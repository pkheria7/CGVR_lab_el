using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using VolcanoScope.Buildings;
using VolcanoScope.CameraControl;
using VolcanoScope.Config;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Evacuation;
using VolcanoScope.Hazards;
using VolcanoScope.Sim;
using VolcanoScope.Audio;
using VolcanoScope.UI;
using VolcanoScope.Volcano;

namespace VolcanoScope.EditorTools
{
    /// <summary>
    /// Idempotently generates Assets/Scenes/MainSimulation.unity and every asset it needs (materials, meshes,
    /// config ScriptableObjects, volume profile, panel settings). Menu: Tools ▸ VolcanoScope ▸ Build Scene.
    /// Command line: -executeMethod VolcanoScope.EditorTools.VolcanoSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static class VolcanoSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainSimulation.unity";
        const string Gen = "Assets/Generated";
        const string MatDir = Gen + "/Materials";
        const string MeshDir = Gen + "/Meshes";
        const string SODir = "Assets/ScriptableObjects";

        [MenuItem("Tools/VolcanoScope/Build Scene")]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorUtility.DisplayDialog("VolcanoScope", "MainSimulation scene built.\nPress Play to run.", "OK");
        }

        /// <summary>Entry point for -executeMethod (batch mode). Throws on failure so Unity exits non-zero.</summary>
        public static void BuildFromCommandLine()
        {
            Build();
            Debug.Log("[VolcanoScope] BuildFromCommandLine: OK");
        }

        public static void Build()
        {
            EnsureFolder("Assets", "Generated"); EnsureFolder(Gen, "Materials"); EnsureFolder(Gen, "Meshes");
            EnsureFolder("Assets", "ScriptableObjects"); EnsureFolder("Assets", "Scenes"); EnsureFolder("Assets", "UI");
            int terrainLayer = EnsureLayer("Terrain", 8);
            ConfigureRenderPipeline();

            var lib = BuildMaterialLibrary();
            var configs = BuildConfigAssets();
            var profile = BuildVolumeProfile();
            var panel = BuildPanelSettings();

            var layout = WorldLayout.Build(SimConstants.DefaultSeed, configs.vuln.parameters);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- lighting / environment ----------------
            var sunGO = new GameObject("Sun");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sunGO.transform.rotation = Quaternion.Euler(36f, 125f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = lib.sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.5f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.72f, 0.78f);
            RenderSettings.fogStartDistance = 450f;
            RenderSettings.fogEndDistance = 3200f;

            var volGO = new GameObject("Global Volume");
            var vol = volGO.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // ---------------- camera ----------------
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 1f; cam.farClipPlane = 6000f; cam.fieldOfView = 50f;
            cam.allowHDR = true; cam.allowMSAA = true;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var rig = camGO.AddComponent<CameraRig>();
            rig.SnapTo(CameraPresets.Overview);
            camGO.AddComponent<AudioListener>();
            var picker = camGO.AddComponent<Picker>();
            picker.cam = cam; picker.rig = rig;

            // ---------------- ground ----------------
            var ground = MeshObject("Ground", null, SaveMesh(TerrainGenerator.BuildGround(), "Ground"), lib.ground, true);
            ground.layer = terrainLayer;
            ground.AddComponent<MeshCollider>().sharedMesh = SaveMesh(TerrainGenerator.BuildGround(160, false), "GroundCollider");
            ground.isStatic = true;

            // ---------------- volcano ----------------
            var volcanoRoot = new GameObject("Volcano");
            var cone = MeshObject("Cone", volcanoRoot.transform, SaveMesh(VolcanoMeshGenerator.BuildVolcano(), "Volcano"), lib.rock, true);
            cone.layer = terrainLayer;
            cone.AddComponent<MeshCollider>().sharedMesh = cone.GetComponent<MeshFilter>().sharedMesh;
            cone.isStatic = true;
            var craterLava = MeshObject("CraterLava", volcanoRoot.transform, SaveMesh(VolcanoMeshGenerator.BuildCraterLava(), "CraterLava"), lib.craterLava, false);
            craterLava.transform.localPosition = new Vector3(0, VolcanoMeshGenerator.CraterLavaY, 0);
            var chamber = MeshObject("MagmaChamber", volcanoRoot.transform, SaveMesh(VolcanoMeshGenerator.BuildChamber(), "MagmaChamber"), lib.magma, false);
            chamber.transform.localPosition = VolcanoMeshGenerator.ChamberCenter;
            var conduit = MeshObject("Conduit", volcanoRoot.transform, SaveMesh(VolcanoMeshGenerator.BuildConduit(), "Conduit"), lib.magma, false);
            var craterLightGO = new GameObject("CraterLight");
            craterLightGO.transform.SetParent(volcanoRoot.transform, false);
            craterLightGO.transform.localPosition = new Vector3(0, TerrainHeight.SummitHeight + 15f, 0);
            var craterLight = craterLightGO.AddComponent<Light>();
            craterLight.type = LightType.Point; craterLight.range = 170f; craterLight.color = new Color(1f, 0.45f, 0.15f); craterLight.intensity = 1f;
            craterLight.shadows = LightShadows.None;

            var vView = volcanoRoot.AddComponent<VolcanoView>();
            vView.craterLava = craterLava.GetComponent<MeshRenderer>();
            vView.craterLight = craterLight;
            vView.EnsureSetup(lib);
            var magmaGO = new GameObject("Magma");
            magmaGO.transform.SetParent(volcanoRoot.transform, false);
            var mView = magmaGO.AddComponent<MagmaView>();
            mView.chamber = chamber.GetComponent<MeshRenderer>();
            mView.conduit = conduit.GetComponent<MeshRenderer>();
            mView.EnsureSetup(lib);
            var cut = volcanoRoot.AddComponent<CutawayController>();
            cut.interiorRenderers = new Renderer[] { mView.chamber, mView.conduit, mView.riseParticles.GetComponent<ParticleSystemRenderer>() };
            foreach (var r in cut.interiorRenderers) r.enabled = false;

            // ---------------- river, roads, bridges ----------------
            var town = new GameObject("TownInfrastructure");
            MeshObject("River", town.transform, SaveMesh(TerrainGenerator.BuildRiver(layout.RiverPath), "River"), lib.water, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MeshObject("Roads", town.transform, SaveMesh(TownLayout.BuildRoads(layout, false), "Roads"), lib.road, false).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            MeshObject("Bridges", town.transform, SaveMesh(TownLayout.BuildBridgeStructures(layout, false), "Bridges"), lib.bridge, true);
            MeshObject("TownDecor", town.transform, SaveMesh(TownDecor.Build(layout), "TownDecor"), lib.bridge, true);
            var eastBridge = new GameObject("EastBridge (infrastructure link)");
            eastBridge.transform.SetParent(town.transform, false);
            MeshObject("Deck", eastBridge.transform, SaveMesh(TownLayout.BuildRoads(layout, true), "EastBridgeDeck"), lib.road, false);
            MeshObject("Structure", eastBridge.transform, SaveMesh(TownLayout.BuildBridgeStructures(layout, true), "EastBridgeStructure"), lib.bridge, true);
            var barriers = MeshObject("Barriers", eastBridge.transform, SaveMesh(TownLayout.BuildBarriers(layout), "Barriers"), lib.barrier, true);

            // ---------------- buildings ----------------
            var bGO = new GameObject("Town");
            var bView = bGO.AddComponent<BuildingsView>();
            bView.EnsureSetup(lib);
            bView.Rebuild(layout, lib);
            picker.buildings = bView;

            // ---------------- shelters ----------------
            var shelters = new GameObject("Shelters");
            var sView = shelters.AddComponent<ShelterView>();
            sView.library = lib;
            sView.bridgeBarriers = barriers;
            var domeMesh = SaveMesh(ShelterView.DomeMesh(), "ShelterDome");
            var flagMesh = SaveMesh(ShelterView.FlagMesh(), "ShelterFlag");
            var crossMesh = SaveMesh(ShelterView.CrossMesh(), "ShelterClosedCross");
            var barMesh = SaveMesh(UnitBar(), "UnitBar");
            for (int k = 0; k < layout.Shelters.Count; k++)
            {
                var site = layout.Shelters[k];
                var sGO = new GameObject(site.Name);
                sGO.transform.SetParent(shelters.transform, false);
                float x = (float)site.Position.x, z = (float)site.Position.z;
                sGO.transform.position = new Vector3(x, TerrainHeight.Height(x, z), z);
                sGO.transform.rotation = Quaternion.LookRotation(new Vector3(-x, 0, -z + 600f).normalized); // face the town
                sView.domes[k] = MeshObject("Dome", sGO.transform, domeMesh, lib.shelter, true).GetComponent<MeshRenderer>();
                sView.flags[k] = MeshObject("Flag", sGO.transform, flagMesh, lib.flagOpen, true).GetComponent<MeshRenderer>();
                sView.closedMarkers[k] = MeshObject("Closed", sGO.transform, crossMesh, lib.barrier, false);
                var bar = MeshObject("Occupancy", sGO.transform, barMesh, lib.flagOpen, false);
                bar.transform.localPosition = new Vector3(-20f, 0.8f, 0);
                sView.occupancyBars[k] = bar.transform;
            }

            // ---------------- props ----------------
            var props = new GameObject("Props (instanced)");
            props.AddComponent<PropScatterer>().library = lib;

            // ---------------- hazards ----------------
            var hz = new GameObject("Hazards");
            var ashGO = Child(hz, "Ashfall");
            var ashView = ashGO.AddComponent<AshfallView>(); ashView.EnsureSetup(lib);

            var lavaGO = Child(hz, "LavaFlow");
            var lavaView = lavaGO.AddComponent<LavaFlowView>();
            lavaView.filter = lavaGO.AddComponent<MeshFilter>();
            lavaView.meshRenderer = lavaGO.AddComponent<MeshRenderer>();
            lavaView.meshRenderer.sharedMaterial = lib.lava;
            lavaView.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var frontLightGO = Child(lavaGO, "FrontLight");
            var frontLight = frontLightGO.AddComponent<Light>();
            frontLight.type = LightType.Point; frontLight.range = 75f; frontLight.color = new Color(1f, 0.42f, 0.12f); frontLight.intensity = 6f; frontLight.shadows = LightShadows.None;
            lavaView.frontLight = frontLight;
            // Secondary flank flows: rim breaches on other sides of the cone (visual only, never reach the town)
            float[,] flows = { { 25f, 200f, 10f }, { 145f, 165f, 25f }, { 200f, 215f, 5f }, { 255f, 150f, 40f }, { 320f, 185f, 18f } };
            for (int f = 0; f < flows.GetLength(0); f++)
            {
                var sGO = Child(lavaGO, $"FlankFlow_{f}");
                var sv = sGO.AddComponent<LavaFlowView>();
                sv.secondary = true;
                sv.startAngleDeg = flows[f, 0]; sv.maxLength = flows[f, 1]; sv.delayMeters = flows[f, 2];
                sv.pathSeed = f + 1;
                sv.widthScale = 0.5f + 0.1f * (f % 3);
                sv.filter = sGO.AddComponent<MeshFilter>();
                sv.meshRenderer = sGO.AddComponent<MeshRenderer>();
                sv.meshRenderer.sharedMaterial = lib.lava;
                sv.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            var pyroGO = Child(hz, "Pyroclastic");
            var pyroView = pyroGO.AddComponent<PyroclasticView>();
            pyroView.EnsureSetup(lib);
            var ringGO = Child(pyroGO, "FrontRing");
            pyroView.ringFilter = ringGO.AddComponent<MeshFilter>();
            pyroView.ringRenderer = ringGO.AddComponent<MeshRenderer>();
            pyroView.ringRenderer.sharedMaterial = lib.pyroRing;
            pyroView.ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var arrow = MeshObject("HeadingArrow", pyroGO.transform, SaveMesh(ArrowMesh(), "HeadingArrow"), lib.hazardArrow, false);
            pyroView.arrow = arrow.transform;
            arrow.SetActive(false);

            var tremorGO = Child(hz, "Tremor");
            var tremor = tremorGO.AddComponent<TremorView>();
            tremor.rig = rig; tremor.buildings = bView;

            // ---------------- evacuation ----------------
            var ev = new GameObject("Evacuation");
            var resGO = Child(ev, "Residents (instanced)");
            var resR = resGO.AddComponent<ResidentRenderer>(); resR.library = lib;
            picker.residents = resR;
            var routesGO = Child(ev, "Routes");
            var routes = routesGO.AddComponent<RouteRenderer>();
            var openGO = Child(routesGO, "Open");
            routes.openFilter = openGO.AddComponent<MeshFilter>();
            var openR = openGO.AddComponent<MeshRenderer>(); openR.sharedMaterial = lib.route; openR.shadowCastingMode = ShadowCastingMode.Off;
            var closedGO = Child(routesGO, "Closed");
            routes.closedFilter = closedGO.AddComponent<MeshFilter>();
            var closedR = closedGO.AddComponent<MeshRenderer>(); closedR.sharedMaterial = lib.routeClosed; closedR.shadowCastingMode = ShadowCastingMode.Off;

            // ---------------- atmosphere ----------------
            var atmoGO = new GameObject("Atmosphere");
            var atmo = atmoGO.AddComponent<AtmosphereController>();
            atmo.sun = sun; atmo.skyMaterial = lib.sky; atmo.volume = vol;

            // ---------------- simulation ----------------
            var simGO = new GameObject("Simulation");
            var sim = simGO.AddComponent<SimulationManager>();
            sim.profiles = configs.profiles;
            sim.scenarios = configs.scenarios;
            sim.vulnerability = configs.vuln;
            sim.library = lib;

            // ---------------- audio (procedurally synthesised clips in Assets/Audio) ----------------
            var audioGO = new GameObject("Audio");
            var audio = audioGO.AddComponent<AudioView>();
            audio.eruptionRumbleLoop = Clip("eruption_rumble_loop", true);
            audio.eruptionBlast = Clip("eruption_blast", false);
            audio.lavaBubblingLoop = Clip("lava_bubbling_loop", true);
            audio.tremorQuake = Clip("tremor_quake", false);
            audio.ashWindLoop = Clip("ash_wind_loop", true);
            audio.pyroclasticRoarLoop = Clip("pyroclastic_roar_loop", true);
            audio.buildingCollapse = Clip("building_collapse", false);
            audio.sirenLoop = Clip("siren_loop", true);
            audio.warningAlert = Clip("warning_alert", false);
            audio.crowdEvacuationLoop = Clip("crowd_evacuation_loop", true);
            audio.shelterArrivalChime = Clip("shelter_arrival_chime", false);
            audio.strandedAlarm = Clip("stranded_alarm", false);

            // ---------------- UI ----------------
            var uiGO = new GameObject("UI");
            var doc = uiGO.AddComponent<UIDocument>();
            var docSO = new SerializedObject(doc);
            docSO.FindProperty("m_PanelSettings").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
            docSO.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Main.uxml");
            docSO.ApplyModifiedPropertiesWithoutUndo();
            var ui = uiGO.AddComponent<UIController>();
            ui.sim = sim; ui.rig = rig; ui.cutaway = cut; ui.picker = picker; ui.atmosphere = atmo;
            ui.buildings = bView; ui.residents = resR; ui.volcano = vView; ui.ashfall = ashView; ui.pyroclastic = pyroView; ui.audioView = audio;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[VolcanoScope] Scene built: {ScenePath} · {layout.Buildings.Count} buildings · {layout.Spawns.Count} residents · {layout.Graph.Edges.Count} road edges");
        }

        // ======================================================================== helpers
        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static int EnsureLayer(string name, int preferred)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (int i = 0; i < layers.arraySize; i++) if (layers.GetArrayElementAtIndex(i).stringValue == name) return i;
            int slot = preferred;
            if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(slot).stringValue))
                for (slot = 8; slot < 32 && !string.IsNullOrEmpty(layers.GetArrayElementAtIndex(slot).stringValue); slot++) { }
            layers.GetArrayElementAtIndex(slot).stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            return slot;
        }

        static void ConfigureRenderPipeline()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (urp == null) { Debug.LogWarning("[VolcanoScope] PC_RPAsset not found; leaving render pipeline settings unchanged."); return; }
            urp.supportsHDR = true;
            urp.shadowDistance = 800f;
            urp.shadowCascadeCount = 2;
            urp.renderScale = 1f;
            urp.msaaSampleCount = 1;
            var so = new SerializedObject(urp);
            SetProp(so, "m_SoftShadowsSupported", true);
            SetProp(so, "m_MainLightShadowmapResolution", 2048);
            SetProp(so, "m_AdditionalLightsRenderingMode", 1);   // per pixel
            SetProp(so, "m_RequireDepthTexture", false);
            SetProp(so, "m_RequireOpaqueTexture", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            if (rendererData != null)
            {
                rendererData.renderingMode = RenderingMode.ForwardPlus;
                EditorUtility.SetDirty(rendererData);
            }
        }

        static void SetProp(SerializedObject so, string name, object value)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;   // for enums this sets the underlying value
                case float f: p.floatValue = f; break;
            }
        }

        static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool castShadows)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Saves a generated mesh as an asset, reusing the existing asset (stable GUID) when re-run.</summary>
        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh UnitBar()
        {
            var mb = new MeshBuilder();
            mb.AddBox(new Vector3(0, 0.5f, 0), Vector3.one, Color.white);
            return mb.ToMesh("UnitBar");
        }

        static Mesh ArrowMesh()
        {
            var mb = new MeshBuilder();
            var c = Color.white;
            mb.AddBox(new Vector3(0, 0, -6f), new Vector3(4f, 2f, 26f), c);
            mb.AddBox(new Vector3(-5.5f, 0, 9f), new Vector3(3.5f, 2f, 16f), c, Quaternion.Euler(0, 40f, 0));
            mb.AddBox(new Vector3(5.5f, 0, 9f), new Vector3(3.5f, 2f, 16f), c, Quaternion.Euler(0, -40f, 0));
            return mb.ToMesh("HeadingArrow");
        }

        // ------------------------------------------------------------------ materials
        static Material Mat(string name, string shaderName, Action<Material> setup)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new Exception($"Shader '{shaderName}' not found — did the shaders compile?");
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            setup?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Lit(string name, Color baseCol, float smooth = 0.15f, Color? emission = null, float globalAsh = 0f, bool instanced = false, CullMode cull = CullMode.Back)
            => Mat(name, "VolcanoScope/Lit", m =>
            {
                m.SetColor("_BaseColor", baseCol);
                m.SetFloat("_Smoothness", smooth);
                m.SetColor("_EmissionColor", emission ?? Color.black);
                m.SetFloat("_UseGlobalAsh", globalAsh);
                m.SetFloat("_Cull", (float)cull);
                m.enableInstancing = instanced;
            });

        static Material Particle(string name, Color tint, bool additive, float noise, float noiseScale, float shade, float procedural = 1f, float fog = 1f)
            => Mat(name, "VolcanoScope/Particle", m =>
            {
                m.SetColor("_Color", tint);
                m.SetFloat("_NoiseAmount", noise);
                m.SetFloat("_NoiseScale", noiseScale);
                m.SetFloat("_Shade", shade);
                m.SetFloat("_Procedural", procedural);
                m.SetFloat("_FogAmount", fog);
                m.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.renderQueue = (int)RenderQueue.Transparent;
            });

        static Material Lava(string name, string mode, float scale, float speed, float crust, float intensity)
            => Mat(name, "VolcanoScope/Lava", m =>
            {
                foreach (var k in new[] { "_MODE_WORLD", "_MODE_RIBBON", "_MODE_VERTICAL" }) m.DisableKeyword(k);
                m.EnableKeyword(mode);
                m.SetFloat("_Mode", mode == "_MODE_WORLD" ? 0 : mode == "_MODE_RIBBON" ? 1 : 2);
                m.SetFloat("_Scale", scale); m.SetFloat("_Speed", speed); m.SetFloat("_CrustAmount", crust); m.SetFloat("_Intensity", intensity);
            });

        static MaterialLibrary BuildMaterialLibrary()
        {
            string path = Gen + "/MaterialLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<MaterialLibrary>(path);
            if (lib == null) { lib = ScriptableObject.CreateInstance<MaterialLibrary>(); AssetDatabase.CreateAsset(lib, path); }

            lib.wall = Lit("Wall", Color.white, 0.1f);
            lib.roof = Lit("Roof", Color.white, 0.22f);
            lib.window = Lit("Window", new Color(0.14f, 0.17f, 0.21f), 0.9f, BuildingView.WindowGlow);
            lib.trim = Lit("Trim", Color.white, 0.2f);
            lib.concrete = Lit("Concrete", Color.white, 0.05f, null, 1f);
            lib.rubble = Lit("Rubble", new Color(0.85f, 0.8f, 0.75f), 0.05f, null, 0.6f);
            lib.outline = Mat("Outline", "VolcanoScope/Outline", m => { m.SetColor("_OutlineColor", new Color(3f, 1.3f, 0.25f)); m.SetFloat("_Width", 0.55f); });
            lib.ground = Mat("Ground", "VolcanoScope/Ground", m => m.SetFloat("_DetailScale", 0.05f));
            lib.rock = Mat("VolcanoRock", "VolcanoScope/Rock", null);
            lib.road = Lit("Road", Color.white, 0.18f, null, 1f);
            lib.water = Lit("Water", new Color(0.14f, 0.27f, 0.33f), 0.92f, null, 0.4f, false, CullMode.Off);
            lib.bridge = Lit("BridgeStone", Color.white, 0.1f, null, 1f);
            lib.barrier = Lit("Barrier", Color.white, 0.3f, new Color(0.25f, 0.02f, 0.01f));
            lib.tree = Lit("Tree", Color.white, 0.05f, null, 0.85f, true);
            lib.streetLight = Lit("StreetLight", Color.white, 0.4f, null, 0.8f, true);
            lib.lamp = Lit("Lamp", Color.white, 0.5f, new Color(1.3f, 0.95f, 0.55f), 0f, true);
            lib.shelter = Lit("ShelterOpen", new Color(0.86f, 0.95f, 0.88f), 0.3f, new Color(0.02f, 0.08f, 0.03f));
            lib.shelterClosed = Lit("ShelterClosed", new Color(0.42f, 0.42f, 0.44f), 0.1f);
            lib.flagOpen = Lit("FlagOpen", new Color(0.2f, 0.8f, 0.35f), 0.2f, new Color(0.2f, 1.6f, 0.5f));
            lib.flagClosed = Lit("FlagClosed", new Color(0.8f, 0.15f, 0.1f), 0.2f, new Color(1.6f, 0.15f, 0.1f));
            lib.hazardArrow = Lit("HazardArrow", new Color(0.9f, 0.25f, 0.15f), 0.2f, new Color(1.1f, 0.22f, 0.08f));

            lib.lava = Lava("LavaFlow", "_MODE_RIBBON", 0.07f, 0.45f, 0.78f, 1f);
            lib.craterLava = Lava("CraterLava", "_MODE_WORLD", 0.09f, 0.35f, 0.6f, 1f);
            lib.magma = Lava("Magma", "_MODE_VERTICAL", 0.05f, 0.4f, 0.5f, 1f);

            lib.smoke = Particle("Smoke", new Color(0.62f, 0.6f, 0.58f, 1f), false, 0.65f, 0.022f, 0.65f);
            lib.ember = Particle("Ember", new Color(4.5f, 1.5f, 0.35f, 1f), true, 0.2f, 0.3f, 0f, 1f, 0.5f);
            lib.ash = Particle("Ash", new Color(0.55f, 0.53f, 0.5f, 0.8f), false, 0.25f, 0.4f, 0.2f);
            lib.pyroCloud = Particle("PyroclasticCloud", new Color(0.85f, 0.78f, 0.72f, 0.9f), false, 0.75f, 0.03f, 0.75f);
            lib.pyroRing = Particle("PyroclasticRing", new Color(1.4f, 0.9f, 0.6f, 1f), false, 0f, 0.1f, 0f, 0f, 0.6f);
            lib.dust = Particle("Dust", new Color(0.8f, 0.74f, 0.66f, 1f), false, 0.55f, 0.05f, 0.5f);

            lib.route = Mat("Route", "VolcanoScope/RouteLine", m => { m.SetColor("_Color", new Color(0.3f, 2.2f, 0.9f)); m.SetFloat("_Closed", 0); });
            lib.routeClosed = Mat("RouteClosed", "VolcanoScope/RouteLine", m => m.SetFloat("_Closed", 1));
            Color[] status =
            {
                new Color(0.25f, 0.55f, 1f), new Color(1f, 0.85f, 0.2f), new Color(1f, 0.5f, 0.1f), new Color(0.2f, 0.9f, 0.4f), new Color(1f, 0.12f, 0.1f)
            };
            string[] sn = { "AtHome", "Waiting", "Evacuating", "Safe", "Stranded" };
            lib.residentStatus = new Material[5];
            for (int i = 0; i < 5; i++) lib.residentStatus[i] = Lit("Resident_" + sn[i], status[i], 0.3f, status[i] * (i == 4 ? 1.6f : 0.7f), 0f, true);
            lib.sky = Mat("Sky", "VolcanoScope/SkyGradient", null);

            lib.residentMesh = SaveMesh(SharedMeshes.Resident(), "Resident");
            lib.treeMeshes = new[] { SaveMesh(SharedMeshes.Tree(0), "Tree0"), SaveMesh(SharedMeshes.Tree(1), "Tree1"), SaveMesh(SharedMeshes.Tree(2), "Tree2") };
            lib.streetLightMesh = SaveMesh(SharedMeshes.StreetLight(), "StreetLight");
            lib.lampMesh = SaveMesh(SharedMeshes.Lamp(), "Lamp");
            lib.debrisMesh = SaveMesh(SharedMeshes.Debris(), "Debris");
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        // ------------------------------------------------------------------ configs
        struct Configs { public EruptionProfile[] profiles; public ScenarioConfig[] scenarios; public VulnerabilityTable vuln; }

        static T LoadOrCreate<T>(string path, Action<T> init) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static Configs BuildConfigAssets()
        {
            var c = new Configs { profiles = new EruptionProfile[3], scenarios = new ScenarioConfig[3] };
            string[] pn = { "Low", "Medium", "High" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                c.profiles[i] = LoadOrCreate<EruptionProfile>($"{SODir}/Eruption_{pn[i]}.asset", p => { p.level = (IntensityLevel)k; p.parameters = EruptionParams.For((IntensityLevel)k); });
            }
            var sc = ScenarioParams.All();
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                c.scenarios[i] = LoadOrCreate<ScenarioConfig>($"{SODir}/Scenario_S{i + 1}.asset", s => s.parameters = sc[k]);
            }
            c.vuln = LoadOrCreate<VulnerabilityTable>($"{SODir}/VulnerabilityTable.asset", v => v.parameters = VulnerabilityParams.Default());
            AssetDatabase.SaveAssets();
            return c;
        }

        static VolumeProfile BuildVolumeProfile()
        {
            string path = Gen + "/VolcanoVolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f); bloom.intensity.Override(0.85f); bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(false);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.25f); ca.contrast.Override(10f); ca.saturation.Override(0f); ca.colorFilter.Override(Color.white);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.22f); vig.smoothness.Override(0.45f); vig.color.Override(new Color(0.08f, 0.05f, 0.03f));
            foreach (var comp in profile.components) { comp.name = comp.GetType().Name; AssetDatabase.AddObjectToAsset(comp, profile); }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>Loads a generated clip and applies import settings: loops compressed in memory, one-shots decompressed.</summary>
        static AudioClip Clip(string name, bool loop)
        {
            string path = $"Assets/Audio/{name}.wav";
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) { Debug.LogWarning($"[VolcanoScope] Missing audio {path} — run Tools/AudioGen/generate_sounds.py"); return null; }
            var settings = importer.defaultSampleSettings;
            settings.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = loop;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        static PanelSettings BuildPanelSettings()
        {
            string path = "Assets/UI/PanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null) { ps = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(ps, path); }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/VolcanoRuntimeTheme.tss");
            EditorUtility.SetDirty(ps);
            AssetDatabase.SaveAssets();
            return ps;
        }
    }
}
