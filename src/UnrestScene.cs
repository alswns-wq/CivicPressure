using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // What the protest sheet draws. Published with UnrestView by the simulation thread; nothing here is saved.
    internal sealed class UnrestScene
    {
        internal long Stamp;
        internal ushort Hall, Station, StartRoad;
        internal bool CityHall;
        internal ushort[] Roads;
        internal int Leg;
        internal string StartName = "", Cause = "";
        internal DamageRecord[] Damage;
        internal ushort[] Cars;
        internal bool[] Armed;

        private static long startStamp;
        private static ushort startRoad;
        private static string startName = "";

        internal static UnrestScene Make(UnrestEvent e, bool cityHall, DateTime now)
        {
            // Walked roads are trimmed from the event, so the first road is kept here. An event loaded halfway has no known start.
            if (startStamp != e.Started)
            {
                startStamp = e.Started; startRoad = 0; startName = "";
                if (e.Leg < e.Roads.Length && now.Ticks - e.Started < GameClock.Minutes(20))
                {
                    startRoad = e.Roads[e.Leg];
                    startName = Singleton<NetManager>.instance.GetSegmentName(startRoad) ?? "";
                }
            }
            UnrestScene s = new UnrestScene { Stamp = e.Started, Hall = e.Hall, Station = e.DeployedStation, CityHall = cityHall,
                Roads = e.Roads, Leg = e.Leg, StartRoad = startRoad, StartName = startName, Damage = e.Damage };
            IncidentReport draft = CivicRecords.Draft;
            if (draft != null) s.Cause = draft.Cause;
            s.Cars = PoliceDeployment.Convoy(e, out s.Armed);
            return s;
        }
    }

    internal static partial class PoliceDeployment
    {
        internal static ushort[] Convoy(UnrestEvent e, out bool[] armed)
        {
            PoliceUnit[] units = Units(e);
            ushort[] cars = new ushort[units.Length]; armed = new bool[units.Length];
            for (int i = 0; i < units.Length; i++) { cars[i] = units[i].Vehicle; armed[i] = DevArmedCars.ContainsKey(cars[i]); }
            return cars;
        }
    }

    // A small map of the real streets around a protest: roads and buildings are painted once into a texture,
    // the crowd, patrol cars and damage are sprites moved every frame.
    internal sealed class SceneMap
    {
        internal const float W = 310, H = 112;
        private const int TW = 620, TH = 224;
        private static readonly Color32 Ground = new Color32(225, 232, 231, 255), House = new Color32(198, 209, 212, 255), Highway = new Color32(240, 150, 40, 255);
        internal int Burning, Fallen, Broken;
        private const float Closest = .15f, Widest = 17280f / TH; // meters per pixel: one street corner to the whole map
        private readonly UIPanel panel;
        private readonly UITextureSprite image;
        private readonly UIButton fit;
        private readonly Texture2D texture;
        private readonly Color32[] pixels = new Color32[TW * TH];
        // What is shown now, the automatic frame around the event, and what the texture holds. Meters are per texture pixel.
        private float left, bottom, meters, homeLeft, homeBottom, homeMeters, paintedLeft, paintedBottom, paintedMeters;
        private float repaintAt, touched;
        private bool dragging; private Vector2 grab;
        // The player's own view of one event outlives the sheet, which is rebuilt whenever its contents change.
        private static long keptFor; private static float keptLeft, keptBottom, keptMeters;
        private ushort markA, markB, start; private int district;
        private readonly List<ushort> route = new List<ushort>();
        private sealed class Label { internal UIPanel Chip; internal Vector3 World; }
        private readonly List<Label> labels = new List<Label>();
        private UISprite crowd;
        private UIPanel crowdTag, policeTag, supportTag;
        private readonly List<UISprite> cars = new List<UISprite>(), marks = new List<UISprite>();
        private readonly List<Rect> taken = new List<Rect>(), moving = new List<Rect>();
        private float nextDamage;
        private long stamp; private ushort hall;
        private bool riot;

        internal SceneMap(UIComponent parent, float x, float y)
        {
            panel = parent.AddUIComponent<UIPanel>();
            Paper.Place(panel, x, y, W, H);
            texture = new Texture2D(TW, TH, TextureFormat.RGBA32, false);
            texture.name = "CivicPressureMap"; texture.wrapMode = TextureWrapMode.Clamp;
            image = panel.AddUIComponent<UITextureSprite>();
            image.isInteractive = false; image.texture = texture;
            Paper.Place(image, 0, 0, W, H);
            panel.clipChildren = true; panel.tooltip = L.T("마우스 휠로 확대·축소하고, 끌어서 옮깁니다.");
            panel.eventMouseDown += delegate { dragging = true; grab = Cursor(); };
            fit = Button(L.T("맞춤"), W - 92, 42, delegate { Home(); });
            Button("−", W - 48, 22, delegate { Zoom(1.6f, new Vector2(W / 2, H / 2)); });
            Button("+", W - 24, 22, delegate { Zoom(1 / 1.6f, new Vector2(W / 2, H / 2)); });
            Wheel(panel);
        }

        // ---- View ----
        private UIButton Button(string text, float x, float w, MouseEventHandler click)
        {
            UIButton button = Paper.Button(panel, text, x, H - 22, w, 20, "b", click);
            Wheel(button); return button;
        }
        private void Wheel(UIComponent c)
        {
            c.eventMouseWheel += delegate(UIComponent s, UIMouseEventParameter p) {
                if (p.used) return;
                p.Use(); Zoom(Mathf.Pow(.8f, Mathf.Clamp(p.wheelDelta, -3, 3)), Cursor());
            };
        }
        private Vector2 Cursor()
        {
            Vector2 view = Paper.ViewSize; Vector3 at = panel.absolutePosition;
            return new Vector2((Input.mousePosition.x / Screen.width * view.x - at.x) / Paper.Scale, ((1 - Input.mousePosition.y / Screen.height) * view.y - at.y) / Paper.Scale);
        }

        // The place under the cursor stays under the cursor.
        private void Zoom(float factor, Vector2 at)
        {
            float next = Mathf.Clamp(meters * factor, Closest, Widest), gain = (meters - next) * 2;
            Look(left + at.x * gain, bottom + (H - at.y) * gain, next);
        }
        private void Look(float x, float z, float scale)
        {
            float w = TW * scale / 2, h = TH * scale / 2;
            meters = scale; left = Mathf.Clamp(x + w, -8640, 8640) - w; bottom = Mathf.Clamp(z + h, -8640, 8640) - h;
            keptFor = stamp; keptLeft = left; keptBottom = bottom; keptMeters = meters;
            Shown();
        }
        private void Home() { left = homeLeft; bottom = homeBottom; meters = homeMeters; keptFor = 0; Shown(); }

        // The old picture is stretched at once; the streets are painted again when the hand rests, or twice a second.
        private void Shown()
        {
            float now = Time.realtimeSinceStartup;
            if (repaintAt == 0) touched = now;
            repaintAt = Mathf.Min(now + .12f, touched + .5f); nextDamage = 0;
            Arrange();
        }

        // Every frame while the sheet is open.
        internal void Tick()
        {
            if (dragging && !Input.GetMouseButton(0)) dragging = false;
            if (dragging)
            {
                Vector2 at = Cursor(), by = (at - grab) * 2 * meters; grab = at;
                if (by.sqrMagnitude > 0) Look(left - by.x, bottom + by.y, meters);
            }
            if (repaintAt > 0 && Time.realtimeSinceStartup >= repaintAt) Draw();
        }

        internal void Release() { Retire(0); }
        internal void Retire(float seconds) { if (texture != null) UnityEngine.Object.Destroy(texture, seconds); }

        // The crowd left the painted area, or the event moved on to another building: paint a new map.
        internal bool Stale(UnrestView view)
        {
            if (view.Scene == null) return false;
            float x = (view.Position.x - homeLeft) / homeMeters, z = (view.Position.z - homeBottom) / homeMeters;
            return stamp != view.Scene.Stamp || hall != view.Scene.Hall || riot != view.Riot || x < 12 || z < 12 || x > TW - 12 || z > TH - 12;
        }

        // ---- Painting ----
        internal void PaintEvent(UnrestView view)
        {
            UnrestScene s = view.Scene;
            stamp = s.Stamp; hall = s.Hall; riot = view.Riot;
            NetSegment[] roads = Singleton<NetManager>.instance.m_segments.m_buffer;
            Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            List<Vector3> focus = new List<Vector3>();
            focus.Add(view.Position);
            Vector3 at;
            bool hasHall = Site(buildings, s.Hall, out at);
            if (hasHall && Near(at, view.Position, 3000)) focus.Add(at);
            Vector3 station;
            bool hasStation = Site(buildings, s.Station, out station) && Near(station, view.Position, 1200);
            if (hasStation) focus.Add(station);
            for (int i = Math.Max(0, s.Leg); s.Roads != null && i < s.Roads.Length; i++) if (LiveRoad(roads, s.Roads[i])) route.Add(s.Roads[i]);
            foreach (ushort id in route) focus.Add(roads[id].m_middlePosition);
            bool hasStart = LiveRoad(roads, s.StartRoad) && Near(roads[s.StartRoad].m_middlePosition, view.Position, 3000);
            if (hasStart) focus.Add(roads[s.StartRoad].m_middlePosition);
            foreach (DamageRecord d in s.Damage) { Vector3 spot = new Vector3(d.X, d.Y, d.Z); if (Near(spot, view.Position, 1200)) focus.Add(spot); }
            Frame(focus, 420);
            markA = s.Hall; if (hasStation) markB = s.Station;
            if (hasStart) start = s.StartRoad;
            if (hasHall) Tag(L.T(s.CityHall ? "시청" : "담당 구청"), at, 1);
            if (hasStation) Tag(L.T("경찰서"), station, 1);
            if (hasStart) Tag(s.StartName.Length > 0 ? L.T("시작") + "  " + s.StartName : L.T("시작"), roads[s.StartRoad].m_middlePosition, 2);
            crowdTag = Chip(L.T(view.Riot ? "폭동" : "시위대"), 3);
            crowd = Paper.Picture(panel, "map.crowd", 0, 0, 16, 16);
            crowd.SendToBack(); crowd.zOrder = 1;
            Edge(); Draw();
            Move(view, true);
        }

        internal void PaintNotice(CityView city, int origin, long since)
        {
            // One notice, one stamp: the zoom kept for it must not reach the next notice or the next city.
            stamp = -1 - since;
            Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            RegionView region = origin >= 0 && origin < city.Regions.Length ? city.Regions[origin] : null;
            ushort office = region != null && region.OfficeTransferred ? region.ServiceOfficeId : region != null && region.OfficeId != 0 ? region.OfficeId : city.CityHallId;
            Vector3 at; bool hasHall = Site(buildings, office, out at);
            List<Vector3> focus = new List<Vector3>();
            Vector3 middle = at;
            if (origin > 0 && Extent(origin, focus)) middle = (focus[0] + focus[1]) * .5f;
            if (hasHall) focus.Add(at);
            if (focus.Count == 0) focus.Add(Vector3.zero);
            Frame(focus, origin > 0 ? 600 : 2400);
            markA = office; district = Math.Max(0, origin);
            if (hasHall) Tag(L.T(office == city.CityHallId ? "시청" : "담당 구청"), at, 1);
            if (region != null && origin > 0) Tag(region.Name, middle, 3);
            Edge(); Draw();
        }

        private void Draw()
        {
            NetSegment[] roads = Singleton<NetManager>.instance.m_segments.m_buffer;
            Base(Singleton<BuildingManager>.instance.m_buildings.m_buffer, roads, markA, markB);
            if (district > 0) Tint(district);
            foreach (ushort id in route) if (LiveRoad(roads, id)) Road(roads[id], 8, Color.white);
            foreach (ushort id in route) if (LiveRoad(roads, id)) Road(roads[id], 5, Paper.Red);
            if (LiveRoad(roads, start)) { Road(roads[start], 17, Color.white); Road(roads[start], 12, Paper.Red); }
            texture.SetPixels32(pixels); texture.Apply(false);
            paintedLeft = left; paintedBottom = bottom; paintedMeters = meters; repaintAt = 0;
            Arrange();
        }

        private static bool Near(Vector3 a, Vector3 b, float distance) { a.y = b.y; return (a - b).sqrMagnitude < distance * distance; }
        private static bool Site(Building[] buildings, ushort id, out Vector3 at)
        {
            at = Vector3.zero;
            if (id == 0 || id >= buildings.Length || (buildings[id].m_flags & Building.Flags.Created) == 0) return false;
            at = buildings[id].m_position; return true;
        }
        private static bool LiveRoad(NetSegment[] roads, ushort id)
        { return id != 0 && id < roads.Length && (roads[id].m_flags & (NetSegment.Flags.Created | NetSegment.Flags.Deleted)) == NetSegment.Flags.Created; }

        private static bool Extent(int district, List<Vector3> corners)
        {
            DistrictManager.Cell[] grid = Singleton<DistrictManager>.instance.m_districtGrid;
            int x0 = 512, x1 = -1, z0 = 512, z1 = -1;
            for (int z = 0; z < 512; z += 2) for (int x = 0; x < 512; x += 2)
            {
                DistrictManager.Cell c = grid[z * 512 + x];
                if (!(c.m_district1 == district && c.m_alpha1 > 127) && !(c.m_district2 == district && c.m_alpha2 > 127)) continue;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
            }
            if (x1 < 0) return false;
            corners.Add(new Vector3((x0 - 256) * 19.2f, 0, (z0 - 256) * 19.2f)); corners.Add(new Vector3((x1 - 255) * 19.2f, 0, (z1 - 255) * 19.2f));
            return true;
        }

        private void Frame(List<Vector3> points, float least)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (Vector3 p in points) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            // Leaves room at the border for icons and labels.
            meters = Mathf.Max(least / TW, Mathf.Max((x1 - x0) / (TW * .78f), (z1 - z0) / (TH * .62f)));
            left = (x0 + x1) / 2 - TW * meters / 2; bottom = (z0 + z1) / 2 - TH * meters / 2;
            homeLeft = left; homeBottom = bottom; homeMeters = meters;
            if (keptFor == stamp) { left = keptLeft; bottom = keptBottom; meters = keptMeters; }
        }

        private Vector2 Point(Vector3 p) { return new Vector2((p.x - left) / meters / 2, H - (p.z - bottom) / meters / 2); }

        private void Base(Building[] buildings, NetSegment[] roads, ushort markA, ushort markB)
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Ground;
            float right = left + TW * meters, top = bottom + TH * meters;
            for (int i = 1; i < buildings.Length; i++)
            {
                if ((buildings[i].m_flags & (Building.Flags.Created | Building.Flags.Deleted)) != Building.Flags.Created) continue;
                Vector3 p = buildings[i].m_position;
                if (p.x < left - 60 || p.x > right + 60 || p.z < bottom - 60 || p.z > top + 60 || buildings[i].Info == null) continue;
                bool mark = i == markA || i == markB;
                Block(p, buildings[i].m_angle, Mathf.Max(mark ? 7 * meters : 0, buildings[i].m_width * 3.3f), Mathf.Max(mark ? 7 * meters : 0, buildings[i].m_length * 3.3f), mark ? Paper.Ink : House);
            }
            List<ushort> highways = new List<ushort>();
            for (int i = 1; i < roads.Length; i++)
            {
                if ((roads[i].m_flags & (NetSegment.Flags.Created | NetSegment.Flags.Deleted)) != NetSegment.Flags.Created) continue;
                Vector3 p = roads[i].m_middlePosition;
                if (p.x < left - 120 || p.x > right + 120 || p.z < bottom - 120 || p.z > top + 120) continue;
                NetInfo info = roads[i].Info;
                if (info == null || info.m_class == null || info.m_class.m_service != ItemClass.Service.Road || info.m_netAI == null || info.m_netAI.IsUnderground()) continue;
                RoadBaseAI ai = info.m_netAI as RoadBaseAI;
                if (ai != null && ai.m_highwayRules) highways.Add((ushort)i);
                else Road(roads[i], Width(info), Color.white);
            }
            foreach (ushort id in highways) Road(roads[id], Width(roads[id].Info), Highway); // on top, so crossings do not cut the line
        }

        private float Width(NetInfo info) { return Mathf.Max(Mathf.Clamp(14 / meters, 1.2f, 3.5f), info.m_halfWidth * 1.7f / meters); }

        private void Road(NetSegment road, float width, Color32 color)
        {
            ColossalFramework.Math.Bezier3 curve = UnrestRoads.Curve(road);
            int steps = Mathf.Clamp(Mathf.CeilToInt(road.m_averageLength / Mathf.Max(16, 3 * meters)), 1, 8);
            Vector3 from = curve.Position(0);
            for (int i = 1; i <= steps; i++) { Vector3 to = curve.Position(i / (float)steps); Line(from, to, width, color); from = to; }
        }

        private void Line(Vector3 a, Vector3 b, float width, Color32 color)
        {
            float ax = (a.x - left) / meters, ay = (a.z - bottom) / meters, bx = (b.x - left) / meters, by = (b.z - bottom) / meters, r = width / 2;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 1)), x1 = Mathf.Min(TW - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 1)), y1 = Mathf.Min(TH - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 1));
            float dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float px = x + .5f - ax, py = y + .5f - ay, t = length <= 0 ? 0 : Mathf.Clamp01((px * dx + py * dy) / length);
                float ex = px - t * dx, ey = py - t * dy, cover = r + .5f - Mathf.Sqrt(ex * ex + ey * ey);
                if (cover > 0) Blend(y * TW + x, color, Mathf.Min(1, cover));
            }
        }

        private void Block(Vector3 center, float angle, float halfWidth, float halfLength, Color32 color)
        {
            float cx = (center.x - left) / meters, cy = (center.z - bottom) / meters, w = halfWidth / meters, h = halfLength / meters, r = w + h + 1;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(TW - 1, (int)(cx + r)), y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(TH - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float dx = x + .5f - cx, dy = y + .5f - cy;
                if (Mathf.Abs(dx * cos + dy * sin) <= w && Mathf.Abs(dy * cos - dx * sin) <= h) pixels[y * TW + x] = color;
            }
        }

        private void Blend(int i, Color32 c, float a) { pixels[i] = a >= 1 ? c : Color32.Lerp(pixels[i], c, a); }

        // Shade the district that announced a rally; its border is drawn in full red.
        private void Tint(int district)
        {
            DistrictManager districts = Singleton<DistrictManager>.instance;
            const int step = 4;
            int columns = TW / step + 1, rows = TH / step + 1;
            bool[] inside = new bool[columns * rows];
            for (int y = 0; y < rows; y++) for (int x = 0; x < columns; x++)
                inside[y * columns + x] = districts.GetDistrict(new Vector3(left + (x * step + 2) * meters, 0, bottom + (y * step + 2) * meters)) == district;
            for (int y = 0; y < TH; y++) for (int x = 0; x < TW; x++)
            {
                int cx = x / step, cy = y / step;
                if (!inside[cy * columns + cx]) continue;
                bool rim = cx == 0 || cy == 0 || !inside[cy * columns + cx - 1] || !inside[cy * columns + cx + 1] || !inside[(cy - 1) * columns + cx] || !inside[(cy + 1) * columns + cx];
                Blend(y * TW + x, Paper.Red, rim ? .85f : .12f);
            }
        }

        private void Edge() { Paper.Frame(panel, 0, 0, W, H, Paper.Ink); }

        // ---- Labels ----
        // look 1: dark, 2: start road, 3: red text
        private UIPanel Chip(string text, int look)
        {
            int style = Paper.OneLine | (look == 3 ? Paper.Bold : 0);
            float w = Mathf.Min(160, Paper.Measure(text, 0, 12, style).x + 9);
            UIPanel chip = panel.AddUIComponent<UIPanel>();
            chip.isInteractive = false; Paper.Place(chip, 0, 0, w, 16);
            if (look == 2) Paper.Fill(chip, 0, 0, w, 16, Paper.Red);
            Paper.Fill(chip, look == 2 ? 1 : 0, look == 2 ? 1 : 0, look == 2 ? w - 2 : w, look == 2 ? 14 : 16, look == 1 ? Paper.Ink : Paper.White);
            Paper.Text(chip, text, 4, 0, w - 6, 12, look == 1 ? Paper.White : look == 3 ? Paper.Red : Paper.Ink, style);
            return chip;
        }

        private void Tag(string text, Vector3 world, int look) { labels.Add(new Label { Chip = Chip(text, look), World = world }); }

        // Puts the picture and the fixed labels where the view is now; the rest follows in Move.
        private void Arrange()
        {
            float grow = paintedMeters / meters;
            image.size = new Vector2(W * grow * Paper.Scale, H * grow * Paper.Scale);
            Set(image, (paintedLeft - left) / meters / 2, H - (paintedBottom + TH * paintedMeters - bottom) / meters / 2);
            fit.isVisible = keptFor == stamp;
            taken.Clear(); taken.Add(new Rect(W - 94, H - 24, 94, 24)); // the buttons
            foreach (Label label in labels)
            {
                Vector2 p = Point(label.World);
                label.Chip.isVisible = p.x >= 0 && p.y >= 0 && p.x <= W && p.y <= H;
                if (label.Chip.isVisible) Seat(label.Chip, p, taken, null);
            }
        }

        // A label takes the nearest side of its icon that covers neither the icon nor another label.
        private static void Seat(UIPanel chip, Vector2 p, List<Rect> seats, List<Rect> others)
        {
            float w = chip.width / Paper.Scale, side = w / 2 + 14;
            float[] offsets = { 0, -20, 0, 20, side, 0, -side, 0, side, -20, -side, -20, side, 20, -side, 20, 0, -38, 0, 38, 0, -56, 0, 56 };
            Rect best = new Rect();
            bool free = false;
            for (int i = 0; i < offsets.Length && !free; i += 2)
            {
                Rect box = new Rect(Mathf.Clamp(p.x + offsets[i] - w / 2, 2, W - w - 2), Mathf.Clamp(p.y + offsets[i + 1] - 8, 2, H - 18), w, 16);
                free = Free(box, p, seats, others);
                if (i == 0 || free) best = box;
            }
            // Zoomed far out everything shares one spot: take the nearest gap anywhere on the map.
            float nearest = float.MaxValue;
            for (float y = 2; y <= H - 18 && !free; y += 18) for (float x = 2; x <= W - w - 2; x += 6)
            {
                Rect box = new Rect(x, y, w, 16);
                float far = (new Vector2(x + w / 2, y + 8) - p).sqrMagnitude;
                if (far < nearest && Free(box, p, seats, others)) { nearest = far; best = box; }
            }
            seats.Add(best); Set(chip, best.x, best.y);
        }

        private static void Set(UIComponent c, float x, float y) { c.relativePosition = new Vector3(Mathf.Round(x * Paper.Scale), Mathf.Round(y * Paper.Scale)); }

        // ---- Movement (every frame) ----
        internal void Move(UnrestView view, bool force)
        {
            if (crowd == null || view.Scene == null) return;
            Vector2 p = Point(view.Position);
            // Outside the view the crowd waits at the edge, on the side it is on.
            p = new Vector2(Mathf.Clamp(p.x, 8, W - 8), Mathf.Clamp(p.y, 8, H - 8));
            Set(crowd, p.x - 8, p.y - 8);
            moving.Clear();
            Seat(crowdTag, p, moving, taken);
            if (force || Time.realtimeSinceStartup >= nextDamage) { nextDamage = Time.realtimeSinceStartup + 1; Damage(view); }
            bool animate = UnrestSettings.Animations;
            float blink = animate ? .7f + .3f * Mathf.Cos(Time.realtimeSinceStartup * Mathf.PI * 2 / 2.4f) : 1;
            foreach (UISprite mark in marks) if (mark.isVisible && mark.spriteName == "map.fire") mark.opacity = blink;
            Cars(view, animate);
        }

        private void Cars(UnrestView view, bool animate)
        {
            UnrestScene s = view.Scene;
            Vehicle[] vehicles = Singleton<VehicleManager>.instance.m_vehicles.m_buffer;
            int used = 0, patrols = 0, supports = 0;
            Vector2 patrolAt = Vector2.zero, supportAt = Vector2.zero;
            bool patrolSeen = false, supportSeen = false;
            for (int i = 0; view.Riot && i < s.Cars.Length; i++)
            {
                ushort id = s.Cars[i];
                if (s.Armed[i]) supports++; else patrols++;
                if (id == 0 || id >= vehicles.Length || (vehicles[id].m_flags & (Vehicle.Flags.Created | Vehicle.Flags.Spawned)) != (Vehicle.Flags.Created | Vehicle.Flags.Spawned)) continue;
                Vector2 p = Point(vehicles[id].GetLastFramePosition());
                if (p.x < 0 || p.y < 0 || p.x > W || p.y > H) continue;
                if (used == cars.Count) { UISprite added = Paper.Picture(panel, "car.2", 0, 0, 22, 22); cars.Add(added); added.SendToBack(); added.zOrder = marks.Count + 2; } // above the crowd, below the labels
                UISprite car = cars[used++];
                string sprite = (s.Armed[i] ? "sup." : "car.") + (animate ? ((int)(Time.realtimeSinceStartup / .4f) + i) % 2 : 2);
                if (car.spriteName != sprite) car.spriteName = sprite;
                car.isVisible = true; Set(car, p.x - 11, p.y - 11);
                if (s.Armed[i]) { if (!supportSeen) { supportSeen = true; supportAt = p; } }
                else if (!patrolSeen) { patrolSeen = true; patrolAt = p; }
            }
            for (int i = used; i < cars.Count; i++) cars[i].isVisible = false;
            Follow(ref policeTag, patrolSeen && !view.Police, patrolAt, patrols, "경찰차 {0}대");
            Follow(ref supportTag, supportSeen, supportAt, supports, "무장 지원 {0}대");
        }

        private void Follow(ref UIPanel tag, bool show, Vector2 p, int count, string text)
        {
            string caption = show ? string.Format(L.In(text, L.Current), count) : "";
            if (tag != null && tag.name != caption) { UnityEngine.Object.Destroy(tag.gameObject); tag = null; }
            if (!show) return;
            if (tag == null) { tag = Chip(caption, 1); tag.name = caption; }
            Seat(tag, p, moving, taken);
        }

        private static bool Free(Rect box, Vector2 icon, List<Rect> seats, List<Rect> others) { return !box.Contains(icon) && !Hits(box, seats) && (others == null || !Hits(box, others)); }
        private static bool Hits(Rect box, List<Rect> others) { foreach (Rect other in others) if (other.Overlaps(box)) return true; return false; }

        // Burning buildings are red and blink; collapsed or burned-down ones are dark rubble; broken roads get a cross.
        private void Damage(UnrestView view)
        {
            Burning = Fallen = Broken = 0;
            int used = 0;
            if (view.Riot)
            {
                Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
                foreach (DamageRecord d in view.Scene.Damage)
                {
                    bool same = d.Building < buildings.Length && buildings[d.Building].m_buildIndex == d.BuildIndex;
                    bool fallen = d.Destroyed || (same && (buildings[d.Building].m_flags & (Building.Flags.Collapsed | Building.Flags.BurnedDown)) != 0);
                    bool fire = !fallen && same && buildings[d.Building].m_fireIntensity != 0;
                    if (!fallen && !fire) continue;
                    if (fallen) Fallen++; else Burning++;
                    Mark(ref used, fallen ? "map.rubble" : "map.fire", new Vector3(d.X, 0, d.Z), 16);
                }
                NetSegment[] roads = Singleton<NetManager>.instance.m_segments.m_buffer;
                // Counted in the automatic frame, so zooming never changes the number in the sheet.
                float right = homeLeft + TW * homeMeters, top = homeBottom + TH * homeMeters;
                for (int i = 1; i < roads.Length; i++)
                {
                    if ((roads[i].m_flags & (NetSegment.Flags.Created | NetSegment.Flags.Deleted | NetSegment.Flags.Collapsed)) != (NetSegment.Flags.Created | NetSegment.Flags.Collapsed)) continue;
                    Vector3 p = roads[i].m_middlePosition;
                    if (p.x < homeLeft || p.x > right || p.z < homeBottom || p.z > top) continue;
                    Broken++; Mark(ref used, "map.broken", p, 20);
                }
            }
            for (int i = used; i < marks.Count; i++) marks[i].isVisible = false;
        }

        private void Mark(ref int used, string sprite, Vector3 world, float size)
        {
            Vector2 p = Point(world);
            if (used >= 40 || p.x < 6 || p.y < 6 || p.x > W - 6 || p.y > H - 6) return;
            if (used == marks.Count) { UISprite added = Paper.Picture(panel, sprite, 0, 0, size, size); marks.Add(added); added.SendToBack(); added.zOrder = 1; }
            UISprite mark = marks[used++];
            mark.spriteName = sprite; mark.isVisible = true; mark.opacity = 1;
            mark.size = new Vector2(Mathf.Round(size * Paper.Scale), Mathf.Round(size * Paper.Scale));
            Set(mark, p.x - size / 2, p.y - size / 2);
        }
    }
}
