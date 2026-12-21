using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 7: developers and products, NEXUS Guard (anti-cheat), AI lab research.</summary>
    public class SoftwareTests
    {
        static Simulation Studio(int developers = 2, int skill = 3)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 21, "Soft-IT");
            var c = sim.State.company;
            c.level = 10;
            c.xp = 9000;
            c.reputation = 70;
            c.moneyCents = 500_000_00;
            c.nextRentMinute = long.MaxValue;
            c.garageLevel = 2;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            for (int i = 0; i < developers; i++)
            {
                Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_devdesk", i, 4, 0)).ok);
                sim.State.employees.Add(new EmployeeState
                {
                    id = sim.State.nextId++, name = "Dev " + i, role = EmployeeRole.Developer, skill = skill, speedPercent = 100,
                    salaryCents = 100_00, motivation = 80, status = EmployeeStatus.OffDuty,
                });
            }
            return sim;
        }

        static void RunDays(Simulation sim, int days) => sim.AdvanceMinutes(days * 24 * 60);

        [Test]
        public void Developers_BuildAProduct_ThatSellsLessEachDay_UntilAnUpdate()
        {
            var sim = Studio();
            var def = SoftwareCatalog.Get("sw_pos");
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.StartSoftware("sw_pos")).ok);
            Assert.AreEqual(money - def.costCents, sim.State.company.moneyCents);
            Assert.IsFalse(sim.Execute(Command.StartSoftware("sw_praxis")).ok, "one task at a time");

            for (int i = 0; i < 6 * 24 && sim.State.software.hasTask; i++) sim.AdvanceMinutes(60);
            Assert.IsFalse(sim.State.software.hasTask, "2 developers × 10 points/h finish 240 points in two work days");
            var p = sim.Product("sw_pos");
            Assert.IsNotNull(p);
            Assert.That(p.quality, Is.InRange(30, 100));

            long first = sim.DailySales(p);
            RunDays(sim, 6);
            long later = sim.DailySales(p);
            Assert.Greater(first, 0);
            Assert.Less(later, first, "sales fade without updates");
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Softwareverkäufe")));

            Assert.IsTrue(sim.Execute(Command.StartSoftware("sw_pos")).ok, "second start = update");
            Assert.AreEqual(DevTaskKind.Update, sim.State.software.task.kind);
            for (int i = 0; i < 6 * 24 && sim.State.software.hasTask; i++) sim.AdvanceMinutes(60);
            Assert.AreEqual(2, p.version);
            Assert.Greater(sim.DailySales(p), later, "an update brings sales back");
        }

        [Test]
        public void NoDevelopersOrDesks_NoProjects()
        {
            var sim = Studio(developers: 0);
            Assert.IsFalse(sim.Execute(Command.StartSoftware("sw_pos")).ok);
            var dev = new EmployeeState { id = 1, role = EmployeeRole.Developer, skill = 2, speedPercent = 100, salaryCents = 50_00 };
            Assert.IsFalse(sim.CanHire(dev, out var reason));
            StringAssert.Contains("Arbeitsplatz", reason);
        }

        static Simulation WithGuard()
        {
            var sim = Studio(developers: 3, skill: 4);
            Assert.IsTrue(sim.Execute(Command.StartSoftware(SoftwareCatalog.Guard)).ok);
            for (int i = 0; i < 10 * 24 && sim.State.software.hasTask; i++) sim.AdvanceMinutes(60);
            Assert.IsNotNull(sim.Product(SoftwareCatalog.Guard));
            return sim;
        }

        [Test]
        public void Guard_DetectionErodes_AndNeverReaches100()
        {
            var sim = WithGuard();
            var sw = sim.State.software;
            float start = sw.detection;
            RunDays(sim, 3);
            Assert.Less(sw.detection, start, "cheat makers adapt every day");

            for (int round = 0; round < 6; round++)
            {
                while (sim.State.software.hasTask) sim.AdvanceMinutes(60);
                var r = sim.Execute(Command.StartGuardTask(round < 2 ? 1 : 0));
                if (!r.ok) continue;
                while (sim.State.software.hasTask) sim.AdvanceMinutes(60);
            }
            Assert.LessOrEqual(sw.detection, sim.GuardCap);
            Assert.Less(sim.GuardCap, 100);
            Assert.IsTrue(sim.Execute(Command.SetStrictness(2)).ok);
            Assert.Less(sim.GuardEffectiveDetection, 100f, "even the strictest setting misses cheats");
        }

        [Test]
        public void Guard_StrictSetting_CausesMoreFalsePositives()
        {
            int FalsePositives(int strictness)
            {
                var sim = WithGuard();
                var sw = sim.State.software;
                sw.strictness = strictness;
                for (int i = 0; i < 4; i++)
                    sw.clients.Add(new GuardClient { id = 900 + i, studio = "Studio " + i, players = 50_000, feePerDayCents = 50_00, satisfaction = 100 });
                for (int d = 0; d < 40; d++)
                {
                    sw.detection = 80f;   // keep it maintained so clients stay
                    foreach (var c in sw.clients) c.satisfaction = 100;
                    RunDays(sim, 1);
                }
                return sw.falsePositives;
            }
            int mild = FalsePositives(0), strict = FalsePositives(2);
            Assert.Greater(strict, mild, $"{strict} vs {mild}");
        }

        [Test]
        public void Guard_ClientsPayAndLeaveWhenDetectionIsPoor()
        {
            var sim = WithGuard();
            var sw = sim.State.software;
            sw.strictness = 0;
            var client = new GuardClient { id = 777, studio = "Testspiel GmbH", players = 80_000, feePerDayCents = 70_00, satisfaction = 40 };
            sw.clients.Add(client);
            long money = sim.State.company.moneyCents;
            sw.detection = 30f;
            RunDays(sim, 3);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("NEXUS Guard Lizenz: Testspiel GmbH")));
            Assert.IsFalse(sw.clients.Contains(client), "a studio with too many cheaters cancels");
        }

        [Test]
        public void AiLab_NeedsGpus_ResearchesInOrder_AndEndsWithNexusAi()
        {
            var sim = Studio(developers: 0);
            Assert.IsFalse(sim.Execute(Command.StartResearch()).ok, "no GPU cluster");
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_gpu", 0, 2, 0)).ok);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_gpu", 1, 2, 0)).ok);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_ac", 5, 4, 0)).ok);
            Assert.AreEqual(24, sim.ResearchPerHour);
            int coolBefore = sim.CoolingWatts;

            foreach (var r in SoftwareCatalog.Research)
            {
                Assert.IsTrue(sim.Execute(Command.StartResearch()).ok, r.id);
                Assert.IsFalse(sim.Execute(Command.StartResearch()).ok, "one at a time");
                for (int h = 0; h < 200 && sim.State.software.researching; h++)
                {
                    sim.State.facility.roomTempC = 25f;   // this test is about research, not cooling
                    sim.AdvanceMinutes(60);
                }
                Assert.IsTrue(sim.HasResearch(r.id), r.id);
            }
            Assert.Greater(sim.CoolingWatts, coolBefore, "intelligent cooling");
            Assert.IsNotNull(sim.Product(SoftwareCatalog.NexusAi));
            Assert.IsFalse(sim.Execute(Command.StartResearch()).ok, "everything researched");
            Assert.Greater(sim.DailySales(sim.Product(SoftwareCatalog.NexusAi)), 1_000_00);
        }

        [Test]
        public void OldSave_GetsEmptySoftwareState()
        {
            var sim = Studio(developers: 0);
            sim.State.software = null;
            var loaded = new Simulation(sim.State, DefaultContent.Build());
            Assert.IsNotNull(loaded.State.software);
            Assert.IsNotNull(loaded.State.software.products);
            Assert.AreEqual(9, loaded.State.saveVersion);
        }
    }
}
