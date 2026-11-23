using UnityEngine;
using VolcanoScope.Sim;

namespace VolcanoScope.Environment
{
    /// <summary>Road network meshes generated along the waypoint graph edges, plus bridge decks where roads cross the river.</summary>
    public static class TownLayout
    {
        public const float RoadWidth = 8f;
        public const float RoadLift = 0.18f;

        static bool NearRiver(float x, float z) => Mathf.Abs(z - (float)WorldLayout.RiverZ(x)) < 26f;

        /// <summary>Road surface height: follows the terrain, but stays at bank level over the river (a bridge).</summary>
        public static float RoadY(float x, float z)
        {
            float h = TerrainHeight.Height(x, z);
            if (NearRiver(x, z)) h = Mathf.Max(h, TerrainHeight.TownPlane(x, z) + 0.9f);
            return h + RoadLift;
        }

        public static Mesh BuildRoads(WorldLayout w, bool includeBridgeLink)
        {
            var mb = new MeshBuilder();
            var asphalt = new Color(0.22f, 0.22f, 0.23f);
            var paint = new Color(0.85f, 0.82f, 0.6f);
            foreach (var e in w.Graph.Edges)
            {
                if (e.IsBridgeLink != includeBridgeLink) continue;
                Vector2 a = new Vector2((float)w.Graph.Nodes[e.A].x, (float)w.Graph.Nodes[e.A].z);
                Vector2 b = new Vector2((float)w.Graph.Nodes[e.B].x, (float)w.Graph.Nodes[e.B].z);
                Strip(mb, a, b, RoadWidth, asphalt, 0f);
                Dashes(mb, a, b, paint);
            }
            if (!includeBridgeLink)
                for (int n = 0; n < w.Graph.Nodes.Count; n++)
                {
                    float x = (float)w.Graph.Nodes[n].x, z = (float)w.Graph.Nodes[n].z;
                    float y = RoadY(x, z) + 0.02f;
                    float h = RoadWidth * 0.5f + 1f;
                    mb.AddQuad(new Vector3(x - h, y, z - h), new Vector3(x - h, y, z + h), new Vector3(x + h, y, z + h), new Vector3(x + h, y, z - h), asphalt, Vector3.up);
                }
            return mb.ToMesh(includeBridgeLink ? "BridgeRoad" : "Roads");
        }

        static void Strip(MeshBuilder mb, Vector2 a, Vector2 b, float width, Color c, float extraLift)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * (width * 0.5f);
            float len = Vector2.Distance(a, b);
            int seg = Mathf.Max(1, Mathf.CeilToInt(len / 10f));
            for (int i = 0; i < seg; i++)
            {
                Vector2 p0 = Vector2.Lerp(a, b, i / (float)seg), p1 = Vector2.Lerp(a, b, (i + 1) / (float)seg);
                Vector3 l0 = P(p0 + n, extraLift), r0 = P(p0 - n, extraLift), l1 = P(p1 + n, extraLift), r1 = P(p1 - n, extraLift);
                // keep the strip flat across its width (use centreline height)
                float y0 = RoadY(p0.x, p0.y) + extraLift, y1 = RoadY(p1.x, p1.y) + extraLift;
                l0.y = r0.y = y0; l1.y = r1.y = y1;
                mb.AddQuad(r0, l0, l1, r1, c);
            }
        }

        static Vector3 P(Vector2 p, float lift) => new Vector3(p.x, RoadY(p.x, p.y) + lift, p.y);

        static void Dashes(MeshBuilder mb, Vector2 a, Vector2 b, Color c)
        {
            float len = Vector2.Distance(a, b);
            Vector2 dir = (b - a).normalized;
            for (float s = 6f; s < len - 6f; s += 9f)
            {
                Vector2 p0 = a + dir * s, p1 = a + dir * Mathf.Min(len - 6f, s + 4f);
                Strip(mb, p0, p1, 0.35f, c, 0.03f);
            }
        }

        /// <summary>Railings + piers for every place a road crosses the river.</summary>
        public static Mesh BuildBridgeStructures(WorldLayout w, bool bridgeLinkOnly)
        {
            var mb = new MeshBuilder();
            var stone = new Color(0.55f, 0.52f, 0.48f);
            foreach (var e in w.Graph.Edges)
            {
                if (e.IsBridgeLink != bridgeLinkOnly) continue;
                Vector2 a = new Vector2((float)w.Graph.Nodes[e.A].x, (float)w.Graph.Nodes[e.A].z);
                Vector2 b = new Vector2((float)w.Graph.Nodes[e.B].x, (float)w.Graph.Nodes[e.B].z);
                Vector2 dir = (b - a).normalized;
                Vector2 n = new Vector2(-dir.y, dir.x);
                float len = Vector2.Distance(a, b);
                float sStart = -1, sEnd = -1;
                for (float s = 0; s <= len; s += 1f)
                {
                    Vector2 p = a + dir * s;
                    if (NearRiver(p.x, p.y)) { if (sStart < 0) sStart = s; sEnd = s; }
                }
                if (sStart < 0) continue;
                for (int side = -1; side <= 1; side += 2)
                    for (float s = sStart; s < sEnd; s += 3f)
                    {
                        Vector2 p = a + dir * (s + 1.5f) + n * side * (RoadWidth * 0.5f + 0.3f);
                        float y = RoadY(p.x, p.y);
                        mb.AddBox(new Vector3(p.x, y + 0.6f, p.y), new Vector3(0.3f, 1.2f, 0.3f), stone);
                        mb.AddBox(new Vector3(p.x, y + 1.2f, p.y), new Vector3(Mathf.Abs(dir.x) * 3f + 0.3f, 0.2f, Mathf.Abs(dir.y) * 3f + 0.3f), stone);
                    }
                // deck underside + piers
                Vector2 mid = a + dir * ((sStart + sEnd) * 0.5f);
                float my = RoadY(mid.x, mid.y);
                float deckLen = sEnd - sStart;
                mb.AddBox(new Vector3(mid.x, my - 0.7f, mid.y), new Vector3(Mathf.Abs(dir.x) * deckLen + Mathf.Abs(n.x) * (RoadWidth + 1f), 1.2f, Mathf.Abs(dir.y) * deckLen + Mathf.Abs(n.y) * (RoadWidth + 1f)), stone,
                    Quaternion.identity);
                mb.AddBox(new Vector3(mid.x, my - 4f, mid.y), new Vector3(3f, 7f, 3f), stone);
            }
            return mb.ToMesh(bridgeLinkOnly ? "BridgeLinkStructure" : "BridgeStructures");
        }

        /// <summary>Red/white closure barriers at both ends of the infrastructure bridge.</summary>
        public static Mesh BuildBarriers(WorldLayout w)
        {
            var mb = new MeshBuilder();
            var e = w.Graph.Edges[w.BridgeEdge];
            Vector2 a = new Vector2((float)w.Graph.Nodes[e.A].x, (float)w.Graph.Nodes[e.A].z);
            Vector2 b = new Vector2((float)w.Graph.Nodes[e.B].x, (float)w.Graph.Nodes[e.B].z);
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x);
            foreach (var end in new[] { a + dir * 10f, b - dir * 10f })
            {
                for (int k = -2; k <= 2; k++)
                {
                    Vector2 p = end + n * k * 1.8f;
                    float y = RoadY(p.x, p.y);
                    var col = (k & 1) == 0 ? new Color(0.9f, 0.1f, 0.08f) : new Color(0.95f, 0.95f, 0.95f);
                    mb.AddBox(new Vector3(p.x, y + 0.6f, p.y), new Vector3(1.6f, 1.2f, 1.6f), col, Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y)));
                }
                float yb = RoadY(end.x, end.y);
                mb.AddBox(new Vector3(end.x, yb + 2.2f, end.y), new Vector3(Mathf.Abs(n.x) * 9f + 0.3f, 0.5f, Mathf.Abs(n.y) * 9f + 0.3f), new Color(0.9f, 0.1f, 0.08f));
            }
            return mb.ToMesh("Barriers");
        }
    }
}
