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
            sim.State.company.moneyCents = 5_000_00; // enough for any spare part; the guide itself is under test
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
            Assert.GreaterOrEqual(maxStep, 7);
        }

        static bool Follow(Simulation sim, TutorialStep step)
        {
            var s = sim.State;
            var job = s.jobs.FirstOrDefault(j => j.status == JobStatus.Accepted || j.status == JobStatus.Repaired);
            var pc = job != null ? s.Computer(job.computerId) : null;
            bool Ok(Command c) => sim.Execute(c).ok;
            switch (step.index)
            {
                case 1: return Ok(Command.AcceptJob(s.jobs.First(j => j.status == JobStatus.Offered).id));
                case 2: return Ok(Command.PickUp(pc.id));
                case 3: return Ok(Command.Place(pc.id, job.status == JobStatus.Repaired ? SpotArea.Pickup : SpotArea.Workbench, 0));
                case 4: return Ok(Command.Diagnose(pc.id));
                case 5: return Ok(Command.ToggleCase(pc.id));
                case 6:
                    if (step.text.Contains("Kühler") && step.text.Contains("abnehmen")) return Ok(Command.RemovePart(pc.id, PartType.Cooler));
                    var broken = pc.parts.FirstOrDefault(p => !p.IsEmpty && p.defective);
                    if (step.text.Contains("ausbauen")) return Ok(Command.RemovePart(pc.id, broken.slot));
                    if (step.text.Contains("Ersatzteil") || step.text.Contains("einbauen"))
                    {
                        var slot = pc.parts.Where(p => p.IsEmpty).OrderBy(p => p.slot == PartType.Cooler ? 1 : 0).First().slot;
                        var item = s.inventory.LastOrDefault(i => i.kind == ItemKind.Part && !i.defective && sim.Content.Part(i.defId)?.type == slot);
                        if (step.text.Contains("Ersatzteil"))
                        {
                            Assert.IsNull(item, "die Anleitung sagt 'kaufen', obwohl ein Teil da ist");
                            return Ok(Command.Buy(sim.Content.Model(pc.modelId).partIds[(int)slot]));
                        }
                        return item != null && Ok(Command.InstallPart(pc.id, slot, item.uid));
                    }
                    if (step.text.Contains("Viren"))
                    {
                        if (!sim.HasTool(ToolKind.AntivirusUsb)) Assert.IsTrue(Ok(Command.Buy("tool_av_usb")));
                        return Ok(Command.RemoveVirus(pc.id));
                    }
                    if (step.text.Contains("Betriebssystem")) return Ok(Command.InstallOs(pc.id));
                    return false;
                case 7:
                    if (pc.caseOpen) return Ok(Command.ToggleCase(pc.id));
                    sim.Execute(Command.PowerTest(pc.id));
                    return pc.passedTest;
                case 8: return Ok(Command.PickUp(pc.id));
            }
            return false;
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
