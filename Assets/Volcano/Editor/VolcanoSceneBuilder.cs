using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-shot scene builder for VolcanoScope. Run VolcanoSceneBuilder.BuildAll()
/// from the live Editor (unity command eval). Idempotent: rebuilds what it owns.
/// </summary>
public static class VolcanoSceneBuilder
{
    const string Root = "Assets/Volcano";
    static System.Random rng = new System.Random(4242);

    [MenuItem("VolcanoScope/Build Scene")]
    public static void BuildAll()
    {
        EnsureFolders();
        FixTextureImporters();

        // Materials
        var rockLower  = RockMat("Rock_Lower",  "rock_dark",  new Color(0.42f, 0.36f, 0.33f));
        var rockMiddle = RockMat("Rock_Middle", "rock_red",   new Color(0.62f, 0.40f, 0.30f));
        var rockUpper  = RockMat("Rock_Upper",  "rock_tan",   new Color(0.78f, 0.66f, 0.47f));
        var volcanoRock= RockMat("VolcanoRock", "rock_dark",  new Color(0.74f, 0.72f, 0.70f));
        var groundMat  = RockMat("GroundRock",  "rock_ground",new Color(0.75f, 0.67f, 0.60f));
        var magma      = MagmaMat();
        var lavaFlow   = LavaFlowMat();
        var ocean      = OceanMat();
        var wood       = SimpleLit("PlatformWood", new Color(0.23f, 0.17f, 0.12f), 0.25f, 0f);
        var metal      = SimpleLit("PlatformMetal",new Color(0.16f, 0.17f, 0.19f), 0.55f, 0.8f);
        var smokeMat   = ParticleMat("ParticleSmoke", "smoke", false);
        var emberMat   = ParticleMat("ParticleEmber", "ember", true);
        var lampMat    = SimpleLit("LampGlow", new Color(1f, 0.8f, 0.5f), 0.1f, 0f);
        lampMat.EnableKeyword("_EMISSION");
        lampMat.SetColor("_EmissionColor", new Color(1f, 0.65f, 0.3f) * 3f);
        lampMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        // Scene anchors (find works even for inactive objects)
        var volcanoRoot = FindGO("VolcanoRoot");
        var exterior    = FindGO("VolcanoRoot/ExteriorVolcano");
        var cutaway     = FindGO("VolcanoRoot/CutawayVolcano");
        var ground      = FindGO("Ground");
        var systems     = FindGO("SystemsRoot");
        var canvasGo    = FindGO("Canvas");
        var mainCamGo   = FindGO("Main Camera");
        var dirLightGo  = FindGO("Directional Light");
        var volumeGo    = FindGO("Global Volume");
        var viewCtlGo   = FindGO("VolcanoViewController");
        if (volcanoRoot == null || exterior == null || cutaway == null || systems == null ||
            canvasGo == null || mainCamGo == null || dirLightGo == null || volumeGo == null)
        { Debug.LogError("VolcanoSceneBuilder: missing base scene objects. Build the base scene first."); return; }

        // ---------------- Exterior ----------------
        DeleteChild(exterior, "ExteriorPlaceholder");
        DeleteChild(exterior, "VolcanoMountain");
        DeleteChild(exterior, "CraterLava");
        DeleteChild(exterior, "LavaChannels");
        DeleteChild(exterior, "Rocks");
        DeleteChild(exterior, "ObservationPlatform");
        DeleteChild(exterior, "VFXRoot");

        var mountain = NewMeshGO("VolcanoMountain", exterior.transform,
            SaveMesh(BuildVolcanoMesh(8f, 1.3f, 7.4f, 2.3f, 26, 48, 11), "VolcanoMountain"), volcanoRock);

        var lava = NewMeshGO("CraterLava", exterior.transform,
            SaveMesh(BuildDiscMesh(1.05f, 24), "CraterLavaDisc"), lavaFlow);
        lava.transform.localPosition = new Vector3(0, 5.55f, 0);

        var channelsParent = new GameObject("LavaChannels");
        channelsParent.transform.SetParent(exterior.transform, false);
        float[] chanAngles = { 0.5f, 2.4f, 4.2f };
        for (int i = 0; i < chanAngles.Length; i++)
        {
            var ch = NewMeshGO($"LavaChannel_{i + 1}", channelsParent.transform,
                SaveMesh(BuildChannelMesh(chanAngles[i], 8f, 1.3f, 7.4f, 11 + i * 5), $"LavaChannel_{i + 1}"), lavaFlow);
        }

        var rocks = new GameObject("Rocks");
        rocks.transform.SetParent(exterior.transform, false);
        for (int i = 0; i < 8; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2);
            float dist = Mathf.Lerp(9.2f, 13f, (float)rng.NextDouble());
            float s = Mathf.Lerp(0.4f, 1.15f, (float)rng.NextDouble());
            var rock = NewMeshGO($"Rock_{i + 1}", rocks.transform,
                SaveMesh(BuildRockMesh(100 + i), $"Rock_{i + 1}"), volcanoRock);
            rock.transform.localPosition = new Vector3(Mathf.Cos(a) * dist, 0.1f * s, Mathf.Sin(a) * dist);
            rock.transform.localScale = Vector3.one * s;
            rock.transform.localRotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360f, 0);
        }

        BuildObservationPlatform(exterior.transform, wood, metal, lampMat);

        // VFX
        var vfxRoot = new GameObject("VFXRoot");
        vfxRoot.transform.SetParent(exterior.transform, false);
        vfxRoot.transform.localPosition = new Vector3(0, 7.5f, 0);
        var smoke = MakeSmoke(vfxRoot.transform, "Smoke", smokeMat,
            rate: 14f, lifetime: 4.5f, speed: 0.7f, size: 1.9f, coneAngle: 10f,
            tint: new Color(0.62f, 0.60f, 0.59f), maxP: 160);
        var ash = MakeSmoke(vfxRoot.transform, "Ash", smokeMat,
            rate: 5f, lifetime: 5f, speed: 0.35f, size: 0.09f, coneAngle: 16f,
            tint: new Color(0.16f, 0.15f, 0.15f), maxP: 80);
        var eruption = MakeEruption(vfxRoot.transform, smokeMat, emberMat);
        var lightGo = new GameObject("MagmaLight");
        lightGo.transform.SetParent(vfxRoot.transform, false);
        lightGo.transform.localPosition = new Vector3(0, -1.4f, 0);
        var magmaLight = lightGo.AddComponent<Light>();
        magmaLight.type = LightType.Point;
        magmaLight.color = new Color(1f, 0.45f, 0.12f);
        magmaLight.range = 8f;
        magmaLight.intensity = 2.4f;
        magmaLight.shadows = LightShadows.None;

        // Audio on state-toggled objects
        var rumbleClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/rumble_loop.wav");
        var eruptionClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/eruption.wav");
        var windClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/wind_loop.wav");
        AddAudio(smoke, rumbleClip, 0.6f, true, 25f);
        AddAudio(eruption, eruptionClip, 0.9f, true, 40f);
        var windGo = FindGO("SystemsRoot/WindAmbient");
        if (windGo == null)
        {
            windGo = new GameObject("WindAmbient");
            windGo.transform.SetParent(systems.transform, false);
            AddAudio(windGo, windClip, 0.35f, true, 0f);
        }

        // Ground + ocean
        if (ground != null)
        {
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(3f, 1f, 3f);
            var r = ground.GetComponent<Renderer>(); if (r != null) r.sharedMaterial = groundMat;
        }
        var oldOcean = FindGO("Ocean"); if (oldOcean != null) Object.DestroyImmediate(oldOcean);
        var oceanGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
        oceanGo.name = "Ocean";
        oceanGo.transform.position = new Vector3(0, -0.35f, 0);
        oceanGo.transform.localScale = new Vector3(40f, 1f, 40f);
        oceanGo.GetComponent<Renderer>().sharedMaterial = ocean;

        // ---------------- Cutaway ----------------
        AssignRenderer(cutaway, "GeologicalLayer_01_Lower", rockLower);
        AssignRenderer(cutaway, "GeologicalLayer_02_Middle", rockMiddle);
        AssignRenderer(cutaway, "GeologicalLayer_03_Upper", rockUpper);
        AssignRenderer(cutaway, "MagmaChamber", magma);
        AssignRenderer(cutaway, "MainConduit", magma);
        DeleteChild(cutaway, "CutawayPlaceholder");
        DeleteChild(cutaway, "CutawaySummit");
        DeleteChild(cutaway, "CutawayBase");
        DeleteChild(cutaway, "CutawayBackPlate");

        var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
        back.name = "CutawayBackPlate";
        back.transform.SetParent(cutaway.transform, false);
        back.transform.localPosition = new Vector3(0, 2.6f, 1.65f);
        back.transform.localScale = new Vector3(5.6f, 6.4f, 0.25f);
        back.GetComponent<Renderer>().sharedMaterial = SimpleLit("CutawayDark", new Color(0.10f, 0.10f, 0.12f), 0.08f, 0f);

        var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseSlab.name = "CutawayBase";
        baseSlab.transform.SetParent(cutaway.transform, false);
        baseSlab.transform.localPosition = new Vector3(0, -0.3f, 1f);
        baseSlab.transform.localScale = new Vector3(5.8f, 0.6f, 2.4f);
        baseSlab.GetComponent<Renderer>().sharedMaterial = back.GetComponent<Renderer>().sharedMaterial;

        var summit = NewMeshGO("CutawaySummit", cutaway.transform,
            SaveMesh(BuildVolcanoMesh(2.2f, 0.5f, 1.7f, 0.65f, 12, 24, 77), "CutawaySummit"), volcanoRock);
        summit.transform.localPosition = new Vector3(0, 4.45f, 1f);
        var summitLava = NewMeshGO("SummitLava", summit.transform,
            SaveMesh(BuildDiscMesh(0.32f, 16), "SummitLavaDisc"), lavaFlow);
        summitLava.transform.localPosition = new Vector3(0, 1.12f, 0);
        var cutSmoke = MakeSmoke(summit.transform, "SummitSmoke", smokeMat,
            rate: 4f, lifetime: 2.6f, speed: 0.35f, size: 0.42f, coneAngle: 10f,
            tint: new Color(0.55f, 0.54f, 0.53f), maxP: 50);
        cutSmoke.transform.localPosition = new Vector3(0, 1.55f, 0);

        DeleteChild(cutaway, "CutawayLight");
        var cutLightGo = new GameObject("CutawayLight");
        cutLightGo.transform.SetParent(cutaway.transform, false);
        cutLightGo.transform.localPosition = new Vector3(0, 3.2f, -2.5f);
        var cutLight = cutLightGo.AddComponent<Light>();
        cutLight.type = LightType.Point;
        cutLight.color = new Color(1f, 0.85f, 0.7f);
        cutLight.intensity = 2.2f;
        cutLight.range = 12f;
        cutLight.shadows = LightShadows.None;

        // ---------------- Cameras ----------------
        mainCamGo.transform.position = new Vector3(0, 7.5f, -17f);
        mainCamGo.transform.rotation = Quaternion.Euler(24f, 0f, 0f);
        var mainCamData = mainCamGo.GetComponent<UniversalAdditionalCameraData>();
        if (mainCamData != null) mainCamData.renderPostProcessing = true;

        var oldPresets = FindGO("CameraPresets"); if (oldPresets != null) Object.DestroyImmediate(oldPresets);
        var presets = new GameObject("CameraPresets");
        var sideCam = MakePresetCamera(presets, "SideCamera", new Vector3(16f, 6f, 0), Quaternion.Euler(20f, -90f, 0));
        var topCam = MakePresetCamera(presets, "TopCamera", new Vector3(0, 18f, 0), Quaternion.Euler(90f, 0f, 0));

        // ---------------- Player ----------------
        var oldPlayer = FindGO("PlayerRoot"); if (oldPlayer != null) Object.DestroyImmediate(oldPlayer);
        var player = new GameObject("PlayerRoot");
        player.transform.position = new Vector3(0, 1f, -10f);
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.center = new Vector3(0, 0.9f, 0); cc.radius = 0.35f;
        var fpCamGo = new GameObject("FirstPersonCamera");
        fpCamGo.transform.SetParent(player.transform, false);
        fpCamGo.transform.localPosition = new Vector3(0, 1.6f, 0);
        fpCamGo.AddComponent<Camera>();
        fpCamGo.AddComponent<AudioListener>();
        var pc = player.AddComponent<PlayerController>();
        SetField(pc, "viewCamera", fpCamGo.GetComponent<Camera>());
        player.SetActive(false);

        // ---------------- Systems wiring ----------------
        var layer1 = cutaway.transform.Find("GeologicalLayer_01_Lower");
        var layer2 = cutaway.transform.Find("GeologicalLayer_02_Middle");
        var layer3 = cutaway.transform.Find("GeologicalLayer_03_Upper");

        var glc = systems.GetComponent<GeologicalLayerController>() ?? systems.AddComponent<GeologicalLayerController>();
        SetField(glc, "geologicalLayers", new Transform[] { layer1, layer2, layer3 });
        SetField(glc, "separationDistance", 1.0f);
        SetField(glc, "movementSpeed", 6f);

        var ti = systems.GetComponent<TransformInspector>() ?? systems.AddComponent<TransformInspector>();
        SetField(ti, "target", (Transform)layer2);

        var vsc = systems.GetComponent<VolcanoStateController>() ?? systems.AddComponent<VolcanoStateController>();
        SetField(vsc, "smoke", smoke);
        SetField(vsc, "eruptionParticles", eruption);
        SetField(vsc, "lavaObjects", channelsParent);
        SetField(vsc, "magmaLight", magmaLight);

        var cvc = systems.GetComponent<CameraViewController>() ?? systems.AddComponent<CameraViewController>();
        SetField(cvc, "cameras", new Camera[] { mainCamGo.GetComponent<Camera>(), sideCam, topCam });
        SetField(cvc, "playerRoot", player);

        var vvc = viewCtlGo.GetComponent<VolcanoViewController>() ?? viewCtlGo.AddComponent<VolcanoViewController>();
        SetField(vvc, "exteriorVolcano", exterior);
        SetField(vvc, "cutawayVolcano", cutaway);

        // ---------------- Lighting / atmosphere ----------------
        var sun = dirLightGo.GetComponent<Light>();
        sun.color = new Color(1f, 0.74f, 0.52f);
        sun.intensity = 2.1f;
        dirLightGo.transform.rotation = Quaternion.Euler(26f, -8f, 0f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.7f;
        RenderSettings.sun = sun;

        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.05f);
        sky.SetFloat("_SunSizeConvergence", 4.2f);
        sky.SetFloat("_AtmosphereThickness", 0.9f);
        sky.SetColor("_SkyTint", new Color(0.42f, 0.47f, 0.58f));
        sky.SetColor("_GroundColor", new Color(0.18f, 0.16f, 0.15f));
        sky.SetFloat("_Exposure", 1.4f);
        SaveAsset(sky, $"{Root}/Materials/DuskSkybox.mat");
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.36f, 0.43f, 0.60f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.43f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.22f, 0.19f, 0.17f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 30f;
        RenderSettings.fogEndDistance = 95f;
        RenderSettings.fogColor = new Color(0.17f, 0.20f, 0.27f);

        // ---------------- Post-processing volume ----------------
        var volume = volumeGo.GetComponent<Volume>();
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{Root}/Settings/VolcanoVolumeProfile.asset");
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            SaveAsset(profile, $"{Root}/Settings/VolcanoVolumeProfile.asset");
        }
        var bloom = GetOrAdd<Bloom>(profile);
        bloom.active = true;
        bloom.intensity.overrideState = true; bloom.intensity.value = 0.35f;
        bloom.threshold.overrideState = true; bloom.threshold.value = 1.0f;
        bloom.scatter.overrideState = true; bloom.scatter.value = 0.65f;
        var tone = GetOrAdd<Tonemapping>(profile);
        tone.active = true;
        tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;
        var vig = GetOrAdd<Vignette>(profile);
        vig.active = true;
        vig.intensity.overrideState = true; vig.intensity.value = 0.22f;
        var ca = GetOrAdd<ColorAdjustments>(profile);
        ca.active = true;
        ca.postExposure.overrideState = true; ca.postExposure.value = 0.15f;
        ca.colorFilter.overrideState = true; ca.colorFilter.value = new Color(1f, 0.97f, 0.94f);
        ca.saturation.overrideState = true; ca.saturation.value = 6f;
        volume.isGlobal = true;
        volume.sharedProfile = profile;

        // ---------------- UI ----------------
        BuildUI(canvasGo, systems, viewCtlGo, glc, ti, vsc);

        // Edit-mode starting state: exterior visible
        exterior.SetActive(true);
        cutaway.SetActive(false);

        // Save
        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("VolcanoSceneBuilder: BUILD COMPLETE");
    }

    // ===================== mesh generators =====================

    static float SurfaceRadius(float y, float theta, float baseR, float rimR, float H, int seed)
    {
        float t = Mathf.Clamp01(y / H);
        float n1 = Mathf.PerlinNoise(Mathf.Cos(theta) * 1.4f + seed, Mathf.Sin(theta) * 1.4f + y * 0.35f) - 0.5f;
        float n2 = Mathf.PerlinNoise(Mathf.Cos(theta) * 3.1f + seed * 2, Mathf.Sin(theta) * 3.1f + y * 0.9f) - 0.5f;
        float gully = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(theta * 6.5f + n2 * 4f)), 8f) * 0.16f;
        float amp = Mathf.Lerp(0.16f, 0.05f, t); // more rugged low, smoother rim
        float r2 = (baseR - rimR) * Mathf.Pow(1f - t, 1.75f) + rimR;
        return r2 * (1f + (n1 * 1.4f + n2 * 0.6f) * amp * 2f - gully * (1f - t * 0.5f));
    }

    static Mesh BuildVolcanoMesh(float baseR, float rimR, float H, float craterDepth, int rings, int segs, int seed)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        int totalRings = rings + 4; // 4 crater rings
        for (int i = 0; i <= totalRings; i++)
        {
            for (int s = 0; s < segs; s++)
            {
                float theta = s / (float)segs * Mathf.PI * 2f;
                float y, r;
                if (i <= rings)
                {
                    float t = i / (float)rings;
                    y = H * t;
                    r = SurfaceRadius(y, theta, baseR, rimR, H, seed);
                }
                else
                {
                    float u = (i - rings) / 4f;
                    y = H - craterDepth * Mathf.SmoothStep(0f, 1f, u);
                    r = Mathf.Lerp(SurfaceRadius(H, theta, baseR, rimR, H, seed), rimR * 0.45f, u);
                }
                verts.Add(new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r));
                uvs.Add(new Vector2(theta / (Mathf.PI * 2f) * 6f, y / H * 3f));
            }
        }
        int baseCenter = verts.Count;
        verts.Add(new Vector3(0, 0, 0)); uvs.Add(new Vector2(0.5f, 0));

        for (int i = 0; i < totalRings; i++)
            for (int s = 0; s < segs; s++)
            {
                int a = i * segs + s;
                int b = i * segs + (s + 1) % segs;
                int c = (i + 1) * segs + s;
                int d = (i + 1) * segs + (s + 1) % segs;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        for (int s = 0; s < segs; s++)
            tris.AddRange(new[] { baseCenter, (s + 1) % segs, s });

        return FlatShade(verts, uvs, tris);
    }

    static Mesh BuildDiscMesh(float radius, int segs)
    {
        var verts = new List<Vector3> { Vector3.zero };
        var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
        for (int s = 0; s < segs; s++)
        {
            float theta = s / (float)segs * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(theta) * radius, 0, Mathf.Sin(theta) * radius));
            uvs.Add(new Vector2(0.5f + Mathf.Cos(theta) * 0.5f, 0.5f + Mathf.Sin(theta) * 0.5f));
        }
        var tris = new List<int>();
        for (int s = 0; s < segs; s++) tris.AddRange(new[] { 0, s + 1, (s + 1) % segs + 1 });
        var m = new Mesh { vertices = verts.ToArray(), uv = uvs.ToArray(), triangles = tris.ToArray() };
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh BuildChannelMesh(float angle0, float baseR, float rimR, float H, int seed)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float phase = seed * 1.37f;
        int steps = 18;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;               // 0 top, 1 bottom
            float y = Mathf.Lerp(H - 0.35f, 0.7f, t);
            float theta = angle0 + 0.28f * Mathf.Sin(y * 0.9f + phase) * t;
            float width = Mathf.Lerp(0.28f, 0.7f, t);
            float r = SurfaceRadius(y, theta, baseR, rimR, H, 11) + 0.07f;
            Vector3 center = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
            Vector3 tangent = new Vector3(-Mathf.Sin(theta), 0, Mathf.Cos(theta));
            verts.Add(center - tangent * width * 0.5f);
            verts.Add(center + tangent * width * 0.5f);
            uvs.Add(new Vector2(0, t * 3f));
            uvs.Add(new Vector2(1, t * 3f));
            if (i > 0)
            {
                int b = i * 2;
                tris.AddRange(new[] { b - 2, b, b - 1, b - 1, b, b + 1 });
                tris.AddRange(new[] { b - 2, b - 1, b, b - 1, b + 1, b }); // double-sided
            }
        }
        var m = new Mesh { vertices = verts.ToArray(), uv = uvs.ToArray(), triangles = tris.ToArray() };
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh BuildRockMesh(int seed)
    {
        // Icosahedron, subdivided once, radial noise, flat shading
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var raw = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        for (int i = 0; i < raw.Count; i++) raw[i] = raw[i].normalized;
        var faces = new List<int[]>
        {
            new[]{0,11,5},new[]{0,5,1},new[]{0,1,7},new[]{0,7,10},new[]{0,10,11},
            new[]{1,5,9},new[]{5,11,4},new[]{11,10,2},new[]{10,7,6},new[]{7,1,8},
            new[]{3,9,4},new[]{3,4,2},new[]{3,2,6},new[]{3,6,8},new[]{3,8,9},
            new[]{4,9,5},new[]{2,4,11},new[]{6,2,10},new[]{8,6,7},new[]{9,8,1}
        };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        foreach (var f in faces)
        {
            Vector3 a = raw[f[0]], b = raw[f[1]], c = raw[f[2]];
            Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            int i0 = AddIcoVert(verts, uvs, a, seed); int i1 = AddIcoVert(verts, uvs, ab, seed); int i2 = AddIcoVert(verts, uvs, ca, seed);
            int i3 = AddIcoVert(verts, uvs, b, seed); int i4 = AddIcoVert(verts, uvs, bc, seed);
            int i5 = AddIcoVert(verts, uvs, c, seed);
            tris.AddRange(new[] { i0, i1, i2, i1, i3, i4, i2, i4, i5, i1, i4, i2 });
        }
        return FlatShade(verts, uvs, tris);
    }

    static int AddIcoVert(List<Vector3> verts, List<Vector2> uvs, Vector3 v, int seed)
    {
        float n = Mathf.PerlinNoise(v.x * 1.6f + seed, v.z * 1.6f + v.y - seed) - 0.5f;
        verts.Add(v * (0.75f + n * 0.5f));
        uvs.Add(new Vector2(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f));
        return verts.Count - 1;
    }

    static Mesh FlatShade(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var fv = new List<Vector3>(tris.Count);
        var fu = new List<Vector2>(tris.Count);
        var fn = new List<Vector3>(tris.Count);
        for (int i = 0; i < tris.Count; i += 3)
        {
            Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            for (int k = 0; k < 3; k++)
            {
                fv.Add(verts[tris[i + k]]);
                fu.Add(uvs[tris[i + k]]);
                fn.Add(n);
            }
        }
        var indices = new int[fv.Count];
        for (int i = 0; i < indices.Length; i++) indices[i] = i;
        var m = new Mesh
        {
            vertices = fv.ToArray(),
            uv = fu.ToArray(),
            normals = fn.ToArray(),
            triangles = indices
        };
        m.RecalculateBounds();
        return m;
    }

    // ===================== particles =====================

    static GameObject MakeSmoke(Transform parent, string name, Material mat, float rate,
        float lifetime, float speed, float size, float coneAngle, Color tint, int maxP)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 5f; main.loop = true;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.8f, size * 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(tint);
        main.maxParticles = maxP;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.35f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.12f;
        noise.scrollSpeed = 0.25f;
        noise.quality = ParticleSystemNoiseQuality.Medium;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;
        return go;
    }

    static GameObject MakeEruption(Transform parent, Material smokeMat, Material emberMat)
    {
        var go = new GameObject("EruptionParticles");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 4f; main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.62f, 0.15f), new Color(1f, 0.35f, 0.05f));
        main.gravityModifier = 0.55f;
        main.maxParticles = 250;
        var emission = ps.emission;
        emission.rateOverTime = 40f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.5f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f), new GradientColorKey(new Color(0.9f, 0.15f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = emberMat;

        // Dense dark plume child
        var plume = MakeSmoke(go.transform, "Plume", smokeMat,
            rate: 30f, lifetime: 4.2f, speed: 4.4f, size: 4.2f, coneAngle: 20f,
            tint: new Color(0.32f, 0.22f, 0.17f), maxP: 250);
        return go;
    }

    // ===================== platform =====================

    static void BuildObservationPlatform(Transform parent, Material wood, Material metal, Material lampMat)
    {
        var root = new GameObject("ObservationPlatform");
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(-8f, 0f, -6.5f);
        root.transform.localRotation = Quaternion.Euler(0, 25f, 0);

        Box(root.transform, "Deck", new Vector3(0, 1.2f, 0), new Vector3(4f, 0.18f, 4f), wood);
        // posts
        foreach (var p in new[] { new Vector3(-1.8f, 0.6f, -1.8f), new Vector3(1.8f, 0.6f, -1.8f),
                                  new Vector3(-1.8f, 0.6f, 1.8f), new Vector3(1.8f, 0.6f, 1.8f) })
            Box(root.transform, "Post", p, new Vector3(0.18f, 1.2f, 0.18f), metal);
        // railings: top + mid on all sides except stair opening on -z
        RailSide(root.transform, new Vector3(0, 0, 1.9f), 0f, metal);
        RailSide(root.transform, new Vector3(-1.9f, 0, 0), 90f, metal);
        RailSide(root.transform, new Vector3(1.9f, 0, 0), 90f, metal);
        // stairs descending -z
        for (int i = 0; i < 6; i++)
            Box(root.transform, $"Step_{i + 1}",
                new Vector3(0, 1.1f - i * 0.2f, -2.15f - i * 0.34f),
                new Vector3(1.5f, 0.1f, 0.36f), wood);
        // lamp + light
        Box(root.transform, "Lamp", new Vector3(1.7f, 2.6f, 1.7f), new Vector3(0.16f, 0.22f, 0.16f), lampMat);
        var lampPost = Box(root.transform, "LampPost", new Vector3(1.7f, 1.9f, 1.7f), new Vector3(0.07f, 1.3f, 0.07f), metal);
        var lgo = new GameObject("LampLight");
        lgo.transform.SetParent(root.transform, false);
        lgo.transform.localPosition = new Vector3(1.7f, 2.55f, 1.7f);
        var l = lgo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.75f, 0.45f);
        l.intensity = 1.4f;
        l.range = 6f;
        l.shadows = LightShadows.None;
    }

    static void RailSide(Transform parent, Vector3 center, float yRot, Material metal)
    {
        foreach (float h in new[] { 0.75f, 1.15f })
        {
            var rail = Box(parent, "Rail", center + new Vector3(0, h + 0.6f, 0), new Vector3(3.8f, 0.05f, 0.05f), metal);
            rail.transform.localRotation = Quaternion.Euler(0, yRot, 0);
            rail.transform.localPosition = Quaternion.Euler(0, yRot, 0) * center + new Vector3(0, h + 0.6f, 0);
        }
        for (int i = 0; i < 5; i++)
        {
            float off = Mathf.Lerp(-1.8f, 1.8f, i / 4f);
            var p = Box(parent, "RailPost", Vector3.zero, new Vector3(0.05f, 1.2f, 0.05f), metal);
            p.transform.localRotation = Quaternion.Euler(0, yRot, 0);
            p.transform.localPosition = Quaternion.Euler(0, yRot, 0) * (center + new Vector3(off, 0, 0)) + new Vector3(0, 1.2f, 0);
        }
    }

    static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    // ===================== UI =====================

    static void BuildUI(GameObject canvasGo, GameObject systems, GameObject viewCtlGo,
        GeologicalLayerController glc, TransformInspector ti, VolcanoStateController vsc)
    {
        DeleteChild(canvasGo, "ControlPanel");
        DeleteChild(canvasGo, "ControlsHint");

        // Restyle magma slider
        var fill = FindGO("Canvas/MagmaLevelSlider/Fill Area/Fill");
        if (fill != null) { var img = fill.GetComponent<Image>(); if (img != null) img.color = new Color(1f, 0.5f, 0.12f); }

        var round = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Textures/ui_round.png");

        var panel = new GameObject("ControlPanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasGo.transform, false);
        var prt = (RectTransform)panel.transform;
        prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
        prt.pivot = new Vector2(1f, 0.5f);
        prt.anchoredPosition = new Vector2(-18f, 0f);
        prt.sizeDelta = new Vector2(230f, 400f);
        var pimg = panel.GetComponent<Image>();
        if (round != null) { pimg.sprite = round; pimg.type = Image.Type.Sliced; }
        pimg.color = new Color(0.08f, 0.08f, 0.10f, 0.85f);

        var title = new GameObject("PanelTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
        title.transform.SetParent(panel.transform, false);
        var trt = (RectTransform)title.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0, -12f);
        trt.sizeDelta = new Vector2(200f, 30f);
        var tmp = title.GetComponent<TextMeshProUGUI>();
        tmp.text = "VOLCANO CONTROLS";
        tmp.fontSize = 15f; tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.75f, 0.45f);

        float y = -52f;
        MakeButton(panel.transform, round, "Toggle Cutaway (C)", ref y, viewCtlGo, "VolcanoViewController", "ToggleView");
        MakeButton(panel.transform, round, "Separate Layers (E)", ref y, systems, "GeologicalLayerController", "ToggleSeparation");
        MakeButton(panel.transform, round, "Reset Layers (R)", ref y, systems, "GeologicalLayerController", "ResetLayers");
        MakeButton(panel.transform, round, "Reset Object", ref y, systems, "TransformInspector", "ResetTransform");
        MakeButton(panel.transform, round, "Dormant (5)", ref y, systems, "VolcanoStateController", "SetDormant");
        MakeButton(panel.transform, round, "Active (6)", ref y, systems, "VolcanoStateController", "SetActive");
        MakeButton(panel.transform, round, "Erupting (7)", ref y, systems, "VolcanoStateController", "SetErupting");

        var hint = new GameObject("ControlsHint", typeof(RectTransform), typeof(TextMeshProUGUI));
        hint.transform.SetParent(canvasGo.transform, false);
        var hrt = (RectTransform)hint.transform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 0f);
        hrt.pivot = new Vector2(0f, 0f);
        hrt.anchoredPosition = new Vector2(14f, 12f);
        hrt.sizeDelta = new Vector2(460f, 120f);
        var htmp = hint.GetComponent<TextMeshProUGUI>();
        htmp.text = "C view  ·  ↑/↓ magma  ·  E/R layers  ·  1-4 cameras\nB/V move  ·  N/M rotate  ·  Z/X scale  ·  5/6/7 state";
        htmp.fontSize = 14f;
        htmp.color = new Color(1f, 1f, 1f, 0.75f);
    }

    static void MakeButton(Transform parent, Sprite round, string label, ref float y,
        GameObject target, string componentName, string method)
    {
        var go = new GameObject($"Btn_{label.Split(' ')[0]}", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, y);
        rt.sizeDelta = new Vector2(198f, 38f);
        y -= 48f;
        var img = go.GetComponent<Image>();
        if (round != null) { img.sprite = round; img.type = Image.Type.Sliced; }
        img.color = new Color(0.20f, 0.21f, 0.25f, 1f);
        var btn = go.GetComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.9f, 0.5f, 0.2f);
        colors.pressedColor = new Color(1f, 0.6f, 0.25f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 15f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;

        var comp = target.GetComponent(componentName);
        if (comp == null) { Debug.LogWarning($"MakeButton: {componentName} missing on {target.name}"); return; }
        var mi = comp.GetType().GetMethod(method);
        var action = (UnityAction)System.Delegate.CreateDelegate(typeof(UnityAction), comp, mi);
        UnityEventTools.AddPersistentListener(btn.onClick, action);
    }

    // ===================== materials =====================

    static Material RockMat(string name, string tex, Color tint)
    {
        var mat = LoadOrCreateMat(name);
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{tex}.png"));
        mat.SetColor("_BaseColor", tint);
        mat.SetFloat("_Smoothness", 0.12f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material SimpleLit(string name, Color color, float smooth, float metallic)
    {
        var mat = LoadOrCreateMat(name);
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smooth);
        mat.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material MagmaMat()
    {
        var mat = LoadOrCreateMat("Magma");
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/lava.png");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f));
        mat.SetFloat("_Smoothness", 0.25f);
        mat.EnableKeyword("_EMISSION");
        mat.SetTexture("_EmissionMap", tex);
        mat.SetColor("_EmissionColor", new Color(1f, 0.42f, 0.08f) * 2.2f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material LavaFlowMat()
    {
        var mat = LoadOrCreateMat("LavaFlow");
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/lava.png");
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.3f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_EMISSION");
        mat.SetTexture("_EmissionMap", tex);
        mat.SetColor("_EmissionColor", new Color(1f, 0.5f, 0.12f) * 3f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material OceanMat()
    {
        var mat = LoadOrCreateMat("Ocean");
        mat.shader = Shader.Find("Universal Render Pipeline/Lit");
        mat.SetColor("_BaseColor", new Color(0.09f, 0.14f, 0.19f));
        mat.SetFloat("_Smoothness", 0.85f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material ParticleMat(string name, string tex, bool additive)
    {
        var mat = LoadOrCreateMat(name);
        mat.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{tex}.png"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 1f : 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_ZWrite", 0f);
        // Explicit blend state — the shader reads these floats directly:
        // Alpha: SrcAlpha / OneMinusSrcAlpha.  Additive: SrcAlpha / One.
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material LoadOrCreateMat(string name)
    {
        var path = $"{Root}/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    // ===================== helpers =====================

    static GameObject FindGO(string path)
    {
        // GameObject.Find misses inactive objects; walk the scene roots instead.
        var scene = SceneManager.GetActiveScene();
        foreach (var rootObj in scene.GetRootGameObjects())
        {
            if (rootObj.name == path) return rootObj;
            if (path.StartsWith(rootObj.name + "/"))
            {
                var t = rootObj.transform.Find(path.Substring(rootObj.name.Length + 1));
                if (t != null) return t.gameObject;
            }
        }
        return null;
    }

    static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
    {
        return profile.TryGet<T>(out var existing) ? existing : profile.Add<T>(true);
    }

    static void EnsureFolders()
    {
        foreach (var f in new[] { "Textures", "Settings", "Meshes" })
            if (!AssetDatabase.IsValidFolder($"{Root}/{f}"))
                AssetDatabase.CreateFolder(Root, f);
    }

    static void FixTextureImporters()
    {
        var ui = AssetImporter.GetAtPath($"{Root}/Textures/ui_round.png") as TextureImporter;
        if (ui != null && ui.textureType != TextureImporterType.Sprite)
        {
            ui.textureType = TextureImporterType.Sprite;
            ui.spriteImportMode = SpriteImportMode.Single;
            ui.spriteBorder = new Vector4(16, 16, 16, 16);
            ui.SaveAndReimport();
        }
        foreach (var t in new[] { "rock_dark", "rock_red", "rock_tan", "rock_ground", "lava" })
        {
            var imp = AssetImporter.GetAtPath($"{Root}/Textures/{t}.png") as TextureImporter;
            if (imp != null && imp.wrapMode != TextureWrapMode.Repeat)
            { imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
        }
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        mesh.name = name;
        var path = $"{Root}/Meshes/{name}.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static void SaveAsset(Object obj, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Object>(path);
        if (existing == null) AssetDatabase.CreateAsset(obj, path);
        else EditorUtility.SetDirty(existing);
    }

    static GameObject NewMeshGO(string name, Transform parent, Mesh mesh, Material mat)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static void AssignRenderer(GameObject parent, string childName, Material mat)
    {
        var t = parent.transform.Find(childName);
        if (t == null) { Debug.LogWarning($"AssignRenderer: {childName} not found"); return; }
        var r = t.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
    }

    static void DeleteChild(GameObject parent, string childName)
    {
        var t = parent.transform.Find(childName);
        if (t != null) Object.DestroyImmediate(t.gameObject);
    }

    static Camera MakePresetCamera(GameObject parent, string name, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        var cam = go.AddComponent<Camera>();
        cam.tag = "Untagged";
        go.SetActive(false);
        return cam;
    }

    static void AddAudio(GameObject go, AudioClip clip, float vol, bool loop, float maxDist)
    {
        if (clip == null) return;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = loop;
        src.playOnAwake = true;
        src.volume = vol;
        if (maxDist > 0f)
        {
            src.spatialBlend = 1f;
            src.maxDistance = maxDist;
            src.rolloffMode = AudioRolloffMode.Linear;
        }
    }

    static void SetField(object target, string fieldName, object value)
    {
        var so = new SerializedObject((Object)target);
        var prop = so.FindProperty(fieldName);
        if (prop == null) { Debug.LogWarning($"SetField: {fieldName} not found on {target}"); return; }
        switch (value)
        {
            case float f: prop.floatValue = f; break;
            case int i: prop.intValue = i; break;
            case bool b: prop.boolValue = b; break;
            case Transform[] arr:
                prop.arraySize = arr.Length;
                for (int i = 0; i < arr.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                break;
            case Camera[] cams:
                prop.arraySize = cams.Length;
                for (int i = 0; i < cams.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = cams[i];
                break;
            case Object o: prop.objectReferenceValue = o; break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
