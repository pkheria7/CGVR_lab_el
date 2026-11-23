using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VolcanoScope.Buildings;
using VolcanoScope.Core;
using VolcanoScope.Evacuation;

namespace VolcanoScope.CameraControl
{
    /// <summary>Left-click raycast picking of buildings (colliders) and residents (nearest to the ray).</summary>
    public class Picker : MonoBehaviour
    {
        public Camera cam;
        public BuildingsView buildings;
        public ResidentRenderer residents;
        public CameraRig rig;

        public int SelectedBuilding { get; private set; } = -1;
        public int SelectedResident { get; private set; } = -1;
        public event Action OnSelectionChanged;
        Vector2 _downPos;

        void Update()
        {
            var mouse = Mouse.current;
            var sim = SimulationManager.Instance;
            if (mouse == null || sim == null || cam == null) return;
            if (mouse.leftButton.wasPressedThisFrame) _downPos = mouse.position.ReadValue();
            if (!mouse.leftButton.wasReleasedThisFrame) return;
            Vector2 pos = mouse.position.ReadValue();
            if ((pos - _downPos).sqrMagnitude > 36f) return;           // was a drag
            if (rig != null && rig.IsPointerOverUI != null && rig.IsPointerOverUI(pos)) return;

            Ray ray = cam.ScreenPointToRay(pos);
            int res = residents ? residents.Pick(sim, ray) : -1;
            if (Physics.Raycast(ray, out var hit, 5000f, ~0, QueryTriggerInteraction.Ignore))
            {
                var bv = hit.collider.GetComponentInParent<BuildingView>();
                if (bv != null && (res < 0 || Vector3.Distance(ray.origin, hit.point) < Vector3.Distance(ray.origin, residents.WorldPosition(sim, res)) - 5f))
                { SelectBuilding(bv.buildingId); return; }
            }
            if (res >= 0) { SelectResident(res); return; }
            ClearSelection();
        }

        public void SelectBuilding(int id)
        {
            SetOutline(SelectedBuilding, false);
            SelectedBuilding = id; SelectedResident = -1;
            SetOutline(id, true);
            OnSelectionChanged?.Invoke();
        }

        public void SelectResident(int id)
        {
            SetOutline(SelectedBuilding, false);
            SelectedBuilding = -1; SelectedResident = id;
            OnSelectionChanged?.Invoke();
        }

        public void ClearSelection()
        {
            SetOutline(SelectedBuilding, false);
            SelectedBuilding = -1; SelectedResident = -1;
            OnSelectionChanged?.Invoke();
        }

        void SetOutline(int id, bool on)
        {
            var v = buildings ? buildings.Find(id) : null;
            if (v != null) v.SetSelected(on, SimulationManager.Instance.library.outline);
        }
    }
}
