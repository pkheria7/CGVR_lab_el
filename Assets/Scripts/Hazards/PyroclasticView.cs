using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Hazards
{
    /// <summary>Billowing pyroclastic density current that advances with the simulated front, a translucent
    /// ground-hugging ring segment at the front and a heading arrow.</summary>
    public class PyroclasticView : MonoBehaviour, ISimView
    {
        public ParticleSystem cloud;
        public MeshFilter ringFilter;
        public MeshRenderer ringRenderer;
        public Transform arrow;
        public int ringSegments = 36;

        Mesh _ring;
        Vector3[] _rv; Color[] _rc; Vector2[] _ruv; int[] _rt;
        float _lastFront = -1;
        float _emitAcc;
        int _mask;

        public void EnsureSetup(MaterialLibrary lib)
        {
            cloud = ParticleFactory.Ensure(transform, "PyroCloud", lib.pyroCloud, 4000, Vector3.zero);
            var m = cloud.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(22f, 46f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            m.startColor = new Color(0.45f, 0.38f, 0.33f, 1f);
            var sz = cloud.sizeOverLifetime; sz.enabled = true; sz.size = ParticleFactory.Grow(0.6f, 1.9f);
            var col = cloud.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 0.9f, 0.08f, 0.5f);
            var rot = cloud.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var em = cloud.emission; em.rateOverTime = 0;
        }

        void BuildRingBuffers()
        {
            int n = (ringSegments + 1) * 2;
            _rv = new Vector3[n]; _rc = new Color[n]; _ruv = new Vector2[n];
            _rt = new int[ringSegments * 6];
            for (int i = 0; i < ringSegments; i++)
            {
                int a = i * 2;
                _rt[i * 6 + 0] = a; _rt[i * 6 + 1] = a + 2; _rt[i * 6 + 2] = a + 3;
                _rt[i * 6 + 3] = a; _rt[i * 6 + 4] = a + 3; _rt[i * 6 + 5] = a + 1;
            }
            _ring = new Mesh { name = "PyroRing" };
            _ring.MarkDynamic();
            ringFilter.sharedMesh = _ring;
        }

        public void OnSimReset(SimulationManager sim)
        {
            if (_rv == null) BuildRingBuffers();
            _mask = LayerMask.GetMask("Terrain");
            if (cloud) cloud.Clear();
            _lastFront = -1;
            ringRenderer.enabled = false;
            if (arrow) arrow.gameObject.SetActive(false);
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State; var p = sim.Profile;
            if (s == null || _rv == null) return;
            bool on = s.HazardEnabled[(int)HazardType.Pyroclastic] && s.PyroActive && s.PyroFront > 1;
            ringRenderer.enabled = on;
            if (arrow) arrow.gameObject.SetActive(on);
            if (!on) { if (cloud && cloud.particleCount > 0 && !s.HazardEnabled[(int)HazardType.Pyroclastic]) cloud.Clear(); return; }

            float front = (float)s.PyroFront;
            Vector2 dir = new Vector2((float)sim.Layout.PyroDirection.x, (float)sim.Layout.PyroDirection.z);
            float baseAng = Mathf.Atan2(dir.y, dir.x);
            float half = (float)p.pyroHalfAngleDeg * Mathf.Deg2Rad;
            bool advancing = front < (float)p.pyroReach - 0.5f && p.pyroEnabled;

            if (Mathf.Abs(front - _lastFront) > 0.5f) { RebuildRing(front, baseAng, half); _lastFront = front; }

            // Emit billowing particles along the front arc (and a thinner body behind it)
            float q = VisualQuality.ParticleMultiplier * (float)p.particleMultiplier;
            float rate = (advancing ? 320f : 90f) * q;
            _emitAcc += rate * dt;
            var ep = new ParticleSystem.EmitParams();
            while (_emitAcc >= 1f)
            {
                _emitAcc -= 1f;
                float a = baseAng + Random.Range(-half, half);
                bool atFront = Random.value < 0.7f;
                float r = atFront ? front - Random.Range(0f, 25f) : Random.Range(Mathf.Max(30f, front - 220f), front);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float y = LavaFlowView.GroundY(x, z, _mask) + Random.Range(4f, atFront ? 26f : 45f);
                ep.position = new Vector3(x, y, z);
                Vector3 outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                ep.velocity = outward * (advancing ? Random.Range(6f, 12f) : Random.Range(0f, 3f)) + Vector3.up * Random.Range(1f, 6f);
                ep.applyShapeToPosition = false;
                cloud.Emit(ep, 1);
            }
            if (!cloud.isPlaying) cloud.Play();

            if (arrow)
            {
                float ax = dir.x * (front + 30f), az = dir.y * (front + 30f);
                arrow.position = new Vector3(ax, LavaFlowView.GroundY(ax, az, _mask) + 30f, az);
                arrow.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0, dir.y), Vector3.up);
                arrow.localScale = Vector3.one * (1f + 0.08f * Mathf.Sin(Time.time * 5f));
            }
        }

        void RebuildRing(float front, float baseAng, float half)
        {
            for (int i = 0; i <= ringSegments; i++)
            {
                float a = baseAng - half + 2f * half * i / ringSegments;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                for (int k = 0; k < 2; k++)
                {
                    float r = front + (k == 0 ? -9f : 2.5f);
                    float x = d.x * r, z = d.y * r;
                    _rv[i * 2 + k] = new Vector3(x, LavaFlowView.GroundY(x, z, _mask) + 1.5f, z);
                    float edge = Mathf.Sin(Mathf.PI * i / ringSegments);
                    _rc[i * 2 + k] = new Color(1f, 0.5f, 0.2f, (k == 0 ? 0.05f : 0.38f) * Mathf.Sqrt(Mathf.Max(0f, edge)));
                    _ruv[i * 2 + k] = new Vector2(i / (float)ringSegments, k);
                }
            }
            _ring.Clear();
            _ring.vertices = _rv;
            _ring.colors = _rc;
            _ring.uv = _ruv;
            _ring.triangles = _rt;
            _ring.RecalculateBounds();
        }

        public int ParticleCount => ParticleFactory.Count(cloud);
    }
}
