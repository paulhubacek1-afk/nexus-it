using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 6: heat and cooling, wear and failures, repairs, maintenance robot, drone pad, SLA contracts.</summary>
    public class DataCenterTests
    {
        static Simulation Annex(int level = 6, long money = 100_000_00)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 7, "RZ-Test");
            var c = sim.State.company;
            c.level = level;
            c.xp = 5000;
            c.reputation = 60;
            c.moneyCents = money;
            c.nextRentMinute = long.MaxValue;
            c.garageLevel = 2;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            return sim;
        }

        /// <summary>Racks in row 2 (x 0..), a switch in the first rack, servers cabled to it.</summary>
        static void AddServers(Simulation sim, int count, string def = "dev_srv_basic")
        {
            int racks = (count + 1 + 3) / 4;
            for (int i = 0; i < racks; i++) Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_rack", i, 2, 0)).ok);
            var rackIds = sim.State.facility.furniture.Where(f => f.defId == "furn_rack").Select(f => f.uid).ToList();
            Assert.IsTrue(sim.Execute(Command.Buy("dev_switch8")).ok);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rackIds[0], 0, sim.State.inventory.Last().uid)).ok);
            int sw = sim.State.facility.devices.Last().uid;
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw, 0, Simulation.RouterDeviceId, 0)).ok);
            for (int i = 0; i < count; i++)
            {
                int slot = i + 1;
                Assert.IsTrue(sim.Execute(Command.Buy(def)).ok);
                Assert.IsTrue(sim.Execute(Command.InstallDevice(rackIds[slot / 4], slot % 4, sim.State.inventory.Last().uid)).ok);
                Assert.IsTrue(sim.Execute(Command.ConnectCable(sim.State.facility.devices.Last().uid, 0, sw, 1 + i)).ok);
            }
        }

        [Test]
        public void Heat_RaisesTheRoomTemperature_CoolingBringsItDown()
        {
            var sim = Annex();
            AddServers(sim, 6, "dev_srv_pro");   // 6 × 480 W
            sim.AdvanceMinutes(6 * 60);
            var f = sim.State.facility;
            Assert.Greater(f.roomTempC, Balance.ThrottleTempC, "uncooled pro servers heat the room");
            Assert.IsTrue(f.throttled || f.overheated);

            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_ac", 5, 4, 0)).ok);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_fan", 5, 3, 0)).ok);
            sim.AdvanceMinutes(8 * 60);
            Assert.Less(f.roomTempC, Balance.ThrottleTempC, "air conditioning cools it again");
            Assert.IsFalse(f.overheated);
            Assert.IsFalse(f.throttled);
            Assert.AreEqual(6, sim.OnlineServerCount);
        }

        [Test]
        public void Overheating_ShutsTheServersDown_AndThrottlingHalvesIncome()
        {
            var sim = Annex();
            AddServers(sim, 7, "dev_srv_pro");   // 3,375 W of heat: target far above 45 °C
            int sawShutdown = 0;
            for (int i = 0; i < 12 * 60; i++)
            {
                sim.AdvanceMinutes(1);
                if (sim.State.facility.overheated) { sawShutdown++; Assert.AreEqual(0, sim.OnlineServerCount); }
            }
            Assert.Greater(sawShutdown, 0, "the room reached the emergency shutdown");
            Assert.IsTrue(sim.State.facility.devices.Where(d => !d.online).All(d => sim.OfflineReason(d) != null));

            // Throttling: same hour, same servers, half the money.
            var cool = Annex();
            AddServers(cool, 2);
            cool.AdvanceMinutes(60 - (int)(cool.State.minute % 60));
            long before = cool.State.company.moneyCents;
            cool.AdvanceMinutes(60);
            long full = cool.State.company.moneyCents - before;
            before = cool.State.company.moneyCents;
            for (int i = 0; i < 60; i++) { cool.State.facility.roomTempC = 38f; cool.AdvanceMinutes(1); }
            Assert.IsTrue(cool.State.facility.throttled);
            long half = cool.State.company.moneyCents - before;
            Assert.Greater(full, 0);
            Assert.AreEqual(full * Balance.ThrottleIncomePercent / 100, half, 20);
        }

        [Test]
        public void WornServers_Fail_AndARepairBringsThemBack()
        {
            var sim = Annex();
            AddServers(sim, 3);
            foreach (var d in sim.State.facility.devices) d.health = 5f;   // nearly worn out
            for (int i = 0; i < 48 && !sim.State.facility.devices.Any(d => d.failed); i++) sim.AdvanceMinutes(60);
            var broken = sim.State.facility.devices.First(d => d.failed);
            Assert.IsFalse(broken.online);
            StringAssert.Contains("Hardwaredefekt", sim.OfflineReason(broken));

            long cost = sim.ServiceCost(broken);
            var def = sim.Content.Device(broken.defId);
            Assert.AreEqual(def.priceCents * Balance.RepairPercentOfPrice / 100, cost);
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.ServiceDevice(broken.uid)).ok);
            Assert.AreEqual(money - cost, sim.State.company.moneyCents);
            Assert.IsFalse(broken.failed);
            Assert.AreEqual(100f, broken.health);
            Assert.IsTrue(broken.online);
            Assert.IsFalse(sim.Execute(Command.ServiceDevice(broken.uid)).ok, "nothing left to do");
        }

        [Test]
        public void MaintenanceRobot_RepairsAFailedServer_ForHalfThePartsPrice()
        {
            var sim = Annex();
            AddServers(sim, 2);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_robot", 5, 4, 0)).ok);
            Assert.IsFalse(sim.Execute(Command.PlaceFurniture("furn_robot", 4, 4, 0)).ok, "only one robot");
            var target = sim.State.facility.devices.Last();
            target.failed = true;
            target.health = 40f;
            long expected = sim.ServiceCost(target) / 2;
            long money = sim.State.company.moneyCents;
            sim.AdvanceMinutes(5);
            Assert.AreNotEqual(RobotStatus.Docked, sim.State.facility.robotStatus);
            Assert.AreEqual(target.uid, sim.State.facility.robotTarget);
            sim.AdvanceMinutes(Balance.RobotTravelMinutes + Balance.RobotRepairMinutes + 2);
            Assert.IsFalse(target.failed);
            Assert.GreaterOrEqual(target.health, 99f, "repaired (an hour of wear may follow)");
            Assert.IsTrue(target.online);
            Assert.Less(sim.State.company.moneyCents, money);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Wartungsroboter") && l.text.Contains(Money.Format(expected).TrimStart('-'))));
            sim.AdvanceMinutes(Balance.RobotTravelMinutes + 1);
            Assert.AreEqual(RobotStatus.Docked, sim.State.facility.robotStatus);
        }

        [Test]
        public void DronePad_BringsRemoteCustomers()
        {
            var sim = Annex(level: 4);
            Assert.IsFalse(sim.Execute(Command.BuyDronePad()).ok, "level 5 needed");
            sim.State.company.level = 6;
            Assert.IsTrue(sim.Execute(Command.BuyDronePad()).ok);
            Assert.IsFalse(sim.Execute(Command.BuyDronePad()).ok, "only once");
            int remote = 0, total = 0;
            for (int i = 0; i < 40 * 24 * 60 && total < 60; i += 30)
            {
                sim.State.jobs.RemoveAll(j => j.status == JobStatus.Offered && !j.remote);
                sim.AdvanceMinutes(30);
                foreach (var j in sim.State.jobs.Where(j => j.status == JobStatus.Offered).ToList())
                {
                    total++;
                    if (j.remote) { remote++; StringAssert.Contains("(", j.customer); }
                    sim.State.jobs.Remove(j);
                }
            }
            Assert.Greater(total, 20);
            Assert.Greater(remote, 0, "some customers are far away");
            Assert.Less(remote, total, "not all");
        }

        [Test]
        public void SlaContract_ChargesAPenaltyForOutages()
        {
            var sim = Annex();
            AddServers(sim, 2);
            sim.State.company.perks.AddRange(new[] { Perks.EfficientPsus, Perks.HostingContracts });
            var k = new HostingContract { id = 999, customer = "Bank Test", servers = 2, payPerDayCents = 240_00, days = 3, slaPercent = 99, penaltyPerHourCents = 40_00 };
            sim.State.contractOffers.Add(k);
            Assert.IsTrue(sim.Execute(Command.AcceptContract(999)).ok);
            long day = 24 * 60;
            long morning = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            sim.AdvanceMinutes((int)(morning - sim.State.minute));

            Assert.IsTrue(sim.Execute(Command.DisconnectCable(Simulation.RouterDeviceId, 0)).ok);
            sim.AdvanceMinutes(3 * 60);
            var sw = sim.State.facility.devices.First();
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw.uid, 0, Simulation.RouterDeviceId, 0)).ok);
            sim.AdvanceMinutes((int)day - 3 * 60);
            var line = sim.State.log.Last(l => l.text.Contains("SLA-Vertragsstrafe"));
            StringAssert.Contains("3 h", line.text);
            StringAssert.Contains(Money.Format(120_00).TrimStart('-'), line.text);
        }

        [Test]
        public void OldSave_DevicesStartHealthy()
        {
            var sim = Annex();
            AddServers(sim, 1);
            sim.State.saveVersion = 5;
            foreach (var d in sim.State.facility.devices) d.health = 0f;
            sim.State.facility.roomTempC = 0f;
            var loaded = new Simulation(sim.State, DefaultContent.Build());
            Assert.IsTrue(loaded.State.facility.devices.All(d => d.health == 100f));
            Assert.AreEqual(Balance.AmbientTempC, loaded.State.facility.roomTempC);
            Assert.AreEqual(7, loaded.State.saveVersion);
        }
    }
}
