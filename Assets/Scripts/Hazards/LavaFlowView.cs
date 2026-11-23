using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Hazards
{
    /// <summary>
    /// Progressive ribbon mesh along the lava spline up to the simulated front. Vertices are conformed to the
    /// ground by raycasts (precomputed once), the mesh grows without per-frame allocations, and a point light
    /// rides the leading edge. Also publishes the covered path to the ground shader for scorching.
    /// </summary>
    public class LavaFlowView : MonoBehaviour, ISimView
    {
        public MeshFilter filter;
        public MeshRenderer meshRenderer;
        public Light frontLight;
        public float sampleSpacing = 2f;

        [Header("Secondary flank flow (visual only: the sim's hazard is the primary channel)")]
        public bool secondary;
        public float startAngleDeg;          // atan2(z, x) angle of the breach on the crater rim
        public float maxLength = 180f;       // stops on the flank, well before the town
        public float delayMeters = 15f;      // starts once the main front has travelled this far
        public float speedScale = 0.8f;
        public float widthScale = 0.6f;
        public int pathSeed = 1;

        Mesh _mesh;
        Vector3[] _left, _right, _center; float[] _dist; int _samples;
        Vector3[] _verts; Vector2[] _uvs; Vector3[] _normals; int[] _tris;
        float _lastFront = -1;
        MaterialPropertyBlock _mpb;
        readonly Vector4[] _pts = new Vector4[16];
        static readonly int FrontId = Shader.PropertyToID("_FrontDist");
        static readonly int GPts = Shader.PropertyToID("_VS_LavaPts");
        static readonly int GCount = Shader.PropertyToID("_VS_LavaCount");
        static readonly int GFront = Shader.PropertyToID("_VS_LavaFront");
        static readonly int GHalf = Shader.PropertyToID("_VS_LavaHalfWidth");

        public static float GroundY(float x, float z, int mask)
        {
            if (mask != 0 && Physics.Raycast(new Vector3(x, 600f, z), Vector3.down, out var hit, 1200f, mask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return TerrainHeight.Height(x, z);
        }

        /// <summary>Downhill path from a rim breach: radial direction with a Perlin meander.</summary>
        Polyline FlankPath()
        {
            var pts = new System.Collections.Generic.List<V2>();
            float a0 = startAngleDeg * Mathf.Deg2Rad;
            for (float r = TerrainHeight.CraterRadius + 1f; r <= TerrainHeight.CraterRadius + maxLength + 10f; r += 10f)
            {
                float a = a0 + (Mathf.PerlinNoise(pathSeed * 3.7f, r * 0.012f) - 0.5f) * 0.45f;
                pts.Add(new V2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return new Polyline(pts);
        }

        void Precompute(WorldLayout layout, float halfWidth)
        {
            var path = secondary ? FlankPath() : layout.LavaPath;
            if (secondary) halfWidth *= widthScale;
            int mask = LayerMask.GetMask("Terrain");
            _samples = Mathf.CeilToInt((float)path.Length / sampleSpacing) + 1;
            _left = new Vector3[_samples]; _right = new Vector3[_samples]; _center = new Vector3[_samples]; _dist = new float[_samples];
            for (int i = 0; i < _samples; i++)
            {
                float s = Mathf.Min((float)path.Length, i * sampleSpacing);
                V2 p = path.Sample(s), a = path.Sample(Mathf.Max(0, s - 3f)), b = path.Sample(Mathf.Min((float)path.Length, s + 3f));
                Vector2 t = new Vector2((float)(b.x - a.x), (float)(b.z - a.z)).normalized;
                Vector2 n = new Vector2(-t.y, t.x);
                float u = s / (float)path.Length;
                float w = halfWidth * Mathf.Lerp(0.45f, 0.95f, Mathf.SmoothStep(0, 1, u)) * (0.9f + 0.2f * Mathf.PerlinNoise(s * 0.03f, 1.7f));
                float cx = (float)p.x, cz = (float)p.z;
                _center[i] = new Vector3(cx, GroundY(cx, cz, mask) + 0.6f, cz);
                float lx = cx + n.x * w, lz = cz + n.y * w, rx = cx - n.x * w, rz = cz - n.y * w;
                _left[i] = new Vector3(lx, Mathf.Max(GroundY(lx, lz, mask), _center[i].y - 6f) + 0.35f, lz);
                _right[i] = new Vector3(rx, Mathf.Max(GroundY(rx, rz, mask), _center[i].y - 6f) + 0.35f, rz);
                _dist[i] = s;
            }
            int maxV = _samples * 3;
            _verts = new Vector3[maxV]; _uvs = new Vector2[maxV]; _normals = new Vector3[maxV];
            _tris = new int[(_samples - 1) * 12];
            for (int i = 0; i < maxV; i++) _normals[i] = Vector3.up;
            if (_mesh == null) { _mesh = new Mesh { name = "LavaRibbon" }; _mesh.MarkDynamic(); }
            filter.sharedMesh = _mesh;

            if (secondary) return; // the ground-scorch uniforms describe the primary (simulated) channel only
            int pc = Mathf.Min(16, path.Points.Count);
            for (int i = 0; i < pc; i++) _pts[i] = new Vector4((float)path.Points[i].x, (float)path.Points[i].z, (float)path.Cumulative[i], 0);
            Shader.SetGlobalVectorArray(GPts, _pts);
            Shader.SetGlobalFloat(GCount, pc);
            Shader.SetGlobalFloat(GHalf, halfWidth);
        }

        public void OnSimReset(SimulationManager sim)
        {
            Precompute(sim.Layout, (float)sim.Profile.lavaHalfWidth);
            _lastFront = -1;
            _mesh.Clear();
            if (!secondary) Shader.SetGlobalFloat(GFront, 0);
            if (frontLight) frontLight.enabled = false;
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null || _left == null) return;
            bool on = s.HazardEnabled[(int)HazardType.Lava] && s.LavaActive && s.LavaFront > 0.5;
            meshRenderer.enabled = on;
            if (frontLight) frontLight.enabled = on;
            float front = on ? (float)s.LavaFront : 0f;
            if (secondary)
            {
                front = Mathf.Min(maxLength, ((float)s.LavaFront - delayMeters) * speedScale);
                on &= front > 0.5f;
                meshRenderer.enabled = on;
            }
            else
            {
                Shader.SetGlobalFloat(GFront, front);
                Shader.SetGlobalFloat(GHalf, (float)sim.Profile.lavaHalfWidth);
            }
            if (!on) return;

            if (Mathf.Abs(front - _lastFront) > 0.25f) { Rebuild(front); _lastFront = front; }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FrontId, front);
            meshRenderer.SetPropertyBlock(_mpb);
            if (frontLight)
            {
                frontLight.transform.position = FrontPoint(front) + Vector3.up * 12f;
                frontLight.intensity = 6f + 2f * Mathf.PerlinNoise(Time.time * 4f, 0.5f);
            }
        }

        Vector3 FrontPoint(float front)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(front / sampleSpacing), 0, _samples - 2);
            float f = Mathf.Clamp01((front - _dist[i]) / Mathf.Max(0.001f, _dist[i + 1] - _dist[i]));
            return Vector3.Lerp(_center[i], _center[i + 1], f);
        }

        void Rebuild(float front)
        {
            int full = Mathf.Clamp(Mathf.FloorToInt(front / sampleSpacing), 0, _samples - 2);
            int rows = full + 2; // full rows + interpolated front row
            float f = Mathf.Clamp01((front - _dist[full]) / Mathf.Max(0.001f, _dist[full + 1] - _dist[full]));
            for (int i = 0; i < rows; i++)
            {
                Vector3 l, r, c; float d;
                if (i <= full) { l = _left[i]; r = _right[i]; c = _center[i]; d = _dist[i]; }
                else
                {
                    l = Vector3.Lerp(_left[full], _left[full + 1], f); r = Vector3.Lerp(_right[full], _right[full + 1], f);
                    c = Vector3.Lerp(_center[full], _center[full + 1], f); d = front;
                    // round the snout: pull the edge vertices back so the front bulges
                    l = Vector3.Lerp(l, c, 0.35f); r = Vector3.Lerp(r, c, 0.35f);
                }
                int v = i * 3;
                _verts[v] = l; _verts[v + 1] = c + Vector3.up * 0.4f; _verts[v + 2] = r;
                _uvs[v] = new Vector2(d, 0); _uvs[v + 1] = new Vector2(d, 0.5f); _uvs[v + 2] = new Vector2(d, 1);
            }
            int t = 0;
            for (int i = 0; i < rows - 1; i++)
            {
                int a = i * 3, b = a + 3;
                _tris[t++] = a; _tris[t++] = b; _tris[t++] = b + 1;
                _tris[t++] = a; _tris[t++] = b + 1; _tris[t++] = a + 1;
                _tris[t++] = a + 1; _tris[t++] = b + 1; _tris[t++] = b + 2;
                _tris[t++] = a + 1; _tris[t++] = b + 2; _tris[t++] = a + 2;
            }
            _mesh.Clear();
            _mesh.SetVertices(_verts, 0, rows * 3);
            _mesh.SetNormals(_normals, 0, rows * 3);
            _mesh.SetUVs(0, _uvs, 0, rows * 3);
            _mesh.SetTriangles(_tris, 0, t, 0, true, 0);
        }
    }
}
