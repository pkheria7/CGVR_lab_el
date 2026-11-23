using UnityEngine;
using VolcanoScope.Sim;

namespace VolcanoScope.Environment
{
    /// <summary>Non-simulated town dressing combined into one static mesh (one draw call): sidewalks, lawns,
    /// hedges, driveways and parked cars. Built from the seed-independent lot grid.</summary>
    public static class TownDecor
    {
        public static Mesh Build(WorldLayout w)
        {
            var mb = new MeshBuilder();
            var rng = new System.Random(4242);
            var walk = new Color(0.62f, 0.61f, 0.58f);
            var hedge = new Color(0.17f, 0.32f, 0.15f);
            var drive = new Color(0.45f, 0.44f, 0.42f);
            Color[] carCols =
            {
                new Color(0.75f, 0.12f, 0.1f), new Color(0.1f, 0.25f, 0.55f), new Color(0.85f, 0.85f, 0.85f), new Color(0.15f, 0.15f, 0.16f),
                new Color(0.9f, 0.7f, 0.15f), new Color(0.2f, 0.45f, 0.3f), new Color(0.55f, 0.55f, 0.58f)
            };
            float rw = TownLayout.RoadWidth * 0.5f;

            foreach (var lot in w.Lots)
            {
                float cx = (float)lot.x, cz = (float)lot.z;
                bool extra = cz > 760f;
                float hx = extra ? 28f : 35f - rw, hz = extra ? 30f : 40f - rw;
                // sidewalk ring (2.4 m) just inside the block edge
                float sw = 2.4f;
                Slab(mb, cx, cz - hz + sw * 0.5f, hx * 2f, sw, 0.22f, walk);
                Slab(mb, cx, cz + hz - sw * 0.5f, hx * 2f, sw, 0.22f, walk);
                Slab(mb, cx - hx + sw * 0.5f, cz, sw, hz * 2f - sw * 2f, 0.22f, walk);
                Slab(mb, cx + hx - sw * 0.5f, cz, sw, hz * 2f - sw * 2f, 0.22f, walk);
                // lawn
                float n = (float)rng.NextDouble();
                var lawn = Color.Lerp(new Color(0.27f, 0.45f, 0.2f), new Color(0.36f, 0.5f, 0.22f), n);
                Slab(mb, cx, cz, hx * 2f - sw * 2f - 0.4f, hz * 2f - sw * 2f - 0.4f, 0.12f, lawn);
                // hedges along the two side boundaries
                float ih = hx - sw - 0.8f, iz = hz - sw - 0.8f;
                Box(mb, cx - ih, cz, 1.2f, iz * 2f, 1.3f, hedge);
                Box(mb, cx + ih, cz, 1.2f, iz * 2f, 1.3f, hedge);
                // driveway towards the nearer street (north or south)
                float side = ((cz % 80f) + 80f) % 80f < 40f ? -1f : 1f;
                if (extra) side = -1f;
                float dx = cx + (float)(rng.NextDouble() - 0.5) * 10f;
                Slab(mb, dx, cz + side * (hz - sw - 4f), 4f, 8f, 0.18f, drive);
            }

            // parked cars along street edges
            foreach (var e in w.Graph.Edges)
            {
                if (e.Kind != EdgeKind.Street) continue;
                Vector2 a = new Vector2((float)w.Graph.Nodes[e.A].x, (float)w.Graph.Nodes[e.A].z);
                Vector2 b = new Vector2((float)w.Graph.Nodes[e.B].x, (float)w.Graph.Nodes[e.B].z);
                Vector2 dir = (b - a).normalized; Vector2 nrm = new Vector2(-dir.y, dir.x);
                float len = Vector2.Distance(a, b);
                for (float s = 12f; s < len - 12f; s += 7f)
                {
                    if (rng.NextDouble() > 0.28) continue;
                    float sideSign = rng.NextDouble() < 0.5 ? -1f : 1f;
                    Vector2 p = a + dir * s + nrm * sideSign * (rw - 1.05f);
                    Car(mb, p, dir, carCols[rng.Next(carCols.Length)]);
                }
            }
            return mb.ToMesh("TownDecor");
        }

        static void Slab(MeshBuilder mb, float x, float z, float sx, float sz, float h, Color c)
        {
            float y = TownLayout.RoadY(x, z) - TownLayout.RoadLift;
            mb.AddBox(new Vector3(x, y + h * 0.5f, z), new Vector3(sx, h, sz), c);
        }

        static void Box(MeshBuilder mb, float x, float z, float sx, float sz, float h, Color c)
        {
            float y = TownLayout.RoadY(x, z) - TownLayout.RoadLift;
            mb.AddBox(new Vector3(x, y + h * 0.5f, z), new Vector3(sx, h, sz), c);
        }

        static void Car(MeshBuilder mb, Vector2 p, Vector2 dir, Color c)
        {
            float y = TownLayout.RoadY(p.x, p.y);
            var rot = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y));
            var basePos = new Vector3(p.x, y, p.y);
            mb.AddBox(basePos + Vector3.up * 0.65f, new Vector3(1.8f, 0.8f, 4.4f), c, rot);
            mb.AddBox(basePos + Vector3.up * 1.35f + rot * new Vector3(0, 0, -0.3f), new Vector3(1.6f, 0.65f, 2.3f), Color.Lerp(c, new Color(0.15f, 0.2f, 0.25f), 0.55f), rot);
        }
    }
}
