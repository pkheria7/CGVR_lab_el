# VolcanoScope: 5-Minute Demo Script

Before you start, run **Tools ▸ VolcanoScope ▸ Build Scene** once and press **Play**. Leave Quality on **Medium** (on the M1) and Intensity on **Medium**. Dismiss the help overlay. F1 brings it back.

| Time | Do | Say |
|---|---|---|
| **0:00 Cold open** | Press **1** (Overview). Slowly right-drag to orbit. | "This is VolcanoScope. The stratovolcano and the town south of it are 100% procedural: the cone is a surface of revolution, and the town, roads, river and trees all come from one seeded layout. Nothing was downloaded." |
| **0:30 Cutaway reveal** | Click **Cutaway**. The camera eases to the side view over 1 s and the clip plane sweeps in. | "A world-space clip plane discards everything in front of it. The back faces are shaded as a capped geological cross-section: we cast a ray from the camera through each back-face pixel onto the plane to colour the real cut surface. There's the magma chamber at −80 m and the curved conduit. Magma rises while the precursor phase runs." Click **Exterior**. |
| **1:15 Run S1 at 2×** | Select **S1**, then **2×**, then **Start**. Press **3** (Town) after the tremor toast. | "Phase one is the precursor: tremors, steam, magma rising. At T = 30 s the eruption begins: ash, then lava down the south flank. S1 has no early warning, so the alarm only goes out at T = 90 s." Point at the routes: "Green chevrons are the A* routes. The struck-out grey link is the east bridge, which is closed in S1." |
| **2:15 Hazards and damage** | Press **1**. Wait for the pyroclastic flow (T ≈ 130 s). | "The pyroclastic current advances in a 50° sector at 14 m/s. People still inside it turn red: stranded. Buildings crack, tilt, then collapse into rubble with a dust burst. Every state comes from ΔD = I·E·V·(1−R)·k·dt." |
| **2:45 Run All (fast)** | Click **Run All Scenarios (fast)**. | "All three scenarios run headless with identical seed, town, residents and intensity. That takes about 300 ms." |
| **3:00 Comparison drawer** | The drawer opens automatically. Read the **explain line**. | "S1 evacuates 2 of 50, S2 evacuates 34, and S3 evacuates all 50 by T ≈ 222 s. Collapses go from 6 to 1. The sentence underneath is generated from these numbers, and none of it is scripted." |
| **3:40 Inspect a collapse** | Close the drawer (C). Click a collapsed house in the east of Zone A. | "The inspector shows the per-hazard damage. Pyroclastic is about 0.9 here. You can also see resistance, roof strength and ash load. The outline is an inverted-hull shader." |
| **4:15 Quality High (RTX)** | On the RTX machine: Quality **High**. Press **F3**. | "High raises particle budgets 1.5×, uses 4 shadow cascades and a longer shadow distance, adds HQ bloom and 4× MSAA. The F3 readout shows FPS, draw calls and particle counts." |
| **4:45 Close** | Press **H** for a clean shot. | "One deterministic model, three preparedness strategies, and the graphics are there to explain the risk." |

## Likely viva questions

**Q: Why not NavMesh agents?**
NavMesh local avoidance isn't deterministic across runs, so S1/S2/S3 wouldn't be a fair comparison. We use a fixed waypoint graph with deterministic A* (insertion-order tie-break) and kinematic movement inside the sim core.

**Q: How is the simulation deterministic?**
It is pure C# with `System.Random(seed)`, a fixed 0.1 s step and integer step counting (time = step × 0.1). Tremors use their own RNG stream, so changing intensity doesn't shift any other random draws. A unit test compares full state fingerprints from two runs.

**Q: How does the cutaway cap work?**
Shaders with the global `_VS_CUTAWAY` keyword `discard` where `dot(n, p) + w > 0`. The meshes are closed solids rendered with `Cull Off`. Through the cut you see back faces (`SV_IsFrontFace` is false), and those are shaded with a strata colour. We reconstruct the point on the cut plane by intersecting the camera ray with the plane.

**Q: Where's the HDR/bloom?**
Lava, embers and window glow output values above 1.0 (HDR). The URP volume has Bloom (threshold 1.0) and ACES tonemapping, so only the emissive parts glow.

**Q: How do the residents render cheaply?**
`Graphics.RenderMeshInstanced` with one batch per status colour (5 draws for 50 people). Positions are interpolated between sim steps using the clock's accumulator fraction.

**Q: How were the damage constants chosen?**
Tuned so that at Medium, S1 ends with about 38% of buildings damaged or worse, including several Zone A collapses, and S3 has clearly fewer collapses. A unit test enforces those targets. Pyroclastic has the highest severity constant k, then lava, tremor and ash.

**Q: Why does S1 evacuate so few people?**
The warning comes at T = 90 s, the reaction delay is 15–30 s and walking speed is 2.0 m/s. By the time people move, there are only about 120 s left for routes of 300–700 m. That result emerges from the model; nothing is hard-coded.

**Q: How do you keep per-frame allocations at zero?**
The lava ribbon reuses its vertex arrays, particles are emitted with `EmitParams`, debris is pooled, `MaterialPropertyBlock`s are cached, and the UI text refreshes at 8 Hz instead of every frame.
