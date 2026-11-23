using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using VolcanoScope.Sim;

namespace VolcanoScope.Tests
{
    public class SimulationTests
    {
        static SimSettings Medium(ScenarioParams sc) => new SimSettings { Intensity = IntensityLevel.Medium, Scenario = sc };

        static ScenarioResult Run(SimSettings s) => SimulationCore.RunHeadless(s);

        [Test]
        public void Determinism_SameSeedAndConfig_GiveIdenticalResults()
        {
            foreach (var sc in ScenarioParams.All())
            {
                var a = Run(Medium(sc));
                var b = Run(Medium(sc));
                Assert.IsTrue(a.ContentEquals(b), $"Results differ for {sc.shortName}:\n{a}\n{b}");
                var ca = new SimulationCore(Medium(sc)); ca.RunToEnd();
                var cb = new SimulationCore(Medium(sc)); cb.RunToEnd();
                Assert.AreEqual(ca.State.Fingerprint(), cb.State.Fingerprint(), "Final state fingerprint differs");
            }
        }

        [Test]
        public void Ordering_MediumIntensity_S3BeatsS2BeatsS1()
        {
            var r1 = Run(Medium(ScenarioParams.S1()));
            var r2 = Run(Medium(ScenarioParams.S2()));
            var r3 = Run(Medium(ScenarioParams.S3()));
            TestContext.WriteLine(r1); TestContext.WriteLine(r2); TestContext.WriteLine(r3);

            Assert.Greater(r3.evacuated, r2.evacuated, "Evacuated S3 > S2");
            Assert.Greater(r2.evacuated, r1.evacuated, "Evacuated S2 > S1");
            Assert.Greater(r1.stranded, r2.stranded, "Stranded S1 > S2");
            Assert.Greater(r2.stranded, r3.stranded, "Stranded S2 > S3");

            // Building damage: S1 ≈ S2 > S3
            Assert.LessOrEqual(System.Math.Abs(r1.damagedAnyLevel - r2.damagedAnyLevel), 1, "Damage S1 ≈ S2");
            Assert.Less(r3.collapsed, r1.collapsed, "Collapses S3 < S1");
            Assert.LessOrEqual(r3.damagedAnyLevel + r3.severelyDamaged + 2 * r3.collapsed,
                               r1.damagedAnyLevel + r1.severelyDamaged + 2 * r1.collapsed, "Weighted damage S3 < S1");

            // Calibration targets from the spec (§6.4)
            double frac = r1.damagedAnyLevel / (double)r1.totalBuildings;
            Assert.That(frac, Is.InRange(0.30, 0.50), "S1 damaged-or-worse fraction");
            var core = new SimulationCore(Medium(ScenarioParams.S1())); core.RunToEnd();
            int zoneACollapses = 0;
            foreach (var b in core.State.Buildings) if (b.Info.Zone == Zone.A && b.State == DamageState.Collapsed) zoneACollapses++;
            Assert.GreaterOrEqual(zoneACollapses, 2, "Several collapses in Zone A");
        }

        [Test]
        public void DamageThresholds_MapCorrectly_AndNeverDeescalate()
        {
            var v = VulnerabilityParams.Default();
            Assert.AreEqual(DamageState.Undamaged, v.StateFor(0.0));
            Assert.AreEqual(DamageState.Undamaged, v.StateFor(0.2499));
            Assert.AreEqual(DamageState.Damaged, v.StateFor(0.25));
            Assert.AreEqual(DamageState.Damaged, v.StateFor(0.5499));
            Assert.AreEqual(DamageState.SeverelyDamaged, v.StateFor(0.55));
            Assert.AreEqual(DamageState.SeverelyDamaged, v.StateFor(0.8499));
            Assert.AreEqual(DamageState.Collapsed, v.StateFor(0.85));
            Assert.AreEqual(DamageState.Collapsed, v.StateFor(1.0));

            var layout = WorldLayout.Build(SimConstants.DefaultSeed, v);
            var b = new BuildingState { Id = 0, Info = layout.Buildings[0] };
            b.HazardDamage[0] = 0.6; DamageModel.Refresh(b, v, 1);
            Assert.AreEqual(DamageState.SeverelyDamaged, b.State);
            b.HazardDamage[0] = 0.1; DamageModel.Refresh(b, v, 2); // artificially lowered damage
            Assert.AreEqual(DamageState.SeverelyDamaged, b.State, "State must never de-escalate");

            // Over a real run, each building's state sequence is monotonic.
            var core = new SimulationCore(Medium(ScenarioParams.S1()));
            var last = new DamageState[core.State.Buildings.Length];
            while (!core.IsFinished)
            {
                core.Step();
                for (int i = 0; i < last.Length; i++)
                {
                    var st = core.State.Buildings[i].State;
                    Assert.GreaterOrEqual((int)st, (int)last[i]);
                    Assert.AreEqual(v.StateFor(core.State.Buildings[i].TotalDamage), st, "State must match the thresholds of the (monotonic) total");
                    last[i] = st;
                }
            }
        }

        [Test]
        public void HazardToggles_AllDisabled_ZeroDamageAndNoHazardStranding()
        {
            foreach (var sc in ScenarioParams.All())
            {
                var s = Medium(sc);
                s.HazardEnabled = new[] { false, false, false, false };
                var core = new SimulationCore(s); core.RunToEnd();
                foreach (var b in core.State.Buildings) Assert.AreEqual(0.0, b.TotalDamage, $"Building {b.Id} damaged with hazards off");
                Assert.AreEqual(0, core.Result.strandedByLava);
                Assert.AreEqual(0, core.Result.strandedByPyroclastic);
                Assert.AreEqual(core.Result.stranded, core.Result.strandedNotReached);
            }
            // Each hazard alone produces damage only through itself.
            for (int h = 0; h < SimConstants.HazardCount; h++)
            {
                var s = Medium(ScenarioParams.S1());
                s.HazardEnabled = new bool[4]; s.HazardEnabled[h] = true;
                var core = new SimulationCore(s); core.RunToEnd();
                double own = 0;
                foreach (var b in core.State.Buildings)
                {
                    for (int o = 0; o < 4; o++) if (o != h) Assert.AreEqual(0.0, b.HazardDamage[o]);
                    own += b.HazardDamage[h];
                }
                Assert.Greater(own, 0, $"Hazard {(HazardType)h} alone should cause some damage");
            }
        }

        [Test]
        public void Reset_RestoresInitialState_AndRerunMatchesFreshRun()
        {
            var settings = Medium(ScenarioParams.S2());
            var fresh = new SimulationCore(settings);
            string initial = fresh.State.Fingerprint();

            var core = new SimulationCore(settings);
            for (int i = 0; i < 1234; i++) core.Step();
            core.SetIntensity(IntensityLevel.High);
            core.Reset();
            Assert.AreEqual(initial, core.State.Fingerprint(), "Reset must restore the initial state exactly");

            core.RunToEnd();
            fresh.RunToEnd();
            Assert.IsTrue(core.Result.ContentEquals(fresh.Result), "Run after reset must match a fresh run");
            Assert.AreEqual(fresh.State.Fingerprint(), core.State.Fingerprint());
        }

        [Test]
        public void Pathfinding_EveryResidentHasValidPathToOpenShelter()
        {
            foreach (var sc in ScenarioParams.All())
            {
                var core = new SimulationCore(Medium(sc));
                var w = core.Layout;
                Assert.AreEqual(SimConstants.ResidentCount, core.State.Residents.Length);
                foreach (var r in core.State.Residents)
                {
                    Assert.GreaterOrEqual(r.Shelter, 0, $"{sc.shortName} resident {r.Id} has no shelter");
                    Assert.IsTrue(core.State.ShelterOpen[r.Shelter], "Assigned shelter must be open");
                    Assert.Greater(r.PathNodes.Count, 1, "Path must have nodes");
                    Assert.AreEqual(w.Shelters[r.Shelter].Node, r.PathNodes[r.PathNodes.Count - 1], "Path must end at the shelter");
                    for (int i = 1; i < r.PathNodes.Count; i++)
                    {
                        int a = r.PathNodes[i - 1], b = r.PathNodes[i];
                        bool found = false;
                        foreach (int ei in w.Graph.Adjacency[a])
                        {
                            var e = w.Graph.Edges[ei];
                            if (e.Other(a) == b && EvacuationModel.EdgeOpen(e, sc)) { found = true; break; }
                        }
                        Assert.IsTrue(found, $"{sc.shortName} resident {r.Id}: no open edge {a}->{b}");
                    }
                }
                if (!sc.bridgeOpen)
                    foreach (var r in core.State.Residents)
                        for (int i = 1; i < r.PathNodes.Count; i++)
                        {
                            var e = w.Graph.Edges[w.BridgeEdge];
                            Assert.IsFalse((r.PathNodes[i - 1] == e.A && r.PathNodes[i] == e.B) || (r.PathNodes[i - 1] == e.B && r.PathNodes[i] == e.A), "Closed bridge used");
                        }
            }
        }

        [Test]
        public void Layout_MatchesSpec()
        {
            var w = WorldLayout.Build(SimConstants.DefaultSeed);
            Assert.AreEqual(26, w.Buildings.Count);
            var counts = new Dictionary<BuildingType, int>();
            foreach (var b in w.Buildings) { counts.TryGetValue(b.Type, out int c); counts[b.Type] = c + 1; }
            Assert.AreEqual(14, counts[BuildingType.House]);
            Assert.AreEqual(6, counts[BuildingType.Shop]);
            Assert.AreEqual(3, counts[BuildingType.Apartment]);
            Assert.AreEqual(1, counts[BuildingType.Hospital]);
            Assert.AreEqual(2, counts[BuildingType.Civic]);
            foreach (var b in w.Buildings) { if (b.Type == BuildingType.Hospital) Assert.AreEqual(Zone.B, b.Zone); Assert.AreNotEqual(Zone.Outside, b.Zone); }
            Assert.AreEqual(3, w.Shelters.Count);
        }

        [Test]
        public void RunAllScenarios_IsFast()
        {
            var sw = Stopwatch.StartNew();
            foreach (var sc in ScenarioParams.All()) Run(Medium(sc));
            sw.Stop();
            Assert.Less(sw.ElapsedMilliseconds, 2000, "Running all three scenarios must take < 2 s");
        }
    }
}
