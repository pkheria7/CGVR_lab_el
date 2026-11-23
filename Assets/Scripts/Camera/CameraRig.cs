using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VolcanoScope.Environment;

namespace VolcanoScope.CameraControl
{
    [Serializable]
    public struct CameraPreset
    {
        public string name;
        public Vector3 target;
        public float yaw, pitch, distance;
        public CameraPreset(string n, Vector3 t, float y, float p, float d) { name = n; target = t; yaw = y; pitch = p; distance = d; }
    }

    public static class CameraPresets
    {
        public static readonly CameraPreset Overview = new CameraPreset("Overview", new Vector3(10, 30, 430), 207f, 29f, 1000f);
        public static readonly CameraPreset Volcano = new CameraPreset("Volcano", new Vector3(0, 110, 0), 200f, 20f, 560f);
        public static readonly CameraPreset Town = new CameraPreset("Town", new Vector3(0, 0, 610), 168f, 42f, 520f);
        public static readonly CameraPreset Cutaway = new CameraPreset("Cutaway", new Vector3(0, -40, 15), 90f, 21f, 780f);
        public static CameraPreset ByIndex(int i) => i switch { 1 => Volcano, 2 => Town, 3 => Cutaway, _ => Overview };
    }

    /// <summary>
    /// Orbit / pan / zoom camera with eased preset transitions (position lerp + rotation slerp) and additive
    /// Perlin-noise shake. Never goes below the terrain.
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public Vector3 target = CameraPresets.Overview.target;
        public float yaw = CameraPresets.Overview.yaw, pitch = CameraPresets.Overview.pitch, distance = CameraPresets.Overview.distance;
        public float orbitSpeed = 0.22f, panSpeed = 0.0016f, zoomSpeed = 0.0012f;
        public float minDistance = 60f, maxDistance = 2400f;
        public Func<Vector2, bool> IsPointerOverUI;
        public bool InputEnabled = true;

        float _transitionT = 1f, _transitionDur = 1f;
        Vector3 _fromPos; Quaternion _fromRot;
        CameraPreset _to;
        float _shakeAmp, _shakeTime, _shakeDur;
        Vector3 _basePos; Quaternion _baseRot;
        bool _dragging;

        public bool InTransition => _transitionT < 1f;

        void Start() { ApplyOrbit(); }

        public void GoTo(CameraPreset p, float duration = 1f)
        {
            _fromPos = _basePos; _fromRot = _baseRot;
            _to = p; _transitionT = 0f; _transitionDur = Mathf.Max(0.01f, duration);
        }

        public void SnapTo(CameraPreset p)
        {
            target = p.target; yaw = p.yaw; pitch = p.pitch; distance = p.distance;
            _transitionT = 1f; ApplyOrbit();
            transform.SetPositionAndRotation(_basePos, _baseRot);
        }

        public void AddShake(float amplitude, float duration)
        {
            _shakeAmp = Mathf.Max(_shakeAmp * Mathf.Clamp01(1f - _shakeTime / Mathf.Max(0.01f, _shakeDur)), amplitude);
            _shakeDur = duration; _shakeTime = 0f;
        }

        static Vector3 OrbitPosition(Vector3 target, float yaw, float pitch, float distance)
            => target + Quaternion.Euler(pitch, yaw, 0) * new Vector3(0, 0, -distance);

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_transitionT < 1f)
            {
                _transitionT = Mathf.Min(1f, _transitionT + dt / _transitionDur);
                float e = _transitionT < 0.5f ? 4f * _transitionT * _transitionT * _transitionT : 1f - Mathf.Pow(-2f * _transitionT + 2f, 3f) / 2f; // easeInOutCubic
                Vector3 toPos = OrbitPosition(_to.target, _to.yaw, _to.pitch, _to.distance);
                Quaternion toRot = Quaternion.LookRotation(_to.target - toPos, Vector3.up);
                _basePos = Vector3.Lerp(_fromPos, toPos, e);
                _baseRot = Quaternion.Slerp(_fromRot, toRot, e);
                if (_transitionT >= 1f) { target = _to.target; yaw = _to.yaw; pitch = _to.pitch; distance = _to.distance; ApplyOrbit(); }
            }
            else
            {
                if (InputEnabled) HandleInput();
                ApplyOrbit();
            }
            ApplyShake(dt);
        }

        void HandleInput()
        {
            var mouse = Mouse.current; var kb = Keyboard.current;
            if (mouse == null) return;
            Vector2 pos = mouse.position.ReadValue();
            bool overUI = IsPointerOverUI != null && IsPointerOverUI(pos);
            bool shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            bool right = mouse.rightButton.isPressed, middle = mouse.middleButton.isPressed;
            if ((mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)) _dragging = !overUI;
            if (!right && !middle) _dragging = false;
            Vector2 delta = mouse.delta.ReadValue();
            if (_dragging)
            {
                if (middle || (right && shift))
                {
                    // pan in the camera's ground-plane frame, scaled by distance
                    Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                    Vector3 rgt = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                    target -= (rgt * delta.x + fwd * delta.y) * (panSpeed * distance);
                    target.x = Mathf.Clamp(target.x, -950f, 950f);
                    target.z = Mathf.Clamp(target.z, -950f, 950f);
                }
                else if (right)
                {
                    yaw += delta.x * orbitSpeed;
                    pitch = Mathf.Clamp(pitch - delta.y * orbitSpeed, 2f, 85f);
                }
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (!overUI && Mathf.Abs(scroll) > 0.01f)
                distance = Mathf.Clamp(distance * (1f - scroll * zoomSpeed * 10f), minDistance, maxDistance);
        }

        void ApplyOrbit()
        {
            Vector3 p = OrbitPosition(target, yaw, pitch, distance);
            float ground = TerrainHeight.Height(p.x, p.z) + 6f;
            if (p.y < ground) p.y = ground;   // never underground
            _basePos = p;
            _baseRot = Quaternion.LookRotation(target - p, Vector3.up);
        }

        void ApplyShake(float dt)
        {
            Vector3 offset = Vector3.zero; Quaternion rotOff = Quaternion.identity;
            if (_shakeTime < _shakeDur)
            {
                _shakeTime += dt;
                float k = 1f - Mathf.Clamp01(_shakeTime / _shakeDur);
                float amp = _shakeAmp * k * k;
                float t = Time.unscaledTime * 14f;
                // Perlin noise in [-1,1] on three decorrelated tracks
                float nx = Mathf.PerlinNoise(t, 0.37f) * 2f - 1f, ny = Mathf.PerlinNoise(1.7f, t) * 2f - 1f, nz = Mathf.PerlinNoise(t, 4.1f) * 2f - 1f;
                offset = _baseRot * new Vector3(nx, ny, 0) * amp * (0.4f + distance * 0.0015f);
                rotOff = Quaternion.Euler(ny * amp * 0.35f, nx * amp * 0.35f, nz * amp * 0.6f);
            }
            transform.SetPositionAndRotation(_basePos + offset, _baseRot * rotOff);
        }
    }
}
