using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VolcanoScope.Environment;

namespace VolcanoScope.Volcano
{
    /// <summary>
    /// Procedural volcano: a surface of revolution (profile curve swept around Y) plus crater lava pool,
    /// magma chamber (ellipsoid) and curved conduit (tube swept along a Bezier curve).
    /// </summary>
    public static class VolcanoMeshGenerator
    {
        public static readonly Vector3 ChamberCenter = new Vector3(0, -80, 0);
        public static readonly Vector3 ChamberRadii = new Vector3(70, 35, 70);
        public const float ConduitRadius = 8f;
        public const float CraterLavaY = TerrainHeight.SummitHeight - TerrainHeight.CraterDepth + 0.6f;

        public static List<float> ProfileRadii()
        {
            var radii = new List<float>();
            for (float r = 0; r < TerrainHeight.CraterFloorRadius; r += 4.5f) radii.Add(r);
            for (float r = TerrainHeight.CraterFloorRadius; r < TerrainHeight.CraterRadius + 6; r += 2f) radii.Add(r);
            float step = 3f;
            for (float r = TerrainHeight.CraterRadius + 6; r < 330f; r += step) { radii.Add(r); step = Mathf.Min(9f, step * 1.035f); }
            radii.Add(330f);
            return radii;
        }

        public static Mesh BuildVolcano(int segments = 160)
        {
            var radii = ProfileRadii();
            var mb = new MeshBuilder();
            int cols = segments + 1;
            for (int ri = 0; ri < radii.Count; ri++)
            {
                float r = radii[ri];
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    float y = TerrainHeight.Volcano(r, Mathf.Atan2(z, x));
                    Vector3 n = AnalyticNormal(x, z);
                    mb.AddVertex(new Vector3(x, y, z), n, Color.white, new Vector2(s / (float)segments, r / 330f));
                }
            }
            for (int ri = 0; ri < radii.Count - 1; ri++)
                for (int s = 0; s < segments; s++)
                {
                    int a = ri * cols + s, b = a + 1, c = a + cols, d = c + 1;
                    // ring ri (inner) -> ri+1 (outer); angle increases with s (counter-clockwise from above)
                    mb.AddTri(a, b, d); mb.AddTri(a, d, c);
                }
            var m = mb.ToMesh("Volcano");
            m.indexFormat = IndexFormat.UInt32;
            m.SetTriangles(mb.T, 0);
            m.RecalculateBounds();
            return m;
        }

        static Vector3 AnalyticNormal(float x, float z)
        {
            const float e = 1.0f;
            float hl = TerrainHeight.VolcanoAt(x - e, z), hr = TerrainHeight.VolcanoAt(x + e, z);
            float hd = TerrainHeight.VolcanoAt(x, z - e), hu = TerrainHeight.VolcanoAt(x, z + e);
            return new Vector3(hl - hr, 2f * e, hd - hu).normalized;
        }

        public static Mesh BuildCraterLava()
        {
            var mb = new MeshBuilder();
            mb.AddDisc(Vector3.zero, TerrainHeight.CraterFloorRadius + 3f, 40, Color.white, true);
            return mb.ToMesh("CraterLava");
        }

        public static Mesh BuildChamber()
        {
            var mb = new MeshBuilder();
            mb.AddEllipsoid(Vector3.zero, ChamberRadii, 40, 20, Color.white);
            return mb.ToMesh("MagmaChamber");
        }

        public static Vector3 ConduitPoint(float t)
        {
            Vector3 p0 = ChamberCenter + Vector3.up * (ChamberRadii.y - 3f);
            Vector3 p1 = new Vector3(0, 40, 16);
            Vector3 p2 = new Vector3(0, 110, -10);
            Vector3 p3 = new Vector3(0, CraterLavaY - 0.5f, 0);
            float u = 1 - t;
            return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
        }

        public static Mesh BuildConduit(int rings = 40, int segments = 20)
        {
            var mb = new MeshBuilder();
            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                Vector3 c = ConduitPoint(t);
                Vector3 tan = (ConduitPoint(Mathf.Min(1, t + 0.01f)) - ConduitPoint(Mathf.Max(0, t - 0.01f))).normalized;
                Vector3 side = Vector3.Cross(tan, Vector3.right).normalized;
                Vector3 bin = Vector3.Cross(tan, side).normalized;
                float rad = ConduitRadius * (1f + 0.25f * Mathf.Sin(t * 9f) * (1 - t));
                for (int s = 0; s <= segments; s++)
                {
                    float a = s / (float)segments * Mathf.PI * 2f;
                    Vector3 n = side * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    mb.AddVertex(c + n * rad, n, Color.white, new Vector2(s / (float)segments, t));
                }
            }
            int cols = segments + 1;
            for (int i = 0; i < rings; i++)
                for (int s = 0; s < segments; s++)
                {
                    int a = i * cols + s, b = a + 1, c = a + cols, d = c + 1;
                    mb.AddTri(a, c, d); mb.AddTri(a, d, b);
                }
            return mb.ToMesh("Conduit");
        }
    }
}
