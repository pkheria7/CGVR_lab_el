using System;

namespace VolcanoScope.Sim
{
    /// <summary>
    /// ΔD_h = I_h(t) · E_h(building) · V_h(type) · (1 − Resistance) · k_h · dt
    /// TotalDamage = clamp01(Σ D_h); damage states only escalate.
    /// </summary>
    public static class DamageModel
    {
        public static void ApplyContinuous(SimState s, EruptionParams p, WorldLayout w, VulnerabilityParams v, double dt)
        {
            foreach (var b in s.Buildings)
            {
                var tv = v.Get(b.Info.Type);
                double vulnFactor = 1.0 - b.Resistance;

                // Ash: deposition also accumulates an ash load used for visuals.
                if (s.AshActive && s.AshLevel > 0)
                {
                    double fall = HazardModels.AshFalloff(b.Info.DistanceToSummit);
                    b.AshLoad = Math.Min(1.0, b.AshLoad + s.AshLevel * fall * dt / 150.0);
                    if (s.HazardEnabled[(int)HazardType.Ash])
                        Add(b, HazardType.Ash, s.AshLevel * HazardModels.AshExposure(b) * tv.ash * vulnFactor * v.kAsh * dt);
                }

                if (s.HazardEnabled[(int)HazardType.Lava])
                {
                    double e = HazardModels.LavaExposure(s, p, w, b.Info.Position);
                    b.InLava = e >= 1.0;
                    if (e > 0) Add(b, HazardType.Lava, 1.0 * e * tv.lava * vulnFactor * v.kLava * dt);
                }
                else b.InLava = false;

                if (s.HazardEnabled[(int)HazardType.Pyroclastic] && s.PyroActive)
                {
                    double ie = HazardModels.PyroLocalIntensity(s, p, w, b.Info.Position);
                    if (ie > 0)
                    {
                        if (b.PyroArrival < 0) b.PyroArrival = s.Time;
                        Add(b, HazardType.Pyroclastic, ie * tv.pyroclastic * vulnFactor * v.kPyroclastic * dt);
                    }
                }
                Refresh(b, v, s.Time);
            }
        }

        /// <summary>Tremors are impulses applied once per event.</summary>
        public static void ApplyTremor(SimState s, VulnerabilityParams v, double magnitude)
        {
            if (!s.HazardEnabled[(int)HazardType.Tremor]) return;
            double m = HazardModels.TremorMagnitudeFactor(magnitude);
            foreach (var b in s.Buildings)
            {
                var tv = v.Get(b.Info.Type);
                Add(b, HazardType.Tremor, m * HazardModels.TremorFalloff(b.Info.DistanceToSummit) * tv.tremor * (1.0 - b.Resistance) * v.kTremor);
                Refresh(b, v, s.Time);
            }
        }

        static void Add(BuildingState b, HazardType h, double delta)
        {
            if (delta > 0) b.HazardDamage[(int)h] += delta;
        }

        public static void Refresh(BuildingState b, VulnerabilityParams v, double time)
        {
            double sum = 0;
            for (int h = 0; h < SimConstants.HazardCount; h++) sum += b.HazardDamage[h];
            b.TotalDamage = SimMath.Clamp01(sum);
            var ns = v.StateFor(b.TotalDamage);
            if (ns > b.State) { b.State = ns; b.StateChangedAt = time; } // never de-escalate
        }
    }
}
