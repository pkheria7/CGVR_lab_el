using System;
using System.Collections.Generic;

namespace VolcanoScope.Sim
{
    public sealed class BuildingInfo
    {
        public int Id;
        public BuildingType Type;
        public string Label;
        public V2 Position;
        public double Width, Depth, Height, RotationDeg;
        public int Floors;
        public RoofStyle Roof;
        public int ColorIndex;
        public double ColorJitter;
        public Zone Zone;
        public double DistanceToSummit;
        public double BaseResistance;
        public double RoofStrength;
        public int ResidentCapacity;
        public V2 Door;
    }

    public sealed class ShelterSite
    {
        public int Index;
        public string Name;
        public V2 Position;
        public int Node;
        public int Capacity = 30;
        public double DistanceToSummit;
    }

    public sealed class ResidentSpawn
    {
        public int Id;
        public int HomeBuilding;
        public V2 Home;
        public double DelayU;   // uniform 0..1, scaled per scenario range
        public double SpeedU;   // uniform 0..1, personal speed variation
    }

    /// <summary>
    /// Static world description generated deterministically from the seed. Shared by the simulation
    /// (exposure, routing) and the Unity views (meshes are built from exactly this data).
    /// Coordinates: summit at origin, +Z = south (the town), +X = west, -X = east.
    /// </summary>
    public sealed class WorldLayout
    {
        public int Seed;
        public readonly List<BuildingInfo> Buildings = new List<BuildingInfo>();
        public readonly List<ShelterSite> Shelters = new List<ShelterSite>();
        public readonly List<ResidentSpawn> Spawns = new List<ResidentSpawn>();
        public WaypointGraph Graph = new WaypointGraph();
        public Polyline LavaPath;
        public Polyline RiverPath;
        public V2 PyroDirection;
        public int BridgeEdge = -1;
        public readonly List<V2> Lots = new List<V2>();
        public static readonly double[] GridX = { -210, -140, -70, 0, 70, 140, 210 };
        public static readonly double[] GridZ = { 420, 500, 580, 660, 740 };
        public const double RoadHalfWidth = 4.0;

        public int GridNode(int row, int col) => row * GridX.Length + col;
        public bool IsStreetNode(int n) => n < GridX.Length * GridZ.Length;

        public static double RiverZ(double x) => 830 + 15 * Math.Sin(x / 130.0);

        public static WorldLayout Build(int seed, VulnerabilityParams vuln = null)
        {
            vuln = vuln ?? VulnerabilityParams.Default();
            var w = new WorldLayout { Seed = seed };
            var rng = new SeededRandom(seed);

            BuildGraph(w);
            BuildHazardGeometry(w);
            BuildLots(w);
            AssignBuildings(w, rng, vuln);
            SpawnResidents(w, rng);
            return w;
        }

        static void BuildGraph(WorldLayout w)
        {
            var g = w.Graph;
            for (int r = 0; r < GridZ.Length; r++)
                for (int c = 0; c < GridX.Length; c++)
                    g.AddNode(new V2(GridX[c], GridZ[r]));
            for (int r = 0; r < GridZ.Length; r++)
                for (int c = 0; c < GridX.Length; c++)
                {
                    int id = w.GridNode(r, c);
                    if (c + 1 < GridX.Length) g.AddEdge(id, w.GridNode(r, c + 1));
                    if (r + 1 < GridZ.Length) g.AddEdge(id, w.GridNode(r + 1, c));
                }
            int lastRow = GridZ.Length - 1;
            // South-West road (+X side) to SW shelter
            int swMid = g.AddNode(new V2(300, 862));
            int swShelter = g.AddNode(new V2(420, 872));
            g.AddEdge(w.GridNode(lastRow, GridX.Length - 1), swMid, EdgeKind.Road);
            g.AddEdge(swMid, swShelter, EdgeKind.Road);
            // South road to S shelter
            int sMid = g.AddNode(new V2(0, 880));
            int sShelter = g.AddNode(new V2(0, 955));
            g.AddEdge(w.GridNode(lastRow, 3), sMid, EdgeKind.Road);
            g.AddEdge(sMid, sShelter, EdgeKind.Road);
            // South-East road (-X side) across the new bridge to SE shelter
            int seNorth = g.AddNode(new V2(-300, 790));
            int seSouth = g.AddNode(new V2(-325, 862));
            int seShelter = g.AddNode(new V2(-420, 872));
            g.AddEdge(w.GridNode(lastRow, 0), seNorth, EdgeKind.Road);
            w.BridgeEdge = g.AddEdge(seNorth, seSouth, EdgeKind.Bridge, bridgeLink: true);
            g.AddEdge(seSouth, seShelter, EdgeKind.Road);

            w.Shelters.Add(new ShelterSite { Index = 0, Name = "South Shelter", Node = sShelter, Position = g.Nodes[sShelter] });
            w.Shelters.Add(new ShelterSite { Index = 1, Name = "South-West Shelter", Node = swShelter, Position = g.Nodes[swShelter] });
            w.Shelters.Add(new ShelterSite { Index = 2, Name = "South-East Shelter", Node = seShelter, Position = g.Nodes[seShelter] });
            foreach (var s in w.Shelters) s.DistanceToSummit = s.Position.Length;
        }

        static void BuildHazardGeometry(WorldLayout w)
        {
            // Lava channel from the south crater rim down the south flank into Zone A (ends z~520).
            w.LavaPath = new Polyline(new[]
            {
                new V2(0, 36), new V2(-6, 90), new V2(-10, 150), new V2(-3, 220), new V2(10, 290),
                new V2(24, 360), new V2(33, 420), new V2(38, 470), new V2(40, 520)
            });
            // Pyroclastic sector centred on south-south-east. South = +Z, east = -X.
            double a = 22.5 * Math.PI / 180.0;
            w.PyroDirection = new V2(-Math.Sin(a), Math.Cos(a));
            var river = new List<V2>();
            for (double x = -1000; x <= 1000.001; x += 25) river.Add(new V2(x, RiverZ(x)));
            w.RiverPath = new Polyline(river);
        }

        static void BuildLots(WorldLayout w)
        {
            for (int r = 0; r < GridZ.Length - 1; r++)
                for (int c = 0; c < GridX.Length - 1; c++)
                    w.Lots.Add(new V2((GridX[c] + GridX[c + 1]) * 0.5, (GridZ[r] + GridZ[r + 1]) * 0.5));
            w.Lots.Add(new V2(-35, 785));
            w.Lots.Add(new V2(35, 785));
        }

        static int FindLot(WorldLayout w, double x, double z)
        {
            for (int i = 0; i < w.Lots.Count; i++) if (Math.Abs(w.Lots[i].x - x) < 1 && Math.Abs(w.Lots[i].z - z) < 1) return i;
            throw new InvalidOperationException("lot missing");
        }

        static void AssignBuildings(WorldLayout w, SeededRandom rng, VulnerabilityParams vuln)
        {
            int n = w.Lots.Count; // 26
            var types = new BuildingType?[n];
            var labels = new string[n];
            int hosp = FindLot(w, 175, 540); types[hosp] = BuildingType.Hospital; labels[hosp] = "Hospital";
            int hall = FindLot(w, 35, 620); types[hall] = BuildingType.Civic; labels[hall] = "Town Hall";
            int school = FindLot(w, -105, 700); types[school] = BuildingType.Civic; labels[school] = "School";

            // Shops cluster near the central avenue (seeded jitter), apartments random, the rest houses.
            var free = new List<int>();
            for (int i = 0; i < n; i++) if (types[i] == null) free.Add(i);
            var shopKey = new Dictionary<int, double>();
            foreach (int i in free) shopKey[i] = Math.Abs(w.Lots[i].x) + Math.Abs(w.Lots[i].z - 600) * 0.4 + rng.Range(0, 90);
            free.Sort((a, b) => shopKey[a].CompareTo(shopKey[b]) != 0 ? shopKey[a].CompareTo(shopKey[b]) : a.CompareTo(b));
            for (int k = 0; k < 6; k++) { types[free[k]] = BuildingType.Shop; }
            free.RemoveRange(0, 6);
            var aptKey = new Dictionary<int, double>();
            foreach (int i in free) aptKey[i] = rng.NextDouble();
            free.Sort((a, b) => aptKey[a].CompareTo(aptKey[b]) != 0 ? aptKey[a].CompareTo(aptKey[b]) : a.CompareTo(b));
            for (int k = 0; k < 3; k++) types[free[k]] = BuildingType.Apartment;
            for (int k = 3; k < free.Count; k++) types[free[k]] = BuildingType.House;

            int houseN = 0, shopN = 0, aptN = 0;
            for (int i = 0; i < n; i++)
            {
                var t = types[i].Value;
                var tv = vuln.Get(t);
                var b = new BuildingInfo { Id = i, Type = t, Position = w.Lots[i] };
                switch (t)
                {
                    case BuildingType.House:
                        b.Width = rng.Range(14, 19); b.Depth = rng.Range(12, 16); b.Floors = rng.RangeInt(1, 3);
                        b.Roof = RoofStyle.Gabled; b.ResidentCapacity = 2; b.Label = labels[i] ?? $"House {++houseN}"; break;
                    case BuildingType.Shop:
                        b.Width = rng.Range(22, 30); b.Depth = rng.Range(15, 20); b.Floors = rng.RangeInt(1, 3);
                        b.Roof = RoofStyle.Flat; b.ResidentCapacity = 1; b.Label = labels[i] ?? $"Shop {++shopN}"; break;
                    case BuildingType.Apartment:
                        b.Width = rng.Range(24, 30); b.Depth = rng.Range(17, 22); b.Floors = rng.RangeInt(4, 7);
                        b.Roof = RoofStyle.Flat; b.ResidentCapacity = 6; b.Label = labels[i] ?? $"Apartments {++aptN}"; break;
                    case BuildingType.Hospital:
                        b.Width = 38; b.Depth = 28; b.Floors = 3; b.Roof = RoofStyle.Dome; b.ResidentCapacity = 0; b.Label = labels[i]; break;
                    default:
                        b.Width = rng.Range(30, 36); b.Depth = rng.Range(20, 24); b.Floors = 2;
                        b.Roof = labels[i] == "School" ? RoofStyle.Gabled : RoofStyle.Flat; b.ResidentCapacity = 0; b.Label = labels[i] ?? "Civic"; break;
                }
                b.Height = b.Floors * 3.4 + 0.6;
                b.RotationDeg = rng.Range(-6, 6);
                b.ColorIndex = rng.RangeInt(0, 6);
                b.ColorJitter = rng.Range(-1, 1);
                b.DistanceToSummit = b.Position.Length;
                b.Zone = SimMath.ZoneForDistance(b.DistanceToSummit);
                b.BaseResistance = tv.baseResistance;
                b.RoofStrength = rng.Range(tv.roofMin, tv.roofMax);
                // Door faces the nearest street row (north/south side of the block)
                double side = (b.Position.z % 80 + 80) % 80 < 40 ? -1 : 1;
                b.Door = new V2(b.Position.x, b.Position.z + side * (b.Depth * 0.5 + 1.5));
                w.Buildings.Add(b);
            }
        }

        static void SpawnResidents(WorldLayout w, SeededRandom rng)
        {
            var homes = new List<int>();
            foreach (var b in w.Buildings) if (b.Type == BuildingType.House || b.Type == BuildingType.Apartment) for (int k = 0; k < b.ResidentCapacity; k++) homes.Add(b.Id);
            foreach (var b in w.Buildings) if (b.Type == BuildingType.Shop && homes.Count < SimConstants.ResidentCount) homes.Add(b.Id);
            int id = 0;
            foreach (int bid in homes)
            {
                if (id >= SimConstants.ResidentCount) break;
                var b = w.Buildings[bid];
                var home = b.Door + new V2(rng.Range(-3, 3), rng.Range(-1.5, 1.5));
                w.Spawns.Add(new ResidentSpawn { Id = id++, HomeBuilding = bid, Home = home, DelayU = rng.NextDouble(), SpeedU = rng.NextDouble() });
            }
        }

        public bool InPyroSector(V2 p, double halfAngleDeg)
        {
            double d = p.Length;
            if (d < 1e-6) return true;
            double cos = V2.Dot(new V2(p.x / d, p.z / d), PyroDirection);
            return cos >= Math.Cos(halfAngleDeg * Math.PI / 180.0);
        }
    }
}
