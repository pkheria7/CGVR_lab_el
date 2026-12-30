# VolcanoScope: PROGRESS

**Current phase:** Phase 8 (polish and docs) is done. Every phase from 1 to 8 has been implemented and verified as far as automated tooling allows.
**Last updated:** 2026-11-23

## Environment detected (§3.1)

* Unity **6000.6.8f1** (Unity 6) at `/Applications/Unity/Hub/Editor/6000.6.8f1/`, URP **17.6.0** (Forward+ renderer `PC_Renderer`).
* There is file-system access and a shell (zsh). Batch-mode compile, tests and `-executeMethod` all worked.
* Editor automation: the **Unity Pipeline** package (`com.unity.pipeline`, CLI `unity command …`) drives a running Editor. It was used to recompile, run the builder, enter Play Mode, evaluate C# and capture the Game view.
* .NET 10 SDK: the pure-C# sim compiles outside Unity (scratch harness) for fast tuning.

## Baseline reset (done at the start of this session)

The previous prototype (`Assets/Volcano/**`, `_Recovery`, `TutorialInfo`, `Readme.asset`, `SampleScene`, TextMesh Pro samples and root `Screenshots/`) was removed. It is still in git history (commit `6ae90fd`). `com.unity.probuilder` was removed from the manifest and `com.unity.test-framework@1.4.6` was added. The URP settings assets and `InputSystem_Actions` were kept.

## Verification status

Legend: **VERIFIED (how)** or **UNVERIFIED**.

| Feature | Status |
|---|---|
| Project compiles, 0 errors / 0 warnings | VERIFIED: batch-mode compile log, plus `unity command script recompile_status` (failed=false) |
| 8 EditMode tests (determinism, ordering, thresholds, toggles, reset, pathfinding, layout, Run All < 2 s) | VERIFIED: batch `-runTests` (results.xml 8/8) and in-Editor `test run` 8/8 |
| S1/S2/S3 ordering emerges (Medium, seed 12345): evacuated 2 / 34 / 50, stranded 48 / 16 / 0, damaged-or-worse 10 / 10 / 8, collapsed 6 / 6 / 1, S3 complete at T = 222.5 s | VERIFIED: test output, Run All in Play Mode, comparison drawer screenshot |
| Scene builder (menu + `BuildFromCommandLine`), idempotent, adds the scene to Build Settings | VERIFIED: ran headless (exit 0) and re-ran in the Editor many times with no console errors |
| Terrain, volcano, town (26 buildings: 14 houses, 6 shops, 3 apartments, hospital in Zone B, school, town hall), roads, river, bridges, shelters, trees and streetlights (instanced) | VERIFIED: Play Mode captures (`Screenshots/s2_town.png`) |
| Rock triplanar shader, crater lava, plume/steam/embers | VERIFIED: Play Mode captures |
| Cutaway (clip plane, capped strata, chamber + conduit only in cutaway, 1 s camera move) | VERIFIED: `Screenshots/cutaway.png` |
| Magma rise (fill level + rising particles) | VERIFIED (code path ran without errors; visible in the cutaway capture). The rise animation was not checked frame by frame |
| Ashfall (particles, fog, sun, sky, vignette, ash tint on buildings and ground) | VERIFIED: captures with ash on and off |
| Lava ribbon (progressive, raycast-conformed, leading-edge glow, front light, scorch) | VERIFIED: captures |
| Five secondary flank lava flows (visual only, rim breaches on other sides, they stop on the slopes) | VERIFIED: `Screenshots/flank_flows_top.png`. Sim and tests are unchanged |
| Pyroclastic flow (billows, front ring, heading arrow, reach changes with intensity) | VERIFIED: captures at Medium (600 m) and High (700 m) |
| Tremors (toast, camera shake, building jitter) | Toast VERIFIED (captures). The shake and jitter code ran without errors, but motion can't be seen in stills, so that part is UNVERIFIED visually |
| Building damage visuals (cracks, tilt, roof drop, debris, collapse squash, rubble, dust) | Collapse and rubble VERIFIED (`collapsed_inspect.png`). The intermediate animations are UNVERIFIED visually |
| Residents (instanced, status colours, interpolated movement), routes with chevrons, closed bridge struck out | VERIFIED: captures. Counts match the sim (dashboard values are read from SimState) |
| Sound effects: 12 procedurally synthesised clips (eruption rumble and blast, lava bubbling, tremor, ash wind, pyroclastic roar, building collapse, civil-defence siren, emergency alert tone, crowd footsteps and murmur, shelter-arrival chime, stranded alarm). Positional loops follow the hazards, one-shots fire on sim events, everything pauses with the sim, mute with M or the toggle | VERIFIED (which sources play, their volumes and positions sampled through every phase in Play Mode; spectra checked offline). The actual sound was **UNVERIFIED by ear**: please listen |
| Dashboard, comparison drawer (5 bar groups, overlaid line chart, generated explanation), inspector card, help overlay, F3 debug | VERIFIED: captures |
| Run All Scenarios (fast) + `results.json` | VERIFIED: 337 ms in the Editor, file written to `persistentDataPath` |
| Runtime seed change rebuilds the town | VERIFIED: `SetSeed(777)` in Play Mode, 26 views rebuilt, no errors |
| Quality tiers (Low/Medium/High) | VERIFIED (High applied in Play Mode, runtime URP asset clone). Low was UNVERIFIED visually |
| Mouse orbit, pan and zoom, keyboard hotkeys (1–4, R, H, C, F1, F3, Space), click picking through real input | **UNVERIFIED**: needs a human. Picking logic was verified by calling `Picker.SelectBuilding` |
| Performance on M1 at 1920×1080 Medium (≥ 45 FPS) | Partly verified: **47 FPS in the Editor** during the heaviest phase (Game view ≈1986×1122, 6.8k particles, 479k tris). A standalone player build was not measured |
| Windows / RTX / `-force-glcore` | **UNVERIFIED** (no Windows machine available) |

## Human checklist (about 3 minutes)

1. Open the project, then go to **Tools ▸ VolcanoScope ▸ Build Scene** and press **Play**.
2. Right-drag to orbit, middle-drag or Shift + right-drag to pan, and scroll to zoom. Confirm the camera can't go underground.
3. Press 1, 2, 3, 4 and R (the transitions should be eased) and H, C, F1, F3, Space.
4. Start S1 at 2×. Confirm a screen shake at each "TREMOR" toast.
5. Listen: rumble grows in the precursor, a blast at T = 30, then lava and ash ambience, siren plus alert tone at the warning, crowd footsteps while people move, a roar when the pyroclastic flow comes, crashes on collapses. Press M to mute.
6. Left-click a building, then a resident (the small figures on the roads). Confirm the inspector card updates.

## Simplifications and deviations (documented per §2.5)

* **Shelter distance:** the shelters sit at about 955–968 m from the summit instead of 1000–1150 m. At 2.5 m/s and 240 s, more distant shelters made even S2 nearly unreachable. The ordering held either way, but the demo was uninformative.
* **Pyroclastic intensity:** I×E is modelled as 1 at front arrival, then decays with τ = 15 s, because the current passes. This lets resistance matter (S3 has fewer collapses). A resident is stranded while the local intensity is above 0.12.
* **Ash damage** uses instantaneous exposure (falloff × (1 − roof strength)). Ash *load* accumulates separately and drives the visual tint.
* **Residents** join the street grid at the corner that minimises their total trip. Hospital, school and town hall sit on fixed lots, and the other types are shuffled by the seed.
* **Shadow distance** is 800 m at Medium (the spec suggests about 600) because the Overview camera sits about 1000 m from the town.
* **Draw cost:** building ash/damage parameters go through `MaterialPropertyBlock`s, as the spec asks. That opts those renderers out of the SRP Batcher, so SetPass is about 320 at Medium. If perf is tight, per-building material instances would restore SRP batching.
* `SeededRandom` and `SimClock` live in the **Sim** assembly, not Core, because Sim must be engine-free.
* `Assets/UI/VolcanoRuntimeTheme.tss` is a one-line hand-written theme that imports Unity's default runtime theme, needed for the Slider, Toggle and IntegerField styling.
* Residents are drawn 4.5× life size so they read at town scale.
* Debris chunks use simple pooled ballistic motion, not rigidbodies.
* **Flank lava flows** (`LavaFlowView` with `secondary = true`) are visual only. They follow the main front's progress (delay plus 0.8× speed) and never reach the town, so the sim's single hazard channel and all results stay the same.

## Known issues

* Unity compiles new shader variants asynchronously. The first time you toggle Cutaway or Quality in a fresh Editor session, objects show cyan for a few seconds.
* The Game view in the Editor costs more than a player build, so FPS figures here are conservative.

## Next step

Run the human checklist above on the M1 (and Quality High on the RTX PC), then make a macOS standalone build and confirm ≥ 45 FPS at 1920×1080 Medium.

## Tooling left in the repo

`AgentScripts/Demo.cs` sits outside `Assets/`, so Unity doesn't compile it. It holds automation entry points used for verification through `unity command script run`. `Screenshots/` holds the verification captures.
