using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// The maintenance robot in the annex. The simulation decides what it does (Docked → Moving → Working → Returning);
    /// this view drives a small wheeled robot along a grid path between its charging dock and the rack it services.
    /// </summary>
    public class RobotController : MonoBehaviour
    {
        public static RobotController Instance { get; private set; }

        const float Speed = 0.9f;
        RobotView _robot;
        readonly List<Vector3> _path = new List<Vector3>();
        (int, int) _goalCell = (-1, -1);
        float _workFx;

        void Awake() => Instance = this;

        public static string StatusText()
        {
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            if (sim == null) return null;
            var f = sim.State.facility;
            string target = f.robotTarget != 0 ? sim.DeviceName(f.robotTarget) : "";
            switch (f.robotStatus)
            {
                case RobotStatus.Moving: return $"Fährt zu: {target}";
                case RobotStatus.Working:
                    var d = sim.DeviceByUid(f.robotTarget);
                    return d != null && d.failed ? $"Repariert: {target}" : $"Wartet: {target}";
                case RobotStatus.Returning: return "Fährt zurück zur Ladestation";
                default: return "Lädt · prüft alle 5 Minuten die Server";
            }
        }

        void Update()
        {
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            var dock = sim != null && sim.HasAnnex ? sim.RobotDock : null;
            if (dock == null)
            {
                if (_robot != null) { Destroy(_robot.gameObject); _robot = null; }
                return;
            }

            var dockCell = (dock.x, dock.z);
            if (_robot == null)
            {
                _robot = RobotView.Create(transform);
                _robot.transform.position = AnnexGrid.CellCenter(dock.x, dock.z);
                _robot.transform.rotation = AnnexGrid.Rotation(dock.rot);
                _goalCell = dockCell;
                _path.Clear();
            }

            var f = sim.State.facility;
            bool away = f.robotStatus == RobotStatus.Moving || f.robotStatus == RobotStatus.Working;
            var goal = dockCell;
            RackDevice target = away ? sim.DeviceByUid(f.robotTarget) : null;
            PlacedFurniture rack = target != null ? sim.FurnitureByUid(target.rackUid) : null;
            if (rack != null) goal = ServiceCell(sim, rack, dockCell);
            if (goal != _goalCell)
            {
                _goalCell = goal;
                PlanPath(sim, goal, dockCell);
            }

            // Drive along the path.
            var t = _robot.transform;
            bool moving = _path.Count > 0;
            if (moving)
            {
                var next = _path[0];
                var to = next - t.position;
                to.y = 0f;
                if (to.magnitude < 0.03f) _path.RemoveAt(0);
                else
                {
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
                    t.position = Vector3.MoveTowards(t.position, next, Speed * Time.deltaTime);
                }
            }
            else if (rack != null)
            {
                // Face the rack while working.
                var look = AnnexGrid.CellCenter(rack.x, rack.z) - t.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f) t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(look), 240f * Time.deltaTime);
            }
            else if (!moving)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, AnnexGrid.Rotation(dock.rot), 180f * Time.deltaTime);
            }

            bool working = f.robotStatus == RobotStatus.Working && !moving;
            _robot.Animate(moving, working);
            if (working && Time.time > _workFx && target != null)
            {
                _workFx = Time.time + Random.Range(0.4f, 1.1f);
                Fx.Sparks(_robot.ToolTip, new Color(1f, 0.75f, 0.35f), 8, 0.7f);
                if (Random.value < 0.3f) Sfx.PlayAt(SfxId.Screw, _robot.ToolTip, 0.35f);
            }
        }

        /// <summary>The free cell in front of a rack (or any free neighbour) the robot drives to.</summary>
        static (int, int) ServiceCell(Simulation sim, PlacedFurniture rack, (int, int) dock)
        {
            var fwd = AnnexGrid.Rotation(rack.rot) * Vector3.forward;
            var front = (rack.x + Mathf.RoundToInt(fwd.x), rack.z - Mathf.RoundToInt(fwd.z));
            if (Free(sim, front, dock)) return front;
            foreach (var d in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var c = (rack.x + d.Item1, rack.z + d.Item2);
                if (Free(sim, c, dock)) return c;
            }
            return dock;
        }

        static bool Free(Simulation sim, (int x, int z) c, (int, int) dock)
        {
            if (c.x < 0 || c.z < 0 || c.x >= Balance.AnnexCellsX || c.z >= Balance.AnnexCellsZ) return false;
            return c == dock || sim.OccupiedBy(c.x, c.z) == null;
        }

        /// <summary>Breadth-first search over free annex cells from the robot's current cell to the goal.</summary>
        void PlanPath(Simulation sim, (int x, int z) goal, (int, int) dock)
        {
            _path.Clear();
            if (!AnnexGrid.WorldToCell(_robot.transform.position, out int sx, out int sz)) { sx = goal.x; sz = goal.z; }
            var start = (sx, sz);
            var prev = new Dictionary<(int, int), (int, int)> { [start] = start };
            var queue = new Queue<(int, int)>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (cur == goal) break;
                foreach (var d in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var n = (cur.Item1 + d.Item1, cur.Item2 + d.Item2);
                    if (prev.ContainsKey(n) || (!Free(sim, n, dock) && n != goal)) continue;
                    prev[n] = cur;
                    queue.Enqueue(n);
                }
            }
            if (!prev.ContainsKey(goal))
            {
                _path.Add(AnnexGrid.CellCenter(goal.x, goal.z));   // boxed in: drive straight
                return;
            }
            var cells = new List<(int, int)>();
            for (var c = goal; c != start; c = prev[c]) cells.Add(c);
            cells.Reverse();
            foreach (var c in cells) _path.Add(AnnexGrid.CellCenter(c.Item1, c.Item2));
        }
    }
}
