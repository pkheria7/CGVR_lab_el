using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Buildings
{
    /// <summary>
    /// Builds a procedural building as a transformation hierarchy:
    /// Root (lot position/rotation) → Foundation, Structure (pivot at base: Walls, Windows, Door, Awning) → Roof, Rubble.
    /// </summary>
    public static class BuildingGenerator
    {
        static readonly Color[] HousePalette =
        {
            new Color(0.93f, 0.87f, 0.74f), new Color(0.80f, 0.52f, 0.40f), new Color(0.66f, 0.76f, 0.82f),
            new Color(0.69f, 0.76f, 0.62f), new Color(0.92f, 0.70f, 0.60f), new Color(0.86f, 0.78f, 0.58f),
        };
        static readonly Color[] ShopPalette =
        {
            new Color(0.95f, 0.85f, 0.55f), new Color(0.70f, 0.82f, 0.88f), new Color(0.88f, 0.62f, 0.55f),
            new Color(0.78f, 0.86f, 0.70f), new Color(0.90f, 0.90f, 0.86f), new Color(0.82f, 0.70f, 0.86f),
        };
        static readonly Color[] RoofPalette =
        {
            new Color(0.55f, 0.20f, 0.16f), new Color(0.34f, 0.24f, 0.20f), new Color(0.30f, 0.33f, 0.38f),
            new Color(0.62f, 0.32f, 0.20f), new Color(0.25f, 0.27f, 0.28f), new Color(0.48f, 0.28f, 0.22f),
        };
        static readonly Color[] AwningPalette =
        {
            new Color(0.80f, 0.20f, 0.18f), new Color(0.15f, 0.45f, 0.65f), new Color(0.20f, 0.55f, 0.30f),
            new Color(0.85f, 0.60f, 0.10f), new Color(0.45f, 0.25f, 0.55f), new Color(0.90f, 0.40f, 0.20f),
        };

        public static Color WallColour(BuildingInfo b)
        {
            Color c;
            switch (b.Type)
            {
                case BuildingType.House: c = HousePalette[b.ColorIndex]; break;
                case BuildingType.Shop: c = ShopPalette[b.ColorIndex]; break;
                case BuildingType.Apartment: c = Color.Lerp(new Color(0.72f, 0.70f, 0.66f), new Color(0.82f, 0.74f, 0.62f), b.ColorIndex / 5f); break;
                case BuildingType.Hospital: c = new Color(0.94f, 0.95f, 0.96f); break;
                default: c = b.Label == "School" ? new Color(0.86f, 0.66f, 0.45f) : new Color(0.84f, 0.80f, 0.70f); break;
            }
            float j = (float)b.ColorJitter * 0.05f;
            return new Color(Mathf.Clamp01(c.r + j), Mathf.Clamp01(c.g + j), Mathf.Clamp01(c.b + j));
        }

        public static Color RoofColour(BuildingInfo b)
        {
            if (b.Type == BuildingType.Hospital) return new Color(0.82f, 0.84f, 0.86f);
            if (b.Roof == RoofStyle.Flat) return new Color(0.36f, 0.36f, 0.37f);
            return RoofPalette[b.ColorIndex];
        }

        public static BuildingView Build(BuildingInfo b, MaterialLibrary lib, Transform parent)
        {
            float gx = (float)b.Position.x, gz = (float)b.Position.z;
            float y = TerrainHeight.Height(gx, gz);
            var root = new GameObject($"B{b.Id:00}_{b.Label.Replace(' ', '_')}");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(gx, y, gz), Quaternion.Euler(0, (float)b.RotationDeg, 0));
            float w = (float)b.Width, d = (float)b.Depth, h = (float)b.Height;
            float doorSide = b.Door.z > b.Position.z ? 1f : -1f; // local +Z or -Z faces the street

            // Foundation (static)
            var mb = new MeshBuilder();
            mb.AddBox(new Vector3(0, 0.0f, 0), new Vector3(w + 2.2f, 1.6f, d + 2.2f), new Color(0.62f, 0.6f, 0.57f));
            var foundation = Part(root.transform, "Foundation", mb.ToMesh("Foundation"), lib.concrete);

            var structure = new GameObject("Structure").transform;
            structure.SetParent(root.transform, false);
            structure.localPosition = new Vector3(0, 0.8f, 0);

            mb.Clear();
            mb.AddBox(new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d), Color.white);
            // corner pilasters / floor bands for apartments, hospital, civic
            if (b.Type != BuildingType.House)
                for (int f = 1; f < b.Floors; f++)
                    mb.AddBox(new Vector3(0, f * 3.4f, 0), new Vector3(w + 0.3f, 0.25f, d + 0.3f), new Color(0.85f, 0.85f, 0.85f));
            var walls = Part(structure, "Walls", mb.ToMesh("Walls"), lib.wall);

            // Windows: one combined mesh of emissive quads on all four facades
            mb.Clear();
            float winW = b.Type == BuildingType.Shop ? 3.2f : 1.4f, winH = b.Type == BuildingType.Shop ? 2.2f : 1.5f;
            for (int f = 0; f < b.Floors; f++)
            {
                float cy = f * 3.4f + 1.9f;
                if (b.Type == BuildingType.Shop && f == 0) cy = 1.7f;
                AddWindowRow(mb, w, d, cy, winW, winH, true, doorSide, f == 0);
                AddWindowRow(mb, d, w, cy, winW, winH, false, doorSide, false);
            }
            var windows = Part(structure, "Windows", mb.ToMesh("Windows"), lib.window);

            mb.Clear();
            float doorW = b.Type == BuildingType.Hospital || b.Type == BuildingType.Civic ? 3.4f : 1.5f;
            mb.AddBox(new Vector3(0, 1.15f, doorSide * (d * 0.5f + 0.06f)), new Vector3(doorW, 2.3f, 0.2f), new Color(0.35f, 0.24f, 0.17f));
            if (b.Type == BuildingType.Shop)
                mb.AddBox(new Vector3(0, 3.0f, doorSide * (d * 0.5f + 1.1f)), new Vector3(w * 0.85f, 0.25f, 2.2f), AwningPalette[b.ColorIndex], Quaternion.Euler(doorSide * -12f, 0, 0));
            if (b.Type == BuildingType.Hospital)
            {
                var red = new Color(0.85f, 0.1f, 0.1f);
                mb.AddBox(new Vector3(0, h - 1.6f, doorSide * (d * 0.5f + 0.1f)), new Vector3(2.6f, 0.8f, 0.15f), red);
                mb.AddBox(new Vector3(0, h - 1.6f, doorSide * (d * 0.5f + 0.1f)), new Vector3(0.8f, 2.6f, 0.15f), red);
            }
            var door = Part(structure, "Details", mb.ToMesh("Details"), lib.trim);

            // Roof (pivot at top of the walls so it can drop / tilt)
            var roofPivot = new GameObject("Roof").transform;
            roofPivot.SetParent(structure, false);
            roofPivot.localPosition = new Vector3(0, h, 0);
            mb.Clear();
            Color rc = Color.white;
            switch (b.Roof)
            {
                case RoofStyle.Gabled:
                    mb.AddGable(Vector3.zero, w, d, Mathf.Min(w, d) * 0.42f, rc);
                    if (b.Type == BuildingType.House) mb.AddBox(new Vector3(w * 0.22f, Mathf.Min(w, d) * 0.3f, d * 0.2f), new Vector3(1f, 2.6f, 1f), new Color(0.55f, 0.35f, 0.3f)); // chimney
                    break;
                case RoofStyle.Dome:
                    mb.AddBox(new Vector3(0, 0.3f, 0), new Vector3(w + 0.6f, 0.6f, d + 0.6f), rc);
                    mb.AddEllipsoid(new Vector3(0, 0.6f, 0), new Vector3(w * 0.3f, w * 0.22f, w * 0.3f), 20, 8, rc, true);
                    break;
                default:
                    mb.AddBox(new Vector3(0, 0.3f, 0), new Vector3(w + 0.4f, 0.6f, d + 0.4f), rc);
                    mb.AddBox(new Vector3(0, 0.9f, d * 0.5f - 0.1f), new Vector3(w + 0.4f, 0.9f, 0.25f), rc);   // parapet
                    mb.AddBox(new Vector3(0, 0.9f, -d * 0.5f + 0.1f), new Vector3(w + 0.4f, 0.9f, 0.25f), rc);
                    mb.AddBox(new Vector3(w * 0.5f - 0.1f, 0.9f, 0), new Vector3(0.25f, 0.9f, d + 0.4f), rc);
                    mb.AddBox(new Vector3(-w * 0.5f + 0.1f, 0.9f, 0), new Vector3(0.25f, 0.9f, d + 0.4f), rc);
                    mb.AddBox(new Vector3(w * 0.2f, 1.4f, -d * 0.15f), new Vector3(2.4f, 1.6f, 1.8f), new Color(0.7f, 0.7f, 0.72f)); // AC unit
                    break;
            }
            var roof = Part(roofPivot, "RoofMesh", mb.ToMesh("Roof"), lib.roof);

            // Rubble pile (hidden until collapse): jittered low-poly chunks in wall + roof colours
            mb.Clear();
            var rr = new System.Random(b.Id * 7919 + 17);
            Color wc = WallColour(b), rcol = RoofColour(b);
            for (int i = 0; i < 26; i++)
            {
                float px = (float)(rr.NextDouble() - 0.5) * w * 0.95f, pz = (float)(rr.NextDouble() - 0.5) * d * 0.95f;
                float mound = 1f - Mathf.Clamp01(new Vector2(px / (w * 0.5f), pz / (d * 0.5f)).magnitude);
                float sx = 1.5f + (float)rr.NextDouble() * 4f;
                var col = (i % 3 == 0 ? rcol : wc) * (0.55f + 0.3f * (float)rr.NextDouble());
                col.a = 1;
                mb.AddBox(new Vector3(px, mound * h * 0.18f + 0.6f, pz), new Vector3(sx, 0.8f + (float)rr.NextDouble() * 1.8f, sx * 0.8f), col,
                    Quaternion.Euler((float)rr.NextDouble() * 40f - 20f, (float)rr.NextDouble() * 180f, (float)rr.NextDouble() * 40f - 20f));
            }
            var rubble = Part(root.transform, "Rubble", mb.ToMesh("Rubble"), lib.rubble);
            rubble.transform.localPosition = new Vector3(0, 0.4f, 0);
            rubble.SetActive(false);

            // Picking collider and the view component
            var col3 = root.AddComponent<BoxCollider>();
            col3.center = new Vector3(0, (h + 1.6f) * 0.5f, 0);
            col3.size = new Vector3(w + 2f, h + 2.4f, d + 2f);
            var view = root.AddComponent<BuildingView>();
            view.buildingId = b.Id;
            view.structure = structure;
            view.roof = roofPivot;
            view.rubble = rubble;
            view.roofHeight = h;
            view.renderers = new[]
            {
                walls.GetComponent<MeshRenderer>(), windows.GetComponent<MeshRenderer>(), door.GetComponent<MeshRenderer>(),
                roof.GetComponent<MeshRenderer>(), foundation.GetComponent<MeshRenderer>(), rubble.GetComponent<MeshRenderer>()
            };
            view.baseColors = new[] { wc, Color.white, Color.white, rcol, Color.white, Color.white };
            view.ApplyBaseColours();
            return view;
        }

        static void AddWindowRow(MeshBuilder mb, float facadeLen, float depth, float cy, float ww, float wh, bool alongX, float doorSide, bool skipDoor)
        {
            int count = Mathf.Max(1, Mathf.FloorToInt((facadeLen - 2f) / (ww + 1.6f)));
            float spacing = facadeLen / count;
            var c = Color.white;
            for (int side = -1; side <= 1; side += 2)
            {
                float off = depth * 0.5f + 0.04f;
                for (int i = 0; i < count; i++)
                {
                    float u = -facadeLen * 0.5f + spacing * (i + 0.5f);
                    if (skipDoor && side == (int)doorSide && Mathf.Abs(u) < 1.8f) continue;
                    float hw = ww * 0.5f, hh = wh * 0.5f;
                    if (alongX)
                    {
                        float z = side * off;
                        Vector3 a = new Vector3(u - hw, cy - hh, z), b = new Vector3(u - hw, cy + hh, z), cc = new Vector3(u + hw, cy + hh, z), d = new Vector3(u + hw, cy - hh, z);
                        if (side > 0) mb.AddQuad(d, cc, b, a, c, Vector3.forward); else mb.AddQuad(a, b, cc, d, c, Vector3.back);
                    }
                    else
                    {
                        float x = side * off;
                        Vector3 a = new Vector3(x, cy - hh, u - hw), b = new Vector3(x, cy + hh, u - hw), cc = new Vector3(x, cy + hh, u + hw), d = new Vector3(x, cy - hh, u + hw);
                        if (side > 0) mb.AddQuad(a, b, cc, d, c, Vector3.right); else mb.AddQuad(d, cc, b, a, c, Vector3.left);
                    }
                }
            }
        }

        static GameObject Part(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }
    }
}
