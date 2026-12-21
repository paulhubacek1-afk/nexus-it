using System.Linq;
using NexusIT.Core;
using NUnit.Framework;

namespace NexusIT.Tests
{
    /// <summary>Phase 4: applicants, hiring, salaries, technicians repairing on their own, fatigue, motivation, admins.</summary>
    public class StaffTests
    {
        /// <summary>Renovated garage (2 workbenches), level 2, 08:00 on day 1, plenty of money.</summary>
        static Simulation StaffSim(long money = 5_000_00)
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 4242, "Test-IT");
            var c = sim.State.company;
            c.level = 2;
            c.garageLevel = 2;
            c.reputation = 40;
            c.moneyCents = money;
            c.nextRentMinute = long.MaxValue;   // keep rent out of these tests
            return sim;
        }

        static EmployeeState Applicant(Simulation sim, EmployeeRole role = EmployeeRole.Technician, int skill = 5, int speed = 120)
        {
            var a = new EmployeeState
            {
                id = sim.State.nextId++, name = "Test Person", role = role, skill = skill, speedPercent = speed,
                salaryCents = 80_00, motivation = 80, status = EmployeeStatus.OffDuty,
            };
            sim.State.applicants.Add(a);
            return a;
        }

        static EmployeeState HireTech(Simulation sim, int skill = 5)
        {
            var a = Applicant(sim, EmployeeRole.Technician, skill);
            var r = sim.Execute(Command.Hire(a.id));
            Assert.IsTrue(r.ok, r.message);
            return sim.State.Employee(a.id);
        }

        [Test]
        public void Applicants_AppearFromLevel2()
        {
            var sim = Simulation.NewGame(DefaultContent.Build(), 1, "Test-IT");
            sim.AdvanceMinutes(5);
            Assert.AreEqual(0, sim.State.applicants.Count, "level 1: nobody applies yet");
            sim.State.company.level = 2;
            sim.AdvanceMinutes(1);
            Assert.AreEqual(Balance.ApplicantCount, sim.State.applicants.Count);
            Assert.IsTrue(sim.State.applicants.All(a => a.role == EmployeeRole.Technician), "no admins without a server room");
            Assert.IsTrue(sim.State.applicants.All(a => a.skill >= 1 && a.skill <= Balance.MaxSkill && a.salaryCents > 0));
        }

        [Test]
        public void Hire_TakesAFreeBench_AndOneBenchStaysWithThePlayer()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            Assert.AreEqual(1, e.bench, "the second bench");
            var second = Applicant(sim);
            Assert.IsFalse(sim.Execute(Command.Hire(second.id)).ok, "bench 0 stays the player's");

            sim.State.company.level = 1;
            var nobody = Simulation.NewGame(DefaultContent.Build(), 2, "X");
            var a = Applicant(nobody);
            Assert.IsFalse(nobody.Execute(Command.Hire(a.id)).ok, "level 1 cannot hire");
        }

        [Test]
        public void Technician_RepairsAndDeliversAJobAlone()
        {
            var sim = StaffSim();
            Bought(sim, "tool_av_usb");
            var e = HireTech(sim);
            var job = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            int delivered = sim.State.stats.jobsDelivered;

            sim.AdvanceMinutes(2);
            Assert.AreEqual(EmployeeStatus.Working, e.status);
            var pc = sim.State.Computer(e.computerId);
            Assert.AreEqual(SpotArea.Workbench, pc.area);
            Assert.AreEqual(e.bench, pc.spot);

            for (int i = 0; i < 600 && sim.State.stats.jobsDelivered == delivered; i++) sim.AdvanceMinutes(1);
            Assert.AreEqual(delivered + 1, sim.State.stats.jobsDelivered, "the technician finished the job");
            Assert.AreEqual(1, e.jobsDone);
            Assert.Greater(e.xp, 0);
            Assert.Greater(e.fatigue, 0f);
        }

        [Test]
        public void Player_CannotUseOrRaidAnEmployeesBench()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            var job = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            sim.AdvanceMinutes(1);
            var pc = sim.State.Computer(e.computerId);
            Assert.IsNotNull(pc);
            Assert.IsFalse(sim.Execute(Command.PickUp(pc.id)).ok, "someone is working on it");
            Assert.IsFalse(sim.Execute(Command.ToggleCase(pc.id)).ok);
        }

        [Test]
        public void NightIsOffDuty_AndWorkPauses()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            long toEvening = Balance.WorkEndHour * 60 - sim.State.minute % (24 * 60);
            sim.AdvanceMinutes((int)toEvening + 1);
            Assert.AreEqual(EmployeeStatus.OffDuty, e.status);
        }

        [Test]
        public void Salary_IsPaidInTheMorning_UnpaidSalaryBecomesDebtAndHurtsMood()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            long day = 24 * 60;
            long morning = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            sim.AdvanceMinutes((int)(morning - sim.State.minute));
            Assert.IsTrue(sim.State.log.Any(l => l.text.Contains("Gehälter")), "salary paid");

            sim.State.company.moneyCents = 0;
            float mood = e.motivation;
            sim.AdvanceMinutes((int)day);
            Assert.Greater(sim.State.company.debtCents, 0, "unpaid salary is a debt");
            Assert.Less(e.motivation, mood);
        }

        [Test]
        public void Motivation_AtZero_TheEmployeeQuits_AndThePcGoesBack()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            var job = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            // Keep a genuine repair open until payday. A free software reinstall could earn enough to pay wages.
            job.faultyParts.Clear();
            job.faultOs = OsState.Infected;
            Assert.IsFalse(sim.HasTool(ToolKind.AntivirusUsb));
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            long day = 24 * 60;
            long morning = (sim.State.minute / day + 1) * day + Balance.DayStartHour * 60;
            job.deadlineMinute = morning + 60;
            sim.AdvanceMinutes(1);
            Assert.AreEqual(job.computerId, e.computerId, "technician claimed the test job");
            e.motivation = 5;
            sim.State.company.moneyCents = 0;
            sim.AdvanceMinutes((int)(morning - sim.State.minute));
            Assert.IsNull(sim.State.Employee(e.id), "quit");
            var pc = sim.State.Computer(job.computerId);
            Assert.IsNotNull(pc, "the customer's device still exists");
            Assert.AreEqual(SpotArea.Intake, pc.area, "unfinished PC back on the intake shelf");
        }

        [Test]
        public void Fatigue_ForcesABreak()
        {
            var sim = StaffSim();
            var e = HireTech(sim);
            var job = sim.State.jobs.First(j => j.status == JobStatus.Offered);
            Assert.IsTrue(sim.Execute(Command.AcceptJob(job.id)).ok);
            sim.AdvanceMinutes(1);
            e.fatigue = Balance.RestAtFatigue;
            sim.AdvanceMinutes(1);
            Assert.AreEqual(EmployeeStatus.Resting, e.status);
            sim.AdvanceMinutes(Balance.RestMinutes + 1);
            Assert.AreNotEqual(EmployeeStatus.Resting, e.status);
            Assert.Less(e.fatigue, Balance.RestAtFatigue);
        }

        [Test]
        public void Training_RaisesSkill_PromotionNeedsExperience()
        {
            var sim = StaffSim();
            var e = HireTech(sim, skill: 2);
            long money = sim.State.company.moneyCents;
            Assert.IsTrue(sim.Execute(Command.Train(e.id)).ok);
            Assert.AreEqual(3, e.skill);
            Assert.AreEqual(money - Balance.TrainingCost(2), sim.State.company.moneyCents);
            Assert.AreEqual(EmployeeStatus.Training, e.status);

            Assert.IsFalse(sim.Execute(Command.Promote(e.id)).ok, "no experience yet");
            e.xp = Balance.RankXp[1];
            long salary = e.salaryCents;
            Assert.IsTrue(sim.Execute(Command.Promote(e.id)).ok);
            Assert.AreEqual(1, e.rank);
            Assert.Greater(e.salaryCents, salary);
        }

        [Test]
        public void Admin_PullsServersAfterOverload_AndResetsTheBreaker()
        {
            var sim = StaffSim(30_000_00);
            var c = sim.State.company;
            c.level = 5;
            c.reputation = 60;
            Assert.IsTrue(sim.Execute(Command.UpgradeGarage()).ok);
            Assert.IsTrue(sim.Execute(Command.PlaceFurniture("furn_rack", 0, 0, 0)).ok);
            int rack = sim.State.facility.furniture.Last().uid;

            var admin = Applicant(sim, EmployeeRole.ServerAdmin);
            Assert.IsTrue(sim.Execute(Command.Hire(admin.id)).ok);
            Assert.IsFalse(sim.Execute(Command.Hire(Applicant(sim, EmployeeRole.ServerAdmin).id)).ok, "one admin");

            for (int i = 0; i < 3; i++) Assert.IsTrue(sim.Execute(Command.InstallDevice(rack, i, Bought(sim, "dev_srv_basic"))).ok);
            Assert.IsTrue(sim.State.facility.breakerTripped);
            sim.AdvanceMinutes(11);
            Assert.IsFalse(sim.State.facility.breakerTripped, "admin switched it back on");
            Assert.AreEqual(2, sim.State.facility.devices.Count, "the newest server was pulled");
            Assert.IsTrue(sim.State.inventory.Any(i => i.defId == "dev_srv_basic"), "back in stock");
        }

        static int Bought(Simulation sim, string defId)
        {
            var r = sim.Execute(Command.Buy(defId));
            Assert.IsTrue(r.ok, r.message);
            return sim.State.inventory.Last(i => i.defId == defId).uid;
        }
    }
}
