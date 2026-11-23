using UnityEngine;
using UnityEngine.Rendering;

namespace VolcanoScope.Core
{
    /// <summary>Creates / re-configures particle systems idempotently (used by the scene builder and at runtime).</summary>
    public static class ParticleFactory
    {
        public static ParticleSystem Ensure(Transform parent, string name, Material mat, int maxParticles, Vector3 localPos)
        {
            var t = parent.Find(name);
            GameObject go = t != null ? t.gameObject : new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0;
            var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0;
            r.maxParticleSize = 4f;
            return ps;
        }

        public static ParticleSystem.MinMaxGradient FadeGradient(Color c, float peakAlpha, float fadeIn = 0.1f, float fadeOutStart = 0.6f)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peakAlpha, fadeIn), new GradientAlphaKey(peakAlpha, fadeOutStart), new GradientAlphaKey(0, 1) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        public static ParticleSystem.MinMaxCurve Grow(float from, float to)
            => new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, from, 1, to));

        public static int Count(ParticleSystem ps) => ps != null ? ps.particleCount : 0;
    }
}
