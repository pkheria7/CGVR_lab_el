using UnityEngine;
using UnityEngine.Rendering;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Evacuation
{
    /// <summary>
    /// Draws all residents with GPU instancing, one batch per status colour. Positions are interpolated between
    /// fixed sim steps (prev → current by the clock's alpha) so movement is continuous.
    /// </summary>
    public class ResidentRenderer : MonoBehaviour, ISimView
    {
        public MaterialLibrary library;
        public float visualScale = 4.5f;   // exaggerated so people read at town scale

        readonly Matrix4x4[][] _batches = new Matrix4x4[5][];
        readonly int[] _counts = new int[5];
        RenderParams[] _rp;
        Vector3[] _heading;
        public int Drawn { get; private set; }

        public Vector3 WorldPosition(SimulationManager sim, int i)
        {
            var r = sim.State.Residents[i];
            float a = sim.Alpha;
            double x = r.PreviousPosition.x + (r.Position.x - r.PreviousPosition.x) * a;
            double z = r.PreviousPosition.z + (r.Position.z - r.PreviousPosition.z) * a;
            float fx = (float)x, fz = (float)z;
            return new Vector3(fx, TownLayout.RoadY(fx, fz), fz);
        }

        public void OnSimReset(SimulationManager sim)
        {
            int n = sim.State.Residents.Length;
            for (int k = 0; k < 5; k++) _batches[k] = new Matrix4x4[n];
            _heading = new Vector3[n];
            for (int i = 0; i < n; i++) _heading[i] = Vector3.back;
            _rp = new RenderParams[5];
            var bounds = new Bounds(new Vector3(0, 0, 600), new Vector3(2000, 400, 1400));
            for (int k = 0; k < 5; k++)
                _rp[k] = new RenderParams(library.residentStatus[k]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = bounds };
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null || _rp == null) return;
            for (int k = 0; k < 5; k++) _counts[k] = 0;
            float t = Time.time;
            for (int i = 0; i < s.Residents.Length; i++)
            {
                var r = s.Residents[i];
                Vector3 p = WorldPosition(sim, i);
                var mv = new Vector3((float)(r.Position.x - r.PreviousPosition.x), 0, (float)(r.Position.z - r.PreviousPosition.z));
                if (mv.sqrMagnitude > 1e-6f) _heading[i] = Vector3.Slerp(_heading[i], mv.normalized, Mathf.Clamp01(dt * 10f));
                float bob = r.Status == EvacStatus.Evacuating ? Mathf.Abs(Mathf.Sin(t * 9f + i)) * 0.35f : 0f;
                float scale = r.Status == EvacStatus.Stranded ? visualScale * 1.15f : visualScale;
                int k2 = (int)r.Status;
                _batches[k2][_counts[k2]++] = Matrix4x4.TRS(p + Vector3.up * bob, Quaternion.LookRotation(-_heading[i], Vector3.up), Vector3.one * scale);
            }
            Drawn = 0;
            for (int k = 0; k < 5; k++)
                if (_counts[k] > 0)
                {
                    Graphics.RenderMeshInstanced(_rp[k], library.residentMesh, 0, _batches[k], _counts[k]);
                    Drawn += _counts[k];
                }
        }

        /// <summary>Nearest resident to a ray (screen-space picking; residents have no colliders).</summary>
        public int Pick(SimulationManager sim, Ray ray, float maxDistance = 7f)
        {
            int best = -1; float bd = maxDistance;
            for (int i = 0; i < sim.State.Residents.Length; i++)
            {
                Vector3 p = WorldPosition(sim, i) + Vector3.up * 2.5f;
                float d = Vector3.Cross(ray.direction, p - ray.origin).magnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }
    }
}
