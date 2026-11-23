using System;

namespace VolcanoScope.Sim
{
    public enum IntensityLevel { Low = 0, Medium = 1, High = 2 }
    public enum HazardType { Ash = 0, Lava = 1, Pyroclastic = 2, Tremor = 3 }
    public enum BuildingType { House = 0, Shop = 1, Apartment = 2, Civic = 3, Hospital = 4, Shelter = 5 }
    public enum DamageState { Undamaged = 0, Damaged = 1, SeverelyDamaged = 2, Collapsed = 3 }
    public enum EvacStatus { AtHome = 0, WaitingForWarning = 1, Evacuating = 2, Safe = 3, Stranded = 4 }
    public enum StrandReason { None = 0, Lava = 1, Pyroclastic = 2, NotReached = 3 }
    public enum Zone { A = 0, B = 1, C = 2, Outside = 3 }
    public enum EruptionPhase { Precursor = 0, Eruption = 1 }
    public enum HazardStatus { Inactive = 0, Active = 1, ArrivedAtTown = 2 }
    public enum RoofStyle { Flat = 0, Gabled = 1, Dome = 2 }

    public static class SimConstants
    {
        public const int HazardCount = 4;
        public const double StepSize = 0.1;
        public const double DefaultDuration = 240.0;
        public const int DefaultSeed = 12345;
        public const double SeriesInterval = 2.0;
        public const int StepsPerSample = 20;      // 2 s / 0.1 s
        public const double ResidentBaseSpeed = 2.5;
        public const int ResidentCount = 50;
        public const double TownInnerRadius = 380.0; // Zone A starts here
    }

    /// <summary>2-D point on the ground plane (x, z). The simulation is planar; heights are visual only.</summary>
    [Serializable]
    public struct V2 : IEquatable<V2>
    {
        public double x, z;
        public V2(double x, double z) { this.x = x; this.z = z; }

        public double Length => Math.Sqrt(x * x + z * z);
        public V2 Normalized { get { double l = Length; return l > 1e-12 ? new V2(x / l, z / l) : new V2(0, 0); } }

        public static V2 operator +(V2 a, V2 b) => new V2(a.x + b.x, a.z + b.z);
        public static V2 operator -(V2 a, V2 b) => new V2(a.x - b.x, a.z - b.z);
        public static V2 operator *(V2 a, double s) => new V2(a.x * s, a.z * s);
        public static double Dot(V2 a, V2 b) => a.x * b.x + a.z * b.z;
        public static double Distance(V2 a, V2 b) => (a - b).Length;
        public static V2 Lerp(V2 a, V2 b, double t) => new V2(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t);

        public bool Equals(V2 o) => x == o.x && z == o.z;
        public override bool Equals(object obj) => obj is V2 o && Equals(o);
        public override int GetHashCode() => x.GetHashCode() * 397 ^ z.GetHashCode();
        public override string ToString() => $"({x:F1}, {z:F1})";
    }

    public static class SimMath
    {
        public static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
        public static double Clamp(double v, double a, double b) => v < a ? a : (v > b ? b : v);
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;
        public static double SmoothStep(double e0, double e1, double v)
        {
            double t = Clamp01((v - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        /// <summary>Distance from p to segment ab; also returns the parameter t in [0,1].</summary>
        public static double DistanceToSegment(V2 p, V2 a, V2 b, out double t)
        {
            V2 ab = b - a;
            double len2 = V2.Dot(ab, ab);
            t = len2 > 1e-12 ? Clamp01(V2.Dot(p - a, ab) / len2) : 0;
            return V2.Distance(p, a + ab * t);
        }

        public static Zone ZoneForDistance(double d)
        {
            if (d < 380) return Zone.Outside;
            if (d < 500) return Zone.A;
            if (d < 650) return Zone.B;
            if (d <= 800) return Zone.C;
            return Zone.Outside;
        }
    }

    /// <summary>Deterministic RNG wrapper over System.Random (never UnityEngine.Random).</summary>
    public sealed class SeededRandom
    {
        readonly Random _r;
        public int Seed { get; }
        public SeededRandom(int seed) { Seed = seed; _r = new Random(seed); }
        public double NextDouble() => _r.NextDouble();
        public double Range(double min, double max) => min + (max - min) * _r.NextDouble();
        /// <summary>Integer in [min, maxExclusive).</summary>
        public int RangeInt(int min, int maxExclusive) => _r.Next(min, maxExclusive);
    }

    /// <summary>Fixed-step accumulator: converts real frame time into whole 0.1 s sim steps.</summary>
    public sealed class SimClock
    {
        public double Accumulator { get; private set; }
        public double Speed = 1.0;
        public bool Paused = true;

        /// <summary>Returns how many fixed steps to run this frame (capped to avoid spirals).</summary>
        public int Advance(double realDeltaSeconds, int maxSteps = 40)
        {
            if (Paused) return 0;
            Accumulator += realDeltaSeconds * Speed;
            int n = (int)Math.Floor(Accumulator / SimConstants.StepSize);
            if (n > maxSteps) { n = maxSteps; Accumulator = 0; }
            else Accumulator -= n * SimConstants.StepSize;
            return n;
        }

        /// <summary>Fraction (0..1) of the way to the next step; used by views for interpolation.</summary>
        public double Alpha => Math.Min(1.0, Accumulator / SimConstants.StepSize);
        public void Reset() { Accumulator = 0; }
    }
}
