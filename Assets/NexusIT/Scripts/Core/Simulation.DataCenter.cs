using System;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 6: the annex becomes a small data center. Servers turn electricity into heat; fans and air conditioners
    /// remove it. Hot rooms throttle hosting income and, above 45 °C, force an emergency shutdown. Devices wear out
    /// and can fail; the player repairs them, or the maintenance robot does. A drone pad brings far-away customers.
    /// </summary>
    public sealed partial class Simulation
    {
        static readonly string[] RemoteTowns = { "Linz", "Graz", "Salzburg", "Innsbruck", "Klagenfurt", "St. Pölten", "Wels", "Villach" };

        // ------------------------------------------------------------------ climate

        public int HeatWatts
        {
            get
            {
                if (F.breakerTripped) return 0;
                int w = 0;
                foreach (var d in F.devices) if (!d.failed && !F.overheated) w += DeviceWatts(Content.Device(d.defId));
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def == null || def.coolingWatts > 0) continue;   // coolers blow their own heat outside
                    if (def.kind == FurnitureKind.GpuCluster && F.overheated) continue;
                    w += def.watts;
                }
                return w;
            }
        }

        public int CoolingWatts
        {
            get
            {
                if (F.breakerTripped) return 0;
                int w = 0;
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def != null) w += def.coolingWatts;
                }
                return HasResearch(SoftwareCatalog.AiCooling) ? w * 125 / 100 : w;
            }
        }

        /// <summary>Where the room temperature is heading with the current heat and cooling.</summary>
        public float TargetTempC => Math.Max(18f, Balance.AmbientTempC + (HeatWatts - CoolingWatts) * Balance.TempPerExcessWatt);

        void UpdateTemperature()
        {
            float target = TargetTempC;
            F.roomTempC += (target - F.roomTempC) / Balance.TempResponseMinutes;

            if (!F.overheated && F.roomTempC >= Balance.ShutdownTempC)
            {
                F.overheated = true;
                Emit(SimEventType.DataCenter, 0, 2,
                    $"NOTABSCHALTUNG: {F.roomTempC:0} °C im Serverraum! Alle Server schalten sich ab, bis es unter {Balance.RestartTempC:0} °C ist. Mehr Kühlung aufstellen.", Tone.Bad);
                UpdateNetwork();
            }
            else if (F.overheated && F.roomTempC < Balance.RestartTempC)
            {
                F.overheated = false;
                Emit(SimEventType.DataCenter, 0, 1, $"Serverraum abgekühlt ({F.roomTempC:0} °C). Die Server fahren wieder hoch.", Tone.Good);
                UpdateNetwork();
            }

            if (!F.throttled && F.roomTempC >= Balance.ThrottleTempC)
            {
                F.throttled = true;
                Emit(SimEventType.DataCenter, 0, 1,
                    $"Serverraum zu warm ({F.roomTempC:0} °C): Die Server drosseln, Hosting bringt nur noch die Hälfte. Ventilator oder Klimagerät aufstellen.", Tone.Warning);
            }
            else if (F.throttled && F.roomTempC < Balance.ThrottleTempC - 2f)
            {
                F.throttled = false;
                Emit(SimEventType.DataCenter, 0, 1, $"Serverraum wieder im grünen Bereich ({F.roomTempC:0} °C).", Tone.Good);
            }
        }

        // ------------------------------------------------------------------ wear and failures

        void WearHour()
        {
            float extra = Math.Max(0f, F.roomTempC - 30f) * Balance.WearPerDegreeAbove30;
            foreach (var d in F.devices)
            {
                if (!d.online || d.failed) continue;
                d.health = Math.Max(0f, d.health - Balance.WearPerHour - extra);
                if (d.health >= Balance.FailureBelowHealth) continue;
                int perMille = (int)((Balance.FailureBelowHealth - d.health) * Balance.FailurePerMilleFactor);
                if (NextRange(0, 1000) >= perMille) continue;
                FailDevice(d);
            }
        }

        void FailDevice(RackDevice d)
        {
            d.failed = true;
            Emit(SimEventType.DataCenter, d.uid, 3,
                $"HARDWAREDEFEKT: {Content.ItemName(d.defId)} ist ausgefallen (Verschleiß). Am Rack reparieren{(HasRobot ? " – oder der Wartungsroboter kümmert sich" : "")}.", Tone.Bad);
            UpdateNetwork();
        }

        /// <summary>What the player pays to repair (failed) or service (worn) a device right now; 0 = nothing to do.</summary>
        public long ServiceCost(RackDevice d)
        {
            var def = Content.Device(d.defId);
            if (def == null) return 0;
            if (d.failed) return def.priceCents * Balance.RepairPercentOfPrice / 100;
            float missing = 100f - d.health;
            if (missing < 1f) return 0;
            return Math.Max(Balance.MinServiceCents, (long)(def.priceCents * missing * Balance.ServicePermillePerHealth / 1000f) / 50 * 50);
        }

        CommandResult ServiceDevice(int uid)
        {
            var d = DeviceByUid(uid);
            if (d == null) return CommandResult.Fail("Gerät nicht gefunden.");
            long cost = ServiceCost(d);
            if (cost <= 0) return CommandResult.Fail("Das Gerät ist in bestem Zustand.");
            if (F.robotStatus != RobotStatus.Docked && F.robotTarget == uid) return CommandResult.Fail("Der Wartungsroboter arbeitet schon daran.");
            if (State.company.moneyCents < cost) return CommandResult.Fail($"Benötigt {Money.Format(cost)} für Ersatzteile.");
            bool wasFailed = d.failed;
            Spend(cost, wasFailed ? $"Reparatur: {Content.ItemName(d.defId)}" : $"Wartung: {Content.ItemName(d.defId)}");
            d.failed = false;
            d.health = 100f;
            GainXp(wasFailed ? 15 : 5);
            Emit(SimEventType.DataCenter, d.uid, 4, null, Tone.Good);
            UpdateNetwork();
            return CommandResult.Ok(wasFailed ? $"{Content.ItemName(d.defId)} repariert und wieder in Betrieb." : $"{Content.ItemName(d.defId)} gewartet: wieder 100 %.");
        }

        // ------------------------------------------------------------------ maintenance robot

        public PlacedFurniture RobotDock
        {
            get
            {
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def != null && def.kind == FurnitureKind.RobotDock) return f;
                }
                return null;
            }
        }

        public bool HasRobot => RobotDock != null;

        RackDevice RobotPickTarget()
        {
            RackDevice best = null;
            foreach (var d in F.devices)
            {
                if (d.failed) return d;
                if (d.health < Balance.RobotServiceBelowHealth && (best == null || d.health < best.health)) best = d;
            }
            return best;
        }

        void SetRobot(RobotStatus status, int target, long phaseEnd)
        {
            F.robotStatus = status;
            F.robotTarget = target;
            F.robotPhaseEnd = phaseEnd;
            Emit(SimEventType.RobotChanged, target, (int)status, null, Tone.Neutral);
        }

        void RobotMinute()
        {
            if (!HasRobot)
            {
                if (F.robotStatus != RobotStatus.Docked) SetRobot(RobotStatus.Docked, 0, 0);
                return;
            }
            var target = F.robotTarget != 0 ? DeviceByUid(F.robotTarget) : null;
            switch (F.robotStatus)
            {
                case RobotStatus.Docked:
                    if (State.minute % 5 != 0 || F.breakerTripped) return;
                    var pick = RobotPickTarget();
                    if (pick == null || State.company.moneyCents < ServiceCost(pick) / 2) return;
                    SetRobot(RobotStatus.Moving, pick.uid, State.minute + Balance.RobotTravelMinutes);
                    break;

                case RobotStatus.Moving:
                    if (target == null || ServiceCost(target) <= 0) { SetRobot(RobotStatus.Returning, 0, State.minute + Balance.RobotTravelMinutes); return; }
                    if (State.minute < F.robotPhaseEnd) return;
                    SetRobot(RobotStatus.Working, target.uid, State.minute + (target.failed ? Balance.RobotRepairMinutes : Balance.RobotServiceMinutes));
                    break;

                case RobotStatus.Working:
                    if (target == null || ServiceCost(target) <= 0) { SetRobot(RobotStatus.Returning, 0, State.minute + Balance.RobotTravelMinutes); return; }
                    if (State.minute < F.robotPhaseEnd) return;
                    long cost = ServiceCost(target) / 2;
                    if (State.company.moneyCents < cost)
                    {
                        if (!F.robotNoMoneyWarned)
                            Emit(SimEventType.DataCenter, target.uid, 0, "Der Wartungsroboter kann keine Ersatzteile kaufen – das Konto reicht nicht.", Tone.Warning);
                        F.robotNoMoneyWarned = true;
                    }
                    else
                    {
                        F.robotNoMoneyWarned = false;
                        bool wasFailed = target.failed;
                        Spend(cost, $"Wartungsroboter: {Content.ItemName(target.defId)}");
                        target.failed = false;
                        target.health = 100f;
                        Emit(SimEventType.DataCenter, target.uid, 4,
                            wasFailed ? $"Der Wartungsroboter hat {Content.ItemName(target.defId)} repariert ({Money.Format(cost)} Teile)." : null, Tone.Good);
                        UpdateNetwork();
                    }
                    SetRobot(RobotStatus.Returning, target.uid, State.minute + Balance.RobotTravelMinutes);
                    break;

                case RobotStatus.Returning:
                    if (State.minute < F.robotPhaseEnd) return;
                    SetRobot(RobotStatus.Docked, 0, 0);
                    break;
            }
        }

        // ------------------------------------------------------------------ drone pad

        CommandResult BuyDronePad()
        {
            var c = State.company;
            if (c.dronePad) return CommandResult.Fail("Der Landeplatz steht schon.");
            if (c.level < Balance.DronePadMinLevel) return CommandResult.Fail($"Benötigt Firmenlevel {Balance.DronePadMinLevel}.");
            if (c.moneyCents < Balance.DronePadCostCents) return CommandResult.Fail($"Benötigt {Money.Format(Balance.DronePadCostCents)}.");
            Spend(Balance.DronePadCostCents, "Lieferdrohne mit Landeplatz");
            c.dronePad = true;
            GainXp(60);
            Emit(SimEventType.DroneFlight, 0, 2, "Lieferdrohne startklar! Ab jetzt fragen auch Fernkunden aus ganz Österreich an – die Drohne holt und bringt ihre Geräte.", Tone.Good);
            return CommandResult.Ok();
        }
    }
}
