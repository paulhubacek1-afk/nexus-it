using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 8: rivals, tenders, branches and takeovers.</summary>
    public class MarketTests
    {
        static Simulation Company(int level = 10, int reputation = 70)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 33, "Welt-IT");
            var c = sim.State.company;
            c.level = level;
            c.xp = Balance.XpForLevel(level);
            c.reputation = reputation;
            c.moneyCents = 1_000_000_00;
            c.nextRentMinute = long.MaxValue;
            return sim;
        }

        static void NextMorning(Simulation sim)
        {
            long day = 24 * 60;
            long target = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            if (target - sim.State.minute > day) target -= day;
            sim.AdvanceMinutes((int)(target - sim.State.minute));
        }

        static Simulation OpenMarket(int level = 10, int reputation = 70)
        {
            var sim = Company(level, reputation);
            NextMorning(sim);
            Assert.IsTrue(sim.MarketOpen);
            return sim;
        }

        static void AddTechnicians(Simulation sim, int n)
        {
            for (int i = 0; i < n; i++)
                sim.State.employees.Add(new EmployeeState
                {
                    id = sim.State.nextId++, name = "Tech " + i, role = EmployeeRole.Technician, skill = 3, speedPercent = 100,
                    salaryCents = 1_00, motivation = 90, status = EmployeeStatus.OffDuty, bench = -1,
                });
        }

        static TenderState ServiceTender(Simulation sim, int need)
        {
            var t = new TenderState
            {
                id = sim.State.nextId++, buyer = "Stadtwerke Talheim", kind = TenderKind.Service, need = need, days = 4,
                payPerDayCents = 300_00, bonusCents = 300_00, closesDay = sim.State.Day + 1, status = TenderStatus.Open,
            };
            sim.State.market.tenders.Add(t);
            return t;
        }

        [Test]
        public void Market_OpensAtLevel8_WithRivalsTendersAndFirms()
        {
            var sim = Company(level: 7);
            NextMorning(sim);
            Assert.IsFalse(sim.MarketOpen, "closed below level 8");
            Assert.AreEqual(0f, sim.PlayerShare);

            sim.State.company.level = 8;
            NextMorning(sim);
            Assert.IsTrue(sim.MarketOpen);
            Assert.AreEqual(MarketCatalog.Rivals.Length, sim.State.market.rivals.Count);
            Assert.IsTrue(sim.State.market.tenders.Count >= 1);
            Assert.IsTrue(sim.State.market.firmOffers.Count >= 1);
            float sum = sim.PlayerShare + sim.State.market.rivals.Sum(r => sim.RivalShare(r));
            Assert.AreEqual(100f, sum, 0.01f);
        }

        [Test]
        public void Tender_NeedsTheRequirement_CheapBidWins_AndPaysDaily()
        {
            var sim = OpenMarket(level: 15, reputation: 100);
            var t = ServiceTender(sim, 2);
            Assert.IsFalse(sim.Execute(Command.BidTender(t.id, 0)).ok, "no technicians");
            AddTechnicians(sim, 2);
            Assert.IsTrue(sim.Execute(Command.BidTender(t.id, 0)).ok);
            Assert.AreEqual(85, t.bidPercent);

            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Running, t.status, "a strong company with a cheap offer wins");
            Assert.AreEqual(1, sim.State.market.tendersWon);

            long money = sim.State.company.moneyCents;
            for (int d = 0; d < 4; d++) NextMorning(sim);
            Assert.AreEqual(TenderStatus.Done, t.status);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Ausschreibung Stadtwerke Talheim")));
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Abschlussbonus")));
            Assert.Greater(sim.State.company.moneyCents, money);
        }

        [Test]
        public void Tender_NotDelivered_IsCancelledWithPenalty()
        {
            var sim = OpenMarket(level: 15, reputation: 100);
            AddTechnicians(sim, 2);
            var t = ServiceTender(sim, 2);
            Assert.IsTrue(sim.Execute(Command.BidTender(t.id, 0)).ok);
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Running, t.status);

            sim.State.employees.Clear();
            int rep = sim.State.company.reputation;
            for (int d = 0; d < Balance.TenderMissedDaysCancel; d++) NextMorning(sim);
            Assert.AreEqual(TenderStatus.Cancelled, t.status);
            Assert.Less(sim.State.company.reputation, rep);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Vertragsstrafe")));
        }

        [Test]
        public void Tender_WeakExpensiveOffer_LosesToARival()
        {
            var sim = OpenMarket(level: 8, reputation: 0);
            AddTechnicians(sim, 2);
            var t = ServiceTender(sim, 2);
            Assert.IsTrue(sim.Execute(Command.BidTender(t.id, 2)).ok);
            NextMorning(sim);
            Assert.AreEqual(TenderStatus.Lost, t.status);
            Assert.IsTrue(MarketCatalog.Rivals.Any(r => r.name == t.winner), t.winner);
            Assert.AreEqual(1, sim.State.market.tendersLost);
        }

        [Test]
        public void Branch_NeedsLevelAndMoney_EarnsEveryMorning_AndCanBeUpgraded()
        {
            var sim = OpenMarket(level: 10, reputation: 70);
            Assert.IsFalse(sim.Execute(Command.OpenBranch("london")).ok, "London needs level 15");
            var linz = MarketCatalog.CityById("linz");
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.OpenBranch("linz")).ok);
            Assert.AreEqual(money - linz.openCents, sim.State.company.moneyCents);
            Assert.IsFalse(sim.Execute(Command.OpenBranch("linz")).ok, "one branch per city");

            NextMorning(sim);
            var b = sim.Branch("linz");
            Assert.Greater(b.lastNetCents, 0);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Standort Linz")));

            long before = sim.BranchRevenue(linz, 1);
            Assert.IsTrue(sim.Execute(Command.UpgradeBranch("linz")).ok);
            Assert.AreEqual(2, b.level);
            Assert.Greater(sim.BranchRevenue(linz, b.level), before);

            // A rival office in the same city takes customers away.
            var wien = MarketCatalog.CityById("wien");
            Assert.IsTrue(sim.RivalIn("wien"));
            sim.Rival("rv_byte").acquired = true;
            long noRival = sim.BranchRevenue(wien, 1);
            sim.Rival("rv_byte").acquired = false;
            Assert.Less(sim.BranchRevenue(wien, 1), noRival);

            Assert.IsTrue(sim.Execute(Command.CloseBranch("linz")).ok);
            Assert.IsNull(sim.Branch("linz"));
        }

        [Test]
        public void Rivals_CanBeBoughtWhenWeak_AndStopCompeting()
        {
            var sim = OpenMarket();
            var byte_ = sim.Rival("rv_byte");
            byte_.power = 1000f;
            Assert.IsFalse(sim.Execute(Command.AcquireRival("rv_byte")).ok, "too strong to buy");

            // Competition: a better rival product lowers our sales in that category.
            var p = new SoftwareProduct { defId = "sw_shop", quality = 40, lastUpdateDay = sim.State.Day };
            sim.State.software.products.Add(p);
            Assert.Less(sim.SoftwareCompetition(p), 1f);
            byte_.priceWarDays = 3;
            Assert.IsTrue(sim.PriceWar);

            byte_.power = 10f;
            Assert.IsTrue(sim.RivalForSale(byte_));
            long price = sim.RivalPrice(byte_);
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.AcquireRival("rv_byte")).ok);
            Assert.AreEqual(money - price, sim.State.company.moneyCents);
            Assert.IsTrue(byte_.acquired);
            Assert.IsFalse(sim.PriceWar, "a bought rival stops the price war");
            Assert.AreEqual(1f, sim.SoftwareCompetition(p));
            Assert.AreEqual(0f, sim.RivalShare(byte_));

            NextMorning(sim);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Gewinn ByteWerk")));
        }

        [Test]
        public void LocalFirms_CanBeBought_AndPayProfit()
        {
            var sim = OpenMarket();
            var offer = sim.State.market.firmOffers[0];
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.BuyFirm(offer.id)).ok);
            Assert.AreEqual(money - offer.priceCents, sim.State.company.moneyCents);
            Assert.IsFalse(sim.Execute(Command.BuyFirm(offer.id)).ok, "already bought");
            NextMorning(sim);
            Assert.Greater(sim.State.market.subsidiaries[0].earnedCents, 0);
        }

        [Test]
        public void BecomingTheBiggest_MakesYouMarketLeader()
        {
            var sim = OpenMarket();
            Assert.IsFalse(sim.State.market.leader);
            foreach (var r in sim.State.market.rivals) r.power = 5f;
            NextMorning(sim);
            Assert.IsTrue(sim.State.market.leader);
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Marktführer")));
        }

        [Test]
        public void OldSave_GetsEmptyMarket()
        {
            var sim = Company();
            sim.State.market = null;
            var loaded = new Simulation(sim.State, DefaultContent.Build());
            Assert.IsNotNull(loaded.State.market);
            Assert.IsNotNull(loaded.State.market.branches);
            Assert.IsFalse(loaded.MarketOpen);
            Assert.AreEqual(9, loaded.State.saveVersion);
        }
    }
}
