using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Places furniture on the annex grid: a ghost follows the crosshair on the floor and snaps to the 1 m grid,
    /// green when the simulation would accept it. E places (the command validates and charges), R rotates, F or Esc cancels.
    /// </summary>
    public class BuildModeController : MonoBehaviour
    {
        public static BuildModeController Instance { get; private set; }
        public static bool Active => Instance != null && Instance._defId != null;

        [SerializeField] Transform aim;
        [SerializeField] Material ghostMaterial;
        [SerializeField] GameObject gridOverlay;

        string _defId;
        int _rot;
        Transform _ghost;
        Renderer[] _ghostRenderers;
        Material _okMat, _badMat;
        bool _valid;
        bool _onGrid;
        int _cx, _cz;

        /// <summary>Hint for the HUD while building.</summary>
        public string Hint { get; private set; }

        public void Configure(Transform aimTransform, Material ghost, GameObject grid)
        {
            aim = aimTransform;
            ghostMaterial = ghost;
            gridOverlay = grid;
        }

        void Awake()
        {
            Instance = this;
            if (ghostMaterial != null)
            {
                // Two tinted copies of the transparent ghost asset (copies keep its shader variant).
                _okMat = Tinted(Palette.Money);
                _badMat = Tinted(Palette.Warning);
            }
            if (gridOverlay != null) gridOverlay.SetActive(false);
        }

        public bool Begin(string defId)
        {
            var sim = GameRoot.Instance?.Sim;
            var def = sim?.Content.Furniture(defId);
            if (def == null || !sim.HasAnnex) return false;
            Cancel();
            _defId = defId;
            _rot = 0;
            BuildGhost(def);
            if (gridOverlay != null) gridOverlay.SetActive(true);
            if (CableController.Instance != null) CableController.Instance.Cancel();
            return true;
        }

        public void Cancel()
        {
            _defId = null;
            Hint = null;
            if (_ghost != null) Destroy(_ghost.gameObject);
            _ghost = null;
            if (gridOverlay != null) gridOverlay.SetActive(false);
        }

        void BuildGhost(FurnitureDef def)
        {
            var root = new GameObject("Build Ghost").transform;
            // Footprint slab plus a body in the furniture's rough shape, and an arrow marking the front.
            float height = def.kind == FurnitureKind.ServerRack ? 1.86f : 0.9f;
            Vector3 body = def.kind == FurnitureKind.ServerRack ? new Vector3(0.62f, height, 0.72f) : new Vector3(def.sizeX - 0.15f, height, 0.85f);
            Prim.Box(root, "Footprint", new Vector3(0, 0.01f, 0), new Vector3(def.sizeX * 0.98f, 0.02f, def.sizeZ * 0.98f), ghostMaterial, false);
            Prim.Box(root, "Body", new Vector3(0, height / 2, 0), body, ghostMaterial, false);
            Prim.Box(root, "Front", new Vector3(0, 0.03f, def.sizeZ * 0.5f - 0.08f), new Vector3(0.5f, 0.04f, 0.12f), ghostMaterial, false);
            _ghost = root;
            _ghostRenderers = root.GetComponentsInChildren<Renderer>();
            foreach (var r in _ghostRenderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Update()
        {
            if (!Active) return;
            var root = GameRoot.Instance;
            var sim = root?.Sim;
            if (sim == null || root.Shell != ShellState.Playing) { if (root == null || root.Shell != ShellState.Paused) Cancel(); return; }
            if (root.UiCapturesInput) return;

            if (NexusInput.Pause.WasPressedThisFrame() || NexusInput.Secondary.WasPressedThisFrame()) { Cancel(); Sfx.Play(SfxId.Click, 0.5f); return; }
            if (NexusInput.Tertiary.WasPressedThisFrame()) { Rotate(); Sfx.Play(SfxId.Click, 0.4f); }

            var def = sim.Content.Furniture(_defId);
            Simulation.Footprint(def, _rot, out int sx, out int sz);
            int hx = 0, hz = 0;
            _onGrid = AimCell(out var hit) && AnnexGrid.WorldToCell(hit, out hx, out hz);
            if (_onGrid)
            {
                // The crosshair cell is the footprint's middle; clamp so the footprint stays in the room.
                _cx = Mathf.Clamp(hx - (sx - 1) / 2, 0, Balance.AnnexCellsX - sx);
                _cz = Mathf.Clamp(hz - (sz - 1) / 2, 0, Balance.AnnexCellsZ - sz);
                _valid = sim.CanPlace(_defId, _cx, _cz, _rot, out string reason);
                if (_valid && sim.State.company.moneyCents < def.priceCents) { _valid = false; reason = $"Zu wenig Geld ({Money.Format(def.priceCents)})"; }
                _ghost.gameObject.SetActive(true);
                _ghost.SetPositionAndRotation(AnnexGrid.FootprintCenter(_cx, _cz, sx, sz) + Vector3.up * 0.005f, AnnexGrid.Rotation(_rot));
                Tint(_valid);
                Hint = NexusInput.Fill(_valid
                    ? $"{def.name} ({Money.Format(def.priceCents)})  ·  [{{E}}] aufstellen  ·  [{{R}}] drehen  ·  [{{F}}] abbrechen"
                    : $"<color={Palette.Rich(Palette.Warning)}>{reason}</color>  ·  [{{R}}] drehen  ·  [{{F}}] abbrechen");
            }
            else
            {
                _valid = false;
                _ghost.gameObject.SetActive(false);
                Hint = NexusInput.Fill($"{def.name}: Schau auf den Boden im Anbau  ·  [{{F}}] abbrechen");
            }

            if (NexusInput.Primary.WasPressedThisFrame()) Confirm();
        }

        /// <summary>Places the furniture where the ghost stands (E). The simulation validates and charges.</summary>
        public bool Confirm()
        {
            if (!Active || !_valid || _ghost == null) return false;
            var root = GameRoot.Instance;
            var r = root.Execute(Command.PlaceFurniture(_defId, _cx, _cz, _rot), quietSuccess: true);
            if (!r.ok) return false;
            Sfx.PlayAt(SfxId.Clunk, _ghost.position, 0.9f);
            Fx.Puff(_ghost.position, 1.1f, 1.1f);
            root.Notify(r.message, Tone.Good);
            Cancel();
            return true;
        }

        public void Rotate() => _rot = (_rot + 1) % 4;

        /// <summary>Ghost cell, rotation and validity (play tests).</summary>
        public string Describe() => Active ? $"{_defId} Zelle ({_cx},{_cz}) rot {_rot} gueltig={_valid} sichtbar={(_ghost != null && _ghost.gameObject.activeSelf)}" : "inaktiv";

        bool AimCell(out Vector3 hit)
        {
            hit = default;
            if (aim == null) return false;
            var ray = new Ray(aim.position, aim.forward);
            if (ray.direction.y > -0.05f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t > 7f) return false;
            hit = ray.GetPoint(t);
            // Only through open space: a wall between the player and the floor point blocks the preview.
            if (Physics.Raycast(ray, out var wall, t - 0.05f, ~0, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<FirstPersonController>() == null)
                return false;
            return true;
        }

        Material Tinted(Color c)
        {
            var m = new Material(ghostMaterial) { name = "Ghost " + ColorUtility.ToHtmlStringRGB(c) };
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.38f));
            m.SetColor("_EmissionColor", c * 0.5f);
            return m;
        }

        void Tint(bool ok)
        {
            var m = ok ? _okMat : _badMat;
            if (m == null) return;
            foreach (var r in _ghostRenderers) r.sharedMaterial = m;
        }
    }
}
