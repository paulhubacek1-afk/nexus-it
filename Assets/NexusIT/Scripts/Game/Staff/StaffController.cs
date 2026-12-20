using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Keeps one EmployeeView per employee and tells it where its workplace is.</summary>
    public class StaffController : MonoBehaviour
    {
        readonly Dictionary<int, EmployeeView> _views = new Dictionary<int, EmployeeView>();
        float _stationCheck;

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

        void Rebuild()
        {
            foreach (var v in _views.Values) if (v != null) Destroy(v.gameObject);
            _views.Clear();
            Sync();
        }

        void OnSimEvent(SimEvent e)
        {
            if (e.type == SimEventType.StaffChanged || e.type == SimEventType.FurnitureChanged || e.type == SimEventType.GarageUpgraded) Sync();
        }

        void Update()
        {
            // Placed workbenches are built a frame later; re-aim the stations now and then.
            _stationCheck -= Time.deltaTime;
            if (_stationCheck <= 0f) { _stationCheck = 1f; UpdateStations(); }
        }

        void Sync()
        {
            var sim = GameRoot.Instance?.Sim;
            if (sim == null) return;
            var alive = new HashSet<int>();
            foreach (var e in sim.State.employees)
            {
                alive.Add(e.id);
                if (!_views.ContainsKey(e.id)) _views[e.id] = EmployeeView.Create(e);
            }
            var gone = new List<int>();
            foreach (var kv in _views) if (!alive.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone)
            {
                if (_views[id] != null) Destroy(_views[id].gameObject);
                _views.Remove(id);
            }
            UpdateStations();
        }

        void UpdateStations()
        {
            var sim = GameRoot.Instance?.Sim;
            var world = FindAnyObjectByType<WorldController>();
            if (sim == null) return;
            foreach (var kv in _views)
            {
                var e = sim.State.Employee(kv.Key);
                if (e == null || kv.Value == null) continue;
                if (e.role == EmployeeRole.Technician && world != null && world.StationFor(e.bench) is WorkbenchStation st && st.transform.parent != null)
                {
                    // The operator stands at the bench's local -x side, between PC and keyboard, facing +x.
                    var bench = st.transform.parent;
                    var pos = bench.TransformPoint(new Vector3(-0.85f, 0f, -0.05f));
                    pos.y = 0f;
                    var dir = bench.TransformDirection(Vector3.right);
                    dir.y = 0f;
                    kv.Value.SetStation(pos, dir.normalized);
                }
                else if (e.role == EmployeeRole.Developer && sim.DeveloperDesk(e) is PlacedFurniture desk)
                {
                    // In front of the desk (local +z), facing the monitors.
                    var rot = AnnexGrid.Rotation(desk.rot);
                    var pos = AnnexGrid.CellCenter(desk.x, desk.z) + rot * new Vector3(0, 0, 0.5f);
                    kv.Value.SetStation(pos, rot * Vector3.back);
                }
                else if (e.role == EmployeeRole.ServerAdmin)
                {
                    // Admin desk spot: in front of the fuse box in the annex, looking at the wall.
                    kv.Value.SetStation(new Vector3(-2.2f, 0f, AnnexGrid.OriginZ - 2.2f), Vector3.left);
                }
            }
        }

        public string Describe()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var v in _views.Values) if (v != null) sb.Append(v.Describe()).Append('\n');
            return sb.ToString();
        }
    }
}
