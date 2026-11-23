using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Environment
{
    /// <summary>Deterministically scatters trees and streetlights and draws them with GPU instancing (RenderMeshInstanced).</summary>
    public class PropScatterer : MonoBehaviour
    {
        public MaterialLibrary library;
        public int treeCount = 300;
        public int treeSeed = 777;

        readonly List<Matrix4x4>[] _trees = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        Matrix4x4[][] _treeArr;
        Matrix4x4[] _lights;
        RenderParams _treeRP, _poleRP, _lampRP;
        bool _ready;
        MaterialPropertyBlock _lampProps;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public int TreeInstances { get; private set; }
        public int LightInstances => _lights?.Length ?? 0;

        void Start() { Generate(WorldLayout.Build(SimConstants.DefaultSeed)); }

        public void Generate(WorldLayout w)
        {
            if (library == null) return;
            foreach (var l in _trees) l.Clear();
            var rng = new System.Random(treeSeed);
            int placed = 0, guard = 0;
            while (placed < treeCount && guard++ < 20000)
            {
                // clustered sampling: forest patches around the town and on the lower slopes
                float x = (float)(rng.NextDouble() * 1900 - 950), z = (float)(rng.NextDouble() * 1900 - 950);
                float r = Mathf.Sqrt(x * x + z * z);
                float patch = Mathf.PerlinNoise(x * 0.004f + 21f, z * 0.004f + 4f);
                if (patch < 0.48f || r < 300f) continue;
                if (!Clear(w, x, z)) continue;
                float y = TerrainHeight.Height(x, z);
                int variant = rng.Next(0, 3);
                float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                _trees[variant].Add(Matrix4x4.TRS(new Vector3(x, y - 0.3f, z), Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Vector3.one * s));
                placed++;
            }
            // yard trees in the corners of every town lot (away from any building footprint)
            foreach (var lot in w.Lots)
            {
                for (int c = 0; c < 4; c++)
                {
                    if (rng.NextDouble() < 0.35) continue;
                    float sx = (c & 1) == 0 ? -1f : 1f, sz = (c & 2) == 0 ? -1f : 1f;
                    float x = (float)lot.x + sx * (22f + (float)rng.NextDouble() * 4f);
                    float z = (float)lot.z + sz * (25f + (float)rng.NextDouble() * 5f);
                    float y = TownLayout.RoadY(x, z) - TownLayout.RoadLift;
                    int variant = rng.Next(0, 3) == 0 ? 0 : 1;
                    _trees[variant].Add(Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0), Vector3.one * (0.55f + (float)rng.NextDouble() * 0.35f)));
                    placed++;
                }
            }
            TreeInstances = placed;
            _treeArr = new[] { _trees[0].ToArray(), _trees[1].ToArray(), _trees[2].ToArray() };

            var lights = new List<Matrix4x4>();
            foreach (var e in w.Graph.Edges)
            {
                if (e.Kind == EdgeKind.Bridge) continue;
                Vector2 a = new Vector2((float)w.Graph.Nodes[e.A].x, (float)w.Graph.Nodes[e.A].z);
                Vector2 b = new Vector2((float)w.Graph.Nodes[e.B].x, (float)w.Graph.Nodes[e.B].z);
                Vector2 dir = (b - a).normalized; Vector2 n = new Vector2(-dir.y, dir.x);
                float len = Vector2.Distance(a, b);
                int side = 1;
                for (float s = 18f; s < len - 10f; s += 38f, side = -side)
                {
                    Vector2 p = a + dir * s + n * side * (TownLayout.RoadWidth * 0.5f + 1.6f);
                    float y = TownLayout.RoadY(p.x, p.y);
                    var rot = Quaternion.LookRotation(new Vector3(n.x * -side, 0, n.y * -side)) * Quaternion.Euler(0, -90, 0);
                    lights.Add(Matrix4x4.TRS(new Vector3(p.x, y, p.y), rot, Vector3.one));
                }
            }
            _lights = lights.ToArray();

            _treeRP = new RenderParams(library.tree) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 2400f) };
            _poleRP = new RenderParams(library.streetLight) { shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 2400f) };
            _lampProps = new MaterialPropertyBlock();
            _lampRP = new RenderParams(library.lamp) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(Vector3.zero, Vector3.one * 2400f), matProps = _lampProps };
            _ready = true;
        }

        static bool Clear(WorldLayout w, float x, float z)
        {
            var p = new V2(x, z);
            foreach (var lot in w.Lots) if (Mathf.Abs((float)(lot.x - x)) < 34f && Mathf.Abs((float)(lot.z - z)) < 38f) return false;
            foreach (var s in w.Shelters) if (V2.Distance(s.Position, p) < 45) return false;
            foreach (var e in w.Graph.Edges)
                if (SimMath.DistanceToSegment(p, w.Graph.Nodes[e.A], w.Graph.Nodes[e.B], out _) < 11) return false;
            if (Mathf.Abs(z - (float)WorldLayout.RiverZ(x)) < 24f) return false;
            if (w.LavaPath.DistanceTo(p, w.LavaPath.Length) < 40) return false;
            return true;
        }

        void Update()
        {
            if (!_ready || library == null) return;
            for (int v = 0; v < 3; v++)
                if (_treeArr[v].Length > 0 && library.treeMeshes != null && v < library.treeMeshes.Length)
                    Graphics.RenderMeshInstanced(_treeRP, library.treeMeshes[v], 0, _treeArr[v]);
            if (_lights.Length > 0)
            {
                Graphics.RenderMeshInstanced(_poleRP, library.streetLightMesh, 0, _lights);
                _lampProps.SetColor(EmissionId, AtmosphereController.LampGlow);
                Graphics.RenderMeshInstanced(_lampRP, library.lampMesh, 0, _lights);
            }
        }
    }
}
