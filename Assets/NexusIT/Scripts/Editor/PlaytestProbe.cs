using System.Linq;
using System.Text;
using NexusIT.Core;
using NexusIT.Game;
using UnityEngine;

namespace NexusIT.EditorTools
{
    /// <summary>
    /// Play-mode probe for automated play tests (driven from the command line with script eval).
    /// It aims the real player at real objects, so the raycast, the option list and the actions under test
    /// are the ones a player uses; only the key press itself is replaced by invoking the option.
    /// </summary>
    public static class PlaytestProbe
    {
        static FirstPersonController Player => Object.FindFirstObjectByType<FirstPersonController>();
        static PlayerInteractor Interactor => Object.FindFirstObjectByType<PlayerInteractor>();

        public static string Start(string company)
        {
            if (!GameRoot.Instance.NewGame(company, out var error)) return error;
            return Summary();
        }

        /// <summary>Stands the player in front of the first interactable whose type/title matches, looking at it.</summary>
        public static string Aim(string match, float distance = 1.2f, float side = 0f)
        {
            var targets = Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None)
                .Where(t => t.isActiveAndEnabled && (t.GetType().Name.Contains(match) || (t.Title ?? "").Contains(match) || t.name.Contains(match)))
                .ToList();
            if (targets.Count == 0) return "kein Ziel: " + match;
            return AimAt(targets[0], distance, side);
        }

        public static string AimPc(int id, float distance = 1.1f) =>
            AimAt(Object.FindObjectsByType<ComputerView>(FindObjectsSortMode.None).First(c => c.ComputerId == id), distance, 0f);

        public static string AimSpot(SpotArea area, int index, float distance = 1.1f) =>
            AimAt(Object.FindObjectsByType<SpotAnchor>(FindObjectsSortMode.None).First(a => a.area == area && a.index == index), distance, 0f);

        public static string AimSocket(int pc, PartType type, float distance = 0.75f)
        {
            var s = Object.FindObjectsByType<PartSocketView>(FindObjectsSortMode.None)
                .First(x => x.GetComponentInParent<ComputerView>().ComputerId == pc && x.name.Contains(type.ToString()));
            return AimAt(s, distance, 0f, s.GetComponentInParent<ComputerView>().transform);
        }

        public static string AimPower(int pc, float distance = 0.8f)
        {
            var b = Object.FindObjectsByType<PowerButtonView>(FindObjectsSortMode.None).First(x => x.GetComponentInParent<ComputerView>().ComputerId == pc);
            return AimAt(b, distance, 0f, b.GetComponentInParent<ComputerView>().transform, front: true);
        }

        static string AimAt(Interactable t0, float distance, float side, Transform approachFrom = null, bool front = false)
        {
            var b = t0.GetComponentsInChildren<Collider>().Where(c => c.enabled).Select(c => c.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            Vector3 center = b.center;
            Vector3 toRoom = new Vector3(-center.x, 0f, -center.z).normalized;
            if (toRoom.sqrMagnitude < 0.01f) toRoom = Vector3.back;
            if (approachFrom != null) toRoom = Vector3.ProjectOnPlane(front ? approachFrom.forward : approachFrom.right, Vector3.up).normalized; // side panel is on local +x, front on +z
            Vector3 sideDir = Vector3.Cross(Vector3.up, toRoom);
            Vector3 feet = new Vector3(center.x, 0.02f, center.z) + toRoom * distance + sideDir * side;
            var p = Player;
            p.Teleport(feet, 0f);
            p.LookAt(center);
            return $"{t0.GetType().Name} '{t0.Title}' bei {center}";
        }

        /// <summary>What the crosshair currently sees, with its options.</summary>
        public static string Look()
        {
            var i = Interactor;
            if (i.Current == null) return "Fadenkreuz: nichts";
            return $"Fadenkreuz: {i.Current.GetType().Name} '{i.Current.Title}' / {i.Current.Subtitle} :: " +
                   string.Join(" | ", i.Options.Select(o => $"[{InteractOption.KeyName(o.key)}] {o.label}{(o.enabled ? "" : " (aus)")}"));
        }

        /// <summary>Uses an option of the thing under the crosshair, as if the key had been pressed (or held).</summary>
        public static string Use(string key)
        {
            var i = Interactor;
            if (i.Current == null) return "nichts im Fadenkreuz";
            var k = key == "E" ? InteractKey.Primary : key == "F" ? InteractKey.Secondary : InteractKey.Tertiary;
            foreach (var o in i.Options)
                if (o.key == k)
                {
                    if (!o.enabled) return $"Option aus: {o.label}";
                    o.action?.Invoke();
                    return $"benutzt: [{key}] {o.label} -> {Summary()}";
                }
            return "keine Option " + key;
        }

        // ------------------------------------------------------------------ phase 3

        /// <summary>Test setup: skips ahead to a company that can afford the annex, then builds it through the real command.</summary>
        public static string Annex(long euro = 20000)
        {
            var c = GameRoot.Instance.Sim.State.company;
            c.level = 5; c.xp = Balance.XpForLevel(5); c.reputation = 60; c.garageLevel = 2; c.moneyCents = euro * 100;
            return Exec(Command.UpgradeGarage()) + " | " + Summary();
        }

        /// <summary>Stands the player at a world point and looks at another one.</summary>
        public static string Stand(float x, float z, float lookX, float lookY, float lookZ)
        {
            Player.Teleport(new Vector3(x, 0.02f, z), 0f);
            Player.LookAt(new Vector3(lookX, lookY, lookZ));
            return "steht bei " + x + "," + z;
        }

        /// <summary>Looks at the floor center of an annex cell from where the player stands.</summary>
        public static string LookCell(int cx, int cz)
        {
            var p = AnnexGrid.CellCenter(cx, cz);
            Player.LookAt(p);
            return "schaut auf Zelle " + cx + "," + cz;
        }

        public static string Build(string defId) => BuildModeController.Instance.Begin(defId) ? "Bau-Modus: " + defId : "Bau-Modus nicht möglich";
        public static string Ghost() => BuildModeController.Instance.Describe() + " | Hinweis: " + BuildModeController.Instance.Hint;
        public static string Confirm() => BuildModeController.Instance.Confirm() ? "aufgestellt | " + Facility() : "nicht aufgestellt | " + Ghost();

        public static string AimPort(int device, int port, float distance = 0.7f)
        {
            var pv = FacilityController.Instance.Port(device, port);
            if (pv == null) return "kein Port " + device + "/" + port;
            var feet = pv.transform.position + pv.transform.forward * distance;
            Player.Teleport(new Vector3(feet.x, 0.02f, feet.z), 0f);
            Player.LookAt(pv.transform.position + pv.transform.forward * 0.01f);
            return "Port " + device + "/" + port;
        }

        public static string AimSlot(int rackUid, int slot, float distance = 0.9f)
        {
            var s = Object.FindObjectsByType<RackSlotView>(FindObjectsSortMode.None).FirstOrDefault(x => x.rackUid == rackUid && x.slot == slot);
            if (s == null) return "kein Einschub";
            var fwd = s.transform.parent.forward;
            var feet = s.transform.position + fwd * distance;
            Player.Teleport(new Vector3(feet.x, 0.02f, feet.z), 0f);
            Player.LookAt(s.transform.position);
            return "Einschub " + slot;
        }

        public static string Facility()
        {
            var sim = GameRoot.Instance.Sim;
            var f = sim.State.facility;
            var sb = new StringBuilder($"Geld {Money.Format(sim.State.company.moneyCents)} | Last {sim.PowerLoad}/{sim.CircuitCapacity} W tripped={f.breakerTripped} | Hosting {Money.Format(sim.HostingIncomePerHour)}/h");
            foreach (var x in f.furniture) sb.Append($" || {x.defId}#{x.uid} @({x.x},{x.z}) rot{x.rot} spot{x.spot}");
            foreach (var d in f.devices) sb.Append($" || {d.defId}#{d.uid} rack{d.rackUid}/{d.slot} online={d.online}");
            foreach (var c in f.cables) sb.Append($" || Kabel {c.deviceA}/{c.portA}-{c.deviceB}/{c.portB}");
            sb.Append($" | Views: Möbel {Object.FindObjectsByType<FurnitureView>(FindObjectsSortMode.None).Length}, Geräte {Object.FindObjectsByType<DeviceView>(FindObjectsSortMode.None).Length}, " +
                      $"Kabel {Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Count(l => l.name == "Cable")}");
            return sb.ToString();
        }

        public static string Exec(Command c)
        {
            var r = GameRoot.Instance.Execute(c);
            return (r.ok ? "OK " : "FEHLER ") + r.message;
        }

        public static string Summary()
        {
            var s = GameRoot.Instance.Sim.State;
            var sb = new StringBuilder();
            sb.Append($"Tag {s.Day} {s.HourOfDay:00}:{s.MinuteOfHour:00} | Geld {Money.Format(s.company.moneyCents)} | Lvl {s.company.level} XP {s.company.xp} | Rep {s.company.reputation} | Shell {GameRoot.Instance.Shell}");
            foreach (var j in s.jobs) sb.Append($" || Job#{j.id} {j.status} pc#{j.computerId} {j.customer} {Money.Format(j.budgetCents)}");
            foreach (var c in s.computers) sb.Append($" || PC#{c.id} {c.area}{c.spot} offen={c.caseOpen} test={c.passedTest} os={c.os}");
            sb.Append(" || Inventar: " + string.Join(",", s.inventory.Select(x => x.defId)));
            return sb.ToString();
        }
    }
}
