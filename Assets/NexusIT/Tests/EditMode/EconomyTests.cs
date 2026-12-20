using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 2: bank loans, dunning with seizure, parts market, used parts, ratings and regular customers.</summary>
    public class EconomyTests
    {
        Simulation NewSim(int seed = 4321) => Simulation.NewGame(DefaultContent.Build(), seed, "Test-IT");

        static void ToNextMorning(Simulation sim)
        {
            long day = 24 * 60;
            long target = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            sim.AdvanceMinutes((int)(target - sim.State.minute));
        }

        [Test]
        public void Loan_PaysOutAndIsRepaidInDailyRatesWithInterest()
        {
            var sim = NewSim();
            var c = sim.State.company;
            long before = c.moneyCents;
            Assert.IsTrue(sim.Execute(Command.TakeLoan(0)).ok);
            Assert.AreEqual(before + Balance.LoanAmountsCents[0], c.moneyCents);
            Assert.AreEqual(Simulation.LoanTotal(0), c.loanBalanceCents);
            Assert.IsFalse(sim.Execute(Command.TakeLoan(0)).ok, "only one loan at a time");

            c.moneyCents += 10_000_00; // rich enough to pay rent and every rate
            long spentBefore = sim.State.stats.spentCents;
            for (int d = 0; d < Balance.LoanDays; d++) ToNextMorning(sim);
            Assert.AreEqual(0, c.loanBalanceCents);
            Assert.AreEqual(0, c.dunningStage);
            long rentPaid = sim.State.log.Count(l => l.text.Contains("Garagenmiete")) * c.rentCents;
            Assert.GreaterOrEqual(sim.State.stats.spentCents - spentBefore, Simulation.LoanTotal(0));
            Assert.Greater(Simulation.LoanTotal(0), Balance.LoanAmountsCents[0], "the bank charges interest");
            Assert.GreaterOrEqual(rentPaid, 0);
        }

        [Test]
        public void BiggerLoans_NeedLevelAndReputation()
        {
            var sim = NewSim();
            Assert.IsFalse(sim.LoanAvailable(2, out _));
            sim.State.company.level = 3;
            sim.State.company.reputation = 50;
            Assert.IsTrue(sim.LoanAvailable(2, out _));
        }

        [Test]
        public void EarlyRepayment_ForgivesHalfTheRemainingInterest()
        {
            var sim = NewSim();
            Assert.IsTrue(sim.Execute(Command.TakeLoan(0)).ok);
            long owed = sim.State.company.loanBalanceCents;
            long pay = sim.EarlyRepayAmount();
            Assert.Less(pay, owed);
            Assert.Greater(pay, Balance.LoanAmountsCents[0]);
            Assert.IsTrue(sim.Execute(Command.RepayLoan()).ok);
            Assert.AreEqual(0, sim.State.company.loanBalanceCents);
        }

        [Test]
        public void MissedLoanRate_StartsDunning()
        {
            var sim = NewSim();
            Assert.IsTrue(sim.Execute(Command.TakeLoan(0)).ok);
            sim.State.company.moneyCents = 0;
            ToNextMorning(sim);
            Assert.AreEqual(1, sim.State.company.dunningStage);
            Assert.Greater(sim.State.company.debtCents, 0);
            Assert.IsFalse(sim.State.company.bankrupt);
        }

        [Test]
        public void RentAndLoanBouncingOnTheSameMorning_EscalateOnlyOnce()
        {
            var sim = NewSim();
            Assert.IsTrue(sim.Execute(Command.TakeLoan(0)).ok);
            var c = sim.State.company;
            c.moneyCents = 100_000_00;
            sim.AdvanceMinutes((int)(c.nextRentMinute - sim.State.minute) - 1); // earlier rates are paid
            c.moneyCents = 0;
            long debtBefore = c.debtCents;
            sim.AdvanceMinutes(1);                                             // rent and rate bounce together
            Assert.AreEqual(0, debtBefore);
            Assert.AreEqual(1, c.dunningStage);
            Assert.AreEqual(c.rentCents + Simulation.LoanRate(0) + Balance.ReminderFeeCents, c.debtCents);
        }

        [Test]
        public void Seizure_CoversDebtWithGoods_ButNeverTakesWorkTools()
        {
            var sim = NewSim();
            var c = sim.State.company;
            c.moneyCents = 2_000_00;
            for (int i = 0; i < 6; i++) Assert.IsTrue(sim.Execute(Command.Buy("gpu_t3")).ok || sim.Execute(Command.Buy("cpu_t3")).ok);
            c.moneyCents = 0;
            c.dunningStage = 3;
            c.lastDunningDay = 0;
            c.debtCents = 200_00;
            sim.AdvanceMinutes((int)(c.nextRentMinute - sim.State.minute));
            Assert.IsFalse(c.bankrupt, "the goods cover the debt");
            Assert.AreEqual(1, c.seizures);
            Assert.AreEqual(0, c.debtCents);
            Assert.AreEqual(0, c.dunningStage);
            Assert.IsTrue(sim.HasTool(ToolKind.Screwdriver));
            Assert.IsTrue(sim.HasTool(ToolKind.DiagnosticStick));
            Assert.IsTrue(sim.HasTool(ToolKind.InstallUsb));
        }

        [Test]
        public void Insolvency_WhenSeizureCannotCoverTheDebt()
        {
            var sim = NewSim();
            var c = sim.State.company;
            c.moneyCents = 0;
            c.dunningStage = 3;
            c.debtCents = 5_000_00;
            sim.AdvanceMinutes((int)(c.nextRentMinute - sim.State.minute));
            Assert.IsTrue(c.bankrupt);
        }

        [Test]
        public void Market_StaysInsideItsBand_AndShopUsesTheMarketPrice()
        {
            var sim = NewSim();
            var cpu = sim.Content.Part("cpu_t1");
            for (int d = 0; d < 40; d++)
            {
                sim.State.company.moneyCents = 100_000_00;
                ToNextMorning(sim);
                foreach (PartType t in System.Enum.GetValues(typeof(PartType)))
                {
                    int p = sim.MarketPercent(t);
                    Assert.That(p, Is.InRange(Balance.MarketMinPercent, Balance.MarketMaxPercent));
                }
            }
            long price = sim.MarketPrice(cpu);
            long before = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.Buy("cpu_t1")).ok);
            Assert.AreEqual(before - price, sim.State.company.moneyCents);
            Assert.Less(sim.UsedPrice(cpu), price);
        }

        [Test]
        public void UsedParts_HideTheirDefect_UntilTheyAreInAPc()
        {
            var sim = NewSim();
            sim.State.company.moneyCents = 100_000_00;
            for (int i = 0; i < 60; i++) Assert.IsTrue(sim.Execute(Command.BuyUsed("ram_t1")).ok);
            var used = sim.State.inventory.Where(i => i.used).ToList();
            Assert.AreEqual(60, used.Count);
            int broken = used.Count(i => i.defective);
            Assert.That(broken, Is.InRange(3, 25), "about one in five is broken");
            Assert.IsTrue(used.All(i => !i.KnownDefective), "nobody knows which ones yet");
            Assert.IsFalse(sim.Execute(Command.SellScrap()).ok, "unknown defects cannot be sold as scrap");
        }

        [Test]
        public void FastDelivery_GetsFiveStars_AndTheCustomerBecomesRegular()
        {
            var sim = NewSim();
            var offer = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            string customer = offer.customer;
            Assert.IsTrue(sim.Execute(Command.AcceptJob(offer.id)).ok);
            var pc = sim.State.Computer(offer.computerId);
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Workbench, 0)).ok);
            // instant repair: make the machine healthy (the honest repair path is covered by SimulationTests)
            foreach (var p in pc.parts) p.defective = false;
            pc.os = OsState.Ok;
            Assert.IsTrue(sim.Execute(Command.PowerTest(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Pickup, 0)).ok);
            Assert.AreEqual(1, sim.State.stats.ratingCount);
            Assert.AreEqual(5, sim.State.stats.ratingSum);
            Assert.Contains(customer, sim.State.regulars);
        }

        [Test]
        public void OldSaves_GetTheNewFieldsFilledIn()
        {
            var sim = NewSim();
            var s = sim.State;
            s.marketPercent = null;
            s.marketYesterday = null;
            s.regulars = null;
            s.facility = null;
            s.saveVersion = 1;
            var loaded = new Simulation(s, DefaultContent.Build());
            Assert.AreEqual(3, loaded.State.saveVersion);
            Assert.IsNotNull(loaded.State.facility?.cables);
            Assert.AreEqual(System.Enum.GetValues(typeof(PartType)).Length, loaded.State.marketPercent.Count);
            Assert.AreEqual(100, loaded.MarketPercent(PartType.Cpu));
            Assert.IsNotNull(loaded.State.regulars);
        }
    }
}
