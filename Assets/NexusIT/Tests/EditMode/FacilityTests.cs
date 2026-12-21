using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 3: annex, furniture grid, racks, cabling, power circuit, hosting income.</summary>
    public class FacilityTests
    {
        static Simulation AnnexSim(long money = 20_000_00)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 777, "Test-IT");
            var c = sim.State.company;
            c.level = 5;
            c.reputation = 60;
            c.garageLevel = 2;
            c.moneyCents = money;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok, "annex can be built");
            Assert.AreEqual(3, c.garageLevel);
            return sim;
        }

        static int Bought(Simulation sim, string defId)
        {
            Assert.IsTrue(sim.Execute(Command.Buy(defId)).ok, defId);
            return sim.State.inventory.Last(i => i.defId == defId).uid;
        }

        static int PlaceRack(Simulation sim, int x, int z)
        {
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_rack", x, z, 0)).ok);
            return sim.State.facility.furniture.Last().uid;
        }

        [Test]
        public void Annex_NeedsRenovationLevelReputationAndMoney()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 1, "Test-IT");
            var c = sim.State.company;
            c.garageLevel = 2;
            c.moneyCents = 10_000_00;
            c.level = Balance.AnnexMinLevel - 1;
            c.reputation = 90;
            Assert.IsFalse(sim.Execute(Command.UpgradeGarage()).ok);
            c.level = Balance.AnnexMinLevel;
            c.reputation = Balance.AnnexMinReputation - 1;
            Assert.IsFalse(sim.Execute(Command.UpgradeGarage()).ok);
            c.reputation = Balance.AnnexMinReputation;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.AreEqual(Balance.AnnexRentCents, c.rentCents);
            Assert.AreEqual(10_000_00 - Balance.AnnexCostCents, c.moneyCents);
        }

        [Test]
        public void Furniture_RespectsGridWalkwayAndOverlap()
        {
            var sim = AnnexSim();
            Assert.IsFalse(sim.Execute(Command.PlaceFurniture("furn_rack", 3, 0, 0)).ok, "walkway stays free");
            Assert.IsFalse(sim.Execute(Command.PlaceFurniture("furn_workbench", 5, 4, 0)).ok, "2x1 does not fit at the edge");
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_workbench", 4, 4, 0)).ok);
            Assert.IsFalse(sim.Execute(Command.PlaceFurniture("furn_rack", 5, 4, 0)).ok, "cell taken");
            Assert.IsTrue(sim.CanPlace("furn_workbench", 5, 2, 1, out _), "rotated 1x2 fits");
            Assert.IsFalse(sim.CanPlace("furn_workbench", 5, 4, 1, out _), "rotated 1x2 sticks out");
        }

        [Test]
        public void PlacedWorkbench_IsAUsableSpotAndBlocksRemovalWhileBusy()
        {
            var sim = AnnexSim();
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_workbench", 0, 4, 0)).ok);
            var bench = sim.State.facility.furniture.Last();
            Assert.AreEqual(2, bench.spot, "spots 0 and 1 are the garage benches");

            var job = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            var pc = sim.State.computers.Last();
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsFalse(sim.Execute(Command.Place(pc.id, SpotArea.Workbench, 3)).ok, "no bench 3");
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Workbench, 2)).ok);
            Assert.IsFalse(sim.Execute(Command.RemoveFurniture(bench.uid)).ok, "a PC is on it");

            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.RemoveFurniture(bench.uid)).ok);
            Assert.AreEqual(money + 600_00 * Balance.FurnitureRefundPercent / 100, sim.State.company.moneyCents);
            Assert.IsFalse(sim.WorkbenchExists(2));
        }

        [Test]
        public void Server_IsOnlineOnlyWithCableToRouter_AndEarnsPerHour()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 0, 0);
            int item = Bought(sim, "dev_srv_basic");
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, item)).ok);
            var server = sim.State.facility.devices.Single();
            Assert.IsFalse(server.online);
            Assert.AreEqual("kein Netzwerkkabel", sim.OfflineReason(server));

            Assert.IsTrue(sim.Execute(Command.ConnectCable(server.uid, 0, Simulation.RouterDeviceId, 0)).ok);
            Assert.IsTrue(server.online);
            Assert.IsTrue(sim.State.facility.firstServerOnline);

            long before = sim.State.company.moneyCents;
            long hour = 60 - sim.State.minute % 60;
            sim.AdvanceMinutes((int)hour + 120); // at least two full billing hours, no morning in between
            Assert.GreaterOrEqual(sim.State.company.moneyCents - before, 2 * DefaultContent.Build().Device("dev_srv_basic").incomeCentsPerHour);

            Assert.IsTrue(sim.Execute(Command.DisconnectCable(Simulation.RouterDeviceId, 0)).ok);
            Assert.IsFalse(server.online);
            Assert.AreEqual("kein Netzwerkkabel", sim.OfflineReason(server));
        }

        [Test]
        public void ServerGuide_FollowsRackStockCablingAndTurnsOffWhenOnline()
        {
            var sim = AnnexSim();
            Assert.AreEqual(TutorialAction.PlaceRack, Tutorial.ServerStep(sim).action);
            int rack = PlaceRack(sim, 0, 0);
            Assert.AreEqual(TutorialAction.BuyServer, Tutorial.ServerStep(sim).action);
            int item = Bought(sim, "dev_srv_basic");
            Assert.AreEqual(TutorialAction.InstallServer, Tutorial.ServerStep(sim).action);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, item)).ok);
            var step = Tutorial.ServerStep(sim);
            Assert.AreEqual(TutorialAction.ConnectServer, step.action);
            Assert.AreEqual(step.count, step.index);
            StringAssert.Contains("zweite Ende", Tutorial.ServerStep(sim, cableInHand: true).text);
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sim.State.facility.devices.Single().uid, 0, Simulation.RouterDeviceId, 0)).ok);
            Assert.IsFalse(Tutorial.ServerStep(sim).Active);
        }

        [Test]
        public void Switch_ForwardsTraffic_ServerDoesNot()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 0, 0);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, Bought(sim, "dev_switch8"))).ok);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 1, Bought(sim, "dev_srv_basic"))).ok);
            var sw = sim.State.facility.devices[0];
            var a = sim.State.facility.devices[1];

            Assert.IsTrue(sim.Execute(Command.ConnectCable(a.uid, 0, sw.uid, 0)).ok);
            Assert.IsFalse(a.online, "switch not yet connected to the router");
            Assert.AreEqual("keine Verbindung zum Router", sim.OfflineReason(a));
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw.uid, 7, Simulation.RouterDeviceId, 3)).ok);
            Assert.IsTrue(a.online);
            Assert.IsFalse(sim.Execute(Command.ConnectCable(sw.uid, 7, Simulation.RouterDeviceId, 1)).ok, "port in use");
            Assert.IsFalse(sim.Execute(Command.ConnectCable(sw.uid, 8, Simulation.RouterDeviceId, 1)).ok, "no port 8");

            // A server has one port and forwards nothing: a server cabled to a server stays offline.
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 2, Bought(sim, "dev_srv_basic"))).ok);
            var b = sim.State.facility.devices[2];
            Assert.IsTrue(sim.Execute(Command.DisconnectCable(a.uid, 0)).ok);
            Assert.IsFalse(a.online);
            Assert.IsTrue(sim.Execute(Command.ConnectCable(b.uid, 0, a.uid, 0)).ok);
            Assert.IsFalse(a.online);
            Assert.IsFalse(b.online);
        }

        [Test]
        public void Overload_TripsBreaker_ResetNeedsLessLoad_UpgradeRaisesCapacity()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 0, 0);
            var f = sim.State.facility;
            for (int i = 0; i < 3; i++) Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, i, Bought(sim, "dev_srv_basic"))).ok);
            Assert.Greater(sim.PowerLoad, Balance.CircuitWatts[0]);
            Assert.IsTrue(f.breakerTripped, "3 x 220 W on a 600 W circuit");
            Assert.AreEqual("kein Strom (Sicherung)", sim.OfflineReason(f.devices[0]));
            Assert.IsFalse(sim.Execute(Command.ResetBreaker()).ok, "still overloaded");

            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            Assert.AreEqual(Balance.CircuitWatts[1], sim.CircuitCapacity);
            Assert.IsTrue(sim.Execute(Command.ResetBreaker()).ok);
            Assert.IsFalse(f.breakerTripped);
        }

        [Test]
        public void Electricity_IsBilledInTheMorning()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 0, 0);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, Bought(sim, "dev_srv_basic"))).ok);
            long day = 24 * 60;
            long target = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            sim.AdvanceMinutes((int)(target - sim.State.minute));
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Stromrechnung")), "bill posted");
            Assert.AreEqual(0, sim.State.facility.energyWattMinutes);
        }

        [Test]
        public void Rack_MustBeEmptyToRemove_DevicesReturnToInventory()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 1, 1);
            int item = Bought(sim, "dev_switch8");
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, item)).ok);
            Assert.IsNull(sim.State.Item(item), "moved out of the inventory");
            var sw = sim.State.facility.devices.Single();
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw.uid, 0, Simulation.RouterDeviceId, 0)).ok);
            Assert.IsFalse(sim.Execute(Command.RemoveFurniture(rack)).ok);
            Assert.IsTrue(sim.Execute(Command.RemoveDevice(sw.uid)).ok);
            Assert.IsEmpty(sim.State.facility.cables, "its cables come out too");
            Assert.IsTrue(sim.State.inventory.Any(i => i.defId == "dev_switch8"));
            Assert.IsTrue(sim.Execute(Command.RemoveFurniture(rack)).ok);
        }

        [Test]
        public void ProServer_NeedsLevel5_AndNothingWithoutAnnex()
        {
            var fresh = Simulation.NewGame(DefaultContent.Build(), 3, "Test-IT");
            fresh.State.company.moneyCents = 10_000_00;
            Assert.IsFalse(fresh.Execute(Command.Buy("dev_srv_basic")).ok, "no annex");
            Assert.IsFalse(fresh.Execute(Command.PlaceFurniture("furn_rack", 0, 0, 0)).ok, "no annex");

            var sim = AnnexSim();
            sim.State.company.level = 4;
            Assert.IsFalse(sim.Execute(Command.Buy("dev_srv_pro")).ok);
            sim.State.company.level = 5;
            Assert.IsTrue(sim.Execute(Command.Buy("dev_srv_pro")).ok);
        }

        [Test]
        public void FacilitySurvivesSaveRoundTrip()
        {
            var sim = AnnexSim();
            int rack = PlaceRack(sim, 0, 0);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, Bought(sim, "dev_srv_basic"))).ok);
            var srv = sim.State.facility.devices.Single();
            Assert.IsTrue(sim.Execute(Command.ConnectCable(srv.uid, 0, Simulation.RouterDeviceId, 2)).ok);

            string xml = ToXml(sim.State);
            var loaded = new Simulation(FromXml(xml), DefaultContent.Build());
            Assert.AreEqual(1, loaded.State.facility.cables.Count);
            Assert.IsTrue(loaded.State.facility.devices.Single().online);
            Assert.AreEqual(9, loaded.State.saveVersion);
        }

        // JsonUtility needs the engine; an XML round trip of the same [Serializable] classes keeps this test engine-free.
        static string ToXml(GameState s)
        {
            var ser = new System.Xml.Serialization.XmlSerializer(typeof(GameState));
            using (var w = new System.IO.StringWriter()) { ser.Serialize(w, s); return w.ToString(); }
        }

        static GameState FromXml(string xml)
        {
            var ser = new System.Xml.Serialization.XmlSerializer(typeof(GameState));
            using (var r = new System.IO.StringReader(xml)) return (GameState)ser.Deserialize(r);
        }
    }
}
