using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The robot body: wheeled base, torso, a sensor head with a glowing eye and a tool arm.</summary>
    public class RobotView : Interactable
    {
        Transform _head, _arm, _body;
        Renderer _eye;
        float _phase;

        public Vector3 ToolTip => _arm != null ? _arm.TransformPoint(new Vector3(0, 0, 0.32f)) : transform.position;

        public static RobotView Create(Transform parent)
        {
            var go = new GameObject("Wartungsroboter");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<RobotView>();
            v.Build();
            return v;
        }

        void Build()
        {
            var white = Mats.Get(new Color(0.9f, 0.91f, 0.93f), 0.55f);
            var dark = Mats.Get(Palette.Shadow * 1.4f, 0.35f);
            var accent = Mats.Get(Palette.Accent, Palette.Accent * 0.6f, 0.5f);
            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            Prim.Cylinder(transform, "Base", new Vector3(0, 0.09f, 0), new Vector3(0.46f, 0.07f, 0.46f), dark, false);
            foreach (var x in new[] { -0.2f, 0.2f })
                Prim.Cylinder(transform, "Wheel", new Vector3(x, 0.07f, 0), new Vector3(0.14f, 0.03f, 0.14f), Mats.Get(new Color(0.08f, 0.08f, 0.09f), 0.2f), false)
                    .transform.localRotation = Quaternion.Euler(0, 0, 90);
            Prim.Box(_body, "Torso", new Vector3(0, 0.36f, 0), new Vector3(0.34f, 0.36f, 0.3f), white, false);
            Prim.Box(_body, "Stripe", new Vector3(0, 0.3f, 0.151f), new Vector3(0.3f, 0.04f, 0.004f), accent, false);
            _head = new GameObject("Head").transform;
            _head.SetParent(_body, false);
            _head.localPosition = new Vector3(0, 0.6f, 0);
            Prim.Box(_head, "Skull", Vector3.zero, new Vector3(0.26f, 0.13f, 0.2f), white, false);
            _eye = Prim.Box(_head, "Eye", new Vector3(0, 0, 0.101f), new Vector3(0.16f, 0.035f, 0.004f), Mats.Get(new Color(0.3f, 0.9f, 1f), new Color(0.3f, 0.9f, 1f) * 3f, 0.5f), false).GetComponent<Renderer>();
            Prim.Cylinder(_head, "Antenna", new Vector3(0.09f, 0.11f, -0.05f), new Vector3(0.012f, 0.06f, 0.012f), dark, false);
            _arm = new GameObject("Arm").transform;
            _arm.SetParent(_body, false);
            _arm.localPosition = new Vector3(0.2f, 0.42f, 0.05f);
            Prim.Box(_arm, "Upper", new Vector3(0, 0, 0.14f), new Vector3(0.05f, 0.05f, 0.28f), white, false);
            Prim.Box(_arm, "Tool", new Vector3(0, 0, 0.3f), new Vector3(0.03f, 0.03f, 0.06f), Mats.Get(new Color(0.85f, 0.65f, 0.2f), 0.7f), false);
            var col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.35f, 0);
            col.size = new Vector3(0.48f, 0.7f, 0.48f);
        }

        public void Animate(bool moving, bool working)
        {
            _phase += Time.deltaTime;
            if (_body != null) _body.localPosition = new Vector3(0, moving ? Mathf.Abs(Mathf.Sin(_phase * 14f)) * 0.008f : 0f, 0);
            if (_head != null) _head.localRotation = Quaternion.Euler(0, working ? Mathf.Sin(_phase * 2f) * 12f : Mathf.Sin(_phase * 0.7f) * 25f, 0);
            if (_arm != null)
            {
                float pitch = working ? -20f + Mathf.Sin(_phase * 9f) * 12f : 55f;
                _arm.localRotation = Quaternion.Slerp(_arm.localRotation, Quaternion.Euler(pitch, 0, 0), Time.deltaTime * 6f);
            }
        }

        public override string Title => "Wartungsroboter";
        public override string Subtitle => RobotController.StatusText();
        public override void GetOptions(List<InteractOption> o) { }
    }
}
