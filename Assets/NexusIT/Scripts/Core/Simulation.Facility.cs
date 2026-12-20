using System;
using System.Collections.Generic;

namespace NexusIT.Core
{
    /// <summary>
    /// Phase 3: the annex behind the garage. Furniture on a 1 m grid, racks with switches and servers,
    /// patch cables to the building's fiber router, one electric circuit with a breaker, hosting income
    /// per online server and a daily electricity bill.
    /// </summary>
    public sealed partial class Simulation
    {
        /// <summary>Device id of the building's fiber router (fixed on the annex wall).</summary>
        public const int RouterDeviceId = 0;

        FacilityState F => State.facility;

        public bool HasAnnex => State.company.garageLevel >= 3;

        // ------------------------------------------------------------------ queries

        public PlacedFurniture FurnitureByUid(int uid)
        {
            foreach (var f in F.furniture) if (f.uid == uid) return f;
            return null;
        }

        public RackDevice DeviceByUid(int uid)
        {
            foreach (var d in F.devices) if (d.uid == uid) return d;
            return null;
        }

        public RackDevice DeviceInRack(int rackUid, int slot)
        {
            foreach (var d in F.devices) if (d.rackUid == rackUid && d.slot == slot) return d;
            return null;
        }

        public CableLink CableAt(int device, int port)
        {
            foreach (var c in F.cables)
                if ((c.deviceA == device && c.portA == port) || (c.deviceB == device && c.portB == port)) return c;
            return null;
        }

        public int PortCount(int device)
        {
            if (device == RouterDeviceId) return HasAnnex ? Balance.RouterPorts : 0;
            var d = DeviceByUid(device);
            var def = d != null ? Content.Device(d.defId) : null;
            return def != null ? def.ports : 0;
        }

        public string DeviceName(int device)
        {
            if (device == RouterDeviceId) return "Glasfaser-Router";
            var d = DeviceByUid(device);
            return d != null ? Content.ItemName(d.defId) : "Gerät";
        }

        public static void Footprint(FurnitureDef def, int rot, out int sx, out int sz)
        {
            bool turned = (rot & 1) == 1;
            sx = turned ? def.sizeZ : def.sizeX;
            sz = turned ? def.sizeX : def.sizeZ;
        }

        public bool WorkbenchExists(int spot)
        {
            if (spot == 0) return true;
            if (spot == 1) return State.company.garageLevel >= 2;
            foreach (var f in F.furniture) if (f.spot == spot) return true;
            return false;
        }

        public int CircuitCapacity => Balance.CircuitWatts[Math.Min(F.circuitLevel, Balance.CircuitWatts.Length - 1)];

        public int PowerLoad
        {
            get
            {
                int w = 0;
                foreach (var d in F.devices)
                {
                    w += DeviceWatts(Content.Device(d.defId));
                }
                foreach (var f in F.furniture)
                {
                    var def = Content.Furniture(f.defId);
                    if (def != null) w += def.watts;
                }
                return w;
            }
        }

        public long HostingIncomePerHour
        {
            get
            {
                long sum = 0;
                foreach (var d in F.devices)
                {
                    var def = Content.Device(d.defId);
                    if (d.online && def != null) sum += def.incomeCentsPerHour;
                }
                return sum;
            }
        }

        /// <summary>Validates a placement on the annex grid. Used by the command and by the build-mode preview.</summary>
        public bool CanPlace(string defId, int x, int z, int rot, out string reason)
        {
            reason = null;
            var def = Content.Furniture(defId);
            if (def == null) { reason = "Unbekanntes Möbelstück."; return false; }
            if (!HasAnnex) { reason = "Erst den Anbau bauen."; return false; }
            if (def.kind == FurnitureKind.RobotDock && HasRobot) { reason = "Ein Wartungsroboter reicht für den Raum."; return false; }
            Footprint(def, rot, out int sx, out int sz);
            if (x < 0 || z < 0 || x + sx > Balance.AnnexCellsX || z + sz > Balance.AnnexCellsZ) { reason = "Passt nicht in den Raum."; return false; }
            for (int cx = x; cx < x + sx; cx++)
            for (int cz = z; cz < z + sz; cz++)
            {
                if (Balance.AnnexCellBlocked(cx, cz)) { reason = "Der Durchgang zur Garage muss frei bleiben."; return false; }
                if (OccupiedBy(cx, cz) != null) { reason = "Hier steht schon etwas."; return false; }
            }
            return true;
        }

        public PlacedFurniture OccupiedBy(int cx, int cz)
        {
            foreach (var f in F.furniture)
            {
                var def = Content.Furniture(f.defId);
                if (def == null) continue;
                Footprint(def, f.rot, out int sx, out int sz);
                if (cx >= f.x && cx < f.x + sx && cz >= f.z && cz < f.z + sz) return f;
            }
            return null;
        }

        /// <summary>Why a device is offline, or null when it is online.</summary>
        public string OfflineReason(RackDevice d)
        {
            if (F.breakerTripped) return "kein Strom (Sicherung)";
            if (d.failed) return "Hardwaredefekt – reparieren";
            if (F.overheated) return "Überhitzung – Notabschaltung";
            if (d.online) return null;
            bool cabled = false;
            int ports = PortCount(d.uid);
            for (int p = 0; p < ports; p++) if (CableAt(d.uid, p) != null) cabled = true;
            return cabled ? "keine Verbindung zum Router" : "kein Netzwerkkabel";
        }

        // ------------------------------------------------------------------ commands

        CommandResult BuyDevice(string defId)
        {
            var def = Content.Device(defId);
            if (def == null) return CommandResult.Fail("Unbekannter Artikel.");
            if (!HasAnnex) return CommandResult.Fail("Server brauchen den Anbau mit Glasfaser-Anschluss.");
            if (State.company.level < def.minLevel) return CommandResult.Fail($"Benötigt Firmenlevel {def.minLevel}.");
            if (State.company.moneyCents < def.priceCents) return CommandResult.Fail("Nicht genug Geld auf dem Konto.");
            Spend(def.priceCents, $"Einkauf: {def.name}");
            AddItem(defId, ItemKind.Device, false);
            return CommandResult.Ok($"{def.name} gekauft. Er liegt im Inventar – am Rack einbauen.");
        }

        CommandResult PlaceFurniture(string defId, int x, int z, int rot)
        {
            rot = ((rot % 4) + 4) % 4;
            var def = Content.Furniture(defId);
            if (def == null) return CommandResult.Fail("Unbekanntes Möbelstück.");
            if (State.company.level < def.minLevel) return CommandResult.Fail($"Benötigt Firmenlevel {def.minLevel}.");
            if (!CanPlace(defId, x, z, rot, out string reason)) return CommandResult.Fail(reason);
            if (State.company.moneyCents < def.priceCents) return CommandResult.Fail($"Benötigt {Money.Format(def.priceCents)}.");

            var f = new PlacedFurniture { uid = State.nextId++, defId = defId, x = x, z = z, rot = rot };
            if (def.kind == FurnitureKind.Workbench)
            {
                int spot = 2;
                while (WorkbenchExists(spot)) spot++;
                f.spot = spot;
            }
            Spend(def.priceCents, $"Ausbau: {def.name}");
            F.furniture.Add(f);
            Emit(SimEventType.FurnitureChanged, f.uid, 1, null, Tone.Neutral);
            return CommandResult.Ok($"{def.name} aufgestellt.");
        }

        CommandResult RemoveFurniture(int uid)
        {
            var f = FurnitureByUid(uid);
            if (f == null) return CommandResult.Fail("Nicht gefunden.");
            var def = Content.Furniture(f.defId);
            if (f.spot >= 0)
            {
                if (State.ComputerAt(SpotArea.Workbench, f.spot) != null) return CommandResult.Fail("Erst das Gerät von der Werkbank nehmen.");
                if (State.BenchOwner(f.spot) is EmployeeState owner) return CommandResult.Fail($"Das ist die Werkbank von {owner.name}.");
            }
            foreach (var d in F.devices) if (d.rackUid == uid) return CommandResult.Fail("Erst alle Geräte aus dem Rack ausbauen.");

            F.furniture.Remove(f);
            long refund = def != null ? def.priceCents * Balance.FurnitureRefundPercent / 100 : 0;
            if (refund > 0) Earn(refund, $"Abbau: {def.name} verkauft");
            Emit(SimEventType.FurnitureChanged, uid, 0, null, Tone.Neutral);
            return CommandResult.Ok($"Abgebaut und für {Money.Format(refund)} verkauft.");
        }

        CommandResult InstallDevice(int rackUid, int slot, int itemUid)
        {
            var rack = FurnitureByUid(rackUid);
            var rackDef = rack != null ? Content.Furniture(rack.defId) : null;
            if (rackDef == null || rackDef.kind != FurnitureKind.ServerRack) return CommandResult.Fail("Kein Rack.");
            if (slot < 0 || slot >= Balance.RackSlots) return CommandResult.Fail("Diesen Einschub gibt es nicht.");
            if (DeviceInRack(rackUid, slot) != null) return CommandResult.Fail("Der Einschub ist belegt.");
            var item = State.Item(itemUid);
            if (item == null || item.kind != ItemKind.Device) return CommandResult.Fail("Dieses Gerät ist nicht im Inventar.");
            var def = Content.Device(item.defId);
            if (def == null) return CommandResult.Fail("Unbekanntes Gerät.");

            State.inventory.Remove(item);
            var d = new RackDevice { uid = State.nextId++, defId = item.defId, rackUid = rackUid, slot = slot };
            F.devices.Add(d);
            Emit(SimEventType.InventoryChanged, item.uid, 0, null, Tone.Neutral);
            Emit(SimEventType.DevicesChanged, d.uid, 1, null, Tone.Neutral);
            CheckPower();
            UpdateNetwork();
            return CommandResult.Ok($"{def.name} eingebaut. Jetzt mit dem Netzwerk verkabeln.");
        }

        CommandResult RemoveDevice(int deviceUid)
        {
            var d = DeviceByUid(deviceUid);
            if (d == null) return CommandResult.Fail("Gerät nicht gefunden.");
            bool hadCables = F.cables.RemoveAll(c => c.deviceA == deviceUid || c.deviceB == deviceUid) > 0;
            F.devices.Remove(d);
            AddItem(d.defId, ItemKind.Device, false);
            if (hadCables) Emit(SimEventType.CablesChanged, deviceUid, 0, null, Tone.Neutral);
            Emit(SimEventType.DevicesChanged, deviceUid, 0, null, Tone.Neutral);
            UpdateNetwork();
            return CommandResult.Ok($"{Content.ItemName(d.defId)} ausgebaut und ins Inventar gelegt.");
        }

        CommandResult ConnectCable(int devA, int portA, int devB, int portB)
        {
            if (!HasAnnex) return CommandResult.Fail("Kein Netzwerk vorhanden.");
            if (devA == devB) return CommandResult.Fail("Ein Kabel braucht zwei verschiedene Geräte.");
            if (portA < 0 || portA >= PortCount(devA) || portB < 0 || portB >= PortCount(devB)) return CommandResult.Fail("Diesen Port gibt es nicht.");
            if (CableAt(devA, portA) != null || CableAt(devB, portB) != null) return CommandResult.Fail("Der Port ist schon belegt.");
            if (State.company.moneyCents < Balance.CableCostCents) return CommandResult.Fail("Nicht genug Geld für ein Patchkabel.");

            Spend(Balance.CableCostCents, "Patchkabel");
            var c = new CableLink { uid = State.nextId++, deviceA = devA, portA = portA, deviceB = devB, portB = portB };
            F.cables.Add(c);
            Emit(SimEventType.CablesChanged, c.uid, 1, null, Tone.Neutral);
            UpdateNetwork();
            return CommandResult.Ok($"Kabel gesteckt: {DeviceName(devA)} ↔ {DeviceName(devB)}.");
        }

        CommandResult DisconnectCable(int device, int port)
        {
            var c = CableAt(device, port);
            if (c == null) return CommandResult.Fail("An diesem Port steckt kein Kabel.");
            F.cables.Remove(c);
            Emit(SimEventType.CablesChanged, c.uid, 0, null, Tone.Neutral);
            UpdateNetwork();
            return CommandResult.Ok("Kabel abgezogen.");
        }

        CommandResult ResetBreaker()
        {
            if (!F.breakerTripped) return CommandResult.Fail("Die Sicherung ist drin.");
            int load = PowerLoad;
            if (load > CircuitCapacity)
                return CommandResult.Fail($"Fliegt sofort wieder raus: {load} W Last bei {CircuitCapacity} W. Erst Geräte ausbauen oder den Stromkreis verstärken.");
            F.breakerTripped = false;
            Emit(SimEventType.PowerChanged, 0, 1, "Sicherung wieder eingeschaltet. Die Server fahren hoch.", Tone.Good);
            UpdateNetwork();
            return CommandResult.Ok();
        }

        CommandResult UpgradeCircuit()
        {
            if (!HasAnnex) return CommandResult.Fail("Erst den Anbau bauen.");
            int next = F.circuitLevel + 1;
            if (next >= Balance.CircuitWatts.Length) return CommandResult.Fail("Mehr Leistung gibt der Hausanschluss nicht her.");
            long cost = Balance.CircuitUpgradeCents[next];
            if (State.company.moneyCents < cost) return CommandResult.Fail($"Benötigt {Money.Format(cost)}.");
            Spend(cost, "Elektriker: Stromkreis verstärkt");
            F.circuitLevel = next;
            Emit(SimEventType.PowerChanged, 0, 0, $"Der Elektriker hat den Stromkreis verstärkt: jetzt {CircuitCapacity} W.", Tone.Good);
            return CommandResult.Ok();
        }

        // ------------------------------------------------------------------ time

        void FacilityMinute()
        {
            if (!HasAnnex) return;
            if (F.devices.Count == 0 && F.furniture.Count == 0) return;
            CheckPower();
            UpdateTemperature();
            if (!F.breakerTripped) F.energyWattMinutes += PowerLoad;
            UpdateNetwork();

            foreach (var d in F.devices) if (d.online) d.onlineMinutes++;
            RobotMinute();
            if (State.minute % 60 == 0) { WearHour(); PayHosting(); }
        }

        void CheckPower()
        {
            if (F.breakerTripped || PowerLoad <= CircuitCapacity) return;
            F.breakerTripped = true;
            Emit(SimEventType.PowerChanged, 0, 0,
                $"SICHERUNG GEFLOGEN: {PowerLoad} W Last, der Stromkreis schafft {CircuitCapacity} W. Alle Server sind offline!", Tone.Bad);
            UpdateNetwork();
        }

        /// <summary>Recomputes which devices reach the router. Only switches forward traffic.</summary>
        void UpdateNetwork()
        {
            var reach = new HashSet<int>();
            if (!F.breakerTripped && !F.overheated && HasAnnex)
            {
                var queue = new Queue<int>();
                queue.Enqueue(RouterDeviceId);
                reach.Add(RouterDeviceId);
                while (queue.Count > 0)
                {
                    int node = queue.Dequeue();
                    foreach (var c in F.cables)
                    {
                        int other = c.deviceA == node ? c.deviceB : c.deviceB == node ? c.deviceA : -1;
                        if (other < 0 || reach.Contains(other)) continue;
                        var od = DeviceByUid(other);
                        if (od == null || od.failed) continue;
                        reach.Add(other);
                        var def = Content.Device(od.defId);
                        if (def != null && def.kind == DeviceKind.Switch) queue.Enqueue(other);
                    }
                }
            }

            foreach (var d in F.devices)
            {
                bool online = reach.Contains(d.uid);
                if (online == d.online) continue;
                d.online = online;
                var def = Content.Device(d.defId);
                bool server = def != null && def.kind == DeviceKind.Server;
                if (online && server && !F.firstServerOnline)
                {
                    F.firstServerOnline = true;
                    GainXp(50);
                    Emit(SimEventType.ServerStatus, d.uid, 1,
                        $"Dein erster Server ist online! Hosting-Kunden zahlen {Money.Format(def.incomeCentsPerHour)} pro Stunde, solange er läuft.", Tone.Good);
                }
                else
                {
                    // A tripped breaker already announced the outage once; no toast per server.
                    string text = server && !F.breakerTripped && !F.overheated && !d.failed ? $"{def.name} ist {(online ? "online" : "OFFLINE")}." : null;
                    Emit(SimEventType.ServerStatus, d.uid, online ? 1 : 0, text, online ? Tone.Good : Tone.Warning);
                }
            }
        }

        void PayHosting()
        {
            long total = 0;
            foreach (var d in F.devices)
            {
                var def = Content.Device(d.defId);
                if (def != null && d.onlineMinutes > 0) total += def.incomeCentsPerHour * Math.Min(60, d.onlineMinutes) / 60;
                d.onlineMinutes = 0;
            }
            if (total > 0 && HasPerk(Perks.DataCenterKnowHow)) total += total / 4;
            if (total > 0 && F.throttled) total = total * Balance.ThrottleIncomePercent / 100;
            if (total > 0 && HasAdmin) total += total * Balance.AdminHostingBonusPercent / 100;
            if (total <= 0) return;
            F.hostingEarnedCents += total;
            F.hostingTodayCents += total;
            Earn(total, "Hosting-Einnahmen", log: false);   // summed up in the morning, not 24 log lines a day
        }

        void BillEnergy()
        {
            if (F.hostingTodayCents > 0)
            {
                Log($"+{Money.Format(F.hostingTodayCents)} Hosting-Einnahmen der letzten 24 Stunden");
                F.hostingTodayCents = 0;
            }
            if (F.energyWattMinutes <= 0) return;
            long cents = F.energyWattMinutes * Balance.EnergyCentsPerKwh / 60_000;
            if (HasAdmin) cents -= cents * Balance.AdminEnergySavingPercent / 100;
            F.energyWattMinutes = 0;
            if (cents <= 0) return;
            if (State.company.moneyCents >= cents) Spend(cents, "Stromrechnung");
            else MissedPayment(cents, "Die Stromrechnung");
        }
    }
}
