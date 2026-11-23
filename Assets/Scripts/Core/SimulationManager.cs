using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VolcanoScope.Config;
using VolcanoScope.Sim;

namespace VolcanoScope.Core
{
    /// <summary>Views implement this; SimulationManager drives them each frame (they only read sim state).</summary>
    public interface ISimView
    {
        void OnSimReset(SimulationManager sim);
        void OnSimFrame(SimulationManager sim, float dt);
    }

    public enum QualityTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>Global visual settings shared by views (particle budgets etc.).</summary>
    public static class VisualQuality
    {
        public static QualityTier Tier = QualityTier.Medium;
        public static float ParticleMultiplier = 1f;
    }

    [Serializable]
    class ResultsFile { public string savedAt; public List<ScenarioResult> results = new List<ScenarioResult>(); }

    /// <summary>
    /// MonoBehaviour bridge around the pure-C# SimulationCore. Owns the clock, settings and results store;
    /// receives commands from the UI; notifies views. Never lets a view mutate SimState.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SimulationManager : MonoBehaviour
    {
        public static SimulationManager Instance { get; private set; }

        [Header("Configuration assets")]
        public EruptionProfile[] profiles = new EruptionProfile[3];
        public ScenarioConfig[] scenarios = new ScenarioConfig[3];
        public VulnerabilityTable vulnerability;
        public MaterialLibrary library;

        [Header("Start-up")]
        public int seed = SimConstants.DefaultSeed;
        public int scenarioIndex = 0;
        public IntensityLevel intensity = IntensityLevel.Medium;

        public SimulationCore Core { get; private set; }
        public WorldLayout Layout { get; private set; }
        public SimSettings Settings { get; private set; }
        public SimClock Clock { get; } = new SimClock();
        public float Alpha => (float)Clock.Alpha;
        public SimState State => Core?.State;
        public EruptionParams Profile => Core?.Profile;
        public ScenarioParams Scenario => Settings.Scenario;
        public ScenarioParams[] ScenarioList { get; private set; }
        public readonly Dictionary<int, ScenarioResult> Results = new Dictionary<int, ScenarioResult>();
        public bool IsPlaying => !Clock.Paused && !State.Finished;
        public int StepsLastFrame { get; private set; }

        public event Action OnReset;
        public event Action<ScenarioResult> OnRunFinished;
        public event Action OnResultsChanged;
        public event Action OnLayoutChanged;
        public event Action<TremorEvent> OnTremor;
        public event Action<double> OnWarning;

        readonly List<ISimView> _views = new List<ISimView>();
        int _lastTremorCount;
        bool _lastWarning;
        bool _finishedHandled;

        void Awake()
        {
            Instance = this;
            BuildScenarioList();
            Settings = new SimSettings { Seed = seed, Intensity = intensity, Scenario = ScenarioList[Mathf.Clamp(scenarioIndex, 0, 2)].Clone() };
            ApplyConfigAssets(Settings);
            Layout = WorldLayout.Build(seed, Settings.Vulnerability);
            Core = new SimulationCore(Settings, Layout);
        }

        void Start()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
                if (mb is ISimView v) _views.Add(v);
            ResetSim();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void BuildScenarioList()
        {
            ScenarioList = new ScenarioParams[3];
            var defaults = ScenarioParams.All();
            for (int i = 0; i < 3; i++)
                ScenarioList[i] = (scenarios != null && i < scenarios.Length && scenarios[i] != null) ? scenarios[i].parameters.Clone() : defaults[i];
        }

        void ApplyConfigAssets(SimSettings s)
        {
            for (int i = 0; i < 3; i++)
                if (profiles != null && i < profiles.Length && profiles[i] != null) s.Profiles[i] = profiles[i].parameters.Clone();
            if (vulnerability != null) s.Vulnerability = vulnerability.parameters;
        }

        void Update()
        {
            if (Core == null) return;
            int steps = Clock.Advance(Time.unscaledDeltaTime);
            StepsLastFrame = steps;
            for (int i = 0; i < steps && !State.Finished; i++) Core.Step();
            if (State.Finished) Clock.Paused = true;
            DispatchEvents();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _views.Count; i++) _views[i].OnSimFrame(this, dt);
        }

        void DispatchEvents()
        {
            var s = State;
            while (_lastTremorCount < s.Tremors.Count) OnTremor?.Invoke(s.Tremors[_lastTremorCount++]);
            if (s.WarningIssued && !_lastWarning) { _lastWarning = true; OnWarning?.Invoke(s.WarningTime); }
            if (s.Finished && !_finishedHandled)
            {
                _finishedHandled = true;
                StoreResult(Core.Result);
                OnRunFinished?.Invoke(Core.Result);
            }
        }

        // ------------------------------------------------------------------ commands from UI
        public void Play() { if (State.Finished) ResetSim(); Clock.Paused = false; }
        public void Pause() { Clock.Paused = true; }
        public void TogglePlay() { if (IsPlaying) Pause(); else Play(); }
        public void SetSpeed(float speed) { Clock.Speed = speed; }

        public void ResetSim()
        {
            Core.Reset();
            Clock.Reset();
            Clock.Paused = true;
            _lastTremorCount = 0; _lastWarning = false; _finishedHandled = false;
            for (int i = 0; i < _views.Count; i++) _views[i].OnSimReset(this);
            OnReset?.Invoke();
        }

        public void SelectScenario(int index)
        {
            scenarioIndex = Mathf.Clamp(index, 0, 2);
            Settings.Scenario = ScenarioList[scenarioIndex].Clone();
            Rebuild(false);
        }

        public void SetIntensity(IntensityLevel level)
        {
            intensity = level;
            Settings.Intensity = level;      // future runs (and Run All) use it
            Core.SetIntensity(level);        // applies from this moment in the current run
        }

        public void StepIntensity(int delta) => SetIntensity((IntensityLevel)Mathf.Clamp((int)intensity + delta, 0, 2));

        public void SetHazardEnabled(HazardType h, bool on)
        {
            Settings.HazardEnabled[(int)h] = on;
            Core.SetHazardEnabled(h, on);
        }

        public void SetSeed(int newSeed)
        {
            if (newSeed == seed) { ResetSim(); return; }
            seed = newSeed;
            Settings.Seed = newSeed;
            Results.Clear();
            OnResultsChanged?.Invoke();
            Rebuild(true);
        }

        void Rebuild(bool layoutChanged)
        {
            if (layoutChanged) Layout = WorldLayout.Build(seed, Settings.Vulnerability);
            var hazards = (bool[])Settings.HazardEnabled.Clone();
            Core = new SimulationCore(Settings, Layout);
            for (int h = 0; h < 4; h++) Core.SetHazardEnabled((HazardType)h, hazards[h]);
            if (layoutChanged) OnLayoutChanged?.Invoke();
            ResetSim();
        }

        /// <summary>Runs all three scenarios headless (same seed, intensity and hazard toggles) and stores results.</summary>
        public double RunAllScenariosFast()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 3; i++)
            {
                var s = Settings.WithScenario(ScenarioList[i]);
                StoreResult(SimulationCore.RunHeadless(s, Layout), false);
            }
            sw.Stop();
            SaveResults();
            OnResultsChanged?.Invoke();
            return sw.Elapsed.TotalMilliseconds;
        }

        void StoreResult(ScenarioResult r, bool save = true)
        {
            if (r == null) return;
            Results[r.scenarioId] = r;
            if (save) { SaveResults(); OnResultsChanged?.Invoke(); }
        }

        public string ResultsPath => Path.Combine(Application.persistentDataPath, "results.json");

        void SaveResults()
        {
            try
            {
                var f = new ResultsFile { savedAt = DateTime.Now.ToString("s") };
                for (int id = 1; id <= 3; id++) if (Results.TryGetValue(id, out var r)) f.results.Add(r);
                File.WriteAllText(ResultsPath, JsonUtility.ToJson(f, true));
            }
            catch (Exception e) { Debug.LogWarning($"[VolcanoScope] Could not write results: {e.Message}"); }
        }

        // ------------------------------------------------------------------ helpers for views
        public static Vector3 ToWorld(V2 p, float y) => new Vector3((float)p.x, y, (float)p.z);
    }
}
