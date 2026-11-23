using UnityEngine;
using VolcanoScope.Core;

namespace VolcanoScope.Volcano
{
    /// <summary>
    /// Animates a world-space clip plane through the volcano. Shaders with the global _VS_CUTAWAY keyword discard
    /// fragments in front of the plane and shade back faces as a capped geological cross-section.
    /// </summary>
    public class CutawayController : MonoBehaviour
    {
        public float duration = 1f;
        public float cutRadius = 360f;
        public float openOffset = 480f;
        public Renderer[] interiorRenderers;   // magma chamber, conduit, conduit particles: visible in cutaway only
        public bool Cutaway { get; private set; }
        public float Progress => _t;

        float _t;
        bool _keywordOn;
        static readonly int PlaneId = Shader.PropertyToID("_VS_ClipPlane");
        static readonly int CenterId = Shader.PropertyToID("_VS_ClipCenter");
        const string Keyword = "_VS_CUTAWAY";

        void OnEnable() { Apply(true); }
        void OnDisable() { Shader.DisableKeyword(Keyword); _keywordOn = false; }

        public void SetCutaway(bool on) { Cutaway = on; }
        public void Toggle() => SetCutaway(!Cutaway);

        void Update()
        {
            float target = Cutaway ? 1f : 0f;
            if (!Mathf.Approximately(_t, target))
            {
                _t = Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, duration));
                Apply(false);
            }
        }

        void Apply(bool force)
        {
            float e = _t * _t * (3f - 2f * _t); // smoothstep easing
            float offset = Mathf.Lerp(openOffset, 0f, e);
            // plane normal -X: discard where -x - offset > 0, i.e. the half facing the cutaway camera (x < -offset)
            Shader.SetGlobalVector(PlaneId, new Vector4(-1f, 0f, 0f, -offset));
            Shader.SetGlobalVector(CenterId, new Vector4(0f, 0f, 0f, cutRadius));
            bool on = _t > 0.0005f;
            if (on != _keywordOn || force)
            {
                if (on) Shader.EnableKeyword(Keyword); else Shader.DisableKeyword(Keyword);
                _keywordOn = on;
                if (interiorRenderers != null)
                    foreach (var r in interiorRenderers) if (r) r.enabled = on;
            }
        }
    }
}
