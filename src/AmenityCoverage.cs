using System;
using System.Collections.Generic;
using ColossalFramework;
using UnityEngine;

namespace CivicPressure
{
    // Per-census spatial index. No path requests and no per-citizen facility scans.
    internal sealed class AmenityCoverage
    {
        private readonly Dictionary<long, List<Vector3>> transit = new Dictionary<long, List<Vector3>>();
        private readonly Dictionary<long, List<Vector3>> parks = new Dictionary<long, List<Vector3>>();
        private int nodeCursor = 1, parkCursor = 1;
        private readonly bool transitUnlocked, parksUnlocked;

        internal AmenityCoverage(bool transitUnlocked, bool parksUnlocked)
        {
            this.transitUnlocked = transitUnlocked;
            this.parksUnlocked = parksUnlocked;
        }
        private static long Key(int x, int z) { return ((long)x << 32) | (uint)z; }
        private static int Cell(float value) { return (int)Math.Floor(value / 800); }
        private static void Add(Dictionary<long, List<Vector3>> grid, Vector3 point)
        {
            long key = Key(Cell(point.x), Cell(point.z)); List<Vector3> list;
            if (!grid.TryGetValue(key, out list)) { list = new List<Vector3>(); grid.Add(key, list); }
            list.Add(point);
        }
        internal static bool Within(float dx, float dz, float radius)
        { return dx * dx + dz * dz <= radius * radius; }
        private static bool Covered(Dictionary<long, List<Vector3>> grid, Vector3 point, float radius)
        {
            for (int x = Cell(point.x - radius); x <= Cell(point.x + radius); x++)
                for (int z = Cell(point.z - radius); z <= Cell(point.z + radius); z++) {
                    List<Vector3> list; if (!grid.TryGetValue(Key(x, z), out list)) continue;
                    foreach (Vector3 stop in list) if (Within(stop.x - point.x, stop.z - point.z, radius)) return true;
                }
            return false;
        }
        internal static bool Running(TransportLine.Flags flags)
        {
            TransportLine.Flags required = TransportLine.Flags.Created | TransportLine.Flags.Complete;
            // Day-only/night-only routes still provide access; do not oscillate at dawn/dusk.
            return (flags & required) == required &&
                (flags & (TransportLine.Flags.Deleted | TransportLine.Flags.Temporary | TransportLine.Flags.Invalid)) == 0 &&
                (flags & (TransportLine.Flags.DisabledDay | TransportLine.Flags.DisabledNight)) !=
                (TransportLine.Flags.DisabledDay | TransportLine.Flags.DisabledNight);
        }
        // Sightseeing, mail, fishing and evacuation lines do not take residents where they need to go.
        internal static bool Public(TransportInfo.TransportType type)
        {
            return type != TransportInfo.TransportType.EvacuationBus && type != TransportInfo.TransportType.Pedestrian &&
                type != TransportInfo.TransportType.TouristBus && type != TransportInfo.TransportType.HotAirBalloon &&
                type != TransportInfo.TransportType.Post && type != TransportInfo.TransportType.Fishing;
        }
        internal bool Step()
        {
            NetNode[] nodes = Singleton<NetManager>.instance.m_nodes.m_buffer;
            TransportLine[] lines = Singleton<TransportManager>.instance.m_lines.m_buffer;
            if (transitUnlocked && nodeCursor < nodes.Length) {
                int end = Math.Min(nodeCursor + 4096, nodes.Length);
                for (; nodeCursor < end; nodeCursor++) {
                    if (nodes[nodeCursor].m_transportLine == 0) continue;
                    NetNode node = nodes[nodeCursor]; ushort line = node.m_transportLine;
                    if ((node.m_flags & (NetNode.Flags.Created | NetNode.Flags.Deleted)) == NetNode.Flags.Created &&
                        line != 0 && line < lines.Length && Running(lines[line].m_flags)) {
                        TransportInfo info = lines[line].Info;
                        if (info == null || Public(info.m_transportType)) Add(transit, node.m_position);
                    }
                }
                return false;
            }
            Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            if ((parksUnlocked || transitUnlocked) && parkCursor < buildings.Length) {
                int end = Math.Min(parkCursor + 4096, buildings.Length);
                for (; parkCursor < end; parkCursor++) {
                    if (!CivicSimulation.Live(buildings[parkCursor].m_flags)) continue;
                    Building b = buildings[parkCursor];
                    if (b.Info == null ||
                        (b.m_flags & (Building.Flags.Active | Building.Flags.Completed)) != (Building.Flags.Active | Building.Flags.Completed) ||
                        (b.m_flags & (Building.Flags.Abandoned | Building.Flags.Collapsed | Building.Flags.Demolishing)) != 0) continue;
                    BuildingAI ai = b.Info.m_buildingAI;
                    if (ai is ParkAI || ai is ParkBuildingAI || ai is ParkGateAI) Add(parks, b.m_position);
                    else if (ai is CableCarStationAI) Add(transit, b.m_position); // Cable cars have no transport line.
                }
                return false;
            }
            return true;
        }
        internal int Missing(Vector3 home)
        {
            int mask = transitUnlocked && !Covered(transit, home, 800) ? 1 << 15 : 0;
            if (parksUnlocked && !Covered(parks, home, 600)) mask |= 1 << 16;
            return mask;
        }
    }
}
