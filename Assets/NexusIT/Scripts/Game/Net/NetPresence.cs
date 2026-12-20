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
            foreach (var a in _avatars.Values)
            {
                if (!a.placed) continue;
                a.root.position = Vector3.Lerp(a.root.position, a.target, k);
                a.root.rotation = Quaternion.Slerp(a.root.rotation, Quaternion.Euler(0f, a.yaw, 0f), k);
                if (cam != null) a.label.transform.rotation = Quaternion.LookRotation(a.label.transform.position - cam.transform.position);
            }
        }

        Avatar Create(int id)
        {
            var color = ColorOf(id);
            var go = new GameObject($"NetAvatar {id}");
            var t = go.transform;
            var suit = Mats.Get(Palette.Metal, 0.35f);
            var trim = Mats.Get(color * 0.5f, color * 1.4f, 0.4f);
            Prim.Cylinder(t, "Body", new Vector3(0, 0.68f, 0), new Vector3(0.46f, 0.66f, 0.3f), suit, false);
            Prim.Box(t, "Stripe", new Vector3(0, 1.1f, 0.152f), new Vector3(0.32f, 0.05f, 0.01f), trim, false);
            Prim.Box(t, "Belt", new Vector3(0, 0.62f, 0), new Vector3(0.47f, 0.05f, 0.31f), trim, false);
            Prim.Sphere(t, "Head", new Vector3(0, 1.5f, 0), new Vector3(0.28f, 0.3f, 0.28f), Mats.Get(Palette.Beige, 0.3f), false);
            Prim.Box(t, "Visor", new Vector3(0, 1.53f, 0.12f), new Vector3(0.22f, 0.07f, 0.06f), trim, false);
            Prim.Box(t, "ArmL", new Vector3(-0.27f, 0.95f, 0.12f), new Vector3(0.08f, 0.08f, 0.38f), suit, false);
            Prim.Box(t, "ArmR", new Vector3(0.27f, 0.95f, 0.12f), new Vector3(0.08f, 0.08f, 0.38f), suit, false);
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
            return new Avatar { root = t, hand = hand, label = label };
        }

        void Clear()
        {
            if (_avatars.Count == 0) return;
            foreach (var a in _avatars.Values) if (a.root) Destroy(a.root.gameObject);
            _avatars.Clear();
        }
    }
}
