using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VolcanoScope.Buildings;
using VolcanoScope.CameraControl;
using VolcanoScope.Core;
using VolcanoScope.Environment;
using VolcanoScope.Evacuation;
using VolcanoScope.Hazards;
using VolcanoScope.Sim;
using VolcanoScope.Volcano;
using VolcanoScope.Audio;

namespace VolcanoScope.UI
{
    /// <summary>Wires the UI Toolkit document to SimulationManager commands; owns dashboard, comparison and inspector.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class UIController : MonoBehaviour
    {
        public SimulationManager sim;
        public CameraRig rig;
        public CutawayController cutaway;
        public Picker picker;
        public AtmosphereController atmosphere;
        public BuildingsView buildings;
        public ResidentRenderer residents;
        public VolcanoView volcano;
        public AshfallView ashfall;
        public PyroclasticView pyroclastic;
        public AudioView audioView;
        Toggle _sound;
        public float refreshHz = 8f;

        VisualElement _root, _left, _right, _inspector, _inspBody, _help;
        Label _toast, _debug, _inspTitle, _inspSub, _runInfo, _scTitle, _scDesc;
        Button _play;
        SliderInt _intensity;
        IntegerField _seed;
        readonly Toggle[] _hz = new Toggle[4];
        readonly Button[] _sc = new Button[3], _sp = new Button[3], _q = new Button[3];
        Button _viewExt, _viewCut;
        DashboardPresenter _dash;
        ComparisonPresenter _cmp;
        float _refreshAcc, _toastT, _fps = 60f;
        bool _uiHidden, _debugOn, _suppressIntensityEvent;
        int _speedIndex;
        QualityTier _quality = QualityTier.Medium;
        ProfilerRecorder _batches, _setPass, _tris;

        // inspector rows (built once, reused)
        Label[] _kvVals; Label[] _kvKeys; VisualElement[] _dmgFill; Label[] _dmgVal; VisualElement _dmgBlock;

        void OnEnable()
        {
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        void OnDisable() { _batches.Dispose(); _setPass.Dispose(); _tris.Dispose(); }

        void Start()
        {
            var doc = GetComponent<UIDocument>();
            var top = doc.rootVisualElement;
            top.pickingMode = PickingMode.Ignore;
            foreach (var c in top.Children()) c.pickingMode = PickingMode.Ignore;
            _root = top.Q("root");
            _left = _root.Q("left-dock"); _right = _root.Q("right-dock");
            _inspector = _root.Q("inspector"); _inspBody = _root.Q("insp-body");
            _inspTitle = _root.Q<Label>("insp-title"); _inspSub = _root.Q<Label>("insp-sub");
            _help = _root.Q("help");
            _toast = _root.Q<Label>("toast"); _debug = _root.Q<Label>("debug");
            _runInfo = _root.Q<Label>("runall-info");
            _scTitle = _root.Q<Label>("scenario-title"); _scDesc = _root.Q<Label>("scenario-desc");
            _toast.pickingMode = PickingMode.Ignore; _debug.pickingMode = PickingMode.Ignore;

            _dash = new DashboardPresenter(_root);
            _cmp = new ComparisonPresenter(_root);
            BuildInspector();

            // --- controls
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                _sc[i] = _root.Q<Button>("sc-" + i); _sc[i].clicked += () => { sim.SelectScenario(k); SyncControls(); };
                _q[i] = _root.Q<Button>("q-" + i); _q[i].clicked += () => SetQuality((QualityTier)k);
            }
            _sp[0] = _root.Q<Button>("sp-1"); _sp[1] = _root.Q<Button>("sp-2"); _sp[2] = _root.Q<Button>("sp-4");
            float[] speeds = { 1f, 2f, 4f };
            for (int i = 0; i < 3; i++) { int k = i; _sp[i].clicked += () => { _speedIndex = k; sim.SetSpeed(speeds[k]); SyncControls(); }; }
            _play = _root.Q<Button>("btn-play"); _play.clicked += () => { sim.TogglePlay(); SyncControls(); };
            _root.Q<Button>("btn-reset").clicked += () => { sim.ResetSim(); SyncControls(); };
            _intensity = _root.Q<SliderInt>("intensity-slider");
            _intensity.RegisterValueChangedCallback(e => { if (!_suppressIntensityEvent) { sim.SetIntensity((IntensityLevel)e.newValue); SyncControls(); } });
            _root.Q<Button>("btn-int-down").clicked += () => { sim.StepIntensity(-1); SyncControls(); };
            _root.Q<Button>("btn-int-up").clicked += () => { sim.StepIntensity(+1); SyncControls(); };
            for (int h = 0; h < 4; h++)
            {
                int k = h;
                _hz[h] = _root.Q<Toggle>("hz-" + h);
                _hz[h].RegisterValueChangedCallback(e => sim.SetHazardEnabled((HazardType)k, e.newValue));
            }
            _viewExt = _root.Q<Button>("view-ext"); _viewCut = _root.Q<Button>("view-cut");
            _viewExt.clicked += () => SetCutaway(false);
            _viewCut.clicked += () => SetCutaway(true);
            _sound = _root.Q<Toggle>("sound-toggle");
            _sound.RegisterValueChangedCallback(e => { if (audioView) audioView.SetMuted(!e.newValue); });
            _seed = _root.Q<IntegerField>("seed-field");
            _root.Q<Button>("btn-seed").clicked += () => { sim.SetSeed(_seed.value); picker?.ClearSelection(); SyncControls(); };
            _root.Q<Button>("btn-runall").clicked += RunAll;
            _root.Q<Button>("btn-compare").clicked += () => { _cmp.Toggle(); _cmp.Refresh(sim); };
            _root.Q<Button>("drawer-close").clicked += () => _cmp.SetOpen(false);
            _root.Q<Button>("btn-help").clicked += () => ShowHelp(true);
            _root.Q<Button>("help-close").clicked += () => ShowHelp(false);
            _root.Q<Button>("btn-hide").clicked += ToggleUI;
            _root.Q<Button>("insp-close").clicked += () => picker?.ClearSelection();
            var lc = _root.Q<Button>("left-collapse");
            lc.clicked += () => { _left.ToggleInClassList("collapsed"); lc.text = _left.ClassListContains("collapsed") ? "›" : "‹"; };
            var rc = _root.Q<Button>("right-collapse");
            rc.clicked += () => { _right.ToggleInClassList("collapsed"); rc.text = _right.ClassListContains("collapsed") ? "‹" : "›"; };

            if (rig) rig.IsPointerOverUI = IsPointerOverUI;
            if (picker) picker.OnSelectionChanged += RefreshInspector;
            sim.OnReset += () => { SyncControls(); RefreshInspector(); };
            sim.OnRunFinished += _ => { _cmp.Refresh(sim); _cmp.SetOpen(true); SyncControls(); };
            sim.OnResultsChanged += () => _cmp.Refresh(sim);
            sim.OnTremor += e => { if (sim.State.HazardEnabled[(int)HazardType.Tremor]) Toast($"TREMOR  M {e.Magnitude:0.0}"); };
            sim.OnWarning += t => Toast($"EVACUATION WARNING ISSUED  ·  T = {t:0} s");

            SetQuality(QualityTier.Medium);
            ShowHelp(true);
            SyncControls();
            _cmp.Refresh(sim);
        }

        // ------------------------------------------------------------------ actions
        void RunAll()
        {
            double ms = sim.RunAllScenariosFast();
            _runInfo.text = $"3 scenarios simulated headless in {ms:0} ms · {sim.Settings.Intensity} · seed {sim.Settings.Seed}";
            _cmp.Refresh(sim);
            _cmp.SetOpen(true);
        }

        void SetQuality(QualityTier q)
        {
            _quality = q;
            if (atmosphere) atmosphere.ApplyQuality(q);
            SyncControls();
        }

        void SetCutaway(bool on)
        {
            if (!cutaway) return;
            if (cutaway.Cutaway == on) return;
            cutaway.SetCutaway(on);
            if (rig) rig.GoTo(on ? CameraPresets.Cutaway : CameraPresets.Overview, 1f);
            SyncControls();
        }

        public void ShowHelp(bool on) { _help.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        void ToggleUI()
        {
            _uiHidden = !_uiHidden;
            _root.style.display = _uiHidden ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Toast(string msg)
        {
            _toast.text = msg;
            _toast.AddToClassList("show");
            _toastT = 2.4f;
        }

        void SyncControls()
        {
            if (sim == null || _sc[0] == null) return;
            for (int i = 0; i < 3; i++)
            {
                _sc[i].EnableInClassList("active", sim.scenarioIndex == i);
                _sp[i].EnableInClassList("active", _speedIndex == i);
                _q[i].EnableInClassList("active", (int)_quality == i);
            }
            _scTitle.text = sim.Scenario.title;
            _scDesc.text = sim.Scenario.description;
            _play.text = sim.IsPlaying ? "Pause" : (sim.State.Finished ? "Restart" : (sim.State.StepIndex > 0 ? "Resume" : "Start"));
            _suppressIntensityEvent = true;
            _intensity.SetValueWithoutNotify((int)sim.intensity);
            _suppressIntensityEvent = false;
            for (int h = 0; h < 4; h++) _hz[h].SetValueWithoutNotify(sim.Settings.HazardEnabled[h]);
            bool cut = cutaway && cutaway.Cutaway;
            _viewExt.EnableInClassList("active", !cut); _viewCut.EnableInClassList("active", cut);
            _seed.SetValueWithoutNotify(sim.Settings.Seed);
        }

        public bool IsPointerOverUI(Vector2 screenPos)
        {
            if (_root == null || _uiHidden || _root.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(_root.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var picked = _root.panel.Pick(p);
            return picked != null;
        }

        // ------------------------------------------------------------------ per frame
        void Update()
        {
            HandleKeys();
            float dt = Time.unscaledDeltaTime;
            _fps = Mathf.Lerp(_fps, 1f / Mathf.Max(1e-4f, dt), 0.05f);
            if (_toastT > 0) { _toastT -= dt; if (_toastT <= 0) _toast.RemoveFromClassList("show"); }
            _refreshAcc += dt;
            if (_refreshAcc >= 1f / refreshHz)
            {
                _refreshAcc = 0;
                if (!_uiHidden)
                {
                    _dash.Update(sim);
                    RefreshInspector();
                    if (sim.IsPlaying != _wasPlaying) { _wasPlaying = sim.IsPlaying; SyncControls(); }
                }
                if (_debugOn) RefreshDebug();
            }
        }
        bool _wasPlaying;

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_seed != null && _seed.focusController?.focusedElement is VisualElement fe && (fe == _seed || _seed.Contains(fe))) return;
            if (kb.digit1Key.wasPressedThisFrame) rig?.GoTo(CameraPresets.Overview);
            if (kb.digit2Key.wasPressedThisFrame) rig?.GoTo(CameraPresets.Volcano);
            if (kb.digit3Key.wasPressedThisFrame) rig?.GoTo(CameraPresets.Town);
            if (kb.digit4Key.wasPressedThisFrame) rig?.GoTo(CameraPresets.Cutaway);
            if (kb.rKey.wasPressedThisFrame) rig?.GoTo(CameraPresets.Overview);
            if (kb.hKey.wasPressedThisFrame) ToggleUI();
            if (kb.cKey.wasPressedThisFrame) { _cmp.Toggle(); _cmp.Refresh(sim); }
            if (kb.f1Key.wasPressedThisFrame) ShowHelp(_help.style.display == DisplayStyle.None);
            if (kb.f3Key.wasPressedThisFrame) ToggleDebug();
            if (kb.mKey.wasPressedThisFrame && audioView) { audioView.SetMuted(!audioView.Muted); _sound.SetValueWithoutNotify(!audioView.Muted); }
            if (kb.spaceKey.wasPressedThisFrame) { sim.TogglePlay(); SyncControls(); }
            if (kb.escapeKey.wasPressedThisFrame) { ShowHelp(false); picker?.ClearSelection(); }
        }

        public void ToggleDebug() { _debugOn = !_debugOn; _debug.style.display = _debugOn ? DisplayStyle.Flex : DisplayStyle.None; if (_debugOn) RefreshDebug(); }

        void RefreshDebug()
        {
            int particles = (volcano ? volcano.ParticleCount : 0) + (ashfall ? ashfall.ParticleCount : 0) + (pyroclastic ? pyroclastic.ParticleCount : 0) + (buildings ? buildings.ParticleCount : 0);
            var s = sim.State;
            string batches = _batches.Valid ? _batches.LastValue.ToString() : "n/a";
            string setpass = _setPass.Valid ? _setPass.LastValue.ToString() : "n/a";
            string tris = _tris.Valid ? (_tris.LastValue / 1000).ToString() + "k" : "n/a";
            _debug.text = $"FPS {_fps:0} ({1000f / Mathf.Max(1f, _fps):0.0} ms)\nDraw calls {batches} · SetPass {setpass} · Tris {tris}\n" +
                          $"Particles {particles}\nSim T {s.Time:0.0} s · step {s.StepIndex} · {sim.StepsLastFrame} steps/frame\n" +
                          $"Residents drawn {(residents ? residents.Drawn : 0)} · Quality {_quality} · Scale {QualitySettings.renderPipeline?.name ?? "default"}";
        }

        // ------------------------------------------------------------------ inspector
        void BuildInspector()
        {
            _kvKeys = new Label[7]; _kvVals = new Label[7];
            for (int i = 0; i < 7; i++)
            {
                var row = new VisualElement(); row.AddToClassList("kv");
                _kvKeys[i] = new Label(); _kvKeys[i].AddToClassList("kv-k");
                _kvVals[i] = new Label(); _kvVals[i].AddToClassList("kv-v");
                row.Add(_kvKeys[i]); row.Add(_kvVals[i]);
                _inspBody.Add(row);
            }
            _dmgBlock = new VisualElement();
            string[] names = { "Ash", "Lava", "Pyroclastic", "Tremor", "TOTAL" };
            _dmgFill = new VisualElement[5]; _dmgVal = new Label[5];
            for (int i = 0; i < 5; i++)
            {
                var row = new VisualElement(); row.AddToClassList("dmg-row");
                var l = new Label(names[i]); l.AddToClassList("dmg-lbl");
                var track = new VisualElement(); track.AddToClassList("dmg-track");
                _dmgFill[i] = new VisualElement(); _dmgFill[i].AddToClassList("dmg-fill");
                if (i == 4) _dmgFill[i].style.backgroundColor = new Color(0.88f, 0.21f, 0.17f);
                track.Add(_dmgFill[i]);
                _dmgVal[i] = new Label(); _dmgVal[i].AddToClassList("dmg-val");
                row.Add(l); row.Add(track); row.Add(_dmgVal[i]);
                _dmgBlock.Add(row);
            }
            _inspBody.Add(_dmgBlock);
        }

        void KV(int i, string k, string v, Color? c = null)
        {
            _kvKeys[i].text = k; _kvVals[i].text = v;
            _kvVals[i].style.color = c ?? new Color(0.91f, 0.91f, 0.91f);
            _kvKeys[i].parent.style.display = DisplayStyle.Flex;
        }

        void RefreshInspector()
        {
            if (picker == null || _inspector == null) return;
            var s = sim.State;
            int b = picker.SelectedBuilding, r = picker.SelectedResident;
            if (b < 0 && r < 0) { _inspector.style.display = DisplayStyle.None; return; }
            _inspector.style.display = DisplayStyle.Flex;
            for (int i = 0; i < 7; i++) _kvKeys[i].parent.style.display = DisplayStyle.None;
            if (b >= 0 && b < s.Buildings.Length)
            {
                var bs = s.Buildings[b]; var info = bs.Info;
                _inspTitle.text = $"#{info.Id:00} · {info.Label}";
                _inspSub.text = $"{info.Type} · Zone {info.Zone} · {info.DistanceToSummit:0} m from summit";
                KV(0, "Resistance", $"{bs.Resistance:0.00}" + (bs.Resistance > info.BaseResistance + 1e-6 ? $"  (base {info.BaseResistance:0.00})" : ""));
                KV(1, "Roof strength", $"{bs.RoofStrength:0.00}");
                KV(2, "Floors / height", $"{info.Floors} / {info.Height:0.0} m");
                KV(3, "Ash load", $"{bs.AshLoad * 100:0}%");
                KV(4, "State", StateName(bs.State), UIColors.Damage[(int)bs.State]);
                _dmgBlock.style.display = DisplayStyle.Flex;
                for (int h = 0; h < 4; h++) SetDmg(h, (float)bs.HazardDamage[h]);
                SetDmg(4, (float)bs.TotalDamage);
            }
            else if (r >= 0 && r < s.Residents.Length)
            {
                var rs = s.Residents[r];
                _inspTitle.text = $"Resident #{rs.Id:00}";
                var home = sim.Layout.Buildings[rs.Spawn.HomeBuilding];
                _inspSub.text = $"Lives at {home.Label} (Zone {home.Zone})";
                string status = rs.Status == EvacStatus.Stranded ? $"Stranded ({rs.StrandReason})" : rs.Status.ToString();
                KV(0, "Status", status, UIColors.Status[(int)rs.Status]);
                KV(1, "Shelter", rs.Shelter >= 0 ? sim.Layout.Shelters[rs.Shelter].Name : "—");
                double eta = EvacuationModel.Eta(s, rs);
                KV(2, "ETA", rs.Status == EvacStatus.Safe ? $"arrived T = {rs.SafeTime:0.0} s" : rs.Status == EvacStatus.Stranded ? "—" : eta < 0 ? "awaiting warning" : $"{eta:0} s (T ≈ {s.Time + eta:0})");
                KV(3, "Speed", $"{rs.Speed:0.00} m/s");
                KV(4, "Reaction delay", $"{rs.ReactionDelay:0.0} s");
                KV(5, "Route length", $"{rs.PathLength:0} m · {rs.PathNodes.Count} waypoints" + (rs.Reroutes > 0 ? $" · rerouted {rs.Reroutes}×" : ""));
                _dmgBlock.style.display = DisplayStyle.None;
            }
        }

        void SetDmg(int i, float v)
        {
            _dmgFill[i].style.width = Length.Percent(Mathf.Clamp01(v) * 100f);
            _dmgVal[i].text = v.ToString("0.00");
        }

        static string StateName(DamageState d) => d == DamageState.SeverelyDamaged ? "Severely damaged" : d.ToString();
    }
}
