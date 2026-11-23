using UnityEngine;

namespace VolcanoScope.Core
{
    /// <summary>All generated materials and shared meshes, created by the scene builder and used by runtime generators.</summary>
    public class MaterialLibrary : ScriptableObject
    {
        [Header("Building parts")]
        public Material wall;
        public Material roof;
        public Material window;
        public Material trim;
        public Material concrete;
        public Material rubble;
        public Material outline;

        [Header("Environment")]
        public Material ground;
        public Material rock;
        public Material road;
        public Material water;
        public Material bridge;
        public Material barrier;
        public Material tree;
        public Material streetLight;
        public Material lamp;
        public Material shelter;
        public Material shelterClosed;
        public Material flagOpen;
        public Material flagClosed;
        public Material sky;

        [Header("Volcano & hazards")]
        public Material lava;
        public Material craterLava;
        public Material magma;
        public Material smoke;
        public Material ember;
        public Material ash;
        public Material pyroCloud;
        public Material pyroRing;
        public Material dust;
        public Material hazardArrow;

        [Header("Evacuation")]
        public Material route;
        public Material routeClosed;
        public Material[] residentStatus = new Material[5]; // AtHome, Waiting, Evacuating, Safe, Stranded

        [Header("Shared meshes")]
        public Mesh residentMesh;
        public Mesh[] treeMeshes;
        public Mesh streetLightMesh;
        public Mesh lampMesh;
        public Mesh debrisMesh;
    }
}
