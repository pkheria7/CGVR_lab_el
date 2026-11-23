using System;
using System.Collections.Generic;

namespace VolcanoScope.Sim
{
    [Serializable]
    public class ScenarioResult
    {
        public int scenarioId;
        public string scenarioName;
        public string intensity;
        public int seed;
        public bool ashEnabled, lavaEnabled, pyroclasticEnabled, tremorEnabled;
        public int totalResidents, evacuated, stranded, strandedNotReached, strandedByLava, strandedByPyroclastic;
        public int totalBuildings, undamaged, damaged, severelyDamaged, collapsed, damagedAnyLevel;
        public bool evacuationComplete;
        public double evacuationCompletionTime = -1; // -1 = incomplete
        public double lastSafeTime = -1;
        public double sampleInterval = SimConstants.SeriesInterval;
        public List<int> evacuatedSeries = new List<int>();

        public static ScenarioResult From(SimState s, WorldLayout w, SimSettings settings)
        {
            var r = new ScenarioResult
            {
                scenarioId = settings.Scenario.id,
                scenarioName = settings.Scenario.title,
                intensity = s.Intensity.ToString(),
                seed = settings.Seed,
                ashEnabled = s.HazardEnabled[0], lavaEnabled = s.HazardEnabled[1],
                pyroclasticEnabled = s.HazardEnabled[2], tremorEnabled = s.HazardEnabled[3],
                totalResidents = s.Residents.Length,
                totalBuildings = s.Buildings.Length,
                lastSafeTime = s.LastSafeTime,
            };
            foreach (var res in s.Residents)
            {
                if (res.Status == EvacStatus.Safe) r.evacuated++;
                else
                {
                    r.stranded++;
                    if (res.StrandReason == StrandReason.Lava) r.strandedByLava++;
                    else if (res.StrandReason == StrandReason.Pyroclastic) r.strandedByPyroclastic++;
                    else r.strandedNotReached++;
                }
            }
            foreach (var b in s.Buildings)
            {
                switch (b.State)
                {
                    case DamageState.Undamaged: r.undamaged++; break;
                    case DamageState.Damaged: r.damaged++; break;
                    case DamageState.SeverelyDamaged: r.severelyDamaged++; break;
                    default: r.collapsed++; break;
                }
            }
            r.damagedAnyLevel = r.damaged + r.severelyDamaged + r.collapsed;
            r.evacuationComplete = r.evacuated == r.totalResidents;
            r.evacuationCompletionTime = r.evacuationComplete ? s.LastSafeTime : -1;
            r.evacuatedSeries.AddRange(s.EvacuatedSeries);
            return r;
        }

        public bool ContentEquals(ScenarioResult o)
        {
            if (o == null) return false;
            if (scenarioId != o.scenarioId || intensity != o.intensity || seed != o.seed) return false;
            if (evacuated != o.evacuated || stranded != o.stranded || strandedNotReached != o.strandedNotReached ||
                strandedByLava != o.strandedByLava || strandedByPyroclastic != o.strandedByPyroclastic) return false;
            if (undamaged != o.undamaged || damaged != o.damaged || severelyDamaged != o.severelyDamaged || collapsed != o.collapsed) return false;
            if (evacuationComplete != o.evacuationComplete || evacuationCompletionTime != o.evacuationCompletionTime || lastSafeTime != o.lastSafeTime) return false;
            if (evacuatedSeries.Count != o.evacuatedSeries.Count) return false;
            for (int i = 0; i < evacuatedSeries.Count; i++) if (evacuatedSeries[i] != o.evacuatedSeries[i]) return false;
            return true;
        }

        public override string ToString() =>
            $"S{scenarioId} [{intensity}] evac={evacuated} stranded={stranded} (notReached={strandedNotReached}, lava={strandedByLava}, pyro={strandedByPyroclastic}) " +
            $"bldg U/D/S/C={undamaged}/{damaged}/{severelyDamaged}/{collapsed} complete={(evacuationComplete ? evacuationCompletionTime.ToString("F1") : "no")}";
    }
}
