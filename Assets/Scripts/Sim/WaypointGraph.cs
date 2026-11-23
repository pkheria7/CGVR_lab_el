using System;
using System.Collections.Generic;

namespace VolcanoScope.Sim
{
    public enum EdgeKind { Street = 0, Road = 1, Bridge = 2 }

    public sealed class GraphEdge
    {
        public int Index, A, B;
        public double Length;
        public EdgeKind Kind;
        public bool IsBridgeLink;   // the infrastructure link closed in S1/S2
        public int Other(int n) => n == A ? B : A;
    }

    /// <summary>Road network used both for A* evacuation routing and for generating road meshes.</summary>
    public sealed class WaypointGraph
    {
        public readonly List<V2> Nodes = new List<V2>();
        public readonly List<GraphEdge> Edges = new List<GraphEdge>();
        public readonly List<List<int>> Adjacency = new List<List<int>>(); // node -> edge indices

        public int AddNode(V2 p) { Nodes.Add(p); Adjacency.Add(new List<int>()); return Nodes.Count - 1; }

        public int AddEdge(int a, int b, EdgeKind kind = EdgeKind.Street, bool bridgeLink = false)
        {
            var e = new GraphEdge { Index = Edges.Count, A = a, B = b, Kind = kind, IsBridgeLink = bridgeLink, Length = V2.Distance(Nodes[a], Nodes[b]) };
            Edges.Add(e);
            Adjacency[a].Add(e.Index);
            Adjacency[b].Add(e.Index);
            return e.Index;
        }

        public int NearestNode(V2 p, Func<int, bool> filter = null)
        {
            int best = -1; double bd = double.MaxValue;
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (filter != null && !filter(i)) continue;
                double d = V2.Distance(p, Nodes[i]);
                if (d < bd - 1e-9) { bd = d; best = i; }
            }
            return best;
        }
    }

    /// <summary>Deterministic A* (binary heap with insertion-order tie break).</summary>
    public static class AStar
    {
        struct HeapItem { public double F; public long Order; public int Node; }

        sealed class MinHeap
        {
            readonly List<HeapItem> _a = new List<HeapItem>();
            public int Count => _a.Count;
            static bool Less(HeapItem x, HeapItem y) => x.F < y.F || (x.F == y.F && x.Order < y.Order);
            public void Push(HeapItem it)
            {
                _a.Add(it); int i = _a.Count - 1;
                while (i > 0) { int p = (i - 1) / 2; if (!Less(_a[i], _a[p])) break; var t = _a[i]; _a[i] = _a[p]; _a[p] = t; i = p; }
            }
            public HeapItem Pop()
            {
                var top = _a[0]; var last = _a[_a.Count - 1]; _a.RemoveAt(_a.Count - 1);
                if (_a.Count > 0)
                {
                    _a[0] = last; int i = 0;
                    while (true)
                    {
                        int l = 2 * i + 1, r = l + 1, m = i;
                        if (l < _a.Count && Less(_a[l], _a[m])) m = l;
                        if (r < _a.Count && Less(_a[r], _a[m])) m = r;
                        if (m == i) break;
                        var t = _a[i]; _a[i] = _a[m]; _a[m] = t; i = m;
                    }
                }
                return top;
            }
        }

        /// <summary>Dijkstra distances from source to every node (double.MaxValue = unreachable).</summary>
        public static double[] DistancesFrom(WaypointGraph g, int source, Func<GraphEdge, bool> edgeOpen)
        {
            int n = g.Nodes.Count;
            var dist = new double[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) dist[i] = double.MaxValue;
            dist[source] = 0;
            var open = new MinHeap();
            long order = 0;
            open.Push(new HeapItem { F = 0, Order = order++, Node = source });
            while (open.Count > 0)
            {
                var cur = open.Pop();
                int u = cur.Node;
                if (done[u]) continue;
                done[u] = true;
                foreach (int ei in g.Adjacency[u])
                {
                    var e = g.Edges[ei];
                    if (edgeOpen != null && !edgeOpen(e)) continue;
                    int v = e.Other(u);
                    double nd = dist[u] + e.Length;
                    if (nd < dist[v] - 1e-9) { dist[v] = nd; open.Push(new HeapItem { F = nd, Order = order++, Node = v }); }
                }
            }
            return dist;
        }

        /// <summary>Returns node path from start to goal (inclusive) or null. edgeOpen filters closed links.</summary>
        public static List<int> FindPath(WaypointGraph g, int start, int goal, Func<GraphEdge, bool> edgeOpen, out double length)
        {
            length = 0;
            if (start < 0 || goal < 0) return null;
            if (start == goal) return new List<int> { start };
            int n = g.Nodes.Count;
            var gScore = new double[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { gScore[i] = double.MaxValue; came[i] = -1; }
            gScore[start] = 0;
            var open = new MinHeap();
            long order = 0;
            open.Push(new HeapItem { F = V2.Distance(g.Nodes[start], g.Nodes[goal]), Order = order++, Node = start });
            while (open.Count > 0)
            {
                var cur = open.Pop();
                int u = cur.Node;
                if (closed[u]) continue;
                if (u == goal) break;
                closed[u] = true;
                foreach (int ei in g.Adjacency[u])
                {
                    var e = g.Edges[ei];
                    if (edgeOpen != null && !edgeOpen(e)) continue;
                    int v = e.Other(u);
                    if (closed[v]) continue;
                    double tg = gScore[u] + e.Length;
                    if (tg < gScore[v] - 1e-9)
                    {
                        gScore[v] = tg; came[v] = u;
                        open.Push(new HeapItem { F = tg + V2.Distance(g.Nodes[v], g.Nodes[goal]), Order = order++, Node = v });
                    }
                }
            }
            if (gScore[goal] == double.MaxValue) return null;
            var path = new List<int>();
            for (int c = goal; c != -1; c = came[c]) path.Add(c);
            path.Reverse();
            length = gScore[goal];
            return path;
        }
    }

    /// <summary>Polyline with arc-length parameterisation (lava channel, river).</summary>
    public sealed class Polyline
    {
        public readonly List<V2> Points = new List<V2>();
        public readonly List<double> Cumulative = new List<double>();
        public double Length => Cumulative.Count > 0 ? Cumulative[Cumulative.Count - 1] : 0;

        public Polyline(IEnumerable<V2> pts)
        {
            foreach (var p in pts)
            {
                Cumulative.Add(Points.Count == 0 ? 0 : Cumulative[Cumulative.Count - 1] + V2.Distance(Points[Points.Count - 1], p));
                Points.Add(p);
            }
        }

        public V2 Sample(double s)
        {
            if (s <= 0) return Points[0];
            for (int i = 1; i < Points.Count; i++)
            {
                if (s <= Cumulative[i])
                {
                    double seg = Cumulative[i] - Cumulative[i - 1];
                    return V2.Lerp(Points[i - 1], Points[i], seg > 0 ? (s - Cumulative[i - 1]) / seg : 0);
                }
            }
            return Points[Points.Count - 1];
        }

        /// <summary>Distance from p to the portion of the polyline in [0, maxAlong].</summary>
        public double DistanceTo(V2 p, double maxAlong)
        {
            if (maxAlong <= 0) return double.MaxValue;
            double best = double.MaxValue;
            for (int i = 1; i < Points.Count; i++)
            {
                double s0 = Cumulative[i - 1];
                if (s0 >= maxAlong) break;
                V2 a = Points[i - 1], b = Points[i];
                if (Cumulative[i] > maxAlong) b = Sample(maxAlong);
                double d = SimMath.DistanceToSegment(p, a, b, out _);
                if (d < best) best = d;
            }
            return best;
        }
    }
}
