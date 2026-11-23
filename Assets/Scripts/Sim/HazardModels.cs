using System;

namespace VolcanoScope.Sim
{
    /// <summary>Hazard evolution (front positions, intensities) and exposure functions E_h.</summary>
    public static class HazardModels
    {
        // ---------- Ash ----------
        public static void StepAsh(SimState s, EruptionParams p, double dt)
        {
            if (!s.AshActive && s.Time >= p.ashStart) s.AshActive = true;
            if (!s.AshActive) return;
            double rate = p.ashMax / Math.Max(1, p.ashRamp);
            if (s.AshLevel < p.ashMax) s.AshLevel = Math.Min(p.ashMax, s.AshLevel + rate * dt);
            else if (s.AshLevel > p.ashMax) s.AshLevel = Math.Max(p.ashMax, s.AshLevel - rate * dt); // intensity lowered mid-run
        }

        /// <summary>Distance falloff of ash deposition (prevailing plume over the town).</summary>
        public static double AshFalloff(double distance) => SimMath.Clamp(1.25 - distance / 1000.0, 0.2, 1.0);

        public static double AshExposure(BuildingState b) => AshFalloff(b.Info.DistanceToSummit) * (1.0 - b.RoofStrength);

        // ---------- Lava ----------
        public static void StepLava(SimState s, EruptionParams p, WorldLayout w, double dt)
        {
            if (!s.LavaActive && s.Time >= p.lavaStart) s.LavaActive = true;
            if (!s.LavaActive) return;
            s.LavaFront = Math.Min(w.LavaPath.Length, s.LavaFront + p.lavaSpeed * dt);
        }

        /// <summary>1 inside the corridor behind the front, linear falloff to 0 at twice the half-width.</summary>
        public static double LavaExposure(SimState s, EruptionParams p, WorldLayout w, V2 pos)
        {
            if (!s.LavaActive || s.LavaFront <= 0) return 0;
            double d = w.LavaPath.DistanceTo(pos, s.LavaFront);
            double hw = p.lavaHalfWidth;
            if (d <= hw) return 1;
            if (d >= 2 * hw) return 0;
            return 1 - (d - hw) / hw;
        }

        public static bool InLavaCorridor(SimState s, EruptionParams p, WorldLayout w, V2 pos)
        {
            if (!s.LavaActive || s.LavaFront <= 0) return false;
            return w.LavaPath.DistanceTo(pos, s.LavaFront) <= p.lavaHalfWidth;
        }

        // ---------- Pyroclastic ----------
        public static void StepPyro(SimState s, EruptionParams p, double dt)
        {
            if (!s.PyroActive && p.pyroEnabled && s.Time >= p.pyroStart) { s.PyroActive = true; s.PyroStartTime = s.Time; }
            if (!s.PyroActive) return;
            double old = s.PyroFront;
            // Switching to Low mid-run halts further advance; lowering the reach never pulls the front back.
            if (p.pyroEnabled) s.PyroFront = Math.Min(old + p.pyroSpeed * dt, Math.Max(old, p.pyroReach));
            int from = (int)Math.Floor(old), to = (int)Math.Floor(s.PyroFront);
            for (int r = Math.Max(0, from); r <= to && r < s.PyroArrivalByMetre.Length; r++)
                if (s.PyroArrivalByMetre[r] < 0) s.PyroArrivalByMetre[r] = s.Time;
        }

        public static double PyroArrivalAt(SimState s, double distance)
        {
            int r = (int)Math.Floor(distance);
            if (r < 0) r = 0;
            if (r >= s.PyroArrivalByMetre.Length) return -1;
            return s.PyroArrivalByMetre[r];
        }

        /// <summary>Exposure x local intensity: 1 at the moment the front passes, decaying with tau as the current moves on.</summary>
        public static double PyroLocalIntensity(SimState s, EruptionParams p, WorldLayout w, V2 pos)
        {
            if (!s.PyroActive) return 0;
            double d = pos.Length;
            if (d > s.PyroFront || !w.InPyroSector(pos, p.pyroHalfAngleDeg)) return 0;
            double arr = PyroArrivalAt(s, d);
            if (arr < 0) return 0;
            return Math.Exp(-(s.Time - arr) / Math.Max(1, p.pyroDecayTau));
        }

        /// <summary>The deadly zone for residents: inside the sector, behind the front, while the current is still hot.</summary>
        public static bool InPyroArea(SimState s, EruptionParams p, WorldLayout w, V2 pos) => PyroLocalIntensity(s, p, w, pos) > 0.12;

        // ---------- Tremor ----------
        public static double TremorMagnitudeFactor(double magnitude) => SimMath.Clamp01((magnitude - 3.0) / 3.0);
        public static double TremorFalloff(double distance) => Math.Exp(-distance / 600.0);

        // ---------- Status helpers for the dashboard ----------
        public static HazardStatus AshStatus(SimState s) => !s.AshActive ? HazardStatus.Inactive : (s.AshLevel > 0.05 ? HazardStatus.ArrivedAtTown : HazardStatus.Active);

        public static HazardStatus LavaStatus(SimState s, WorldLayout w)
        {
            if (!s.LavaActive) return HazardStatus.Inactive;
            return w.LavaPath.Sample(s.LavaFront).Length >= SimConstants.TownInnerRadius ? HazardStatus.ArrivedAtTown : HazardStatus.Active;
        }

        public static HazardStatus PyroStatus(SimState s) => !s.PyroActive ? HazardStatus.Inactive : (s.PyroFront >= SimConstants.TownInnerRadius ? HazardStatus.ArrivedAtTown : HazardStatus.Active);

        public static HazardStatus TremorStatus(SimState s) => s.Tremors.Count == 0 ? HazardStatus.Inactive : (s.Time - s.LastTremor.Time < 3 ? HazardStatus.ArrivedAtTown : HazardStatus.Active);
    }
}
