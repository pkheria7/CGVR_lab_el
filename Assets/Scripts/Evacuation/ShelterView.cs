using UnityEngine;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Sim;

namespace VolcanoScope.Evacuation
{
    /// <summary>Shelter structures (open/closed look + live occupancy bar) and the infrastructure bridge's closure barriers.</summary>
    public class ShelterView : MonoBehaviour, ISimView
    {
        public MaterialLibrary library;
        public MeshRenderer[] domes = new MeshRenderer[3];
        public MeshRenderer[] flags = new MeshRenderer[3];
        public Transform[] occupancyBars = new Transform[3];
        public GameObject[] closedMarkers = new GameObject[3];
        public GameObject bridgeBarriers;
        public GameObject bridgeLinkRoute;
        int[] _shownOcc = new int[3];

        public static Mesh DomeMesh()
        {
            var mb = new MeshBuilder();
            mb.AddCylinder(Vector3.zero, 26f, 0.8f, 32, new Color(0.6f, 0.6f, 0.58f));        // pad
            mb.AddEllipsoid(new Vector3(0, 0.8f, 0), new Vector3(16f, 10f, 16f), 24, 8, Color.white, true);
            mb.AddBox(new Vector3(0, 2.2f, 16.2f), new Vector3(5f, 4.4f, 2.5f), new Color(0.85f, 0.85f, 0.85f)); // entrance
            return mb.ToMesh("ShelterDome");
        }

        public static Mesh FlagMesh()
        {
            var mb = new MeshBuilder();
            mb.AddCylinder(new Vector3(20f, 0, 0), 0.25f, 16f, 6, new Color(0.8f, 0.8f, 0.8f));
            mb.AddBox(new Vector3(22.2f, 14.5f, 0), new Vector3(4.2f, 2.6f, 0.12f), Color.white);
            return mb.ToMesh("ShelterFlag");
        }

        public static Mesh CrossMesh()
        {
            var mb = new MeshBuilder();
            mb.AddBox(new Vector3(0, 6, 17.5f), new Vector3(16f, 2f, 0.6f), Color.white, Quaternion.Euler(0, 0, 45));
            mb.AddBox(new Vector3(0, 6, 17.5f), new Vector3(16f, 2f, 0.6f), Color.white, Quaternion.Euler(0, 0, -45));
            return mb.ToMesh("ClosedCross");
        }

        public void OnSimReset(SimulationManager sim)
        {
            var s = sim.State;
            for (int k = 0; k < 3; k++)
            {
                bool open = s.ShelterOpen[k];
                if (domes[k]) domes[k].sharedMaterial = open ? library.shelter : library.shelterClosed;
                if (flags[k]) flags[k].sharedMaterial = open ? library.flagOpen : library.flagClosed;
                if (closedMarkers[k]) closedMarkers[k].SetActive(!open);
                _shownOcc[k] = -1;
            }
            if (bridgeBarriers) bridgeBarriers.SetActive(!sim.Scenario.bridgeOpen);
        }

        public void OnSimFrame(SimulationManager sim, float dt)
        {
            var s = sim.State;
            if (s == null) return;
            for (int k = 0; k < 3; k++)
            {
                if (occupancyBars[k] == null || s.ShelterOccupancy[k] == _shownOcc[k]) continue;
                _shownOcc[k] = s.ShelterOccupancy[k];
                float f = Mathf.Clamp01(_shownOcc[k] / (float)sim.Layout.Shelters[k].Capacity);
                occupancyBars[k].localScale = new Vector3(2.2f, Mathf.Max(0.05f, f * 18f), 2.2f);
                occupancyBars[k].gameObject.SetActive(s.ShelterOpen[k]);
            }
        }
    }
}
