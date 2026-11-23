using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VolcanoScope.Environment
{
    /// <summary>Small procedural mesh helper: boxes, prisms, cylinders, cones, spheres, all with vertex colours.</summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> V = new List<Vector3>();
        public readonly List<Vector3> N = new List<Vector3>();
        public readonly List<Color> C = new List<Color>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> T = new List<int>();

        public int AddVertex(Vector3 p, Vector3 n, Color c, Vector2 uv)
        {
            V.Add(p); N.Add(n); C.Add(c); UV.Add(uv);
            return V.Count - 1;
        }

        public void AddTri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }

        /// <summary>Quad with corners in clockwise order seen from the front (Unity winding); normal = cross(b-a, c-a).</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3? normal = null)
        {
            Vector3 n = normal ?? Vector3.Cross(b - a, c - a).normalized;
            int i0 = AddVertex(a, n, col, new Vector2(0, 0));
            int i1 = AddVertex(b, n, col, new Vector2(1, 0));
            int i2 = AddVertex(c, n, col, new Vector2(1, 1));
            int i3 = AddVertex(d, n, col, new Vector2(0, 1));
            AddTri(i0, i1, i2); AddTri(i0, i2, i3);
        }

        /// <summary>Axis-aligned box (in local space of an optional rotation) with hard normals.</summary>
        public void AddBox(Vector3 center, Vector3 size, Color col, Quaternion? rot = null)
        {
            Quaternion q = rot ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + q * new Vector3(x * h.x, y * h.y, z * h.z);
            // +Y
            AddQuad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), col, q * Vector3.up);
            // -Y
            AddQuad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), col, q * Vector3.down);
            // +Z
            AddQuad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), col, q * Vector3.forward);
            // -Z
            AddQuad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), col, q * Vector3.back);
            // +X
            AddQuad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), col, q * Vector3.right);
            // -X
            AddQuad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), col, q * Vector3.left);
        }

        /// <summary>Gabled roof prism: footprint w (x) by d (z), ridge along z, apex height h, base at y0.</summary>
        public void AddGable(Vector3 baseCenter, float w, float d, float h, Color col, float overhang = 0.6f)
        {
            float hw = w * 0.5f + overhang, hd = d * 0.5f + overhang;
            Vector3 o = baseCenter;
            Vector3 l0 = o + new Vector3(-hw, 0, -hd), l1 = o + new Vector3(-hw, 0, hd);
            Vector3 r0 = o + new Vector3(hw, 0, -hd), r1 = o + new Vector3(hw, 0, hd);
            Vector3 t0 = o + new Vector3(0, h, -hd), t1 = o + new Vector3(0, h, hd);
            AddQuad(l1, t1, t0, l0, col);    // left slope
            AddQuad(r0, t0, t1, r1, col);    // right slope
            // gable ends
            Vector3 nF = Vector3.back, nB = Vector3.forward;
            int a = AddVertex(l0, nF, col, Vector2.zero), b = AddVertex(t0, nF, col, Vector2.up), c = AddVertex(r0, nF, col, Vector2.right);
            AddTri(a, b, c);
            a = AddVertex(r1, nB, col, Vector2.zero); b = AddVertex(t1, nB, col, Vector2.up); c = AddVertex(l1, nB, col, Vector2.right);
            AddTri(a, b, c);
            AddQuad(l0, r0, r1, l1, col, Vector3.down); // underside
        }

        public void AddCylinder(Vector3 baseCenter, float radius, float height, int segments, Color col, bool caps = true, float topRadius = -1)
        {
            if (topRadius < 0) topRadius = radius;
            int start = V.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float slope = (radius - topRadius) / Mathf.Max(0.001f, height);
                Vector3 n = (dir + Vector3.up * slope).normalized;
                AddVertex(baseCenter + dir * radius, n, col, new Vector2(i / (float)segments, 0));
                AddVertex(baseCenter + dir * topRadius + Vector3.up * height, n, col, new Vector2(i / (float)segments, 1));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                AddTri(b0, t0, t1); AddTri(b0, t1, b1);
            }
            if (caps)
            {
                AddDisc(baseCenter + Vector3.up * height, topRadius, segments, col, true);
                AddDisc(baseCenter, radius, segments, col, false);
            }
        }

        public void AddDisc(Vector3 center, float radius, int segments, Color col, bool up)
        {
            Vector3 n = up ? Vector3.up : Vector3.down;
            int c = AddVertex(center, n, col, new Vector2(0.5f, 0.5f));
            int first = V.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2;
                AddVertex(center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius, n, col, new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                if (up) AddTri(c, first + i + 1, first + i); else AddTri(c, first + i, first + i + 1);
            }
        }

        public void AddCone(Vector3 baseCenter, float radius, float height, int segments, Color col)
        {
            AddCylinder(baseCenter, radius, height, segments, col, false, 0.0f);
            AddDisc(baseCenter, radius, segments, col, false);
        }

        /// <summary>UV sphere / ellipsoid (radii), optionally only the upper hemisphere.</summary>
        public void AddEllipsoid(Vector3 center, Vector3 radii, int seg, int rings, Color col, bool hemisphere = false)
        {
            int start = V.Count;
            int ringCount = rings;
            for (int r = 0; r <= ringCount; r++)
            {
                float v = r / (float)ringCount;
                float phi = hemisphere ? v * Mathf.PI * 0.5f : v * Mathf.PI; // from top
                for (int s = 0; s <= seg; s++)
                {
                    float u = s / (float)seg;
                    float th = u * Mathf.PI * 2;
                    Vector3 unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    Vector3 p = new Vector3(unit.x * radii.x, unit.y * radii.y, unit.z * radii.z);
                    Vector3 n = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized;
                    AddVertex(center + p, n, col, new Vector2(u, 1 - v));
                }
            }
            for (int r = 0; r < ringCount; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = start + r * (seg + 1) + s, b = a + seg + 1;
                    AddTri(a, a + 1, b + 1); AddTri(a, b + 1, b);
                }
        }

        public Mesh ToMesh(string name, bool recalcNormals = false)
        {
            var m = new Mesh { name = name };
            if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(V);
            m.SetNormals(N);
            m.SetColors(C);
            m.SetUVs(0, UV);
            m.SetTriangles(T, 0);
            if (recalcNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public void Clear() { V.Clear(); N.Clear(); C.Clear(); UV.Clear(); T.Clear(); }
    }

    public static class SharedMeshes
    {
        public static Mesh Resident()
        {
            var mb = new MeshBuilder();
            var white = Color.white;
            mb.AddCylinder(new Vector3(0, 0.0f, 0), 0.22f, 1.15f, 8, white, true, 0.26f); // body
            mb.AddEllipsoid(new Vector3(0, 1.38f, 0), new Vector3(0.2f, 0.22f, 0.2f), 8, 6, white); // head
            mb.AddBox(new Vector3(0, 0.95f, 0.18f), new Vector3(0.36f, 0.25f, 0.12f), new Color(0.8f, 0.8f, 0.8f)); // backpack (shows heading)
            return mb.ToMesh("Resident");
        }

        public static Mesh Tree(int variant)
        {
            var mb = new MeshBuilder();
            var trunk = new Color(0.36f, 0.25f, 0.16f);
            Color[] greens = { new Color(0.16f, 0.36f, 0.17f), new Color(0.22f, 0.42f, 0.16f), new Color(0.13f, 0.30f, 0.20f) };
            var g = greens[variant % greens.Length];
            mb.AddCylinder(Vector3.zero, 0.45f, 3.2f, 6, trunk, false);
            if (variant == 1)
            {
                mb.AddEllipsoid(new Vector3(0, 6.5f, 0), new Vector3(3.6f, 4.0f, 3.6f), 8, 6, g); // broadleaf
            }
            else
            {
                mb.AddCone(new Vector3(0, 2.4f, 0), 3.6f, 6.0f, 8, g);
                mb.AddCone(new Vector3(0, 5.6f, 0), 2.7f, 5.0f, 8, g * 1.1f);
                mb.AddCone(new Vector3(0, 8.4f, 0), 1.8f, 3.8f, 8, g * 1.2f);
            }
            return mb.ToMesh("Tree" + variant);
        }

        public static Mesh StreetLight()
        {
            var mb = new MeshBuilder();
            var grey = new Color(0.32f, 0.33f, 0.35f);
            mb.AddCylinder(Vector3.zero, 0.15f, 7.5f, 6, grey);
            mb.AddBox(new Vector3(0.9f, 7.4f, 0), new Vector3(1.9f, 0.16f, 0.16f), grey);
            return mb.ToMesh("StreetLight");
        }

        public static Mesh Lamp()
        {
            var mb = new MeshBuilder();
            mb.AddBox(new Vector3(1.75f, 7.2f, 0), new Vector3(0.7f, 0.25f, 0.45f), Color.white);
            return mb.ToMesh("Lamp");
        }

        public static Mesh Debris()
        {
            var mb = new MeshBuilder();
            mb.AddBox(Vector3.zero, Vector3.one, Color.white, Quaternion.Euler(12, 30, 7));
            return mb.ToMesh("Debris");
        }
    }
}
