using System;
using System.Collections.Generic;

namespace VolcanoScope.Sim
{
    /// <summary>Shelter assignment, A* routing and kinematic resident movement.</summary>
    public static class EvacuationModel
    {
        public static bool EdgeOpen(GraphEdge e, ScenarioParams sc) => !e.IsBridgeLink || sc.bridgeOpen;

        static bool IsShelterNode(WorldLayout w, int node)
        {
            foreach (var s in w.Shelters) if (s.Node == node) return true;
            return false;
        }

        public static int EntryNode(WorldLayout w, V2 home) => w.Graph.NearestNode(home, n => !IsShelterNode(w, n));

        public static List<int> PathTo(WorldLayout w, ScenarioParams sc, int fromNode, int shelter, out double length)
            => AStar.FindPath(w.Graph, fromNode, w.Shelters[shelter].Node, e => EdgeOpen(e, sc), out length);

        /// <summary>Assigns every resident a shelter and an initial path.</summary>
        public static void AssignShelters(SimState s, WorldLayout w, ScenarioParams sc)
        {
            int nS = w.Shelters.Count;
            int nR = s.Residents.Length;
            var lengths = new double[nR, nS];
            var paths = new List<int>[nR, nS];
            var distToShelter = new double[nS][];
            for (int k = 0; k < nS; k++)
                distToShelter[k] = s.ShelterOpen[k] ? AStar.DistancesFrom(w.Graph, w.Shelters[k].Node, e => EdgeOpen(e, sc)) : null;
            for (int i = 0; i < nR; i++)
            {
                var r = s.Residents[i];
                for (int k = 0; k < nS; k++)
                {
                    lengths[i, k] = double.MaxValue;
                    if (!s.ShelterOpen[k]) continue;
                    // Residents join the street network at whichever corner gives the shortest total trip.
                    int entry = -1; double best = double.MaxValue;
                    for (int n = 0; n < w.Graph.Nodes.Count; n++)
                    {
                        if (!w.IsStreetNode(n) || distToShelter[k][n] == double.MaxValue) continue;
                        double lead = V2.Distance(r.Spawn.Home, w.Graph.Nodes[n]);
                        if (lead > 120) continue;
                        double tot = lead + distToShelter[k][n];
                        if (tot < best - 1e-9) { best = tot; entry = n; }
                    }
                    if (entry < 0) continue;
                    var p = PathTo(w, sc, entry, k, out double len);
                    if (p == null) continue;
                    paths[i, k] = p;
                    lengths[i, k] = len + V2.Distance(r.Spawn.Home, w.Graph.Nodes[entry]);
                }
            }

            var assigned = new int[nS];
            if (!sc.balancedAssignment)
            {
                // Naive: nearest open shelter by straight-line distance, ignoring capacity and roads.
                for (int i = 0; i < nR; i++)
                {
                    int best = -1; double bd = double.MaxValue;
                    for (int k = 0; k < nS; k++)
                    {
                        if (!s.ShelterOpen[k] || lengths[i, k] == double.MaxValue) continue;
                        double d = V2.Distance(s.Residents[i].Spawn.Home, w.Shelters[k].Position);
                        if (d < bd) { bd = d; best = k; }
                    }
                    SetRoute(s.Residents[i], w, best, paths[i, best]);
                }
            }
            else
            {
                // Balanced: residents with the most to lose (largest regret) pick first; capacity respected; path length based.
                var order = new List<int>();
                var regret = new double[nR];
                for (int i = 0; i < nR; i++)
                {
                    double b1 = double.MaxValue, b2 = double.MaxValue;
                    for (int k = 0; k < nS; k++) { double l = lengths[i, k]; if (l < b1) { b2 = b1; b1 = l; } else if (l < b2) b2 = l; }
                    regret[i] = (b2 == double.MaxValue ? 1e6 : b2 - b1) + b1 * 1e-3;
                    order.Add(i);
                }
                order.Sort((a, b) => regret[b].CompareTo(regret[a]) != 0 ? regret[b].CompareTo(regret[a]) : a.CompareTo(b));
                foreach (int i in order)
                {
                    int best = -1; double bd = double.MaxValue;
                    for (int k = 0; k < nS; k++)
                    {
                        if (lengths[i, k] == double.MaxValue || assigned[k] >= w.Shelters[k].Capacity) continue;
                        if (lengths[i, k] < bd) { bd = lengths[i, k]; best = k; }
                    }
                    if (best < 0) // all full: fall back to shortest
                        for (int k = 0; k < nS; k++) if (lengths[i, k] < bd) { bd = lengths[i, k]; best = k; }
                    assigned[best]++;
                    SetRoute(s.Residents[i], w, best, paths[i, best]);
                }
            }
        }

        static void SetRoute(ResidentState r, WorldLayout w, int shelter, List<int> nodes)
        {
            r.Shelter = shelter;
            r.PathNodes.Clear(); r.Waypoints.Clear();
            r.WaypointIndex = 0;
            if (nodes == null) return;
            r.PathNodes.AddRange(nodes);
            foreach (int n in nodes) r.Waypoints.Add(w.Graph.Nodes[n]);
            r.PathLength = r.RemainingDistance();
        }

        /// <summary>Shelter full: re-route to the nearest open shelter with space (by path length).</summary>
        static bool Reroute(SimState s, WorldLayout w, ScenarioParams sc, ResidentState r)
        {
            int from = w.Shelters[r.Shelter].Node;
            int best = -1; double bd = double.MaxValue; List<int> bp = null;
            for (int k = 0; k < w.Shelters.Count; k++)
            {
                if (k == r.Shelter || !s.ShelterOpen[k] || s.ShelterOccupancy[k] >= w.Shelters[k].Capacity) continue;
                var p = AStar.FindPath(w.Graph, from, w.Shelters[k].Node, e => EdgeOpen(e, sc), out double len);
                if (p != null && len < bd) { bd = len; best = k; bp = p; }
            }
            if (best < 0) return false;
            r.Shelter = best;
            r.PathNodes.Clear(); r.PathNodes.AddRange(bp);
            r.Waypoints.Clear(); foreach (int n in bp) r.Waypoints.Add(w.Graph.Nodes[n]);
            r.WaypointIndex = 0;
            r.Reroutes++;
            return true;
        }

        public static void Step(SimState s, WorldLayout w, ScenarioParams sc, EruptionParams p, double dt)
        {
            foreach (var r in s.Residents)
            {
                r.PreviousPosition = r.Position;
                switch (r.Status)
                {
                    case EvacStatus.AtHome:
                        if (s.WarningIssued || s.Time >= p.precursorEnd) r.Status = EvacStatus.WaitingForWarning;
                        break;
                    case EvacStatus.WaitingForWarning:
                        if (s.WarningIssued && s.Time >= s.WarningTime + r.ReactionDelay - 1e-9)
                        {
                            r.Status = EvacStatus.Evacuating;
                            r.EvacStartTime = s.Time;
                        }
                        break;
                    case EvacStatus.Evacuating:
                        Move(s, w, sc, r, dt);
                        break;
                }

                if (r.Status != EvacStatus.Safe && r.Status != EvacStatus.Stranded)
                {
                    if (s.HazardEnabled[(int)HazardType.Lava] && HazardModels.InLavaCorridor(s, p, w, r.Position))
                    { r.Status = EvacStatus.Stranded; r.StrandReason = StrandReason.Lava; }
                    else if (s.HazardEnabled[(int)HazardType.Pyroclastic] && HazardModels.InPyroArea(s, p, w, r.Position))
                    { r.Status = EvacStatus.Stranded; r.StrandReason = StrandReason.Pyroclastic; }
                }
            }
        }

        static void Move(SimState s, WorldLayout w, ScenarioParams sc, ResidentState r, double dt)
        {
            double budget = r.Speed * dt;
            int guard = 0;
            while (budget > 1e-9 && guard++ < 16)
            {
                if (r.WaypointIndex >= r.Waypoints.Count)
                {
                    // Arrived at shelter
                    if (r.Shelter >= 0 && s.ShelterOccupancy[r.Shelter] < w.Shelters[r.Shelter].Capacity)
                    {
                        s.ShelterOccupancy[r.Shelter]++;
                        r.Status = EvacStatus.Safe;
                        r.SafeTime = s.Time;
                        s.LastSafeTime = s.Time;
                        return;
                    }
                    if (r.Shelter < 0 || !Reroute(s, w, sc, r)) return; // nowhere to go: keeps waiting at the door
                    continue;
                }
                V2 target = r.Waypoints[r.WaypointIndex];
                double d = V2.Distance(r.Position, target);
                if (d <= budget) { r.Position = target; budget -= d; r.WaypointIndex++; }
                else { r.Position = r.Position + (target - r.Position) * (budget / d); budget = 0; }
            }
        }

        public static double Eta(SimState s, ResidentState r)
        {
            if (r.Status == EvacStatus.Safe || r.Status == EvacStatus.Stranded) return 0;
            double wait = 0;
            if (r.Status != EvacStatus.Evacuating)
            {
                if (!s.WarningIssued) return -1;
                wait = Math.Max(0, s.WarningTime + r.ReactionDelay - s.Time);
            }
            return wait + r.RemainingDistance() / Math.Max(0.01, r.Speed);
        }
    }
}
