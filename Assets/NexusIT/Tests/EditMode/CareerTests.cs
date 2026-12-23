using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 5: career shop with XP, master specialisation, perk effects, hosting contracts.</summary>
    public class CareerTests
    {
        static Simulation Sim(int level = 5, int xp = 2000, long money = 20_000_00)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 99, "Test-IT");
            var c = sim.State.company;
            c.level = level;
            c.xp = xp;
            c.reputation = 60;
            c.moneyCents = money;
            c.nextRentMinute = long.MaxValue;
            return sim;
        }

        static void Buy(Simulation sim, string perk)
        {
            var r = sim.Execute(Command.BuyPerk(perk));
            Assert.IsTrue(r.ok, perk + ": " + r.message);
        }

        [Test]
        public void Perk_CostsXpAndMoney_ButNotTheLevel()
        {
            var sim = Sim();
            var c = sim.State.company;
            Buy(sim, Perks.UsedPartsExpert);
            Buy(sim, Perks.ExpressService);
            var express = Perks.Get(Perks.ExpressService);
            Assert.AreEqual(2000 - 60 - express.xpCost, sim.XpAvailable);
            Assert.AreEqual(20_000_00 - express.moneyCents, c.moneyCents);
            Assert.AreEqual(5, c.level, "spending XP never lowers the level");
            Assert.AreEqual(2000, c.xp);
            Assert.IsFalse(sim.Execute(Command.BuyPerk(Perks.UsedPartsExpert)).ok, "only once");
        }

        [Test]
        public void Perk_NeedsPreviousTier_LevelAndEnoughXp()
        {
            var sim = Sim(level: 2, xp: 100);
            Assert.IsFalse(sim.Execute(Command.BuyPerk(Perks.ExpressService)).ok, "tier 1 first");
            Buy(sim, Perks.UsedPartsExpert);
            Assert.IsFalse(sim.Execute(Command.BuyPerk(Perks.ExpressService)).ok, "level 3 needed");
            sim.State.company.level = 3;
            Assert.IsFalse(sim.Execute(Command.BuyPerk(Perks.ExpressService)).ok, "only 40 XP left");
            Assert.IsFalse(sim.Execute(Command.BuyPerk(Perks.EfficientPsus)).ok, "network branch needs the annex");
        }

        [Test]
        public void OnlyOneMasterBranch()
        {
            var sim = Sim(xp: 5000);
            sim.State.company.garageLevel = 3;
            foreach (var p in new[] { Perks.UsedPartsExpert, Perks.ExpressService, Perks.MasterWorkshop, Perks.WordOfMouth, Perks.StaffDevelopment })
                Buy(sim, p);
            var r = sim.Execute(Command.BuyPerk(Perks.BuyingGroup));
            Assert.IsFalse(r.ok);
            StringAssert.Contains("Meister", r.message);
        }

        [Test]
        public void UsedPartsExpert_LowersDefectRate()
        {
            int Broken(bool perk)
            {
                var sim = Sim(money: 1_000_000_00);
                if (perk) Buy(sim, Perks.UsedPartsExpert);
                int n = 0;
                for (int i = 0; i < 400; i++)
                {
                    Assert.IsTrue(sim.Execute(Command.BuyUsed("ram_t2")).ok);
                    if (sim.State.inventory.Last().defective) n++;
                }
                return n;
            }
            int without = Broken(false), with = Broken(true);
            Assert.Less(with, without, $"{with} vs {without}");
            Assert.Less(with, 400 * 14 / 100);
        }

        [Test]
        public void BuyingGroup_MakesPartsCheaper()
        {
            var sim = Sim(xp: 5000);
            var part = sim.Content.Part("ram_t2");
            long before = sim.MarketPrice(part);
            Buy(sim, Perks.WordOfMouth);
            Buy(sim, Perks.StaffDevelopment);
            Buy(sim, Perks.BuyingGroup);
            Assert.Less(sim.MarketPrice(part), before);
        }

        static Simulation AnnexWithServers(int servers, int xp = 5000)
        {
            var sim = Sim(xp: xp, money: 50_000_00);
            sim.State.company.garageLevel = 2;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.IsTrue(sim.Execute(Command.UpgradeCircuit()).ok);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_rack", 0, 0, 0)).ok);
            int rack = sim.State.facility.furniture.Last().uid;
            Assert.IsTrue(sim.Execute(Command.Buy("dev_switch8")).ok);
            Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 0, sim.State.inventory.Last().uid)).ok);
            int sw = sim.State.facility.devices.Last().uid;
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw, 0, Simulation.RouterDeviceId, 0)).ok);
            for (int i = 0; i < servers; i++)
            {
                Assert.IsTrue(sim.Execute(Command.Buy("dev_srv_basic")).ok);
                Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, 1 + i, sim.State.inventory.Last().uid)).ok);
                Assert.IsTrue(sim.Execute(Command.ConnectCable(sim.State.facility.devices.Last().uid, 0, sw, 1 + i)).ok);
            }
            Assert.AreEqual(servers, sim.OnlineServerCount);
            return sim;
        }

        [Test]
        public void EfficientPsus_LowerThePowerLoad()
        {
            var sim = AnnexWithServers(2);
            int load = sim.PowerLoad;
            Buy(sim, Perks.EfficientPsus);
            Assert.AreEqual(load * 80 / 100, sim.PowerLoad, 2);
        }

        [Test]
        public void HostingContract_PaysByAvailability_AndNeedsFreeServers()
        {
            var sim = AnnexWithServers(3);
            Buy(sim, Perks.EfficientPsus);
            Buy(sim, Perks.HostingContracts);
            Assert.AreEqual(2, sim.State.contractOffers.Count);
            var offer = sim.State.contractOffers.OrderBy(k => k.servers).First();
            offer.servers = 3;
            offer.days = 2;
            offer.payPerDayCents = 150_00;
            Assert.IsTrue(sim.Execute(Command.AcceptContract(offer.id)).ok);
            var other = sim.State.contractOffers.First();
            Assert.IsFalse(sim.Execute(Command.AcceptContract(other.id)).ok, "all servers already rented");

            // A full day with all servers online pays the whole day rate.
            long day = 24 * 60;
            long morning = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            sim.AdvanceMinutes((int)(morning - sim.State.minute));
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Hosting-Vertrag")), "first (partial) day paid");
            long money = sim.State.company.moneyCents;
            var k = sim.State.contracts.Single();

            // Pull the uplink for 12 hours of the second day: about half the pay.
            Assert.IsTrue(sim.Execute(Command.DisconnectCable(Simulation.RouterDeviceId, 0)).ok);
            sim.AdvanceMinutes(12 * 60);
            Assert.IsTrue(k.down);
            var sw = sim.State.facility.devices.First();
            Assert.IsTrue(sim.Execute(Command.ConnectCable(sw.uid, 0, Simulation.RouterDeviceId, 0)).ok);
            int xp = sim.State.company.xp;
            sim.AdvanceMinutes((int)day - 12 * 60);
            var line = sim.State.log.Last(l => l.text.Contains($"Hosting-Vertrag {k.customer}"));
            StringAssert.Contains("12/24 h", line.text);
            Assert.AreEqual(0, sim.State.contracts.Count, "contract over after 2 days");
            Assert.AreEqual(xp, sim.State.company.xp, "no bonus XP with a 12 h outage");
        }

        static void NextMorning(Simulation sim)
        {
            long day = 24 * 60;
            long target = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            if (target - sim.State.minute > day) target -= day;
            sim.AdvanceMinutes((int)(target - sim.State.minute));
        }

        static Simulation HostingMarket()
        {
            var sim = AnnexWithServers(3);
            Buy(sim, Perks.EfficientPsus);
            Buy(sim, Perks.HostingContracts);
            sim.State.company.level = 15;
            sim.State.company.reputation = 100;
            NextMorning(sim);
            Assert.IsTrue(sim.MarketOpen);
            sim.State.market.tenders.Clear();
            return sim;
        }

        static TenderState HostingTender(Simulation sim, int need)
        {
            var t = new TenderState
            {
                id = sim.State.nextId++, buyer = "Testbehörde", kind = TenderKind.Hosting,
                need = need, days = 2, payPerDayCents = 300_00, bonusCents = 100_00,
                closesDay = sim.State.Day + 1, status = TenderStatus.Open
            };
            sim.State.market.tenders.Add(t);
            return t;
        }

        [Test]
        public void HostingTender_ReservesOnlyOnAward_AndSharesCapacityWithContracts()
        {
            var sim = HostingMarket();
            var t = HostingTender(sim, 2);
            Assert.IsTrue(sim.Execute(Command.BidTender(t.id, 0)).ok);
            Assert.AreEqual(3, sim.FreeHostingServers, "bid does not reserve");
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Running, t.status);
            Assert.AreEqual(2, sim.MarketReservedServers);
            Assert.AreEqual(1, sim.FreeHostingServers);
            var offer = sim.State.contractOffers.First();
            offer.servers = 2;
            offer.days = 3;
            Assert.IsFalse(sim.Execute(Command.AcceptContract(offer.id)).ok);
            Assert.Contains(offer, sim.State.contractOffers);
            offer.servers = 1;
            Assert.IsTrue(sim.Execute(Command.AcceptContract(offer.id)).ok);
            Assert.AreEqual(0, sim.FreeHostingServers);
            Assert.IsTrue(sim.TenderRequirementMet(t), "delivery must not count itself twice");
            NextMorning(sim);
            Assert.AreEqual(0, t.missedDays);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Ausschreibung Testbehörde")));
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains($"Hosting-Vertrag {offer.customer}") && l.text.Contains("24/24 h")));
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Done, t.status);
            Assert.AreEqual(2, sim.FreeHostingServers, "completed tender releases reservation");
        }

        [Test]
        public void HostingContract_BlocksOversizedBidAndAwardRechecksCapacity()
        {
            var sim = HostingMarket();
            var t = HostingTender(sim, 2);
            Assert.IsTrue(sim.Execute(Command.BidTender(t.id, 0)).ok);
            var offer = sim.State.contractOffers.First();
            offer.servers = 2;
            offer.days = 4;
            Assert.IsTrue(sim.Execute(Command.AcceptContract(offer.id)).ok);
            Assert.AreEqual(1, sim.FreeHostingServers);
            var second = HostingTender(sim, 2);
            Assert.IsFalse(sim.Execute(Command.BidTender(second.id, 0)).ok);
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Lost, t.status, "award must recheck after ordinary commitment");
            Assert.AreEqual(0, sim.MarketReservedServers);
            var fits = HostingTender(sim, 1);
            Assert.IsTrue(sim.Execute(Command.BidTender(fits.id, 0)).ok);
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Running, fits.status);
            Assert.AreEqual(0, sim.FreeHostingServers);
            Assert.IsTrue(sim.Execute(Command.DisconnectCable(Simulation.RouterDeviceId, 0)).ok);
            Assert.AreEqual(-3, sim.FreeHostingServers, "real outage exposes shortfall");
            NextMorning(sim);
            Assert.AreEqual(1, fits.missedDays);
        }

        [Test]
        public void OldSave_GetsEmptyCareerData()
        {
            var sim = Sim();
            sim.State.company.perks = null;
            sim.State.contracts = null;
            sim.State.contractOffers = null;
            var loaded = new Simulation(sim.State, DefaultContent.Build());
            Assert.IsNotNull(loaded.State.company.perks);
            Assert.IsNotNull(loaded.State.contracts);
            Assert.AreEqual(9, loaded.State.saveVersion);
        }
    }
}
