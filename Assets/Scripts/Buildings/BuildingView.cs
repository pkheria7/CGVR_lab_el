using UnityEngine;
using VolcanoScope.Sim;

namespace VolcanoScope.Buildings
{
    /// <summary>
    /// Visual state of one building, driven from its BuildingState. Transitions animate over ~0.5 s:
    /// Damaged → cracks + darkening; Severe → roof drops, structure tilts, debris; Collapsed → squash + rubble + dust.
    /// </summary>
    public class BuildingView : MonoBehaviour
    {
        public int buildingId;
        public Transform structure;
        public Transform roof;
        public GameObject rubble;
        public MeshRenderer[] renderers;
        public Color[] baseColors;
        public float roofHeight;

        public DamageState VisualState { get; private set; }
        MaterialPropertyBlock _mpb;
        float _damageShown, _damageTarget, _ash = -1, _ashShown;
        float _anim = 1f; // 0..1 progress of the current transition
        DamageState _from;
        Quaternion _tilt;
        Vector3 _roofRestPos; Quaternion _roofRestRot;
        float _shakeAmp, _shakeT;
        bool _selected;
        Material[][] _origMats;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int DamageId = Shader.PropertyToID("_Damage");
        static readonly int AshId = Shader.PropertyToID("_AshAmount");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public static readonly Color WindowGlow = new Color(1.9f, 1.45f, 0.85f);

        void Awake() { CacheRest(); }

        void CacheRest()
        {
            _roofRestPos = new Vector3(0, roofHeight, 0); _roofRestRot = Quaternion.identity;
            var r = new System.Random(buildingId * 31 + 5);
            float angle = 4f + (float)r.NextDouble() * 4f;
            float axis = (float)r.NextDouble() * 360f;
            _tilt = Quaternion.AngleAxis(angle, Quaternion.Euler(0, axis, 0) * Vector3.right);
        }

        public void ApplyBaseColours()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, baseColors[i]);
                _mpb.SetFloat(DamageId, 0);
                _mpb.SetFloat(AshId, 0);
                if (i == 1) _mpb.SetColor(EmissionId, WindowGlow);
                renderers[i].SetPropertyBlock(_mpb);
            }
        }

        public void ResetVisual()
        {
            CacheRest();
            VisualState = DamageState.Undamaged; _from = DamageState.Undamaged;
            _damageShown = _damageTarget = 0; _ash = -1; _ashShown = 0; _anim = 1;
            structure.localRotation = Quaternion.identity;
            structure.localScale = Vector3.one;
            structure.localPosition = new Vector3(0, 0.8f, 0);
            if (roof) { roof.gameObject.SetActive(true); roof.localPosition = _roofRestPos; roof.localRotation = _roofRestRot; }
            if (rubble) { rubble.SetActive(false); rubble.transform.localScale = Vector3.one; }
            ApplyBaseColours();
        }

        public void Shake(float amp, float duration) { _shakeAmp = amp; _shakeT = duration; }

        /// <summary>Returns true the frame a transition to a new state starts (BuildingsView spawns debris/dust).</summary>
        public bool Tick(BuildingState s, float dt, out DamageState started)
        {
            started = VisualState;
            bool changed = false;
            if (s.State > VisualState)
            {
                _from = VisualState;
                VisualState = s.State;
                _anim = 0;
                started = VisualState;
                changed = true;
            }
            _damageTarget = VisualState == DamageState.Undamaged ? 0f : VisualState == DamageState.Damaged ? 0.45f : VisualState == DamageState.SeverelyDamaged ? 0.75f : 1f;
            if (_anim < 1f) _anim = Mathf.Min(1f, _anim + dt / 0.5f);
            float e = 1f - (1f - _anim) * (1f - _anim); // ease-out

            // shader parameters (only pushed when they change)
            float newDamage = Mathf.MoveTowards(_damageShown, _damageTarget, dt * 2f);
            float ashTarget = (float)s.AshLoad;
            float newAsh = Mathf.MoveTowards(_ashShown, ashTarget, dt * 0.5f);
            if (!Mathf.Approximately(newDamage, _damageShown) || Mathf.Abs(newAsh - _ash) > 0.004f)
            {
                _damageShown = newDamage; _ashShown = newAsh; _ash = newAsh;
                PushShader();
            }

            // structural animation
            Vector3 jitter = Vector3.zero;
            if (_shakeT > 0)
            {
                _shakeT -= dt;
                float t = Time.time * 23f + buildingId;
                jitter = new Vector3(Mathf.PerlinNoise(t, 0.1f) - 0.5f, 0, Mathf.PerlinNoise(0.7f, t) - 0.5f) * (2f * _shakeAmp * Mathf.Clamp01(_shakeT));
            }
            switch (VisualState)
            {
                case DamageState.SeverelyDamaged:
                    structure.localRotation = Quaternion.Slerp(Quaternion.identity, _tilt, e);
                    if (roof)
                    {
                        roof.localPosition = Vector3.Lerp(_roofRestPos, _roofRestPos + new Vector3(0.8f, -1.6f, 0.6f), e);
                        roof.localRotation = Quaternion.Slerp(_roofRestRot, _roofRestRot * Quaternion.Euler(14f, 0, -9f), e);
                    }
                    break;
                case DamageState.Collapsed:
                    float sq = Mathf.Lerp(1f, 0.2f, e * e);
                    structure.localScale = new Vector3(1f + 0.08f * e, sq, 1f + 0.08f * e);
                    structure.localRotation = Quaternion.Slerp(_from >= DamageState.SeverelyDamaged ? _tilt : Quaternion.identity, Quaternion.Slerp(Quaternion.identity, _tilt, 0.5f), e);
                    if (roof) roof.gameObject.SetActive(e < 0.6f);
                    if (rubble)
                    {
                        if (!rubble.activeSelf) rubble.SetActive(true);
                        rubble.transform.localScale = new Vector3(1f, Mathf.Max(0.05f, e), 1f);
                    }
                    break;
            }
            structure.localPosition = new Vector3(0, 0.8f, 0) + jitter;
            return changed;
        }

        void PushShader()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetFloat(DamageId, i == 4 ? _damageShown * 0.4f : _damageShown);
                _mpb.SetFloat(AshId, _ashShown);
                renderers[i].SetPropertyBlock(_mpb);
            }
        }

        public void SetSelected(bool on, Material outline)
        {
            if (on == _selected || outline == null) return;
            _selected = on;
            if (on)
            {
                _origMats = new Material[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null || i == 1) continue; // windows don't need a hull
                    _origMats[i] = renderers[i].sharedMaterials;
                    var arr = new Material[_origMats[i].Length + 1];
                    _origMats[i].CopyTo(arr, 0);
                    arr[arr.Length - 1] = outline;
                    renderers[i].sharedMaterials = arr;
                }
            }
            else if (_origMats != null)
            {
                for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null && _origMats[i] != null) renderers[i].sharedMaterials = _origMats[i];
                _origMats = null;
            }
        }

        public Vector3 TopCenter => transform.position + Vector3.up * 8f;
    }
}
