# VolcanoScope

**Visualizing Volcanic Hazards. Understanding Disaster Preparedness.**

An interactive 3D simulation, built for a Computer Graphics / VR lab, that shows how a volcanic eruption affects a nearby town, and how early warning and better infrastructure change the outcome. Everything is procedural: there are no downloaded or paid assets, and every shader is hand-written HLSL.

![Eruption](Screenshots/s1_eruption.png)

## Requirements

| | |
|---|---|
| Engine | **Unity 6000.6.8f1** (Unity 6), Universal Render Pipeline 17.6 (Forward+) |
| Packages | Input System, UI Toolkit (built-in), Test Framework 1.4.6 (all in `Packages/manifest.json`) |
| Baseline hardware | MacBook M1, 8 GB (Metal) at Medium quality |
| Also runs on | Windows PC with an RTX GPU (Direct3D 11/12), and High quality is meant for that machine |

Unity uses **Metal** on macOS and **Direct3D** on Windows. To run on OpenGL Core on Windows, pass `-force-glcore` to the Editor or the player.

## Open, build the scene, press Play

1. Open the project folder in Unity Hub (Unity 6000.6.8f1) and wait for the scripts to compile.
2. Menu: **Tools ▸ VolcanoScope ▸ Build Scene**. This (re)generates `Assets/Scenes/MainSimulation.unity` together with every material, mesh, config asset, volume profile and panel setting it needs, and adds the scene to Build Settings. Re-running it is safe because it is idempotent.
3. Press **Play**.

To build headless from a terminal (with Unity closed):

```bash
/Applications/Unity/Hub/Editor/6000.6.8f1/Unity.app/Contents/MacOS/Unity -batchmode -quit -nographics -projectPath . -executeMethod VolcanoScope.EditorTools.VolcanoSceneBuilder.BuildFromCommandLine -logFile -
```

## Controls

| Input | Action |
|---|---|
| Right-drag | Orbit |
| Middle-drag or Shift + right-drag | Pan |
| Scroll wheel | Zoom (the camera never goes underground) |
| **1 / 2 / 3 / 4** | Camera presets: Overview / Volcano / Town / Cutaway side view (1 s eased transition) |
| **R** | Reset the camera to Overview |
| Left-click | Inspect a building (ID, type, zone, resistance, per-hazard damage, state) or a resident (status, shelter, ETA) |
| **Space** | Start / Pause |
| **C** | Open or close the scenario comparison drawer |
| **H** | Hide or show the whole UI (for clean screenshots) |
| **F1** | Show the help overlay |
| **M** | Mute or unmute sound effects (also the *Sound effects* toggle in the View card) |
| **F3** | Debug readout (FPS, draw calls, SetPass, triangles, particles, sim time) |
| Esc | Close help and clear the selection |

Left dock: scenario S1/S2/S3, Start/Pause/Reset, speed 1×/2×/4×, intensity slider with Decrease/Increase, hazard toggles, Exterior/Cutaway, quality Low/Medium/High, seed, and **Run All Scenarios (fast)**.
Right dock: the live dashboard. Bottom drawer: the comparison charts and a generated explanation line.

## Run the tests

There are 8 EditMode tests in `Assets/Tests/EditMode/`. They cover determinism, the S1/S2/S3 ordering, damage thresholds, hazard toggles, reset, pathfinding, the layout and Run All timing.

* In the Editor: **Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All**
* Headless (with Unity closed):

```bash
/Applications/Unity/Hub/Editor/6000.6.8f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile -
```

## Architecture (one-way data flow)

```
UI (UI Toolkit) ──commands──▶ SimulationManager (MonoBehaviour bridge, fixed 0.1 s clock)
                                     │ steps
                                     ▼
                         SimulationCore (pure C#, assembly VolcanoScope.Sim, no UnityEngine)
                                     │ SimState (read-only for views)
                                     ▼
        Views: Volcano · Magma · Cutaway · Ash · Lava · Pyroclastic · Tremor · Buildings · Residents · Routes · Shelters · Atmosphere
```

* `Assets/Scripts/Sim/`: the deterministic model. It uses `System.Random` with seed 12345 by default and has no `Time.deltaTime` or `UnityEngine.Random`.
* `Assets/Scripts/Config/`: ScriptableObject wrappers (`EruptionProfile`, `ScenarioConfig`, `VulnerabilityTable`). The assets are in `Assets/ScriptableObjects/`.
* `Assets/Editor/VolcanoSceneBuilder.cs`: generates the scene.
* `Assets/Shaders/`: Rock, Ground, Lit (buildings), Lava, RouteLine, Particle, SkyGradient, Outline, plus the shared `VSCommon.hlsl`.
* `Assets/Audio/`: 12 sound effects synthesised by `Tools/AudioGen/generate_sounds.py` (noise, oscillators and filters, no downloaded audio). Regenerate with `uv run Tools/AudioGen/generate_sounds.py`. `Assets/Scripts/Audio/AudioView.cs` plays them from the sim state.
* Results are written to `Application.persistentDataPath/results.json` (on macOS: `~/Library/Application Support/DefaultCompany/VolcanoScope/results.json`).

More documents: [DEMO_GUIDE.md](DEMO_GUIDE.md) (a 5-minute presentation script plus viva Q&A), [CG_CONCEPTS.md](CG_CONCEPTS.md) (a map from each graphics concept to its file), and [PROGRESS.md](PROGRESS.md) (status and how each feature was verified).
