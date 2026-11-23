using System.Collections.Generic;
using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Evacuation
{
    /// <summary>Glowing ground lines with animated chevrons along every route residents use; closed links drawn struck out.</summary>
    public class RouteRenderer : MonoBehaviour, ISimView
    {
        public MeshFilter openFilter;
        public MeshFilter closedFilter;
        public float width = 3.6f;
        public float lift = 0.35f;
        int _rerouteSum = -1;
        Mesh _open, _closed;

        public void OnSimReset(SimulationManager sim) { _rerouteSum = -1; Rebuild(sim); }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            int sum = 0;
            foreach (var r in sim.State.Residents) sum += r.Reroutes;
            if (sum != _rerouteSum) Rebuild(sim);
        }

        void Rebuild(SimulationManager sim)
        {
            var s = sim.State; var w = sim.Layout;
            var used = new HashSet<long>();
            var directed = new List<(int a, int b)>();
            int sum = 0;
            foreach (var r in s.Residents)
            {
                sum += r.Reroutes;
                for (int i = 1; i < r.PathNodes.Count; i++)
                {
                    int a = r.PathNodes[i - 1], b = r.PathNodes[i];
                    long key = Mathf.Min(a, b) * 1000L + Mathf.Max(a, b);
                    if (used.Add(key)) directed.Add((a, b));
                }
            }
            _rerouteSum = sum;
            var mb = new MeshBuilder();
            foreach (var (a, b) in directed) AddSegment(mb, w, a, b);
            if (_open == null) _open = new Mesh { name = "Routes" };
            Assign(_open, mb, openFilter);

            mb.Clear();
            if (!sim.Scenario.bridgeOpen)
            {
                var e = w.Graph.Edges[w.BridgeEdge];
                AddSegment(mb, w, e.A, e.B);
            }
            if (_closed == null) _closed = new Mesh { name = "ClosedRoutes" };
            Assign(_closed, mb, closedFilter);
        }

        static void Assign(Mesh m, MeshBuilder mb, MeshFilter f)
        {
            m.Clear();
            m.SetVertices(mb.V); m.SetNormals(mb.N); m.SetUVs(0, mb.UV); m.SetTriangles(mb.T, 0);
            m.RecalculateBounds();
            if (f) f.sharedMesh = m;
        }

        void AddSegment(MeshBuilder mb, WorldLayout w, int na, int nb)
        {
            Vector2 a = new Vector2((float)w.Graph.Nodes[na].x, (float)w.Graph.Nodes[na].z);
            Vector2 b = new Vector2((float)w.Graph.Nodes[nb].x, (float)w.Graph.Nodes[nb].z);
            Vector2 dir = (b - a).normalized; Vector2 n = new Vector2(-dir.y, dir.x) * (width * 0.5f);
            float len = Vector2.Distance(a, b);
            int seg = Mathf.Max(1, Mathf.CeilToInt(len / 8f));
            int start = mb.V.Count;
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                Vector2 p = Vector2.Lerp(a, b, u);
                float y = TownLayout.RoadY(p.x, p.y) + lift;
                mb.AddVertex(new Vector3(p.x + n.x, y, p.y + n.y), Vector3.up, Color.white, new Vector2(u * len, 0));
                mb.AddVertex(new Vector3(p.x - n.x, y, p.y - n.y), Vector3.up, Color.white, new Vector2(u * len, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int l0 = start + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                mb.AddTri(r0, l0, l1); mb.AddTri(r0, l1, r1);
            }
        }
    }
}
