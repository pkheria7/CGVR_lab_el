using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Hazards
{
    /// <summary>Falling ash over the town; emission follows I_ash from the sim.</summary>
    public class AshfallView : MonoBehaviour, ISimView
    {
        public ParticleSystem ash;
        public float maxRate = 420f;

        public void EnsureSetup(MaterialLibrary lib)
        {
            ash = ParticleFactory.Ensure(transform, "Ashfall", lib.ash, 7000, new Vector3(0, 230, 560));
            var m = ash.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(10f, 13f);
            m.startSpeed = 0f;
            m.startSize = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
            m.startColor = new Color(0.42f, 0.4f, 0.38f, 1f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var sh = ash.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1300, 10, 1100);
            var vel = ash.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-2f, 2f); vel.y = new ParticleSystem.MinMaxCurve(-24f, -16f); vel.z = new ParticleSystem.MinMaxCurve(3f, 7f);
            var noise = ash.noise; noise.enabled = true; noise.strength = 3f; noise.frequency = 0.05f; noise.quality = ParticleSystemNoiseQuality.Low;
            var col = ash.colorOverLifetime; col.enabled = true; col.color = ParticleFactory.FadeGradient(Color.white, 0.8f, 0.1f, 0.85f);
        }

        public void OnSimReset(SimulationManager sim) { if (ash) ash.Clear(); }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null || ash == null) return;
            bool on = s.HazardEnabled[(int)HazardType.Ash];
            float rate = on ? (float)s.AshLevel * maxRate * VisualQuality.ParticleMultiplier * (float)sim.Profile.particleMultiplier : 0f;
            var em = ash.emission; em.rateOverTime = rate;
            if (!on && ash.particleCount > 0) ash.Clear();
            if (rate > 0 && !ash.isPlaying) ash.Play();
        }

        public int ParticleCount => ParticleFactory.Count(ash);
    }
}
