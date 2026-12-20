using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>One hardware slot inside a ComputerView: shows the part (or an empty socket) and offers remove/install.</summary>
    public class PartSocketView : Interactable
    {
        ComputerView _pc;
        PartType _type;
        GameObject _part;
        GameObject _emptyMark;
        Renderer _faultLed;
        BoxCollider _collider;
        InstalledPart _shown;
        int _candidateIndex;

        public void Init(ComputerView pc, PartType type, Vector3 size)
        {
            _pc = pc;
            _type = type;
            _collider = gameObject.AddComponent<BoxCollider>();
            _collider.size = size * 1.25f + Vector3.one * 0.01f; // generous: tiny parts are hard to aim at

            _part = Prim.Box(transform, "Part", Vector3.zero, size, Mats.Get(Palette.PartColor(type), 0.45f), false);
            if (type == PartType.Cooler)
            {
                var fan = Prim.Cylinder(_part.transform, "Fan", new Vector3(0.52f, 0, 0), new Vector3(0.9f, 0.05f, 0.9f), Mats.Get(Palette.Shadow), false);
                fan.transform.localRotation = Quaternion.Euler(0, 0, 90);
            }
            if (type == PartType.Ram)
                Prim.Box(_part.transform, "Chips", new Vector3(0, -0.05f, 0.55f), new Vector3(0.8f, 0.5f, 0.15f), Mats.Get(Palette.Shadow), false);
            if (type == PartType.Gpu)
                Prim.Box(_part.transform, "Shroud", new Vector3(0.45f, 0, 0), new Vector3(0.3f, 0.9f, 0.95f), Mats.Get(Palette.Metal), false);

            _emptyMark = Prim.Box(transform, "EmptySocket", Vector3.zero, Vector3.Scale(size, new Vector3(0.3f, 1f, 1f)),
                Mats.Get(Palette.Shadow, Palette.Accent * 0.25f), false);
            _faultLed = Prim.Box(transform, "FaultLed", new Vector3(0, size.y * 0.5f + 0.012f, 0), Vector3.one * 0.016f,
                Mats.Get(Palette.Warning, Palette.Warning * 3f), false).GetComponent<Renderer>();
        }

        public void Show(InstalledPart p, ContentDatabase content, bool caseOpen)
        {
            _shown = p;
            bool has = !p.IsEmpty;
            _part.SetActive(has);
            _emptyMark.SetActive(!has && caseOpen);
            _faultLed.gameObject.SetActive(has && p.diagnosed && p.defective);
            // Empty sockets are placement zones (triggers), so a real part behind them still wins the crosshair.
            // The cooler socket only exists for the player once a CPU sits underneath it.
            _collider.isTrigger = !has;
            _collider.enabled = caseOpen && (_type != PartType.Cooler || has || CpuPresent());
        }

        bool CpuPresent()
        {
            var cpu = _pc != null ? _pc.State?.Slot(PartType.Cpu) : null;
            return cpu != null && !cpu.IsEmpty;
        }

        public override string Title
        {
            get
            {
                string name = _shown == null || _shown.IsEmpty ? "leer" : GameRoot.Instance.Content.ItemName(_shown.partId);
                return $"{PartTypeNames.German(_type)}: {name}";
            }
        }

        public override string Subtitle
        {
            get
            {
                if (_shown == null || _shown.IsEmpty) return "Leerer Steckplatz";
                if (!_shown.diagnosed) return "Zustand: ungeprüft (Diagnose-Stick)";
                return _shown.defective
                    ? $"<color={Palette.Rich(Palette.Warning)}>Zustand: DEFEKT</color>"
                    : $"<color={Palette.Rich(Palette.Money)}>Zustand: in Ordnung</color>";
            }
        }

        public override void GetOptions(List<InteractOption> o)
        {
            var root = GameRoot.Instance;
            var pcState = _pc.State;
            if (root?.Sim == null || pcState == null || _shown == null || !pcState.caseOpen) return;

            if (!_shown.IsEmpty)
            {
                o.Add(InteractOption.Make(InteractKey.Primary, "Ausbauen", () =>
                {
                    var r = root.Execute(Command.RemovePart(_pc.ComputerId, _type));
                    if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position);
                }, hold: 0.5f));
                // The cooler sits right on top of the CPU, so it is mounted from here while its own slot is empty.
                if (_type == PartType.Cpu && (pcState.Slot(PartType.Cooler)?.IsEmpty ?? false))
                {
                    var coolers = Candidates(root.Sim, pcState, PartType.Cooler);
                    if (coolers.Count == 0)
                        o.Add(InteractOption.Make(InteractKey.Secondary, "Kein CPU-Kühler im Inventar", null, enabled: false));
                    else
                    {
                        var c = coolers[0];
                        o.Add(InteractOption.Make(InteractKey.Secondary, "Kühler aufsetzen: " + root.Content.ItemName(c.defId) + (c.KnownDefective ? " (defekt!)" : c.used ? " (gebraucht)" : ""), () =>
                        {
                            var r = root.Execute(Command.InstallPart(_pc.ComputerId, PartType.Cooler, c.uid));
                            if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position);
                        }, hold: 0.6f));
                    }
                }
                return;
            }

            var candidates = Candidates(root.Sim, pcState, _type);
            if (candidates.Count == 0)
            {
                o.Add(InteractOption.Make(InteractKey.Primary, "Kein passendes Teil im Inventar – Terminal → Teilehandel", null, enabled: false));
                return;
            }
            _candidateIndex %= candidates.Count;
            var item = candidates[_candidateIndex];
            var itemDef = root.Content.Part(item.defId);
            var pcModel = root.Content.Model(pcState.modelId);
            bool wrongGen = (_type == PartType.Cpu || _type == PartType.Ram) && pcModel != null && itemDef != null && itemDef.tier != pcModel.boardTier;
            string label = "Einbauen: " + root.Content.ItemName(item.defId) + (item.KnownDefective ? " (defekt!)" : item.used ? " (gebraucht)" : "") +
                           (wrongGen ? $" <color={Palette.Rich(Palette.Warning)}>(falsche Generation)</color>" : "");
            o.Add(InteractOption.Make(InteractKey.Primary, label, () =>
            {
                var r = root.Execute(Command.InstallPart(_pc.ComputerId, _type, item.uid));
                if (r.ok) Sfx.PlayAt(SfxId.Clunk, transform.position);
            }, hold: 0.6f));
            if (candidates.Count > 1)
                o.Add(InteractOption.Make(InteractKey.Tertiary, $"Anderes Teil ({_candidateIndex + 1}/{candidates.Count})",
                    () => { _candidateIndex++; Sfx.Play(SfxId.Click); }));
        }

        /// <summary>Matching parts in the inventory, best first: working, right generation.</summary>
        List<InventoryItem> Candidates(Simulation sim, ComputerState pc, PartType type)
        {
            var model = sim.Content.Model(pc.modelId);
            var list = new List<InventoryItem>();
            foreach (var i in sim.State.inventory)
            {
                if (i.kind != ItemKind.Part) continue;
                var def = sim.Content.Part(i.defId);
                if (def != null && def.type == type) list.Add(i);
            }
            list.Sort((a, b) => Score(sim, model, b, type).CompareTo(Score(sim, model, a, type)));
            return list;
        }

        static int Score(Simulation sim, ComputerModel model, InventoryItem i, PartType type)
        {
            var def = sim.Content.Part(i.defId);
            int s = i.KnownDefective ? 0 : i.used ? 80 : 100;
            bool genLocked = type == PartType.Cpu || type == PartType.Ram;
            if (!genLocked || model == null || def.tier == model.boardTier) s += 50;
            return s + def.tier;
        }
    }
}
