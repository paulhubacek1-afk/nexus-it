using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    public class TutorialTests
    {
        /// <summary>
        /// A bot that does exactly what the guide says, nothing else. If the guide ever sends the player somewhere
        /// that does not work or misses a step, the bot gets stuck and the test fails.
        /// </summary>
        [TestCase(1)] [TestCase(7)] [TestCase(42)] [TestCase(99)] [TestCase(2024)] [TestCase(31337)]
        public void FollowingTheGuide_DeliversTheFirstJob(int seed)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), seed, "Tutorial-IT");
            // Exercise the non-starter offer as well, at the actual starting budget.
            sim.State.jobs.RemoveAll(j => j.introductory);
            int maxStep = 0;
            for (int guard = 0; guard < 60; guard++)
            {
                var step = Tutorial.Step(sim);
                if (!step.Active) break;
                Assert.That(step.index, Is.InRange(1, Tutorial.Steps));
                StringAssert.DoesNotContain("{{", step.text);
                maxStep = System.Math.Max(maxStep, step.index);
                Assert.IsTrue(Follow(sim, step), $"Schritt {step.index} ließ sich nicht ausführen: {step.text}");
            }
            Assert.IsFalse(Tutorial.Step(sim).Active, "die Anleitung endet");
            Assert.AreEqual(1, sim.State.stats.jobsDelivered, "mit dem ersten ausgelieferten Auftrag");
            Assert.AreEqual(Tutorial.Steps, maxStep);
        }

        static bool Follow(Simulation sim, TutorialStep step)
        {
            var s = sim.State;
            var pc = s.Computer(step.computerId);
            bool Ok(Command c) => sim.Execute(c).ok;
            switch (step.action)
            {
                case TutorialAction.AcceptJob:
                    return Ok(Command.AcceptJob(s.jobs.First(j => j.status == JobStatus.Offered).id));
                case TutorialAction.PickUp:
                case TutorialAction.PickUpRepaired:
                    return Ok(Command.PickUp(pc.id));
                case TutorialAction.PlaceOnBench:
                    return Ok(Command.Place(pc.id, SpotArea.Workbench, 0));
                case TutorialAction.Deliver:
                    return Ok(Command.Place(pc.id, SpotArea.Pickup, 0));
                case TutorialAction.Diagnose:
                    return Ok(Command.Diagnose(pc.id));
                case TutorialAction.OpenCase:
                case TutorialAction.CloseCase:
                    return Ok(Command.ToggleCase(pc.id));
                case TutorialAction.RemovePart:
                    StringAssert.Contains("halte {e}", step.text.ToLowerInvariant());
                    return Ok(Command.RemovePart(pc.id, step.part));
                case TutorialAction.BuyPart:
                    Assert.IsTrue(sim.FitsSlot(pc, step.part, sim.Content.Part(step.purchaseId)));
                    return Ok(Command.Buy(step.purchaseId));
                case TutorialAction.InstallPart:
                    StringAssert.Contains(step.part == PartType.Cooler ? "halte {F}" : "Halte {E}", step.text);
                    var item = s.inventory.First(i => i.kind == ItemKind.Part && !i.KnownDefective && sim.FitsSlot(pc, step.part, sim.Content.Part(i.defId)));
                    return Ok(Command.InstallPart(pc.id, step.part, item.uid));
                case TutorialAction.BuyAntivirus:
                    Assert.IsFalse(sim.HasTool(ToolKind.AntivirusUsb));
                    return Ok(Command.Buy(step.purchaseId));
                case TutorialAction.Scan:
                    Assert.IsTrue(sim.HasTool(ToolKind.AntivirusUsb));
                    return Ok(Command.RemoveVirus(pc.id));
                case TutorialAction.InstallOs:
                    return Ok(Command.InstallOs(pc.id));
                case TutorialAction.Test:
                    return Ok(Command.PowerTest(pc.id)) && pc.passedTest;
                default: return false;
            }
        }

        static ComputerState BenchFirst(Simulation sim, string modelId, PartType? broken, OsState os = OsState.Ok)
        {
            var job = sim.State.jobs[0];
            job.modelId = modelId;
            job.faultyParts.Clear();
            if (broken.HasValue) job.faultyParts.Add(broken.Value);
            job.faultOs = os;
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            var pc = sim.State.Computer(job.computerId);
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.Place(pc.id, SpotArea.Workbench, 0)).ok);
            Assert.IsTrue(sim.Execute(Command.Diagnose(pc.id)).ok);
            return pc;
        }

        [Test]
        public void StarterJob_NeedsNoPurchasesAndCanCoverFirstRent()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5);
            var job = sim.State.jobs.Single(j => j.introductory);
            Assert.AreEqual(OsState.Corrupted, job.faultOs);
            Assert.IsEmpty(job.faultyParts);
            Assert.Greater(job.offeredUntilMinute - sim.State.minute, Balance.OfferLifetimeMinutes);
            for (int i = 0; i < 20 && Tutorial.Step(sim).Active; i++)
            {
                var step = Tutorial.Step(sim);
                Assert.That(step.action, Is.Not.EqualTo(TutorialAction.BuyPart).And.Not.EqualTo(TutorialAction.BuyAntivirus));
                Assert.IsTrue(Follow(sim, step), step.text);
            }
            Assert.AreEqual(1, sim.State.stats.jobsDelivered);
            Assert.GreaterOrEqual(sim.State.company.moneyCents, sim.State.company.rentCents);
        }

        [Test]
        public void WrongGenerationInInventory_PromptsAFittingPurchase()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5);
            var pc = BenchFirst(sim, "pc_office_old", PartType.Ram);
            Assert.IsTrue(sim.State.inventory.Any(i => i.defId == "ram_t2"));
            Assert.IsTrue(sim.Execute(Command.ToggleCase(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.RemovePart(pc.id, PartType.Ram)).ok);
            var step = Tutorial.Step(sim);
            Assert.AreEqual(TutorialAction.BuyPart, step.action);
            Assert.AreEqual("ram_t1", step.purchaseId);
            StringAssert.Contains(sim.Content.Part("ram_t1").name, step.text);
        }

        [Test]
        public void VirusStep_ExplainsMissingToolBeforeSendingPlayerToKeyboard()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5);
            BenchFirst(sim, "pc_office_old", null, OsState.Infected);
            var step = Tutorial.Step(sim);
            Assert.AreEqual(TutorialAction.BuyAntivirus, step.action);
            Assert.IsTrue(Follow(sim, step));
            step = Tutorial.Step(sim);
            Assert.AreEqual(TutorialAction.Scan, step.action);
            StringAssert.Contains("halte {F}", step.text);
        }

        [Test]
        public void SuccessfulRepair_KeepsFinalStepWhileCarrying()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5);
            var pc = BenchFirst(sim, "pc_office_old", null, OsState.Corrupted);
            Assert.IsTrue(sim.Execute(Command.InstallOs(pc.id)).ok);
            Assert.IsTrue(sim.Execute(Command.PowerTest(pc.id)).ok);
            Assert.AreEqual(Tutorial.Steps, Tutorial.Step(sim).index);
            Assert.IsTrue(sim.Execute(Command.PickUp(pc.id)).ok);
            Assert.AreEqual(Tutorial.Steps, Tutorial.Step(sim).index);
            Assert.AreEqual(TutorialAction.Deliver, Tutorial.Step(sim).action);
        }

        [Test]
        public void AnotherPlayersDevice_DoesNotHideAUsableJob()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5);
            var a = sim.State.jobs[0];
            var b = sim.State.jobs[1];
            Assert.IsTrue(sim.Execute(Command.AcceptJob(a.id)).ok);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(b.id)).ok);
            var carried = Command.PickUp(a.computerId);
            carried.playerId = 2;
            Assert.IsTrue(sim.Execute(carried).ok);
            Assert.AreEqual(b.computerId, Tutorial.Step(sim).computerId);
            Assert.AreEqual(a.computerId, Tutorial.Step(sim, 2).computerId);
        }

        [Test]
        public void NoGuide_AfterTheFirstDeliveryOrForLoadedVeterans()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 5, "Profi");
            Assert.IsTrue(Tutorial.Step(sim).Active);
            Assert.AreEqual(1, Tutorial.Step(sim).index);
            sim.State.stats.jobsDelivered = 3;
            Assert.IsFalse(Tutorial.Step(sim).Active);
        }
    }
}
