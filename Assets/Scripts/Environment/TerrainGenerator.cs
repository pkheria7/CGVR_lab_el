using UnityEngine;
using UnityEngine.Rendering;
using VolcanoScope.Sim;

namespace VolcanoScope.Environment
{
    /// <summary>Analytic height functions shared by mesh generation and by views that place things on the ground.</summary>
    public static class TerrainHeight
    {
        public const float WorldHalfSize = 1000f;
        public const float SlabBottom = -200f;
        public const float VolcanoBaseRadius = 260f, SummitHeight = 190f, CraterRadius = 35f, CraterDepth = 25f, CraterFloorRadius = 18f;

        static float Smooth(float e0, float e1, float x) { float t = Mathf.Clamp01((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); }

        /// <summary>1 inside the flattened town / shelter plateau, 0 outside.</summary>
        public static float TownMask(float x, float z)
        {
            float mx = 1f - Smooth(470f, 600f, Mathf.Abs(x));
            float mz = Smooth(300f, 390f, z) * (1f - Smooth(1010f, 1110f, z));
            return mx * mz;
        }

        public static float TownPlane(float x, float z) => 3f - (z - 600f) * 0.006f + (Mathf.PerlinNoise(x * 0.01f + 40f, z * 0.01f + 40f) - 0.5f) * 1.2f;

        public static float RiverDepression(float x, float z)
        {
            float dr = Mathf.Abs(z - (float)WorldLayout.RiverZ(x));
            return 4.5f * (1f - Smooth(9f, 30f, dr));
        }

        public static float Ground(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float hills = (Mathf.PerlinNoise(x * 0.0021f + 13.1f, z * 0.0021f + 7.7f) - 0.45f) * 70f
                        + (Mathf.PerlinNoise(x * 0.0071f + 3.3f, z * 0.0071f + 9.9f) - 0.5f) * 14f;
            // gentle foothills that rise toward the volcano base, then a sunken core under the cone
            hills += 10f * Mathf.Exp(-Mathf.Pow((r - 330f) / 120f, 2f));
            float h = Mathf.Lerp(-4f, hills, Smooth(215f, 430f, r));
            h = Mathf.Lerp(h, TownPlane(x, z), TownMask(x, z));
            h -= RiverDepression(x, z);
            return h;
        }

        /// <summary>Radial stratovolcano profile with deterministic ridge noise on the flanks.</summary>
        public static float Volcano(float r, float angle)
        {
            if (r <= CraterFloorRadius) return SummitHeight - CraterDepth;
            if (r <= CraterRadius)
                return Mathf.Lerp(SummitHeight - CraterDepth, SummitHeight, Smooth(CraterFloorRadius, CraterRadius, r));
            // irregular footprint: the base radius wobbles with angle (lobes of old flows)
            float lobe = 1f + 0.16f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + 7f, Mathf.Sin(angle) * 1.3f + 3f) - 0.5f) * 2f;
            float baseR = VolcanoBaseRadius * lobe;
            if (r <= baseR + 60f)
            {
                float t = Mathf.Clamp01((r - CraterRadius) / (baseR - CraterRadius));
                float h = SummitHeight * Mathf.Pow(1f - t, 1.75f);          // concave profile
                float flank = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
                float ridges = (Mathf.PerlinNoise(angle * 3.2f + 11f, r * 0.018f) - 0.5f) * 16f
                             + (Mathf.PerlinNoise(angle * 9.0f + 5f, r * 0.05f) - 0.5f) * 5f;
                h += ridges * flank;
                if (r > baseR) h -= (r - baseR) * 0.25f; // bury the skirt
                return h;
            }
            return -20f;
        }

        public static float VolcanoAt(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            return Volcano(r, Mathf.Atan2(z, x));
        }

        public static float Height(float x, float z) => Mathf.Max(Ground(x, z), VolcanoAt(x, z));
    }

    /// <summary>Builds the ground as a closed slab (heightfield top + walls + bottom) so the cutaway can be capped.</summary>
    public static class TerrainGenerator
    {
        public static Mesh BuildGround(int resolution = 160, bool solid = true)
        {
            var mb = new MeshBuilder();
            float size = TerrainHeight.WorldHalfSize * 2f;
            float step = size / resolution;
            int row = resolution + 1;
            // Top heightfield
            for (int j = 0; j <= resolution; j++)
                for (int i = 0; i <= resolution; i++)
                {
                    float x = -TerrainHeight.WorldHalfSize + i * step;
                    float z = -TerrainHeight.WorldHalfSize + j * step;
                    float h = TerrainHeight.Ground(x, z);
                    mb.AddVertex(new Vector3(x, h, z), Vector3.up, BiomeColour(x, z, h), new Vector2(x, z));
                }
            for (int j = 0; j < resolution; j++)
                for (int i = 0; i < resolution; i++)
                {
                    int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                    mb.AddTri(a, c, d); mb.AddTri(a, d, b);
                }
            // Normals from central differences
            for (int j = 0; j <= resolution; j++)
                for (int i = 0; i <= resolution; i++)
                {
                    int idx = j * row + i;
                    float hl = mb.V[j * row + Mathf.Max(0, i - 1)].y, hr = mb.V[j * row + Mathf.Min(resolution, i + 1)].y;
                    float hd = mb.V[Mathf.Max(0, j - 1) * row + i].y, hu = mb.V[Mathf.Min(resolution, j + 1) * row + i].y;
                    mb.N[idx] = new Vector3(hl - hr, 2f * step, hd - hu).normalized;
                }
            if (!solid) { var top = mb.ToMesh("GroundCollider"); top.indexFormat = IndexFormat.UInt32; top.SetTriangles(mb.T, 0); top.RecalculateBounds(); return top; }
            // Side walls and bottom (closed solid for back-face capping)
            var wallCol = new Color(0.25f, 0.2f, 0.17f);
            float hs = TerrainHeight.WorldHalfSize, yb = TerrainHeight.SlabBottom;
            for (int i = 0; i < resolution; i++)
            {
                // south edge (z = +hs), outward +Z
                Wall(mb, mb.V[resolution * row + i + 1], mb.V[resolution * row + i], yb, wallCol);
                // north edge (z = -hs), outward -Z
                Wall(mb, mb.V[i], mb.V[i + 1], yb, wallCol);
                // east/west edges
                Wall(mb, mb.V[(i + 1) * row + resolution], mb.V[i * row + resolution], yb, wallCol); // +X? see winding below
                Wall(mb, mb.V[i * row], mb.V[(i + 1) * row], yb, wallCol);
            }
            mb.AddQuad(new Vector3(-hs, yb, hs), new Vector3(-hs, yb, -hs), new Vector3(hs, yb, -hs), new Vector3(hs, yb, hs), wallCol, Vector3.down);
            var m = mb.ToMesh("Ground");
            m.indexFormat = IndexFormat.UInt32;
            m.SetTriangles(mb.T, 0);
            m.RecalculateBounds();
            return m;
        }

        // Vertical quad from top edge (p0->p1) down to y = yb; Cull Off shaders make orientation non-critical.
        static void Wall(MeshBuilder mb, Vector3 p0, Vector3 p1, float yb, Color c)
        {
            mb.AddQuad(new Vector3(p0.x, yb, p0.z), p0, p1, new Vector3(p1.x, yb, p1.z), c);
        }

        public static Color BiomeColour(float x, float z, float h)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float n = Mathf.PerlinNoise(x * 0.013f + 100f, z * 0.013f + 100f);
            float n2 = Mathf.PerlinNoise(x * 0.05f + 7f, z * 0.05f + 3f);
            Color lush = Color.Lerp(new Color(0.20f, 0.33f, 0.14f), new Color(0.30f, 0.40f, 0.17f), n);
            Color dry = Color.Lerp(new Color(0.42f, 0.38f, 0.24f), new Color(0.36f, 0.30f, 0.21f), n2);
            Color rock = new Color(0.30f, 0.27f, 0.25f);
            Color c = Color.Lerp(lush, dry, Mathf.Clamp01(1f - (r - 380f) / 380f) * 0.8f + (n2 - 0.5f) * 0.3f);
            c = Color.Lerp(c, new Color(0.31f, 0.29f, 0.22f), Mathf.Clamp01(1f - (r - 240f) / 160f) * 0.8f);
            float town = TerrainHeight.TownMask(x, z);
            c = Color.Lerp(c, Color.Lerp(new Color(0.36f, 0.42f, 0.22f), new Color(0.44f, 0.44f, 0.27f), n2), town * 0.55f);
            float river = TerrainHeight.RiverDepression(x, z) / 4.5f;
            c = Color.Lerp(c, new Color(0.24f, 0.22f, 0.17f), river);
            if (h > 25f) c = Color.Lerp(c, new Color(0.38f, 0.37f, 0.34f), Mathf.Clamp01((h - 25f) / 30f) * 0.6f);
            return c;
        }

        /// <summary>River ribbon that follows the channel bed.</summary>
        public static Mesh BuildRiver(Polyline river, float width = 26f)
        {
            var mb = new MeshBuilder();
            var col = Color.white;
            float acc = 0;
            for (int i = 0; i < river.Points.Count; i++)
            {
                var p = river.Points[i];
                var prev = river.Points[Mathf.Max(0, i - 1)];
                var next = river.Points[Mathf.Min(river.Points.Count - 1, i + 1)];
                Vector2 t = new Vector2((float)(next.x - prev.x), (float)(next.z - prev.z)).normalized;
                Vector2 nrm = new Vector2(-t.y, t.x);
                float x = (float)p.x, z = (float)p.z;
                float y = TerrainHeight.Ground(x, z) + 2.2f;
                if (i > 0) acc += (float)V2.Distance(prev, p);
                mb.AddVertex(new Vector3(x + nrm.x * width * 0.5f, y, z + nrm.y * width * 0.5f), Vector3.up, col, new Vector2(acc, 0));
                mb.AddVertex(new Vector3(x - nrm.x * width * 0.5f, y, z - nrm.y * width * 0.5f), Vector3.up, col, new Vector2(acc, 1));
            }
            for (int i = 0; i < river.Points.Count - 1; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                mb.AddTri(a, c, d); mb.AddTri(a, d, b);
            }
            return mb.ToMesh("River");
        }
    }
}
