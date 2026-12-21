using System.Collections.Generic;
using System.Text;
using NexusIT.Core;
using NexusIT.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusIT.Game
{
    /// <summary>TAB overlay listing tools and parts (stacked by type and condition). Movement stays possible.</summary>
    public class InventoryUI : MonoBehaviour
    {
        Canvas _canvas;
        TextMeshProUGUI _tools, _parts, _title;
        bool _open;
        bool _dirty = true;

        void Awake()
        {
            _canvas = UiKit.CreateCanvas("Inventory", 15);
            _canvas.transform.SetParent(transform, false);
            var panel = UiKit.Panel(_canvas.transform, "Panel", Palette.PanelBg);
            panel.rectTransform.Anchor(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, -40), new Vector2(560, 640));
            UiKit.Border(panel, Palette.PanelLine);
            _title = UiKit.Label(panel.transform, "Title", "INVENTAR", 26, Palette.Accent, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            _title.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(-48, 36));
            _tools = UiKit.Label(panel.transform, "Tools", "", 19, Palette.Text, TextAlignmentOptions.TopLeft);
            _tools.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -62), new Vector2(-48, 150));
            _parts = UiKit.Label(panel.transform, "Parts", "", 19, Palette.Text, TextAlignmentOptions.TopLeft);
            _parts.rectTransform.Anchor(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -214), new Vector2(-48, 400));
            _canvas.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent += OnSim;
        }

        void OnDisable()
        {
            if (GameRoot.Instance != null) GameRoot.Instance.SimEvent -= OnSim;
        }

        void OnSim(SimEvent e)
        {
            if (e.type == SimEventType.InventoryChanged) _dirty = true;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            bool can = root != null && root.Sim != null && root.Shell == ShellState.Playing && !root.UiCapturesInput;
            if (can && NexusInput.Inventory.WasPressedThisFrame())
            {
                _open = !_open;
                Sfx.Play(SfxId.Click);
                _dirty = true;
            }
            if (!can) _open = false;
            _canvas.gameObject.SetActive(_open);
            if (_open && _dirty) Refresh(root.Sim);
        }

        void Refresh(Simulation sim)
        {
            _dirty = false;
            var tools = new StringBuilder($"<color={Palette.Rich(Palette.TextDim)}>WERKZEUG</color>\n");
            var stacks = new SortedDictionary<string, int>();
            var devices = new SortedDictionary<string, int>();
            foreach (var i in sim.State.inventory)
            {
                if (i.kind == ItemKind.Tool) { tools.Append("  ").Append(sim.Content.ItemName(i.defId)).Append('\n'); continue; }
                if (i.kind == ItemKind.Device)
                {
                    string dk = sim.Content.ItemName(i.defId);
                    devices.TryGetValue(dk, out int dn);
                    devices[dk] = dn + 1;
                    continue;
                }
                string key = sim.Content.ItemName(i.defId) + (i.KnownDefective ? $"  <color={Palette.Rich(Palette.Warning)}>(defekt)</color>" : i.used ? $"  <color={Palette.Rich(Palette.TextDim)}>(gebraucht)</color>" : "");
                stacks.TryGetValue(key, out int n);
                stacks[key] = n + 1;
            }
            if (devices.Count > 0)
            {
                tools.Append($"\n<color={Palette.Rich(Palette.TextDim)}>NETZWERK & SERVER</color>\n");
                foreach (var kv in devices) tools.Append($"  {kv.Value}×  {kv.Key}\n");
                tools.Append($"<color={Palette.Rich(Palette.TextDim)}>Am Rack im Anbau einbauen.</color>\n");
            }
            _tools.text = tools.ToString();

            var parts = new StringBuilder($"<color={Palette.Rich(Palette.TextDim)}>TEILE</color>\n");
            if (stacks.Count == 0) parts.Append($"  <color={Palette.Rich(Palette.TextDim)}>keine – im Teilehandel am Terminal kaufen</color>\n");
            foreach (var kv in stacks) parts.Append($"  {kv.Value}×  {kv.Key}\n");
            parts.Append($"\n<color={Palette.Rich(Palette.TextDim)}>Defekte Teile kauft der Schrotthändler (Schrottkiste).\nTeile werden an offenen Steckplätzen mit {NexusInput.KeyName(InteractKey.Primary)} eingebaut.</color>");
            _parts.text = parts.ToString();
        }
    }
}
