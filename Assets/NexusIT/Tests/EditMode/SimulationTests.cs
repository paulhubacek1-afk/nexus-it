using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    public class SimulationTests
    {
        Simulation NewSim(int seed = 1234) => Simulation.NewGame(DefaultContent.Build(), seed, "Test-IT");

        static Command WithPlayer(Command c, int player = 0) { c.playerId = player; return c; }

        ComputerState AcceptAndBench(Simulation sim)
        {
            var offer = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(offer.id)).ok);
            var pc = sim.State.Computer(offer.computerId);
            Assert.IsTrue(sim.Execute(WithPlayer(Command.PickUp(pc.id))).ok);
            Assert.IsTrue(sim.Execute(WithPlayer(Command.Place(pc.id, SpotArea.Workbench, 0))).ok);
            return pc;
        }

        /// <summary>Repairs the computer the honest way: buy matching parts and swap every defective one.</summary>
        void Repair(Simulation sim, ComputerState pc)
        {
            var model = sim.Content.Model(pc.modelId);
            Assert.IsTrue(sim.Execute(Command.Diagnose(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            foreach (var slot in pc.parts.Where(p => p.defective).Select(p => p.slot).ToList())
            {
                string partId = model.partIds[(int)slot];
                sim.State.company.moneyCents += sim.MarketPrice(sim.Content.Part(partId)); // test budget
                Assert.IsTrue(sim.Execute(Command.Buy(partId)).ok);
                InventoryItem cooler = null;
                if (slot == PartType.Cpu)
                {
                    // The cooler sits on top of the CPU and has to come off first.
                    Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Cooler)).ok);
                    cooler = sim.State.inventory.Last();
                }
                Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, slot)).ok);
                var item = sim.State.inventory.Last(i => i.defId == partId && !i.defective);
                var r = sim.Execute(Command.InstallPart(pc.id, slot, item.uid));
                Assert.IsTrue(r.ok, r.message);
                if (cooler != null) Assert.IsTrue(sim.Execute(Command.InstallPart(pc.id, PartType.Cooler, cooler.uid)).ok);
            }
            if (pc.os == OsState.Infected)
            {
                sim.State.company.moneyCents += 40_00;
                Assert.IsTrue(sim.Execute(Command.Buy("tool_av_usb")).ok);
                Assert.IsTrue(sim.Execute(Command.RemoveVirus(pc.id)).ok);
            }
            else if (pc.os != OsState.Ok)
            {
                var r = sim.Execute(Command.InstallOs(pc.id));
                Assert.IsTrue(r.ok, r.message);
            }
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
        }

        [Test]
        public void NewGame_StartsInTheGarageWithLittleMoneyAndTwoOffers()
        {
            var sim = NewSim();
            Assert.AreEqual(Balance.StartMoneyCents, sim.State.company.moneyCents);
            Assert.AreEqual(2, sim.State.jobs.Count(j => j.status == JobStatus.Offered));
            Assert.AreEqual(1, sim.State.company.garageLevel);
            Assert.IsTrue(sim.HasTool(ToolKind.Screwdriver));
        }

        [Test]
        public void FullRepairLoop_PaysMoneyXpAndReputation()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            var job = sim.State.Job(pc.jobId);
            Assert.IsFalse(sim.Execute(Command.PowerTest(pc.id)).ok, "a fresh customer PC must be broken");

            Repair(sim, pc);
            var test = sim.Execute(Command.PowerTest(pc.id));
            Assert.IsTrue(test.ok, pc.lastTestResult);
            Assert.AreEqual(JobStatus.Repaired, job.status);

            long moneyBefore = sim.State.company.moneyCents;
            int repBefore = sim.State.company.reputation;
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Pickup, 0)).ok);

            Assert.Greater(sim.State.company.moneyCents, moneyBefore);
            Assert.Greater(sim.State.company.reputation, repBefore);
            Assert.Greater(sim.State.company.xp, 0);
            Assert.IsNull(sim.State.Computer(pc.id));
            Assert.AreEqual(1, sim.State.stats.jobsDelivered);
        }

        [Test]
        public void BrokenComputer_CannotBePlacedInPickupShelf()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsFalse(sim.Execute(Command.Place(pc.id, SpotArea.Pickup, 0)).ok);
        }

        [Test]
        public void OpeningTestedComputer_RequiresRetestBeforeDelivery()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Repair(sim, pc);
            var job = sim.State.Job(pc.jobId);
            Assert.IsTrue(sim.Execute(Command.PowerTest(pc.id)).ok);
            long balance = sim.State.company.moneyCents;

            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.AreEqual(JobStatus.Accepted, job.status);
            Assert.IsFalse(sim.ReadyForPickup(pc));
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsFalse(sim.Execute(Command.Place(pc.id, SpotArea.Pickup, 0)).ok);
            Assert.AreEqual(balance, sim.State.company.moneyCents);

            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Workbench, 0)).ok);
            var test = sim.Execute(Command.PowerTest(pc.id));
            Assert.IsFalse(test.ok);
            StringAssert.Contains("Seitenwand", test.message);
            Assert.AreEqual(JobStatus.Accepted, job.status);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.PowerTest(pc.id)).ok);
            Assert.IsTrue(sim.ReadyForPickup(pc));
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Pickup, 0)).ok);
            Assert.AreEqual(1, sim.State.stats.jobsDelivered);
        }

        [Test]
        public void OldRepairState_LoadsWithNoStaleDeliveryApproval()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            var job = sim.State.Job(pc.jobId);
            job.status = JobStatus.Repaired;
            pc.passedTest = true;
            pc.caseOpen = true;
            var loaded = new Simulation(sim.State, sim.Content);
            Assert.AreEqual(JobStatus.Accepted, job.status);
            Assert.IsFalse(loaded.ReadyForPickup(pc));
        }

        [Test]
        public void DisconnectedGuestReturnsComputerWhenAShelfSpotFrees()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(WithPlayer(Command.PickUp(pc.id), 2)).ok);
            sim.State.computers.Add(new ComputerState { id = 10000, area = SpotArea.Workbench, spot = 0 });
            for (int i = 0; i < Balance.IntakeSpots; i++)
                sim.State.computers.Add(new ComputerState { id = 10001 + i, area = SpotArea.Intake, spot = i });

            Assert.IsTrue(sim.Execute(Command.ReleaseCarried(2)).ok);
            Assert.AreEqual(SpotArea.Carried, pc.area);
            Assert.AreEqual(-1, pc.carriedBy, "the next peer reusing ID 2 must not own this device");
            sim.AdvanceMinutes(1);
            Assert.AreEqual(SpotArea.Carried, pc.area);
            sim.State.computers.Remove(sim.State.ComputerAt(SpotArea.Intake, 0));
            sim.AdvanceMinutes(1);
            Assert.AreSame(pc, sim.State.ComputerAt(SpotArea.Intake, 0));
        }

        [Test]
        public void ReopeningSavedCompanyReturnsRemoteDevicesButKeepsHostsOwn()
        {
            var sim = NewSim();
            var hostPc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(Command.PickUp(hostPc.id)).ok);
            var offer = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(offer.id)).ok);
            var guestPc = sim.State.Computer(offer.computerId);
            Assert.IsTrue(sim.Execute(WithPlayer(Command.PickUp(guestPc.id), 3)).ok);
            var loaded = new Simulation(sim.State, sim.Content);
            loaded.ReleaseRemoteComputers();
            Assert.AreEqual(SpotArea.Intake, guestPc.area);
            Assert.AreEqual(SpotArea.Carried, hostPc.area);
            Assert.AreEqual(0, hostPc.carriedBy);
        }

        [Test]
        public void Buying_WithoutMoney_IsRejected_AndMoneyNeverGoesNegative()
        {
            var sim = NewSim();
            sim.State.company.moneyCents = 5_00;
            var r = sim.Execute(Command.Buy("gpu_t3"));
            Assert.IsFalse(r.ok);
            Assert.AreEqual(5_00, sim.State.company.moneyCents);
        }

        [Test]
        public void CpuAndCooler_MustBeHandledInTheRightOrder()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.IsFalse(sim.Execute(Command.RemovePart(pc.id, PartType.Cpu)).ok, "CPU must not come out under the cooler");
            Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Cooler)).ok);
            var cooler = sim.State.inventory.Last();
            Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Cpu)).ok);
            Assert.IsFalse(sim.Execute(Command.InstallPart(pc.id, PartType.Cooler, cooler.uid)).ok, "cooler needs a CPU");
        }

        [Test]
        public void SwappingGoodPartsBackAndForth_GivesNoXp()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            var good = pc.parts.First(p => !p.defective && p.slot != PartType.Cpu && p.slot != PartType.Cooler).slot;
            int xp = sim.State.company.xp;
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, good)).ok);
                Assert.IsTrue(sim.Execute(Command.InstallPart(pc.id, good, sim.State.inventory.Last().uid)).ok);
            }
            Assert.AreEqual(xp, sim.State.company.xp);
        }

        [Test]
        public void InstallPart_RejectsWrongGeneration()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            var model = sim.Content.Model(pc.modelId);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Ram)).ok);
            string wrong = model.boardTier == 1 ? "ram_t3" : "ram_t1";
            sim.State.company.moneyCents += 100_00;
            Assert.IsTrue(sim.Execute(Command.Buy(wrong)).ok);
            var item = sim.State.inventory.Last(i => i.defId == wrong);
            Assert.IsFalse(sim.Execute(Command.InstallPart(pc.id, PartType.Ram, item.uid)).ok);
        }

        [Test]
        public void ReplacingStorage_RemovesTheOperatingSystem()
        {
            var sim = NewSim();
            var pc = AcceptAndBench(sim);
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Storage)).ok);
            Assert.AreEqual(OsState.Missing, pc.os);
        }

        [Test]
        public void UnpaidRent_EscalatesThroughDunningToBankruptcy()
        {
            var sim = NewSim();
            sim.State.company.moneyCents = 0;
            int interval = Balance.RentIntervalDays * 24 * 60;
            sim.AdvanceMinutes(interval);
            Assert.AreEqual(1, sim.State.company.dunningStage);
            sim.AdvanceMinutes(interval);
            Assert.AreEqual(2, sim.State.company.dunningStage);
            Assert.AreEqual(Balance.RentCents * 2 + Balance.DunningFeeCents, sim.State.company.debtCents);
            sim.AdvanceMinutes(interval);
            Assert.AreEqual(3, sim.State.company.dunningStage);
            Assert.IsFalse(sim.State.company.bankrupt);
            sim.AdvanceMinutes(interval);
            Assert.IsTrue(sim.State.company.bankrupt);
            Assert.IsFalse(sim.Execute(Command.Buy("ram_t1")).ok, "a bankrupt company can't act");
        }

        [Test]
        public void PayDebt_ClearsDunning()
        {
            var sim = NewSim();
            sim.State.company.moneyCents = 0;
            sim.AdvanceMinutes(Balance.RentIntervalDays * 24 * 60);
            sim.State.company.moneyCents = 1_000_00;
            Assert.IsTrue(sim.Execute(Command.PayDebt()).ok);
            Assert.AreEqual(0, sim.State.company.dunningStage);
            Assert.AreEqual(0, sim.State.company.debtCents);
        }

        [Test]
        public void GarageUpgrade_NeedsLevelReputationAndMoney_ThenAddsWorkbench()
        {
            var sim = NewSim();
            var c = sim.State.company;
            c.moneyCents = 5_000_00;
            Assert.IsFalse(sim.Execute(Command.UpgradeGarage()).ok, "level 1 is not enough");
            c.level = 2;
            c.reputation = 40;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.AreEqual(2, c.garageLevel);
            Assert.AreEqual(2, Balance.WorkbenchSpots(c.garageLevel));
        }

        [Test]
        public void MissedDeadline_FailsJobAndCostsReputation()
        {
            var sim = NewSim();
            sim.State.company.moneyCents = 100_000_00; // keep rent out of the way
            var pc = AcceptAndBench(sim);
            var job = sim.State.Job(pc.jobId);
            int rep = sim.State.company.reputation;
            sim.AdvanceMinutes((int)(job.deadlineMinute - sim.State.minute) + 1);
            Assert.IsNull(sim.State.Job(job.id));
            Assert.IsNull(sim.State.Computer(pc.id));
            Assert.Less(sim.State.company.reputation, rep);
        }

        [Test]
        public void SameSeed_GivesSameJobs()
        {
            var a = NewSim(99);
            var b = NewSim(99);
            a.AdvanceMinutes(600);
            b.AdvanceMinutes(600);
            CollectionAssert.AreEqual(a.State.jobs.Select(j => j.symptom).ToList(), b.State.jobs.Select(j => j.symptom).ToList());
        }

        [Test]
        public void ManyRandomJobs_AreAllRepairable()
        {
            for (int seed = 1; seed <= 40; seed++)
            {
                var sim = NewSim(seed);
                sim.State.company.moneyCents = 100_000_00;
                var pc = AcceptAndBench(sim);
                Repair(sim, pc);
                Assert.IsTrue(sim.Execute(Command.PowerTest(pc.id)).ok, $"seed {seed}: {pc.lastTestResult}");
            }
        }

        [Test]
        public void MoneyFormat_IsGerman()
        {
            Assert.AreEqual("1.200 €", Money.Format(1_200_00));
            Assert.AreEqual("12,50 €", Money.Format(12_50));
            Assert.AreEqual("-300 €", Money.Format(-300_00));
        }
    }
}
