using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Environment
{
    /// <summary>
    /// Atmospheric approximation driven by ash: linear fog closes in, the sun dims and shifts to sepia,
    /// sky exposure drops, vignette and desaturation grow. Also applies Low/Medium/High quality tiers.
    /// </summary>
    public class AtmosphereController : MonoBehaviour, ISimView
    {
        public Light sun;
        public Material skyMaterial;
        public Volume volume;
        public static Color LampGlow = new Color(1.3f, 0.95f, 0.55f);

        [Header("Clear sky")]
        public Color clearSun = new Color(1f, 0.95f, 0.86f);
        public float clearSunIntensity = 1.6f;
        public Color clearFog = new Color(0.66f, 0.72f, 0.78f);
        public float clearFogStart = 450f, clearFogEnd = 3200f;

        [Header("Heavy ash")]
        public Color ashSun = new Color(1f, 0.62f, 0.36f);
        public float ashSunIntensity = 0.35f;
        public Color ashFog = new Color(0.42f, 0.37f, 0.32f);
        public float ashFogStart = 60f, ashFogEnd = 1000f;

        Vignette _vignette;
        ColorAdjustments _color;
        Bloom _bloom;
        float _ash;
        UniversalRenderPipelineAsset _runtimeAsset;
        static readonly int AshGlobalId = Shader.PropertyToID("_VS_AshGlobal");
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        static readonly int HazeId = Shader.PropertyToID("_Haze");

        void Awake()
        {
            if (skyMaterial) { skyMaterial = new Material(skyMaterial); RenderSettings.skybox = skyMaterial; } // runtime copy, asset untouched
            if (volume && volume.profile)
            {
                volume.profile.TryGet(out _vignette);
                volume.profile.TryGet(out _color);
                volume.profile.TryGet(out _bloom);
            }
        }

        void OnDisable()
        {
            Shader.SetGlobalFloat(AshGlobalId, 0);
            if (skyMaterial) { skyMaterial.SetFloat(ExposureId, 1); skyMaterial.SetFloat(HazeId, 0); }
        }

        public void OnSimReset(SimulationManager sim) { _ash = 0; Apply(0); }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null) return;
            float target = s.HazardEnabled[(int)HazardType.Ash] ? (float)s.AshLevel : 0f;
            _ash = Mathf.MoveTowards(_ash, target, dt * 0.25f);
            Apply(_ash);
        }

        void Apply(float a)
        {
            float k = Mathf.SmoothStep(0, 1, a) * 0.72f;   // even the heaviest ash keeps the scene readable
            if (sun)
            {
                sun.color = Color.Lerp(clearSun, ashSun, k);
                sun.intensity = Mathf.Lerp(clearSunIntensity, ashSunIntensity, k);
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(clearFog, ashFog, k);
            RenderSettings.fogStartDistance = Mathf.Lerp(clearFogStart, ashFogStart, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(clearFogEnd, ashFogEnd, k);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.55f, 0.62f, 0.72f), new Color(0.38f, 0.33f, 0.29f), k);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.48f, 0.5f, 0.5f), new Color(0.33f, 0.29f, 0.25f), k);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.25f, 0.23f, 0.2f), new Color(0.18f, 0.15f, 0.13f), k);
            if (skyMaterial)
            {
                skyMaterial.SetFloat(ExposureId, Mathf.Lerp(1f, 0.5f, k));
                skyMaterial.SetFloat(HazeId, k * 0.85f);
            }
            Shader.SetGlobalFloat(AshGlobalId, k * 0.8f);
            if (_vignette != null) _vignette.intensity.Override(Mathf.Lerp(0.22f, 0.48f, k));
            if (_color != null)
            {
                _color.saturation.Override(Mathf.Lerp(0f, -28f, k));
                _color.colorFilter.Override(Color.Lerp(Color.white, new Color(1f, 0.88f, 0.75f), k));
            }
            LampGlow = new Color(2.2f, 1.6f, 0.9f) * Mathf.Lerp(0.6f, 2.4f, k);
        }

        /// <summary>Quality tiers: particle budgets, shadow distance/cascades, bloom quality, render scale, MSAA.</summary>
        public void ApplyQuality(QualityTier tier)
        {
            VisualQuality.Tier = tier;
            if (_runtimeAsset == null)
            {
                var src = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (src != null)
                {
                    _runtimeAsset = Instantiate(src);
                    _runtimeAsset.name = src.name + " (Runtime)";
                    QualitySettings.renderPipeline = _runtimeAsset;
                }
            }
            switch (tier)
            {
                case QualityTier.Low:
                    VisualQuality.ParticleMultiplier = 0.45f;
                    SetUrp(0.75f, 300f, 1, 1);
                    if (_bloom != null) _bloom.highQualityFiltering.Override(false);
                    break;
                case QualityTier.High:
                    VisualQuality.ParticleMultiplier = 1.5f;
                    SetUrp(1f, 900f, 4, 4);
                    if (_bloom != null) _bloom.highQualityFiltering.Override(true);
                    break;
                default:
                    VisualQuality.ParticleMultiplier = 1f;
                    SetUrp(1f, 600f, 2, 1);
                    if (_bloom != null) _bloom.highQualityFiltering.Override(false);
                    break;
            }
            if (sun) sun.shadows = tier == QualityTier.Low ? LightShadows.Hard : LightShadows.Soft;
        }

        void SetUrp(float renderScale, float shadowDistance, int cascades, int msaa)
        {
            if (_runtimeAsset == null) return;
            _runtimeAsset.renderScale = renderScale;
            _runtimeAsset.shadowDistance = shadowDistance;
            _runtimeAsset.shadowCascadeCount = cascades;
            _runtimeAsset.msaaSampleCount = msaa;
        }

        void OnDestroy()
        {
            if (_runtimeAsset != null) { QualitySettings.renderPipeline = null; Destroy(_runtimeAsset); }
        }
    }
}
