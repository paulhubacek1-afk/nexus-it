using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// Mirrors the simulation into the scene: spawns/moves/removes ComputerViews at their spot anchors,
    /// shows the carried PC in the player's hands, and switches the garage's upgrade visuals.
    /// </summary>
    public class WorldController : MonoBehaviour
    {
        public static WorldController Instance { get; private set; }

        [SerializeField] Material baseLitMaterial;
        [SerializeField] Transform holdPoint;
        [SerializeField] FirstPersonController player;
        [SerializeField] Transform playerSpawn;

        readonly Dictionary<int, ComputerView> _views = new Dictionary<int, ComputerView>();
        readonly Dictionary<(SpotArea, int), SpotAnchor> _anchors = new Dictionary<(SpotArea, int), SpotAnchor>();
        readonly Dictionary<int, WorkbenchStation> _stations = new Dictionary<int, WorkbenchStation>();
        GarageLevelVisual[] _levelVisuals;

        public void Configure(Material baseLit, Transform hold, FirstPersonController fp, Transform spawn)
        {
            baseLitMaterial = baseLit;
            holdPoint = hold;
            player = fp;
            playerSpawn = spawn;
        }

        void Awake()
        {
            Instance = this;
            Mats.Init(baseLitMaterial);
            foreach (var a in FindObjectsByType<SpotAnchor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _anchors[(a.area, a.index)] = a;
            foreach (var s in FindObjectsByType<WorkbenchStation>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _stations[s.workbenchIndex] = s;
            _levelVisuals = FindObjectsByType<GarageLevelVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        void OnEnable()
        {
            if (GameRoot.Instance == null) return;
            GameRoot.Instance.SimReplaced += Rebuild;
            GameRoot.Instance.SimEvent += OnSimEvent;
        }

        void OnDisable()
        {
            if (GameRoot.Instance == null) return;
            GameRoot.Instance.SimReplaced -= Rebuild;
            GameRoot.Instance.SimEvent -= OnSimEvent;
        }

        void Start() => Rebuild();

        public WorkbenchStation StationFor(int workbenchIndex) => _stations.TryGetValue(workbenchIndex, out var s) ? s : null;

        TerminalStation _tutorialTerminal;

        /// <summary>One landmark for the current instruction, without changing scene or save data.</summary>
        public Transform TutorialLandmark(Simulation sim, TutorialStep step)
        {
            switch (step.action)
            {
                case TutorialAction.AcceptJob:
                case TutorialAction.BuyPart:
                case TutorialAction.BuyAntivirus:
                case TutorialAction.BuyServer:
                case TutorialAction.PlaceRack:
                    if (_tutorialTerminal == null) _tutorialTerminal = FindAnyObjectByType<TerminalStation>();
                    return _tutorialTerminal != null ? _tutorialTerminal.transform : null;
                case TutorialAction.PlaceOnBench:
                    return FreeTutorialLandmark(sim, SpotArea.Workbench);
                case TutorialAction.Deliver:
                    return FreeTutorialLandmark(sim, SpotArea.Pickup);
                case TutorialAction.InstallOs:
                case TutorialAction.Scan:
                    var pc = sim.State.Computer(step.computerId);
                    var station = pc != null ? StationFor(pc.spot) : null;
                    return station != null ? station.transform : null;
                case TutorialAction.InstallServer:
                    return FacilityController.Instance != null ? FacilityController.Instance.FirstServerSlotTarget(sim) : null;
                case TutorialAction.ConnectServer:
                    return FacilityController.Instance != null ? FacilityController.Instance.ServerCableTarget(sim) : null;
                case TutorialAction.RemovePart:
                case TutorialAction.InstallPart:
                    return _views.TryGetValue(step.computerId, out var pcView) && pcView != null && pcView.isActiveAndEnabled
                        ? pcView.TutorialPartTarget(step.part, step.action == TutorialAction.InstallPart) : null;
                case TutorialAction.Test:
                    return _views.TryGetValue(step.computerId, out var testView) && testView != null && testView.isActiveAndEnabled
                        ? testView.TutorialPowerTarget : null;
                case TutorialAction.None:
                case TutorialAction.Wait:
                    return null;
                default:
                    return _views.TryGetValue(step.computerId, out var view) && view != null && view.isActiveAndEnabled
                        ? view.transform : null;
            }
        }

        Transform FreeTutorialLandmark(Simulation sim, SpotArea area)
        {
            SpotAnchor best = null;
            foreach (var anchor in _anchors.Values)
            {
                if (anchor == null || !anchor.isActiveAndEnabled || anchor.area != area) continue;
                if (best != null && anchor.index >= best.index) continue;
                if (sim.State.ComputerAt(area, anchor.index) != null) continue;
                if (area == SpotArea.Workbench && (!sim.WorkbenchExists(anchor.index) || sim.State.BenchOwner(anchor.index) != null)) continue;
                best = anchor;
            }
            return best != null ? best.transform : null;
        }

        // Placed workbenches (phase 3) bring their own anchor and station at runtime.
        public void RegisterAnchor(SpotAnchor a) => _anchors[(a.area, a.index)] = a;
        public void RegisterStation(WorkbenchStation s) => _stations[s.workbenchIndex] = s;

        public void UnregisterAnchor(SpotAnchor a)
        {
            if (_anchors.TryGetValue((a.area, a.index), out var cur) && cur == a) _anchors.Remove((a.area, a.index));
        }

        public void UnregisterStation(WorkbenchStation s)
        {
            if (_stations.TryGetValue(s.workbenchIndex, out var cur) && cur == s) _stations.Remove(s.workbenchIndex);
        }

        void Rebuild()
        {
            foreach (var v in _views.Values) if (v != null) Destroy(v.gameObject);
            _views.Clear();
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            ApplyGarageLevel(sim?.State.company.garageLevel ?? 1);
            if (FacilityController.Instance != null) FacilityController.Instance.Rebuild();
            if (BuildModeController.Instance != null) BuildModeController.Instance.Cancel();
            if (sim == null) return;

            foreach (var pc in sim.State.computers) Spawn(pc);
            if (player != null && playerSpawn != null && !GameRoot.Instance.KeepPlayerPosition)
            {
                // Co-op partners spawn side by side instead of inside each other.
                int id = GameRoot.Instance.LocalPlayerId;
                var offset = playerSpawn.right * (id == 0 ? 0f : (id % 2 == 1 ? 0.9f : -0.9f) * ((id + 1) / 2));
                player.Teleport(playerSpawn.position + offset, playerSpawn.eulerAngles.y);
            }
        }

        /// <summary>Devices a co-op partner carries follow that partner's avatar.</summary>
        void LateUpdate()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Mode == NetMode.Offline || root.Sim == null) return;
            foreach (var kv in _views)
            {
                var view = kv.Value;
                if (view == null) continue;
                var st = root.Sim.State.Computer(kv.Key);
                if (st == null || st.area != SpotArea.Carried || st.carriedBy == root.LocalPlayerId) continue;
                var hand = NetPresence.Instance != null ? NetPresence.Instance.HandOf(st.carriedBy) : null;
                if (hand != null && view.transform.parent != hand)
                {
                    view.transform.SetParent(hand, false);
                    view.transform.localPosition = Vector3.zero;
                    view.transform.localRotation = Quaternion.identity;
                }
                view.gameObject.SetActive(hand != null);
            }
        }

        void OnSimEvent(SimEvent e)
        {
            var sim = GameRoot.Instance.Sim;
            switch (e.type)
            {
                case SimEventType.ComputerSpawned:
                    var st = sim.State.Computer(e.id);
                    if (st != null) Spawn(st).Pop();
                    break;
                case SimEventType.ComputerMoved:
                    if (_views.TryGetValue(e.id, out var mv)) Place(mv, sim.State.Computer(e.id));
                    break;
                case SimEventType.ComputerChanged:
                    if (_views.TryGetValue(e.id, out var cv)) cv.Refresh();
                    break;
                case SimEventType.ComputerRemoved:
                    if (_views.TryGetValue(e.id, out var rv))
                    {
                        _views.Remove(e.id);
                        if (rv != null) Destroy(rv.gameObject);
                    }
                    break;
                case SimEventType.GarageUpgraded:
                    ApplyGarageLevel((int)e.amount);
                    break;
                case SimEventType.JobAccepted:
                    Door()?.Cycle();
                    break;
                case SimEventType.JobFinished:
                    if (e.amount > 0) Door()?.Cycle(1.8f);   // customer picks up
                    break;
            }
        }

        GarageDoor _door;
        GarageDoor Door() => _door != null ? _door : (_door = FindAnyObjectByType<GarageDoor>());

        ComputerView Spawn(ComputerState st)
        {
            var view = ComputerView.Create(st, GameRoot.Instance.Content);
            _views[st.id] = view;
            Place(view, st);
            return view;
        }

        void Place(ComputerView view, ComputerState st)
        {
            if (st == null) return;
            if (st.area == SpotArea.Carried)
            {
                bool mine = st.carriedBy == GameRoot.Instance.LocalPlayerId;
                var partner = !mine && NetPresence.Instance != null ? NetPresence.Instance.HandOf(st.carriedBy) : null;
                view.gameObject.SetActive(mine || partner != null);
                view.transform.SetParent(mine ? holdPoint : partner, false);
                view.transform.localPosition = Vector3.zero;
                view.transform.localRotation = Quaternion.identity;
                view.SetCarried(true);
                return;
            }

            if (!_anchors.TryGetValue((st.area, st.spot), out var anchor))
            {
                Debug.LogWarning($"[NEXUS IT] Kein Anker für {st.area} #{st.spot}");
                return;
            }
            view.gameObject.SetActive(true);
            view.transform.SetParent(anchor.transform, false);
            view.transform.localPosition = Vector3.zero;
            view.transform.localRotation = Quaternion.identity;
            view.SetCarried(false);
        }

        void ApplyGarageLevel(int level)
        {
            foreach (var v in _levelVisuals) if (v != null) v.Apply(level);
        }
    }
}
