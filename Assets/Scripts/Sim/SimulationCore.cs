using System;

namespace VolcanoScope.Sim
{
    /// <summary>
    /// Pure C# simulation core: no UnityEngine, no UnityEngine.Random, no Time.deltaTime.
    /// Advances SimState in fixed 0.1 sim-second steps. Views only read State.
    /// </summary>
    public sealed class SimulationCore
    {
        public SimSettings Settings { get; }
        public WorldLayout Layout { get; }
        public SimState State { get; private set; }
        public ScenarioResult Result { get; private set; }
        SeededRandom _tremorRng;
        int _totalSteps;

        public SimulationCore(SimSettings settings, WorldLayout layout = null)
        {
            Settings = settings;
            Layout = layout ?? WorldLayout.Build(settings.Seed, settings.Vulnerability);
            Reset();
        }

        public EruptionParams Profile => Settings.Profiles[(int)State.Intensity];
        public bool IsFinished => State.Finished;

        public void Reset()
        {
            Result = null;
            var sc = Settings.Scenario;
            var v = Settings.Vulnerability;
            var s = new SimState
            {
                Duration = Settings.Duration,
                Intensity = Settings.Intensity,
                PyroArrivalByMetre = new double[1200],
            };
            for (int i = 0; i < s.PyroArrivalByMetre.Length; i++) s.PyroArrivalByMetre[i] = -1;
            for (int h = 0; h < SimConstants.HazardCount; h++) s.HazardEnabled[h] = Settings.HazardEnabled[h];

            s.Buildings = new BuildingState[Layout.Buildings.Count];
            for (int i = 0; i < s.Buildings.Length; i++)
            {
                var info = Layout.Buildings[i];
                s.Buildings[i] = new BuildingState
                {
                    Id = info.Id, Info = info,
                    Resistance = Math.Min(v.resistanceCap, info.BaseResistance + sc.resistanceBonus),
                    RoofStrength = Math.Min(0.95, info.RoofStrength + sc.resistanceBonus * 0.5),
                };
            }

            int nS = Layout.Shelters.Count;
            s.ShelterOccupancy = new int[nS];
            s.ShelterOpen = new bool[nS];
            for (int k = 0; k < nS; k++) s.ShelterOpen[k] = k < sc.openShelters;

            s.Residents = new ResidentState[Layout.Spawns.Count];
            for (int i = 0; i < s.Residents.Length; i++)
            {
                var sp = Layout.Spawns[i];
                s.Residents[i] = new ResidentState
                {
                    Id = sp.Id, Spawn = sp, Position = sp.Home, PreviousPosition = sp.Home,
                    ReactionDelay = sc.reactionMin + (sc.reactionMax - sc.reactionMin) * sp.DelayU,
                    Speed = SimConstants.ResidentBaseSpeed * (0.9 + 0.2 * sp.SpeedU) * sc.speedMultiplier,
                    Status = EvacStatus.AtHome,
                };
            }
            EvacuationModel.AssignShelters(s, Layout, sc);

            _tremorRng = new SeededRandom(unchecked(Settings.Seed * 31 + 7));
            s.NextTremorTime = Profile0(s).tremorFirst;
            _totalSteps = (int)Math.Round(Settings.Duration / SimConstants.StepSize);
            State = s;
            UpdateCounters();
            s.EvacuatedSeries.Add(0);
        }

        EruptionParams Profile0(SimState s) => Settings.Profiles[(int)s.Intensity];

        public void SetIntensity(IntensityLevel level) { State.Intensity = level; }
        public void SetHazardEnabled(HazardType h, bool on) { State.HazardEnabled[(int)h] = on; }

        public void Step()
        {
            var s = State;
            if (s.Finished) return;
            double dt = SimConstants.StepSize;
            s.StepIndex++;
            s.Time = s.StepIndex * dt;
            var p = Profile;
            var sc = Settings.Scenario;

            s.Phase = s.Time >= p.precursorEnd ? EruptionPhase.Eruption : EruptionPhase.Precursor;
            // Magma rises up the conduit through the precursor, then stays high while erupting.
            s.MagmaLevel = Math.Min(1.0, s.Time / p.precursorEnd);

            if (!s.WarningIssued && s.Time >= sc.warningTime - 1e-9) { s.WarningIssued = true; s.WarningTime = s.Time; }

            // Tremors (seeded schedule; magnitude grows through the precursor)
            if (s.Time >= s.NextTremorTime - 1e-9)
            {
                double growth = 0.75 + 0.25 * Math.Min(1.0, s.Time / p.precursorEnd);
                double mag = p.tremorMagnitude * growth * (0.9 + 0.2 * _tremorRng.NextDouble());
                s.Tremors.Add(new TremorEvent { Time = s.Time, Magnitude = mag });
                DamageModel.ApplyTremor(s, Settings.Vulnerability, mag);
                s.NextTremorTime = s.Time + _tremorRng.Range(p.tremorIntervalMin, p.tremorIntervalMax);
            }

            HazardModels.StepAsh(s, p, dt);
            HazardModels.StepLava(s, p, Layout, dt);
            HazardModels.StepPyro(s, p, dt);
            DamageModel.ApplyContinuous(s, p, Layout, Settings.Vulnerability, dt);
            EvacuationModel.Step(s, Layout, sc, p, dt);
            UpdateCounters();

            if (s.StepIndex % SimConstants.StepsPerSample == 0) s.EvacuatedSeries.Add(s.CountSafe);

            if (s.StepIndex >= _totalSteps)
            {
                foreach (var r in s.Residents)
                    if (r.Status != EvacStatus.Safe && r.Status != EvacStatus.Stranded)
                    { r.Status = EvacStatus.Stranded; r.StrandReason = StrandReason.NotReached; }
                UpdateCounters();
                s.Finished = true;
                Result = ScenarioResult.From(s, Layout, Settings);
            }
        }

        public void RunToEnd() { while (!State.Finished) Step(); }

        void UpdateCounters()
        {
            var s = State;
            s.CountAtHome = s.CountWaiting = s.CountEvacuating = s.CountSafe = s.CountStranded = 0;
            foreach (var r in s.Residents)
            {
                switch (r.Status)
                {
                    case EvacStatus.AtHome: s.CountAtHome++; break;
                    case EvacStatus.WaitingForWarning: s.CountWaiting++; break;
                    case EvacStatus.Evacuating: s.CountEvacuating++; break;
                    case EvacStatus.Safe: s.CountSafe++; break;
                    default: s.CountStranded++; break;
                }
            }
            Array.Clear(s.BuildingStateCounts, 0, 4);
            foreach (var b in s.Buildings) s.BuildingStateCounts[(int)b.State]++;
        }

        /// <summary>Runs one scenario headless start-to-finish and returns its result.</summary>
        public static ScenarioResult RunHeadless(SimSettings settings, WorldLayout layout = null)
        {
            var core = new SimulationCore(settings, layout);
            core.RunToEnd();
            return core.Result;
        }
    }
}
