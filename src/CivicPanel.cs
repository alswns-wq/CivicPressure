using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace CivicPressure
{
    // The folding inbox: a rail of file tabs at the screen edge (this component) and one sheet at a time that slides
    // out from under it (CivicPapers.cs). Map pins, visitor pins and the camera helpers live here too.
    public sealed partial class CivicPanel : UIPanel
    {
        private const int None = -1, Complaints = 0, Opinions = 1, Unrest = 2, Happy = 3;
#if DEV
        private const float RailWidth = 64, RailHeight = 282;
#else
        private const float RailWidth = 64, RailHeight = 256;
#endif
        private static readonly string[] TabIcons = { "tab.c", "tab.o", "tab.u", "tab.s" };
        private static readonly string[] TabNames = { "민원", "반대·건의", "시위 · 폭동", "도시 행정" };
        private static readonly Color32[] TabColors = { new Color32(124, 47, 42, 255), new Color32(107, 98, 54, 255), new Color32(58, 63, 68, 255), new Color32(47, 91, 80, 255) };

        private UIView ui;
        private readonly UIPanel[] tabs = new UIPanel[4];
        private readonly UIButton[] tabHits = new UIButton[4];
        private readonly UISprite[] tabCards = new UISprite[4], tabSigns = new UISprite[4];
        private readonly UILabel[] tabCounts = new UILabel[4];
        private readonly string[] tabState = new string[4];
        private UIPanel paper;
        private UIPanel backTab;
        private int open = None, lastTab = Complaints;
        private bool away; // The sheet is put aside so the place on the map can be seen.
        private bool leftSide, dragging;
        private float railY, builtScale, screenWidth, screenHeight, nextPoll;
        private int builtLanguage = -1, positionRevision = -1;
        private bool initialized;
        private ushort observed, openedFor;
        private bool followingPolice, observedUnrest;
        private int newestComplaints = -1;
        private string statusText = "";
#if DEV
        private DevAiPanel aiTest = null;
#endif

        private sealed class Tween
        {
            internal UIComponent Target;
            internal Vector2 From, To;
            internal float Start, Duration;
            internal bool Out, Remove;
        }
        private readonly List<Tween> tweens = new List<Tween>();

        internal void Initialize()
        {
            ui = UIView.GetAView();
            name = "CivicPressurePanel";
            leftSide = UnrestSettings.RailLeft;
            BuildRail();
            // The Unified UI button is a second way in; the rail always stays on screen.
            UnifiedUIButton.Register(L.T("도시 행정"), delegate(bool on) { if (on != (open != None)) TogglePopup(); });
            initialized = true;
            isVisible = true;
            UnifiedUIButton.SetPressed(open != None);
        }

        // ---- Rail ----
        private void BuildRail()
        {
            Paper.Scale = Paper.FitScale;
            builtScale = Paper.Scale; builtLanguage = L.Current; positionRevision = UnrestSettings.ButtonPositionRevision;
            screenWidth = Paper.ViewSize.x; screenHeight = Paper.ViewSize.y;
            Paper.LanguageChanged();
            for (int i = components.Count - 1; i >= 0; i--) { UIComponent old = components[i]; RemoveUIComponent(old); UnityEngine.Object.Destroy(old.gameObject); }
            size = new Vector2(Mathf.Round(RailWidth * Paper.Scale), Mathf.Round(RailHeight * Paper.Scale));
            Paper.Fill(this, 0, 0, RailWidth, RailHeight, new Color32(7, 10, 11, 255));
            Paper.Fill(this, 1, 1, RailWidth - 2, RailHeight - 2, new Color32(20, 25, 28, 255));
            for (int i = 0; i < 3; i++) Paper.Fill(this, 19, 7 + i * 4, 26, 1, new Color32(75, 87, 93, 255));
            UIPanel grip = AddUIComponent<UIPanel>();
            Paper.Place(grip, 0, 0, RailWidth, 20);
            grip.tooltip = L.T("끌어서 옮기기");
            grip.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p) { if (p.buttons == UIMouseButton.Left) dragging = true; };
            for (int i = 0; i < 4; i++)
            {
                int tab = i;
                UIPanel holder = tabs[i] = AddUIComponent<UIPanel>();
                Paper.Place(holder, 2, 20 + i * 58, 60, 56);
                Paper.Fill(holder, 0, 0, 60, 56, TabColors[i]);
                Paper.Fill(holder, 0, 0, 60, 1, Color32.Lerp(TabColors[i], Paper.White, .3f));
                Paper.Fill(holder, 0, 54, 60, 2, Color32.Lerp(TabColors[i], Paper.Edge, .5f));
                Paper.Grain(holder, 0, 0, 60, 56);
                tabCards[i] = Paper.Fill(holder, 5, 7, 38, 40, Paper.Card);
                tabSigns[i] = Paper.Picture(holder, TabIcons[i], 14, 10, 19, 19);
                tabCounts[i] = Paper.Text(holder, "0", 5, 28, 38, 15, Paper.Ink, Paper.Bold | Paper.Center | Paper.OneLine);
                Paper.Picture(holder, "ring", 43, 20, 16, 16);
                tabHits[i] = Paper.Hit(holder, 0, 0, 60, 56, delegate { ClickTab(tab); });
                tabState[i] = null;
            }
#if DEV
            Paper.Button(this, "DEV", 2, 254, 60, 26, "b", delegate { DevPanel.Toggle(); }).tooltip = "개발자 창 열기/닫기";
#endif
            railY = ButtonPosition.Resolve(UnrestSettings.RailY, 250, screenHeight - 40, height);
            leftSide = UnrestSettings.RailLeft;
            PlaceRail();
        }

        private void PlaceRail()
        {
            relativePosition = new Vector3(leftSide ? 0 : Paper.ViewSize.x - width, Mathf.Round(railY));
            if (paper != null && !Moving(paper)) paper.relativePosition = Resting(paper);
            if (backTab != null) backTab.relativePosition = new Vector3(leftSide ? width + 6 : Paper.ViewSize.x - width - 6 - backTab.width, Mathf.Round(railY + 20 * Paper.Scale));
        }

        private Vector3 Resting(UIComponent sheet)
        {
            float gap = Mathf.Round(8 * Paper.Scale);
            return new Vector3(leftSide ? width + gap : Paper.ViewSize.x - width - gap - sheet.width, Mathf.Round(Mathf.Max(6, Mathf.Min(railY, Paper.ViewSize.y - 46 - sheet.height))));
        }
        private Vector3 Hidden(UIComponent sheet) { Vector3 p = Resting(sheet); p.x = leftSide ? -sheet.width : Paper.ViewSize.x; return p; }

        private void DragRail()
        {
            if (!dragging) return;
            float x = Input.mousePosition.x / Screen.width * Paper.ViewSize.x, y = (1 - Input.mousePosition.y / Screen.height) * Paper.ViewSize.y;
            bool side = x < Paper.ViewSize.x / 2;
            railY = ButtonPosition.Clamp(y - 10 * Paper.Scale, Paper.ViewSize.y - 40, height);
            leftSide = side;
            PlaceRail();
            if (Input.GetMouseButton(0)) return;
            dragging = false;
            UnrestSettings.SaveRail(leftSide, ButtonPosition.Normalize(railY, Paper.ViewSize.y - 40, height));
            positionRevision = UnrestSettings.ButtonPositionRevision;
        }

        private void RefreshRail(CityView view, UnrestView unrest)
        {
            int[] counts = new int[2]; bool[] urgent = new bool[2]; int unresolved = 0;
            foreach (ComplaintView c in view.Complaints)
            {
                int tab = TabOf(c);
                if (tab == Complaints) unresolved++;
                if (!Waiting(c)) continue;
                counts[tab]++;
                if (c.Hours < 24) urgent[tab] = true;
            }
            double score = view.CityScore;
            Tab(Complaints, counts[0].ToString(), counts[0] > 0, urgent[0], false, L.T("미해결 민원 ") + unresolved);
            Tab(Opinions, counts[1].ToString(), counts[1] > 0, urgent[1], false, "");
            Tab(Unrest, unrest.Active || unrest.Announced ? "1" : "0", unrest.Active || unrest.Announced, unrest.Active, unrest.Riot,
                unrest.Active ? unrest.Riot ? L.T("폭동 진행 중") : L.T("시위 진행 중") : unrest.Announced ? L.T("집회 사전 예고") : "");
            string grade = CivicStanding.UnseenGrade;
            Tab(Happy, double.IsNaN(score) ? "–" : Math.Floor(score).ToString("0"), !double.IsNaN(score), score < 40, false, grade.Length > 0 ? L.T("새 행정 평가 ") + grade : "");
            // A complaint that has just arrived pushes its tab out for a moment.
            if (newestComplaints >= 0 && counts[0] > newestComplaints) Pop(Complaints);
            newestComplaints = counts[0];
            statusText = unrest.Active ? unrest.Riot ? L.T("폭동 진행 중") : L.T("시위 진행 중") : unresolved > 0 ? L.T("미해결 민원 ") + unresolved : L.T("도시 행정");
            if (!unrest.Active && CivicStanding.UnseenGrade.Length > 0) statusText = L.T("새 행정 평가 ") + CivicStanding.UnseenGrade;
            UnifiedUIButton.SetTooltip(statusText);
        }

        private void Tab(int tab, string count, bool any, bool hot, bool alarm, string note)
        {
            string state = count + any + hot + alarm + note;
            if (tabState[tab] == state) return;
            tabState[tab] = state;
            Color32 ink = alarm ? Paper.White : any ? Paper.Ink : new Color32(141, 153, 157, 255);
            tabCards[tab].color = alarm ? Paper.Red : Paper.Card;
            tabSigns[tab].color = ink;
            Paper.Write(tabCounts[tab], count, 15, Paper.Bold | Paper.Center | Paper.OneLine);
            Paper.Tint(tabCounts[tab], !alarm && any && hot ? Paper.Red : ink);
            tabHits[tab].tooltip = L.T(TabNames[tab]) + (note.Length > 0 ? " · " + note : "");
        }

        private void PlaceTabs()
        {
            for (int i = 0; i < 4; i++)
                if (!Moving(tabs[i])) tabs[i].relativePosition = new Vector3(Mathf.Round((2 + (open == i && !away ? leftSide ? 5 : -5 : 0)) * Paper.Scale), tabs[i].relativePosition.y);
        }

        // ---- Movement ----
        private bool Moving(UIComponent c) { foreach (Tween t in tweens) if (ReferenceEquals(t.Target, c)) return true; return false; }

        private void Slide(UIComponent c, Vector2 from, Vector2 to, float duration, float delay, bool easeOut, bool remove)
        {
            for (int i = tweens.Count - 1; i >= 0; i--) if (ReferenceEquals(tweens[i].Target, c)) tweens.RemoveAt(i);
            if (!UnrestSettings.Animations)
            {
                if (remove) UnityEngine.Object.Destroy(c.gameObject); else c.relativePosition = to;
                return;
            }
            c.relativePosition = from;
            tweens.Add(new Tween { Target = c, From = from, To = to, Start = Time.realtimeSinceStartup + delay, Duration = duration, Out = easeOut, Remove = remove });
        }

        private void Pop(int tab)
        {
            if (!UnrestSettings.Animations) return;
            Vector2 home = tabs[tab].relativePosition, side = home + new Vector2((leftSide ? 18 : -18) * Paper.Scale, 0);
            if (Moving(tabs[tab])) return;
            Slide(tabs[tab], home, side, .16f, 0, true, false);
            tweens.Add(new Tween { Target = tabs[tab], From = side, To = home, Start = Time.realtimeSinceStartup + .31f, Duration = .21f });
        }

        private void Animate()
        {
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < tweens.Count; i++)
            {
                Tween t = tweens[i];
                if (t.Target == null) { tweens.RemoveAt(i--); continue; }
                if (now < t.Start) continue;
                float f = Mathf.Clamp01((now - t.Start) / t.Duration);
                Vector2 p = Vector2.Lerp(t.From, t.To, t.Out ? 1 - (1 - f) * (1 - f) : f * f);
                t.Target.relativePosition = new Vector3(Mathf.Round(p.x), Mathf.Round(p.y));
                if (f < 1) continue;
                tweens.RemoveAt(i--);
                if (t.Remove) UnityEngine.Object.Destroy(t.Target.gameObject);
            }
        }

        // ---- Loop ----
        public override void Update()
        {
            base.Update();
            if (!initialized) return;
            if (builtScale != Paper.FitScale || builtLanguage != L.Current || positionRevision != UnrestSettings.ButtonPositionRevision || screenWidth != Paper.ViewSize.x || screenHeight != Paper.ViewSize.y)
            {
                // The options window reports every slider step; rebuild once the mouse button is up.
                if (!Input.GetMouseButton(0)) { dragging = false; BuildRail(); Rebuild(); RebuildHelp(); }
            }
            DragRail();
            UpdateMap();
            UpdateVisitors();
            if (followingPolice)
            {
                UnrestView tracking = CivicUnrest.View;
                CameraController camera = ToolsModifierControl.cameraController;
                if (open != Unrest || tracking.PoliceVehicle == 0 || camera == null) followingPolice = false;
                else camera.m_targetPosition = tracking.PolicePosition;
            }
            if (ShortcutSettings.Pressed()) TogglePopup();
            Animate();
            Frame();
            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + 0.25f;
            ushort id = WorldInfoPanel.AnyWorldInfoPanelOpen() ? WorldInfoPanel.GetCurrentInstanceID().Building : (ushort)0;
            if (id != observed)
            {
                observed = id;
                if (openedFor != id) openedFor = 0;
                CivicSimulation.Select(id);
            }
            CityView view = CivicSimulation.View;
            UnrestView unrest = CivicUnrest.View;
            if (id != 0 && view.Selected == id && view.Registered && openedFor != id) { openedFor = id; OpenOffice(view); }
            RefreshRail(view, unrest);
            // The next shortcut opens the protest sheet; a sheet that is being read is never swapped.
            if (unrest.Active && !observedUnrest) { Pop(Unrest); if (open == None) lastTab = Unrest; }
            observedUnrest = unrest.Active;
            Render();
            PlaceTabs();
        }

        // Clicking a city hall or district office opens what that office has to deal with.
        private void OpenOffice(CityView view)
        {
            if (open != None && !away) return;
            int area = view.Selected == view.CityHallId ? -1 : view.SelectedDistrict;
            foreach (ComplaintView c in view.Complaints)
                if ((area < 0 || c.Region == area) && Waiting(c)) { Pick(c); Open(TabOf(c), Page.Sheet); return; }
            region = area;
            Open(Happy, area < 0 ? Page.Sheet : Page.Region);
        }

        private void ClickTab(int tab)
        {
            if (open == tab && !away && page == Page.Sheet) { ClosePopup(); return; }
            if (open != tab || away || page == Page.Sheet) PickWaiting(tab);
            Open(tab, Page.Sheet);
        }

        private void Open(int tab, Page next)
        {
            open = lastTab = tab; page = next; away = false;
            if (backTab != null) { UnityEngine.Object.Destroy(backTab.gameObject); backTab = null; }
            isVisible = true;
            UnifiedUIButton.SetPressed(true);
            Render(); PlaceTabs();
        }

        private void ClosePopup()
        {
            // Keep a pending selection response from immediately reopening a manually closed sheet.
            openedFor = WorldInfoPanel.AnyWorldInfoPanelOpen() ? WorldInfoPanel.GetCurrentInstanceID().Building : observed;
            open = None; away = false; page = Page.Sheet; decided = null;
            if (backTab != null) { UnityEngine.Object.Destroy(backTab.gameObject); backTab = null; }
            Render(); PlaceTabs();
            UnifiedUIButton.SetPressed(false);
        }

        private void TogglePopup()
        {
            if (open != None && !away) { ClosePopup(); return; }
            if (!away) PickWaiting(lastTab);
            Open(lastTab, away ? page : Page.Sheet);
        }

        // Slides the sheet away after a camera jump and leaves a tab that brings it back.
        private void StepAside()
        {
            away = true;
            Render(); PlaceTabs();
            if (backTab != null) UnityEngine.Object.Destroy(backTab.gameObject);
            backTab = (UIPanel)ui.AddUIComponent(typeof(UIPanel));
            backTab.name = "CivicPressureBack";
            backTab.size = new Vector2(Mathf.Round(168 * Paper.Scale), Mathf.Round(40 * Paper.Scale));
            Paper.Button(backTab, L.T("서류로 돌아가기"), 0, 0, 168, 40, "b", delegate { Open(open, page); });
            PlaceRail();
            backTab.BringToFront();
        }

        // ---- Camera ----
        private void GoTo(Vector3 position, float distance)
        {
            CameraController camera = ToolsModifierControl.cameraController;
            if (camera == null) return;
            followingPolice = false;
            camera.ClearTarget(); camera.m_targetPosition = position; camera.m_targetSize = distance;
            StepAside();
        }

        private void ShowPlace(ComplaintView c)
        {
            CameraController camera = ToolsModifierControl.cameraController;
            if (c == null || !c.HasRoad || camera == null) return;
            if (c.Visitor != 0) { if (FollowVisitor(camera, c.Visitor, 0)) StepAside(); return; }
            if (c.Kind == ComplaintKind.Opposition) { GoTo(c.Position, 150); return; }
            Vector3 destination = c.Position;
            bool found = c.Hotspot != null ? c.Hotspot.Live() : c.Site != null ? c.Site.Position(out destination) : c.ServiceSite != null ? c.ServiceSite.Position(out destination) :
                c.Home == null || c.Home.Position(out destination);
            if (!found) { Flash(L.T("현장이 변경되었습니다. 다시 집계해 주세요.")); return; }
            if (c.Hotspot != null) destination = c.Hotspot.Position;
            GoTo(destination, c.Home != null || c.Site != null || c.ServiceSite != null ? 60 : 120);
        }

        // Follows the resident on foot, the vehicle they are riding, or the office they are inside.
        private bool FollowVisitor(CameraController camera, uint citizen, ushort office)
        {
            Vector3 spot; InstanceID id;
            if (!VisitorSpot(citizen, office, out spot, out id)) { Flash(L.T("방문자가 이미 도착했거나 이동을 멈췄습니다.")); return false; }
            followingPolice = false;
            camera.SetTarget(id, spot, true);
            return true;
        }

        // Where a visitor is right now: walking (citizen instance), riding (their vehicle, including transit), or
        // inside the office (the building). Riding used to hide the pin and drop the camera (user report 2026-09-18).
        private static bool VisitorSpot(uint citizen, ushort office, out Vector3 spot, out InstanceID id)
        {
            spot = Vector3.zero; id = default(InstanceID);
            CitizenManager citizens = ColossalFramework.Singleton<CitizenManager>.instance;
            if (citizen != 0 && citizen < citizens.m_citizens.m_buffer.Length)
            {
                Citizen person = citizens.m_citizens.m_buffer[citizen];
                // The vehicle comes first: boarding does not release the walking instance at once, so it would sit frozen
                // at the kerb while the car drives away (user report 2026-09-18).
                ushort vehicle = person.m_vehicle;
                VehicleManager vehicles = ColossalFramework.Singleton<VehicleManager>.instance;
                if (vehicle != 0 && vehicle < vehicles.m_vehicles.m_buffer.Length && (vehicles.m_vehicles.m_buffer[vehicle].m_flags & Vehicle.Flags.Created) != 0)
                {
                    spot = vehicles.m_vehicles.m_buffer[vehicle].GetLastFramePosition();
                    id.Vehicle = vehicle;
                    return true;
                }
                ushort instance = person.m_instance;
                if (instance != 0 && instance < citizens.m_instances.m_buffer.Length)
                {
                    spot = citizens.m_instances.m_buffer[instance].GetLastFramePosition();
                    id.CitizenInstance = instance;
                    return true;
                }
            }
            if (office == 0) return false;
            Building[] buildings = ColossalFramework.Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            if (office >= buildings.Length || !CivicSimulation.Live(buildings[office])) return false;
            spot = buildings[office].m_position;
            id.Building = office;
            return true;
        }

        private static UIButton Pin(UIView view, float w, float h, MouseEventHandler click)
        {
            UIButton pin = (UIButton)view.AddUIComponent(typeof(UIButton));
            pin.atlas = Paper.Atlas; pin.canFocus = false; pin.autoSize = false; pin.wordWrap = true;
            pin.size = new Vector2(w, h); pin.font = view.defaultFont;
            pin.normalBgSprite = pin.hoveredBgSprite = pin.pressedBgSprite = pin.focusedBgSprite = "b";
            pin.color = pin.focusedColor = Paper.White; pin.hoveredColor = pin.pressedColor = Paper.Pale;
            pin.textColor = pin.hoveredTextColor = pin.pressedTextColor = pin.focusedTextColor = Paper.Ink;
            pin.textHorizontalAlignment = UIHorizontalAlignment.Center; pin.textVerticalAlignment = UIVerticalAlignment.Middle;
            UISprite stripe = pin.AddUIComponent<UISprite>();
            stripe.atlas = Paper.Atlas; stripe.spriteName = "white"; stripe.isInteractive = false; stripe.name = "Stripe";
            stripe.relativePosition = Vector3.zero; stripe.size = new Vector2(5 * Paper.Scale, h);
            pin.eventClick += click;
            return pin;
        }

        private bool Covered(Rect box) { return Under(box, this) || Under(box, paper) || Under(box, helpWindow) || Under(box, backTab); }
        private static bool Under(Rect box, UIComponent c)
        { return c != null && c.isVisible && box.Overlaps(new Rect(c.relativePosition.x, c.relativePosition.y, c.width, c.height)); }

        private bool mapVisible { get { return UnrestSettings.MapMarkers; } set { UnrestSettings.SetMapMarkers(value); } }
        private bool visitorsVisible { get { return Features.VisitorMarkers; } set { UnrestSettings.SetVisitorMarkers(value); } }
        private int mapShown, visitorsShown;
        private readonly UIButton[] mapPins = new UIButton[24];
        private readonly ComplaintMarker[] mapTargets = new ComplaintMarker[24];
        private readonly Rect[] occupiedPins = new Rect[24];
        // Visitor pins: the mod's own office visitors, so they can be told apart from ordinary citizens.
        private readonly UIButton[] visitorPins = new UIButton[16];
        private readonly uint[] visitorTargets = new uint[16];
        private readonly ushort[] visitorOffices = new ushort[16];
        private float pinScale;

        private void UpdateMap()
        {
            // A new interface size starts with fresh pins.
            if (pinScale != Paper.Scale) { pinScale = Paper.Scale; DropPins(); }
            if (!mapVisible) { foreach (UIButton pin in mapPins) if (pin != null && pin.isVisible) pin.Hide(); return; }
            Camera camera = Camera.main;
            ComplaintMarker[] markers = CivicSimulation.View.Markers;
            float w = 190 * Paper.Scale, h = 44 * Paper.Scale;
            int occupied = 0;
            for (int i = 0; i < mapPins.Length; i++)
            {
                if (camera == null || i >= markers.Length) { if (mapPins[i] != null) mapPins[i].Hide(); continue; }
                ComplaintMarker target = markers[i]; Vector3 point = camera.WorldToScreenPoint(target.Position + Vector3.up * 8);
                if (point.z <= 0) { if (mapPins[i] != null) mapPins[i].Hide(); continue; }
                Rect box = new Rect(point.x / Screen.width * Paper.ViewSize.x - w / 2, (1 - point.y / Screen.height) * Paper.ViewSize.y - h, w, h);
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    bool overlap = false;
                    for (int j = 0; j < occupied; j++) if (box.Overlaps(occupiedPins[j])) { overlap = true; break; }
                    if (!overlap) break;
                    box.y -= h + 2;
                }
                bool blocked = box.x < 0 || box.y < 0 || box.xMax > Paper.ViewSize.x || box.yMax > Paper.ViewSize.y || Covered(box);
                for (int j = 0; j < occupied; j++) if (box.Overlaps(occupiedPins[j])) blocked = true;
                if (blocked) { if (mapPins[i] != null) mapPins[i].Hide(); continue; }
                if (mapPins[i] == null)
                {
                    int slot = i;
                    mapPins[i] = Pin(ui, w, h, delegate { SelectMarker(mapTargets[slot]); });
                    mapPins[i].textScale = .72f * Paper.Scale; Paper.Settle(mapPins[i]);
                }
                mapTargets[i] = target; mapPins[i].relativePosition = new Vector3(box.x, box.y);
                if (mapPins[i].text != target.Text) { mapPins[i].text = target.Text; mapPins[i].tooltip = target.Text; }
                Stripe(mapPins[i], target.Office ? Paper.Blue : target.Severe ? Paper.Red : Paper.Ink);
                mapPins[i].Show(); occupiedPins[occupied++] = box;
            }
            mapShown = occupied;
        }

        // Tooltips of the two switches; only an open sheet asks for them.
        private string MapStatus()
        {
            int total = CivicSimulation.View.Markers.Length;
            return total == 0 ? L.T("민원 지도: 표시할 현장이 없습니다. 집계 완료와 일반 민원을 확인하세요.") :
                L.T("민원 지도: 표시 ") + mapShown + " / " + total + (mapShown == 0 ? L.T(" · 시점을 옮기거나 서류를 접어 가려진 현장을 확인하세요.") : "");
        }

        private string VisitorStatus()
        {
            int total = CivicVisits.Marks.Length;
            return total == 0 ? L.T("방문자 표시: 지금 행정청으로 가는 주민이 없습니다.")
                : L.T("방문자 표시: 화면 안 ") + visitorsShown + " / " + total + L.T("명 · 표식을 누르면 따라갑니다.");
        }

        private static void Stripe(UIButton pin, Color32 color)
        {
            UISprite stripe = pin.Find<UISprite>("Stripe");
            if (stripe != null && !stripe.color.Equals(color)) stripe.color = color;
        }

        private void DropPins()
        {
            for (int i = 0; i < mapPins.Length; i++) if (mapPins[i] != null) { UnityEngine.Object.Destroy(mapPins[i].gameObject); mapPins[i] = null; }
            for (int i = 0; i < visitorPins.Length; i++) if (visitorPins[i] != null) { UnityEngine.Object.Destroy(visitorPins[i].gameObject); visitorPins[i] = null; }
        }

        // Pins over the residents this mod sent to an office, so they are not mistaken for ordinary citizens
        // (subscriber feedback 2026-09-18). Clicking one follows that resident with the camera.
        private void UpdateVisitors()
        {
            VisitorMark[] marks = CivicVisits.Marks;
            if (!visitorsVisible || marks.Length == 0) { foreach (UIButton pin in visitorPins) if (pin != null && pin.isVisible) pin.Hide(); return; }
            Camera camera = Camera.main;
            float w = 180 * Paper.Scale, h = 38 * Paper.Scale;
            int shown = 0;
            for (int i = 0; i < visitorPins.Length; i++)
            {
                bool visible = camera != null && i < marks.Length;
                Vector3 spot = Vector3.zero;
                InstanceID unused;
                // Walking, riding (car or transit), or inside the office during a disturbance.
                if (visible) visible = VisitorSpot(marks[i].Citizen, marks[i].Office, out spot, out unused);
                Vector3 point = visible ? camera.WorldToScreenPoint(spot + Vector3.up * 14) : Vector3.zero;
                Rect box = new Rect(point.x / Screen.width * Paper.ViewSize.x - w / 2, (1 - point.y / Screen.height) * Paper.ViewSize.y - h, w, h);
                if (!visible || point.z <= 0 || box.x < 0 || box.y < 0 || box.xMax > Paper.ViewSize.x || box.yMax > Paper.ViewSize.y || Covered(box)) { if (visitorPins[i] != null) visitorPins[i].Hide(); continue; }
                if (visitorPins[i] == null)
                {
                    int slot = i;
                    visitorPins[i] = Pin(ui, w, h, delegate {
                        CameraController control = ToolsModifierControl.cameraController;
                        if (control != null && visitorTargets[slot] != 0) FollowVisitor(control, visitorTargets[slot], visitorOffices[slot]);
                    });
                    visitorPins[i].textScale = .66f * Paper.Scale; Paper.Settle(visitorPins[i]);
                }
                visitorTargets[i] = marks[i].Citizen; visitorOffices[i] = marks[i].Office;
                visitorPins[i].relativePosition = new Vector3(box.x, box.y);
                string text = VisitorText(marks[i]);
                if (visitorPins[i].text != text) { visitorPins[i].text = text; visitorPins[i].tooltip = text + L.T(" · 이 모드가 보낸 주민입니다. 누르면 따라갑니다."); }
                Stripe(visitorPins[i], marks[i].Kind == 0 ? Paper.Ink : marks[i].Kind == 1 ? Paper.Blue : Paper.Red);
                visitorPins[i].Show(); shown++;
            }
            visitorsShown = shown;
        }

        // Flavour only: why this resident says they came. Everyday errands differ between the city hall and a district office.
        private static readonly string[] HallErrands = { "여권을 만들기 위해", "사업자 등록을 하러", "건축 허가를 문의하러", "세금 문제를 상의하러", "도시 계획 설명을 들으러", "봉사 활동을 신청하러", "반려동물 등록을 하러" };
        private static readonly string[] OfficeErrands = { "주민등록증을 발급받으러", "전입 신고를 하러", "등본을 떼러", "출생 신고를 하러", "혼인 신고를 하러", "복지 상담을 받으러", "쓰레기 배출 신고를 하러", "주차 과태료를 내러", "주차 허가증을 받으러", "이사 폐기물 수거를 신청하러" };

        private string VisitorText(VisitorMark mark)
        {
            string place = OfficeName(mark.Office);
            if (mark.Kind == 2) return place + L.T("에 불만을 품고\n난동을 피우러 방문") ;
            if (mark.Kind == 0) return L.T("민원을 접수하러\n") + place + L.T(" 행정 방문");
            string[] errands = mark.Hall ? HallErrands : OfficeErrands;
            int index = mark.Purpose < 0 || mark.Purpose >= errands.Length ? 0 : mark.Purpose;
            return L.In(errands[index], L.Current) + "\n" + place + L.T(" 행정 방문");
        }

        private readonly System.Collections.Generic.Dictionary<ushort, string> officeNames = new System.Collections.Generic.Dictionary<ushort, string>();
        private float nextNameSweep;

        private string OfficeName(ushort building)
        {
            if (building == 0) return L.T("행정청");
            // Building names change rarely; the cache is dropped every 30 seconds instead of asking the game every frame.
            if (Time.realtimeSinceStartup >= nextNameSweep) { officeNames.Clear(); nextNameSweep = Time.realtimeSinceStartup + 30f; }
            string name;
            if (officeNames.TryGetValue(building, out name)) return name;
            try { name = ColossalFramework.Singleton<BuildingManager>.instance.GetBuildingName(building, InstanceID.Empty); }
            catch (Exception) { name = null; }
            if (string.IsNullOrEmpty(name)) name = L.T("행정청");
            officeNames[building] = name;
            return name;
        }

        private void SelectMarker(ComplaintMarker marker)
        {
            if (marker == null) return;
            foreach (ComplaintView c in CivicSimulation.View.Complaints)
                if (c.Region == marker.Region && c.Key == marker.Key && c.Stamp == marker.Stamp) { Pick(c); Open(TabOf(c), Page.Sheet); return; }
        }

        public override void OnDestroy()
        {
            initialized = false;
#if DEV
            if (aiTest != null) UnityEngine.Object.Destroy(aiTest.gameObject);
#endif
            foreach (Tween t in tweens) if (t.Remove && t.Target != null) UnityEngine.Object.Destroy(t.Target.gameObject);
            tweens.Clear();
            if (map != null) map.Release();
            if (paper != null) UnityEngine.Object.Destroy(paper.gameObject);
            if (backTab != null) UnityEngine.Object.Destroy(backTab.gameObject);
            if (helpWindow != null) UnityEngine.Object.Destroy(helpWindow.gameObject);
            DropPins();
            base.OnDestroy();
        }
    }
}
