using System;
using System.Collections.Generic;

namespace VolcanoScope.Sim
{
    public sealed class BuildingState
    {
        public int Id;
        public BuildingInfo Info;
        public double Resistance;
        public double RoofStrength;
        public readonly double[] HazardDamage = new double[SimConstants.HazardCount];
        public double TotalDamage;
        public DamageState State;
        public double StateChangedAt = -1;
        public double AshLoad;          // 0..1, visual + inspector
        public double PyroArrival = -1; // sim time the pyroclastic front reached this building
        public bool InLava;
    }

    public sealed class ResidentState
    {
        public int Id;
        public ResidentSpawn Spawn;
        public V2 Position, PreviousPosition;
        public double Speed;
        public double ReactionDelay;
        public int Shelter = -1;
        public readonly List<int> PathNodes = new List<int>();
        public readonly List<V2> Waypoints = new List<V2>();
        public int WaypointIndex;
        public double PathLength;
        public EvacStatus Status;
        public StrandReason StrandReason;
        public double EvacStartTime = -1;
        public double SafeTime = -1;
        public int Reroutes;

        public double RemainingDistance()
        {
            if (Waypoints.Count == 0) return 0;
            double d = 0; V2 p = Position;
            for (int i = WaypointIndex; i < Waypoints.Count; i++) { d += V2.Distance(p, Waypoints[i]); p = Waypoints[i]; }
            return d;
        }
    }

    public struct TremorEvent
    {
        public double Time;
        public double Magnitude;
    }

    public sealed class SimState
    {
        public int StepIndex;
        public double Time;
        public double Duration;
        public bool Finished;
        public IntensityLevel Intensity;
        public EruptionPhase Phase;
        public readonly bool[] HazardEnabled = new bool[SimConstants.HazardCount];

        public bool WarningIssued;
        public double WarningTime = -1;

        // Hazards
        public bool AshActive; public double AshLevel;
        public bool LavaActive; public double LavaFront;           // metres along lava path
        public bool PyroActive; public double PyroFront;           // metres from summit
        public double PyroStartTime = -1;
        public double[] PyroArrivalByMetre;                         // time the front passed radius r
        public double NextTremorTime;
        public readonly List<TremorEvent> Tremors = new List<TremorEvent>();
        public double MagmaLevel;                                   // 0..1 conduit fill (visual)

        public BuildingState[] Buildings;
        public ResidentState[] Residents;
        public int[] ShelterOccupancy;
        public bool[] ShelterOpen;

        public readonly List<int> EvacuatedSeries = new List<int>();
        public double LastSafeTime = -1;

        // Counters (refreshed each step)
        public int CountAtHome, CountWaiting, CountEvacuating, CountSafe, CountStranded;
        public readonly int[] BuildingStateCounts = new int[4];

        public TremorEvent LastTremor => Tremors.Count > 0 ? Tremors[Tremors.Count - 1] : new TremorEvent { Time = -1000, Magnitude = 0 };

        /// <summary>Stable textual fingerprint of the full state; used by determinism/reset tests.</summary>
        public string Fingerprint()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(StepIndex).Append('|').Append(Time.ToString("R")).Append('|').Append((int)Intensity).Append('|')
              .Append(WarningIssued).Append('|').Append(AshLevel.ToString("R")).Append('|').Append(LavaFront.ToString("R")).Append('|')
              .Append(PyroFront.ToString("R")).Append('|').Append(NextTremorTime.ToString("R")).Append('|').Append(Tremors.Count).Append('#');
            foreach (var b in Buildings)
            {
                sb.Append(b.Id).Append(':').Append(b.Resistance.ToString("R")).Append(',').Append(b.TotalDamage.ToString("R")).Append(',').Append((int)b.State);
                for (int h = 0; h < SimConstants.HazardCount; h++) sb.Append(',').Append(b.HazardDamage[h].ToString("R"));
                sb.Append(';');
            }
            sb.Append('#');
            foreach (var r in Residents)
            {
                sb.Append(r.Id).Append(':').Append(r.Position.x.ToString("R")).Append(',').Append(r.Position.z.ToString("R")).Append(',')
                  .Append((int)r.Status).Append(',').Append(r.Shelter).Append(',').Append(r.ReactionDelay.ToString("R")).Append(',')
                  .Append(r.Speed.ToString("R")).Append(',').Append(r.WaypointIndex).Append(';');
            }
            sb.Append('#');
            foreach (int o in ShelterOccupancy) sb.Append(o).Append(',');
            return sb.ToString();
        }
    }
}
