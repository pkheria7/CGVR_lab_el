using System;

namespace VolcanoScope.Sim
{
    /// <summary>Per-intensity eruption parameters. Wrapped by the EruptionProfile ScriptableObject.</summary>
    [Serializable]
    public class EruptionParams
    {
        public string name = "Medium";
        public double precursorEnd = 30;
        // Tremors
        public double tremorFirst = 5, tremorIntervalMin = 12, tremorIntervalMax = 20, tremorMagnitude = 4.5;
        // Ash
        public double ashStart = 35, ashRamp = 40, ashMax = 0.8;
        // Lava
        public double lavaStart = 45, lavaSpeed = 3.0, lavaHalfWidth = 25;
        // Pyroclastic density current
        public bool pyroEnabled = true;
        public double pyroStart = 130, pyroSpeed = 14, pyroReach = 600, pyroHalfAngleDeg = 25, pyroDecayTau = 15;
        // Visual multipliers (read by views only)
        public double plumeMultiplier = 1.0, particleMultiplier = 1.0;

        public EruptionParams Clone() => (EruptionParams)MemberwiseClone();

        public static EruptionParams Low() => new EruptionParams
        {
            name = "Low", tremorMagnitude = 3.7, tremorIntervalMin = 15, tremorIntervalMax = 24,
            ashStart = 45, ashRamp = 50, ashMax = 0.5,
            lavaStart = 60, lavaSpeed = 2.0, lavaHalfWidth = 20,
            pyroEnabled = false, pyroStart = 9999, pyroReach = 0,
            plumeMultiplier = 0.55, particleMultiplier = 0.6
        };

        public static EruptionParams Medium() => new EruptionParams();

        public static EruptionParams High() => new EruptionParams
        {
            name = "High", tremorMagnitude = 5.3, tremorIntervalMin = 10, tremorIntervalMax = 16,
            ashStart = 32, ashRamp = 30, ashMax = 1.0,
            lavaStart = 40, lavaSpeed = 4.5, lavaHalfWidth = 28,
            pyroEnabled = true, pyroStart = 100, pyroSpeed = 14, pyroReach = 700,
            plumeMultiplier = 1.6, particleMultiplier = 1.4
        };

        public static EruptionParams For(IntensityLevel level)
        {
            switch (level)
            {
                case IntensityLevel.Low: return Low();
                case IntensityLevel.High: return High();
                default: return Medium();
            }
        }
    }

    /// <summary>Preparedness scenario parameters. Wrapped by the ScenarioConfig ScriptableObject.</summary>
    [Serializable]
    public class ScenarioParams
    {
        public int id = 1;
        public string shortName = "S1";
        public string title = "Limited Preparedness";
        public string description = "";
        public double warningTime = 90;
        public double reactionMin = 15, reactionMax = 30;
        public double speedMultiplier = 0.8;
        public int openShelters = 2;
        public bool bridgeOpen = false;
        public bool balancedAssignment = false;
        public double resistanceBonus = 0;

        public ScenarioParams Clone() => (ScenarioParams)MemberwiseClone();

        public static ScenarioParams S1() => new ScenarioParams
        {
            id = 1, shortName = "S1", title = "Limited Preparedness",
            description = "Warning only after the eruption is observed (T=90 s); slow, congested response.",
            warningTime = 90, reactionMin = 15, reactionMax = 30, speedMultiplier = 0.8,
            openShelters = 2, bridgeOpen = false, balancedAssignment = false, resistanceBonus = 0
        };

        public static ScenarioParams S2() => new ScenarioParams
        {
            id = 2, shortName = "S2", title = "Early Warning",
            description = "Precursors detected: warning at T=12 s; quicker reaction, same roads and shelters.",
            warningTime = 12, reactionMin = 5, reactionMax = 12, speedMultiplier = 1.0,
            openShelters = 2, bridgeOpen = false, balancedAssignment = false, resistanceBonus = 0
        };

        public static ScenarioParams S3() => new ScenarioParams
        {
            id = 3, shortName = "S3", title = "Early Warning + Infrastructure",
            description = "Early warning plus a third shelter, the east bridge, managed routing and reinforced buildings.",
            warningTime = 12, reactionMin = 3, reactionMax = 6, speedMultiplier = 1.3,
            openShelters = 3, bridgeOpen = true, balancedAssignment = true, resistanceBonus = 0.25
        };

        public static ScenarioParams[] All() => new[] { S1(), S2(), S3() };
    }

    [Serializable]
    public class TypeVulnerability
    {
        public BuildingType type;
        public double baseResistance;
        public double roofMin, roofMax;
        public double ash, lava, pyroclastic, tremor;

        public double For(HazardType h)
        {
            switch (h)
            {
                case HazardType.Ash: return ash;
                case HazardType.Lava: return lava;
                case HazardType.Pyroclastic: return pyroclastic;
                default: return tremor;
            }
        }
    }

    /// <summary>Vulnerability per building type and hazard severity constants. Wrapped by VulnerabilityTable SO.</summary>
    [Serializable]
    public class VulnerabilityParams
    {
        public TypeVulnerability[] types;
        // Severity constants k_h: pyroclastic > lava > tremor > ash.
        public double kPyroclastic = 0.078, kLava = 0.035, kTremor = 0.036, kAsh = 0.0032;
        public double damagedThreshold = 0.25, severeThreshold = 0.55, collapsedThreshold = 0.85;
        public double resistanceCap = 0.9;

        public double K(HazardType h)
        {
            switch (h)
            {
                case HazardType.Ash: return kAsh;
                case HazardType.Lava: return kLava;
                case HazardType.Pyroclastic: return kPyroclastic;
                default: return kTremor;
            }
        }

        public TypeVulnerability Get(BuildingType t)
        {
            for (int i = 0; i < types.Length; i++) if (types[i].type == t) return types[i];
            return types[0];
        }

        public DamageState StateFor(double total)
        {
            if (total >= collapsedThreshold) return DamageState.Collapsed;
            if (total >= severeThreshold) return DamageState.SeverelyDamaged;
            if (total >= damagedThreshold) return DamageState.Damaged;
            return DamageState.Undamaged;
        }

        public static VulnerabilityParams Default() => new VulnerabilityParams
        {
            types = new[]
            {
                new TypeVulnerability { type = BuildingType.House,     baseResistance = 0.20, roofMin = 0.20, roofMax = 0.45, ash = 1.00, lava = 1.00, pyroclastic = 1.00, tremor = 1.00 },
                new TypeVulnerability { type = BuildingType.Shop,      baseResistance = 0.35, roofMin = 0.30, roofMax = 0.50, ash = 0.90, lava = 1.00, pyroclastic = 0.95, tremor = 0.90 },
                new TypeVulnerability { type = BuildingType.Apartment, baseResistance = 0.40, roofMin = 0.50, roofMax = 0.70, ash = 0.60, lava = 0.90, pyroclastic = 0.90, tremor = 1.10 },
                new TypeVulnerability { type = BuildingType.Civic,     baseResistance = 0.50, roofMin = 0.55, roofMax = 0.75, ash = 0.70, lava = 0.90, pyroclastic = 0.80, tremor = 0.80 },
                new TypeVulnerability { type = BuildingType.Hospital,  baseResistance = 0.60, roofMin = 0.65, roofMax = 0.80, ash = 0.60, lava = 0.90, pyroclastic = 0.75, tremor = 0.70 },
                new TypeVulnerability { type = BuildingType.Shelter,   baseResistance = 0.85, roofMin = 0.85, roofMax = 0.95, ash = 0.30, lava = 0.80, pyroclastic = 0.50, tremor = 0.40 },
            }
        };
    }

    /// <summary>Everything needed to start a run.</summary>
    public class SimSettings
    {
        public int Seed = SimConstants.DefaultSeed;
        public IntensityLevel Intensity = IntensityLevel.Medium;
        public bool[] HazardEnabled = { true, true, true, true };
        public ScenarioParams Scenario = ScenarioParams.S1();
        public EruptionParams[] Profiles = { EruptionParams.Low(), EruptionParams.Medium(), EruptionParams.High() };
        public VulnerabilityParams Vulnerability = VulnerabilityParams.Default();
        public double Duration = SimConstants.DefaultDuration;

        public SimSettings Clone()
        {
            var s = (SimSettings)MemberwiseClone();
            s.HazardEnabled = (bool[])HazardEnabled.Clone();
            s.Scenario = Scenario.Clone();
            s.Profiles = new[] { Profiles[0].Clone(), Profiles[1].Clone(), Profiles[2].Clone() };
            return s;
        }

        public SimSettings WithScenario(ScenarioParams sc)
        {
            var s = Clone();
            s.Scenario = sc.Clone();
            return s;
        }
    }
}
