using UnityEngine;
using VolcanoScope.Buildings;
using VolcanoScope.CameraControl;
using VolcanoScope.Core;
using VolcanoScope.Sim;

namespace VolcanoScope.Hazards
{
    /// <summary>Turns sim tremor events into Perlin camera shake and building jitter.</summary>
    public class TremorView : MonoBehaviour
    {
        public CameraRig rig;
        public BuildingsView buildings;
        SimulationManager _sim;

        void Start()
        {
            _sim = SimulationManager.Instance;
            if (_sim != null) _sim.OnTremor += HandleTremor;
        }

        void OnDestroy() { if (_sim != null) _sim.OnTremor -= HandleTremor; }

        void HandleTremor(TremorEvent e)
        {
            if (_sim == null || !_sim.State.HazardEnabled[(int)HazardType.Tremor]) return;
            float strength = (float)HazardModels.TremorMagnitudeFactor(e.Magnitude);
            float duration = 1.2f + 1.8f * strength;
            if (rig) rig.AddShake(0.4f + 2.6f * strength, duration);
            if (buildings) buildings.Shake(0.05f + 0.25f * strength, duration);
        }
    }
}
