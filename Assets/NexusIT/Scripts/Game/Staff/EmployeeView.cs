using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// A staff member in the world: a simple figure built from primitives that walks in from the garage door at the
    /// start of the shift, works at its bench (arms busy, head down), takes breaks and walks out at the end of the day.
    /// Purely visual; the simulation decides what the person does.
    /// </summary>
    public class EmployeeView : MonoBehaviour
    {
        public int employeeId;

        Transform _body, _head, _armL, _armR, _legL, _legR;
        TextMeshPro _tag;
        readonly List<Vector3> _path = new List<Vector3>();
        Vector3 _standPos, _standDir;
        bool _present;      // inside the building (shift running)
        bool _leaving;
        float _phase, _seed;
        string _lastTag;

        static readonly Color[] Hair = { new Color(0.12f, 0.09f, 0.07f), new Color(0.45f, 0.3f, 0.15f), new Color(0.8f, 0.65f, 0.35f), new Color(0.2f, 0.2f, 0.22f), new Color(0.55f, 0.2f, 0.1f) };
        static readonly Color[] Skin = { new Color(0.96f, 0.8f, 0.68f), new Color(0.85f, 0.65f, 0.5f), new Color(0.62f, 0.44f, 0.32f), new Color(0.42f, 0.29f, 0.2f) };

        public static readonly Vector3 DoorPoint = new Vector3(0.2f, 0f, 3.5f);

        public static EmployeeView Create(EmployeeState e)
        {
            var go = new GameObject($"Employee {e.name}");
            var v = go.AddComponent<EmployeeView>();
            v.employeeId = e.id;
            v.Build(e);
            go.transform.position = DoorPoint;
            v.SetVisible(false);
            return v;
        }

        void Build(EmployeeState e)
        {
            _seed = e.id * 0.731f;
            var shirt = e.role == EmployeeRole.ServerAdmin ? Mats.Get(new Color(0.18f, 0.2f, 0.24f), 0.2f) : Mats.Get(Palette.Accent * 0.75f, 0.25f);
            var pants = Mats.Get(new Color(0.16f, 0.18f, 0.24f), 0.2f);
            var skin = Mats.Get(Skin[e.id % Skin.Length], 0.3f);
            var hair = Mats.Get(Hair[(e.id / 3) % Hair.Length], 0.2f);
            var shoes = Mats.Get(new Color(0.1f, 0.1f, 0.1f), 0.3f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            Prim.Box(_body, "Torso", new Vector3(0, 1.22f, 0), new Vector3(0.42f, 0.56f, 0.24f), shirt, false);
            Prim.Box(_body, "Collar", new Vector3(0, 1.5f, 0.02f), new Vector3(0.2f, 0.03f, 0.2f), shirt, false);
            if (e.role == EmployeeRole.Technician)
                Prim.Box(_body, "Logo", new Vector3(-0.1f, 1.36f, 0.121f), new Vector3(0.08f, 0.04f, 0.004f), Mats.Get(Palette.Text, Palette.Accent * 0.4f, 0.4f), false);
            else
                Prim.Box(_body, "Badge", new Vector3(0.11f, 1.33f, 0.121f), new Vector3(0.06f, 0.08f, 0.004f), Mats.Get(Palette.Text, 0.4f), false);

            _head = Pivot(_body, "Head", new Vector3(0, 1.56f, 0));
            Prim.Box(_head, "Neck", new Vector3(0, 0.03f, 0), new Vector3(0.09f, 0.08f, 0.09f), skin, false);
            Prim.Sphere(_head, "Face", new Vector3(0, 0.17f, 0), new Vector3(0.22f, 0.25f, 0.22f), skin);
            Prim.Sphere(_head, "Hair", new Vector3(0, 0.23f, -0.02f), new Vector3(0.235f, 0.18f, 0.235f), hair);
            Prim.Box(_head, "EyeL", new Vector3(-0.045f, 0.18f, 0.105f), new Vector3(0.025f, 0.025f, 0.01f), shoes, false);
            Prim.Box(_head, "EyeR", new Vector3(0.045f, 0.18f, 0.105f), new Vector3(0.025f, 0.025f, 0.01f), shoes, false);

            _armL = Limb(_body, "ArmL", new Vector3(-0.27f, 1.46f, 0), 0.56f, 0.09f, shirt, skin);
            _armR = Limb(_body, "ArmR", new Vector3(0.27f, 1.46f, 0), 0.56f, 0.09f, shirt, skin);
            _legL = Limb(transform, "LegL", new Vector3(-0.1f, 0.94f, 0), 0.92f, 0.13f, pants, shoes);
            _legR = Limb(transform, "LegR", new Vector3(0.1f, 0.94f, 0), 0.92f, 0.13f, pants, shoes);

            var tagGo = new GameObject("NameTag");
            tagGo.transform.SetParent(transform, false);
            tagGo.transform.localPosition = new Vector3(0, 2.08f, 0);
            _tag = tagGo.AddComponent<TextMeshPro>();
            _tag.rectTransform.sizeDelta = new Vector2(1.6f, 0.3f);
            _tag.fontSize = 1.1f;
            _tag.alignment = TextAlignmentOptions.Center;
            _tag.textWrappingMode = TextWrappingModes.NoWrap;
            _tag.color = Palette.Text;
            _tag.outlineWidth = 0.2f;
            _tag.outlineColor = Palette.Shadow;
        }

        static Transform Pivot(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        /// <summary>An arm or leg hanging down from a pivot (shoulder or hip), with a hand or shoe at the end.</summary>
        static Transform Limb(Transform parent, string name, Vector3 pivot, float length, float thickness, Material upper, Material end)
        {
            var p = Pivot(parent, name, pivot);
            Prim.Box(p, "Upper", new Vector3(0, -length * 0.45f, 0), new Vector3(thickness, length * 0.9f, thickness), upper, false);
            bool leg = name.StartsWith("Leg");
            Prim.Box(p, "End", leg ? new Vector3(0, -length + 0.03f, 0.04f) : new Vector3(0, -length + 0.02f, 0),
                leg ? new Vector3(thickness + 0.01f, 0.06f, 0.22f) : new Vector3(thickness * 0.9f, 0.1f, thickness * 0.9f), end, false);
            return p;
        }

        void SetVisible(bool on)
        {
            foreach (Transform c in transform) c.gameObject.SetActive(on);
        }

        /// <summary>Where to stand while working and which way to face (from the bench's station).</summary>
        public void SetStation(Vector3 pos, Vector3 facing)
        {
            _standPos = pos;
            _standDir = facing;
        }

        /// <summary>Route from the garage door to a point (annex benches go through the door in the back wall).</summary>
        static void Route(List<Vector3> path, Vector3 from, Vector3 to)
        {
            path.Clear();
            bool fromAnnex = from.z < -4.1f, toAnnex = to.z < -4.1f;
            if (fromAnnex != toAnnex)
            {
                path.Add(fromAnnex ? new Vector3(1.0f, 0, -4.7f) : new Vector3(1.0f, 0, -3.5f));
                path.Add(fromAnnex ? new Vector3(1.0f, 0, -3.5f) : new Vector3(1.0f, 0, -4.7f));
            }
            path.Add(to);
        }

        void Update()
        {
            var sim = GameRoot.Instance?.Sim;
            var e = sim?.State.Employee(employeeId);
            if (e == null) return;
            bool atWork = e.status != EmployeeStatus.OffDuty && e.status != EmployeeStatus.Training;
            float dt = Time.deltaTime;

            if (atWork && !_present)
            {
                _present = true;
                _leaving = false;
                transform.position = DoorPoint;
                SetVisible(true);
                Route(_path, DoorPoint, _standPos);
            }
            else if (!atWork && _present && !_leaving)
            {
                _leaving = true;
                Route(_path, transform.position, DoorPoint);
            }

            if (!_present) return;

            bool walking = _path.Count > 0;
            if (walking)
            {
                var target = _path[0];
                var to = target - transform.position;
                to.y = 0;
                float step = 1.5f * dt;
                if (to.magnitude <= step)
                {
                    transform.position = new Vector3(target.x, 0, target.z);
                    _path.RemoveAt(0);
                    if (_path.Count == 0 && _leaving)
                    {
                        _present = false;
                        _leaving = false;
                        SetVisible(false);
                        return;
                    }
                }
                else
                {
                    transform.position += to.normalized * step;
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to.normalized), 10f * dt);
                }
            }
            else
            {
                // Station moved (bench rebuilt): walk over.
                if ((transform.position - _standPos).sqrMagnitude > 0.04f) { Route(_path, transform.position, _standPos); return; }
                if (_standDir.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(_standDir), 6f * dt);
            }

            Animate(e, walking, dt);
            UpdateTag(e);
        }

        void Animate(EmployeeState e, bool walking, float dt)
        {
            _phase += dt;
            float t = _phase + _seed;
            Quaternion armL, armR, legL, legR, head;
            float bob = 0f;
            if (walking)
            {
                float s = Mathf.Sin(t * 9f);
                legL = Quaternion.Euler(s * 28f, 0, 0);
                legR = Quaternion.Euler(-s * 28f, 0, 0);
                armL = Quaternion.Euler(-s * 22f, 0, 4f);
                armR = Quaternion.Euler(s * 22f, 0, -4f);
                head = Quaternion.identity;
                bob = Mathf.Abs(Mathf.Cos(t * 9f)) * 0.04f;
            }
            else
            {
                legL = legR = Quaternion.identity;
                switch (e.status)
                {
                    case EmployeeStatus.Working:
                        // Hands on the PC: short screwing motions, head down to the case.
                        armL = Quaternion.Euler(-62f + Mathf.Sin(t * 7f) * 6f, 0, 8f);
                        armR = Quaternion.Euler(-70f + Mathf.Sin(t * 11f + 1f) * 12f, 0, -10f + Mathf.Sin(t * 5f) * 6f);
                        head = Quaternion.Euler(24f + Mathf.Sin(t * 0.7f) * 4f, Mathf.Sin(t * 0.45f) * 14f, 0);
                        bob = Mathf.Sin(t * 2.2f) * 0.006f;
                        break;
                    case EmployeeStatus.Resting:
                        // Stretching, looking around.
                        armL = Quaternion.Euler(-150f + Mathf.Sin(t * 1.3f) * 10f, 0, 10f);
                        armR = Quaternion.Euler(-150f + Mathf.Sin(t * 1.3f) * 10f, 0, -10f);
                        head = Quaternion.Euler(-12f, Mathf.Sin(t * 0.6f) * 40f, 0);
                        bob = Mathf.Sin(t * 1.3f) * 0.01f;
                        break;
                    case EmployeeStatus.Blocked:
                        // Arms crossed, shaking the head.
                        armL = Quaternion.Euler(-80f, 35f, 20f);
                        armR = Quaternion.Euler(-80f, -35f, -20f);
                        head = Quaternion.Euler(6f, Mathf.Sin(t * 5f) * 18f * Mathf.Clamp01(Mathf.Sin(t * 0.8f) * 3f), 0);
                        break;
                    default:
                        armL = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 3f, 0, 4f);
                        armR = Quaternion.Euler(-Mathf.Sin(t * 1.1f) * 3f, 0, -4f);
                        head = Quaternion.Euler(0, Mathf.Sin(t * 0.35f) * 35f, 0);
                        bob = Mathf.Sin(t * 1.6f) * 0.005f;
                        break;
                }
            }
            float k = 1f - Mathf.Exp(-12f * dt);
            _armL.localRotation = Quaternion.Slerp(_armL.localRotation, armL, k);
            _armR.localRotation = Quaternion.Slerp(_armR.localRotation, armR, k);
            _legL.localRotation = Quaternion.Slerp(_legL.localRotation, legL, k);
            _legR.localRotation = Quaternion.Slerp(_legR.localRotation, legR, k);
            _head.localRotation = Quaternion.Slerp(_head.localRotation, head, k);
            _body.localPosition = new Vector3(0, bob, 0);
        }

        void UpdateTag(EmployeeState e)
        {
            var cam = Camera.main;
            if (cam != null) _tag.transform.rotation = Quaternion.LookRotation(_tag.transform.position - cam.transform.position);
            Color c = e.status == EmployeeStatus.Blocked ? Palette.Warning : e.status == EmployeeStatus.Working ? Palette.Accent : Palette.TextDim;
            string text = $"<b>{e.name}</b>\n<size=75%><color={Palette.Rich(c)}>{Simulation.StatusText(e)}</color></size>";
            if (text == _lastTag) return;
            _lastTag = text;
            _tag.text = text;
        }

        /// <summary>For play tests.</summary>
        public string Describe() => $"{name} sichtbar={_present} weg={_path.Count} pos={transform.position}";
    }
}
