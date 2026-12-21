using System.Collections.Generic;
using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// NEXUS CONNECT presence: sends the local player's position ~10x per second and shows the other
    /// players as simple avatars with a name plate. Avatars have no colliders, so they never block
    /// interaction raycasts. Devices a partner carries hang at that avatar's hand point.
    /// </summary>
    public class NetPresence : MonoBehaviour
    {
        public static NetPresence Instance { get; private set; }

        const float SendInterval = 0.1f;
        static readonly Color[] Colors = { Palette.Accent, Palette.Money, Palette.Warning, Palette.Bulb };

        sealed class Avatar
        {
            public Transform root, hand;
            public TextMeshPro label;
            public Vector3 target;
            public float yaw;
            public bool placed;
            public HumanRig rig;
            public float phase, walk;
            public Vector3 lastPos;
        }

        readonly Dictionary<int, Avatar> _avatars = new Dictionary<int, Avatar>();
        readonly List<NetPlayer> _players = new List<NetPlayer>();
        readonly List<int> _stale = new List<int>();
        FirstPersonController _player;
        float _nextSend;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        public Transform HandOf(int playerId) => _avatars.TryGetValue(playerId, out var a) && a.placed ? a.hand : null;

        public static Color ColorOf(int playerId) => Colors[Mathf.Abs(playerId) % Colors.Length];

        /// <summary>Everyone in the session including the local player (empty offline).</summary>
        public List<NetPlayer> Players()
        {
            _players.Clear();
            var root = GameRoot.Instance;
            if (root == null) return _players;
            if (root.Host != null) _players.AddRange(root.Host.Players());
            else if (root.Client != null && root.Client.Status == NetClientStatus.Joined) _players.AddRange(root.Client.Players);
            return _players;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            bool online = root != null && root.Mode != NetMode.Offline && root.Sim != null && root.Shell != ShellState.Title;
            if (!online) { Clear(); return; }

            if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();
            if (_player != null && Time.unscaledTime >= _nextSend)
            {
                _nextSend = Time.unscaledTime + SendInterval;
                var p = _player.transform.position;
                var pose = new NetPose { x = p.x, y = p.y, z = p.z, yaw = _player.transform.eulerAngles.y, valid = true };
                if (root.Host != null) root.Host.SendHostPose(pose);
                else root.Client?.SendPose(pose);
            }

            int me = root.LocalPlayerId;
            _stale.Clear();
            _stale.AddRange(_avatars.Keys);
            foreach (var pl in Players())
            {
                if (pl.id == me) continue;
                _stale.Remove(pl.id);
                if (!_avatars.TryGetValue(pl.id, out var a)) _avatars[pl.id] = a = Create(pl.id);
                a.label.text = pl.name;
                if (!pl.pose.valid) { a.root.gameObject.SetActive(false); continue; }
                a.target = new Vector3(pl.pose.x, pl.pose.y, pl.pose.z);
                a.yaw = pl.pose.yaw;
                if (!a.placed) { a.root.position = a.target; a.placed = true; }
                a.root.gameObject.SetActive(true);
            }
            foreach (var id in _stale) { if (_avatars[id].root) Destroy(_avatars[id].root.gameObject); _avatars.Remove(id); }

            // Smooth between the 10 Hz updates; the name plate always faces the camera.
            var cam = Camera.main;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
            float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
            foreach (var pair in _avatars)
            {
                var a = pair.Value;
                if (!a.placed) continue;
                a.root.position = Vector3.Lerp(a.root.position, a.target, k);
                a.root.rotation = Quaternion.Slerp(a.root.rotation, Quaternion.Euler(0f, a.yaw, 0f), k);
                // Walk cycle from the actual movement; arms forward while carrying a device.
                var flat = a.root.position - a.lastPos; flat.y = 0f;
                a.lastPos = a.root.position;
                a.walk = Mathf.MoveTowards(a.walk, Mathf.Clamp01(flat.magnitude / dt / 1.6f), dt * 4f);
                a.phase += dt * Mathf.Lerp(6f, 10f, a.walk) * (a.walk > 0.02f ? 1f : 0f);
                a.rig.Pose(a.phase, a.walk, Carrying(root, pair.Key), dt);
                if (cam != null) a.label.transform.rotation = Quaternion.LookRotation(a.label.transform.position - cam.transform.position);
            }
        }

        Avatar Create(int id)
        {
            var color = ColorOf(id);
            var go = new GameObject($"NetAvatar {id}");
            var t = go.transform;
            // A technician in a work jacket in the player's colour, with a matching cap – easy to tell apart.
            var rig = HumanModel.Build(t, new HumanLook
            {
                skin = HumanModel.SkinColors[(id * 3 + 1) % HumanModel.SkinColors.Length],
                hair = HumanModel.HairColors[(id * 2) % HumanModel.HairColors.Length],
                shirt = Color.Lerp(color, new Color(0.15f, 0.17f, 0.2f), 0.35f),
                pants = new Color(0.2f, 0.22f, 0.27f),
                shoes = new Color(0.12f, 0.1f, 0.09f),
                hairStyle = 3,
                accent = color,
            });
            var hand = new GameObject("Hand").transform;
            hand.SetParent(t, false);
            hand.localPosition = new Vector3(0, 0.95f, 0.45f);

            var lgo = new GameObject("Name");
            lgo.transform.SetParent(t, false);
            lgo.transform.localPosition = new Vector3(0, 1.92f, 0);
            var label = lgo.AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(2f, 0.3f);
            label.fontSize = 1.1f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.color = color;
            label.outlineWidth = 0.2f;
            label.outlineColor = Palette.Shadow;
            go.SetActive(false);
            return new Avatar { root = t, hand = hand, label = label, rig = rig };
        }

        static bool Carrying(GameRoot root, int playerId)
        {
            foreach (var pc in root.Sim.State.computers)
                if (pc.area == SpotArea.Carried && pc.carriedBy == playerId) return true;
            return false;
        }

        void Clear()
        {
            if (_avatars.Count == 0) return;
            foreach (var a in _avatars.Values) if (a.root) Destroy(a.root.gameObject);
            _avatars.Clear();
        }
    }
}
