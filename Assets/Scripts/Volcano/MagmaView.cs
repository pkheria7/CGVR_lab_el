using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Volcano
{
    /// <summary>Magma chamber + conduit: rising fill level, upward-scrolling emissive and glowing particles in the conduit.</summary>
    public class MagmaView : MonoBehaviour, ISimView
    {
        public MeshRenderer chamber;
        public MeshRenderer conduit;
        public ParticleSystem riseParticles;

        MaterialPropertyBlock _mpb;
        static readonly int FillId = Shader.PropertyToID("_FillY");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        float _fill;
        float _emitAcc;

        public void EnsureSetup(MaterialLibrary lib)
        {
            riseParticles = ParticleFactory.Ensure(transform, "ConduitParticles", lib.ember, 500, Vector3.zero);
            var m = riseParticles.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            m.startColor = new Color(1f, 0.6f, 0.2f, 1f);
            var col = riseParticles.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 1f, 0.15f, 0.6f);
            var em = riseParticles.emission; em.rateOverTime = 0;
        }

        public void OnSimReset(SimulationManager sim) { _fill = 0; if (riseParticles) riseParticles.Clear(); }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null) return;
            bool erupting = s.Phase == EruptionPhase.Eruption;
            float lvl = (float)s.Intensity;
            _fill = Mathf.MoveTowards(_fill, (float)s.MagmaLevel, dt * 0.5f);
            float bottom = VolcanoMeshGenerator.ChamberCenter.y + VolcanoMeshGenerator.ChamberRadii.y;
            float fillY = Mathf.Lerp(bottom - 4f, VolcanoMeshGenerator.CraterLavaY + 2f, _fill);
            float riseSpeed = erupting ? 0.6f + 0.35f * lvl : 0.15f + 0.35f * _fill;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (conduit)
            {
                conduit.GetPropertyBlock(_mpb);
                _mpb.SetFloat(FillId, fillY);
                _mpb.SetFloat(SpeedId, riseSpeed);
                _mpb.SetFloat(IntensityId, 0.8f + 0.5f * _fill);
                conduit.SetPropertyBlock(_mpb);
            }
            if (chamber)
            {
                chamber.GetPropertyBlock(_mpb);
                _mpb.SetFloat(FillId, 10000f);
                _mpb.SetFloat(SpeedId, 0.12f + 0.25f * riseSpeed);
                _mpb.SetFloat(IntensityId, 0.7f + 0.4f * _fill);
                chamber.SetPropertyBlock(_mpb);
            }

            if (riseParticles && conduit && conduit.enabled)
            {
                // Glowing blobs travelling up the conduit below the current fill level.
                float rate = (25f + 70f * riseSpeed) * VisualQuality.ParticleMultiplier;
                _emitAcc += rate * dt;
                var ep = new ParticleSystem.EmitParams();
                while (_emitAcc >= 1f)
                {
                    _emitAcc -= 1f;
                    float tMax = Mathf.InverseLerp(bottom, VolcanoMeshGenerator.CraterLavaY, fillY);
                    float t = Random.value * Mathf.Max(0.05f, tMax);
                    Vector3 pos = VolcanoMeshGenerator.ConduitPoint(t);
                    Vector3 tan = (VolcanoMeshGenerator.ConduitPoint(Mathf.Min(1, t + 0.02f)) - pos).normalized;
                    Vector3 jp = pos + Random.insideUnitSphere * (VolcanoMeshGenerator.ConduitRadius * 0.6f);
                    jp.x = Mathf.Abs(jp.x); // keep behind the cut plane so blobs never float in front of the section
                    ep.position = jp;
                    ep.velocity = tan * (12f + 30f * riseSpeed);
                    ep.applyShapeToPosition = false;
                    riseParticles.Emit(ep, 1);
                }
            }
        }
    }
}
