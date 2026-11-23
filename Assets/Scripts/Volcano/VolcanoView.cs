using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Volcano
{
    /// <summary>Crater lava, eruption plume and lava fountain embers. Reads eruption phase/intensity from the sim.</summary>
    public class VolcanoView : MonoBehaviour, ISimView
    {
        public MeshRenderer craterLava;
        public ParticleSystem plume;
        public ParticleSystem embers;
        public ParticleSystem steam;
        public Light craterLight;

        MaterialPropertyBlock _mpb;
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int SpeedId = Shader.PropertyToID("_Speed");
        static readonly int HeatId = Shader.PropertyToID("_VS_Heat");
        float _heat;

        public void EnsureSetup(MaterialLibrary lib)
        {
            var crater = new Vector3(0, TerrainHeight.SummitHeight - 8f, 0);
            plume = ParticleFactory.Ensure(transform, "Plume", lib.smoke, 1400, crater + Vector3.up * 10);
            {
                var m = plume.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(14f, 20f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(16f, 30f);
                m.startSize = new ParticleSystem.MinMaxCurve(28f, 48f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                m.startColor = new Color(0.32f, 0.3f, 0.29f, 1f);
                var sh = plume.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 12f;
                sh.rotation = new Vector3(-90, 0, 0);
                var sz = plume.sizeOverLifetime; sz.enabled = true; sz.size = ParticleFactory.Grow(0.6f, 3.6f);
                var col = plume.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 0.85f, 0.08f, 0.55f);
                var vel = plume.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(-2f, 2f); vel.y = new ParticleSystem.MinMaxCurve(0f, 2f); vel.z = new ParticleSystem.MinMaxCurve(6f, 11f);
                var lim = plume.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 14f; lim.dampen = 0.08f;
                var rot = plume.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            }
            steam = ParticleFactory.Ensure(transform, "Steam", lib.smoke, 200, crater);
            {
                var m = steam.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
                m.startSize = new ParticleSystem.MinMaxCurve(12f, 22f);
                m.startColor = new Color(0.85f, 0.85f, 0.86f, 1f);
                var sh = steam.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 16f; sh.rotation = new Vector3(-90, 0, 0);
                var sz = steam.sizeOverLifetime; sz.enabled = true; sz.size = ParticleFactory.Grow(0.6f, 2.4f);
                var col = steam.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 0.45f);
                var vel = steam.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World; vel.z = new ParticleSystem.MinMaxCurve(2f, 5f);
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            }
            embers = ParticleFactory.Ensure(transform, "Embers", lib.ember, 700, crater);
            {
                var m = embers.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(28f, 60f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.6f, 4f);
                m.gravityModifier = 1.4f;
                m.startColor = new Color(1f, 0.55f, 0.15f, 1f);
                var sh = embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 8f; sh.rotation = new Vector3(-90, 0, 0);
                var col = embers.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 1f, 0.02f, 0.5f);
                var sz = embers.sizeOverLifetime; sz.enabled = true; sz.size = ParticleFactory.Grow(1f, 0.3f);
            }
        }

        public void OnSimReset(SimulationManager sim)
        {
            if (plume) plume.Clear();
            if (embers) embers.Clear();
            if (steam) steam.Clear();
            _heat = 0;
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State; var p = sim.Profile;
            if (s == null) return;
            float q = VisualQuality.ParticleMultiplier;
            float lvl = (float)s.Intensity;
            bool erupting = s.Phase == EruptionPhase.Eruption;
            float precursor = Mathf.Clamp01((float)(s.Time / p.precursorEnd));

            float targetHeat = erupting ? 0.75f + 0.125f * lvl : 0.1f + 0.25f * precursor;
            _heat = Mathf.MoveTowards(_heat, targetHeat, dt * 0.6f);
            Shader.SetGlobalFloat(HeatId, _heat);

            SetRate(steam, erupting ? 2f : (1f + 9f * precursor) * q);
            SetRate(plume, erupting ? 30f * (float)p.plumeMultiplier * q : 0f);
            if (plume)
            {
                var m = plume.main;
                float sizeMul = (float)(0.7 + 0.3 * p.plumeMultiplier);
                m.startSize = new ParticleSystem.MinMaxCurve(28f * sizeMul, 48f * sizeMul);
            }
            SetRate(embers, erupting ? (40f + 40f * lvl) * q : 0f);

            if (craterLava)
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                craterLava.GetPropertyBlock(_mpb);
                _mpb.SetFloat(IntensityId, 0.35f + _heat * 1.1f);
                _mpb.SetFloat(SpeedId, 0.2f + 0.4f * _heat);
                craterLava.SetPropertyBlock(_mpb);
            }
            if (craterLight)
            {
                craterLight.intensity = Mathf.Lerp(0.5f, 9f, _heat) * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 3f, 0.3f));
            }
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = rate;
            if (rate > 0 && !ps.isPlaying) ps.Play();
        }

        public int ParticleCount => ParticleFactory.Count(plume) + ParticleFactory.Count(embers) + ParticleFactory.Count(steam);
    }
}
