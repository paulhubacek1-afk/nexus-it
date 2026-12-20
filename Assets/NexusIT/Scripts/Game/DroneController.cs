using System.Collections;
using System.Collections.Generic;
using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>
    /// The delivery drone on its pad in front of the garage. Shown once the pad is bought; flies in with a
    /// customer's device when a remote job is accepted and carries it away when the job is delivered.
    /// </summary>
    public class DroneController : MonoBehaviour
    {
        public Transform pad;       // pad root (hidden until bought)
        public Transform drone;     // drone body, child of this object
        public Transform parcel;    // box under the drone
        public Spinner[] rotors;

        Vector3 _home;
        readonly Queue<bool> _flights = new Queue<bool>();
        bool _busy;
        AudioSource _buzz;

        void Start()
        {
            if (drone != null) _home = drone.localPosition;
            if (GameRoot.Instance != null)
            {
                GameRoot.Instance.SimEvent += OnSimEvent;
                GameRoot.Instance.SimReplaced += Refresh;
            }
            _buzz = gameObject.AddComponent<AudioSource>();
            _buzz.clip = Buzz();
            _buzz.loop = true;
            _buzz.spatialBlend = 1f;
            _buzz.minDistance = 2f;
            _buzz.maxDistance = 25f;
            _buzz.volume = 0f;
            _buzz.Play();
            Refresh();
        }

        void OnDestroy()
        {
            if (GameRoot.Instance != null)
            {
                GameRoot.Instance.SimEvent -= OnSimEvent;
                GameRoot.Instance.SimReplaced -= Refresh;
            }
        }

        void Refresh()
        {
            var sim = GameRoot.Instance != null ? GameRoot.Instance.Sim : null;
            bool has = sim != null && sim.State.company.dronePad;
            if (pad != null) pad.gameObject.SetActive(has);
            if (parcel != null) parcel.gameObject.SetActive(false);
            SetRotors(0f);
        }

        void OnSimEvent(SimEvent e)
        {
            if (e.type != SimEventType.DroneFlight) return;
            if (e.amount == 2) { Refresh(); if (pad != null) StartCoroutine(Ease.Tween(0.5f, k => pad.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k), Ease.OutBack)); return; }
            _flights.Enqueue(e.amount == 1);
            if (!_busy) StartCoroutine(Fly());
        }

        void SetRotors(float speed)
        {
            if (rotors == null) return;
            foreach (var r in rotors) if (r != null) r.degreesPerSecond = speed;
        }

        IEnumerator Fly()
        {
            _busy = true;
            while (_flights.Count > 0)
            {
                bool incoming = _flights.Dequeue();
                if (drone == null) break;
                // Keep the roll-up door open so the flight can be watched from inside.
                var door = FindFirstObjectByType<GarageDoor>();
                if (door != null) door.Cycle(incoming ? 9.5f : 6f);
                var high = _home + new Vector3(-4f, 14f, 9f);
                // Spin up and take off (carrying the finished device when it goes out).
                if (parcel != null) parcel.gameObject.SetActive(!incoming);
                SetRotors(2400f);
                yield return Ease.Tween(0.6f, k => _buzz.volume = 0.35f * k * Sfx.SfxVolume, Ease.Linear, false);
                yield return new WaitForSeconds(incoming ? 0.2f : 0.1f);
                if (incoming)
                {
                    // Leave empty, come back with the customer's device.
                    yield return Travel(_home, high, 2.6f);
                    if (parcel != null) parcel.gameObject.SetActive(true);
                    yield return new WaitForSeconds(1.2f);
                    yield return Travel(high, _home, 3.2f);
                    Sfx.PlayAt(SfxId.Clunk, drone.position, 0.5f);
                    Fx.Puff(drone.position, 1.2f, 1.2f);
                    yield return new WaitForSeconds(0.4f);
                    if (parcel != null) parcel.gameObject.SetActive(false);
                }
                else
                {
                    yield return Travel(_home, high, 3.2f);
                    if (parcel != null) parcel.gameObject.SetActive(false);
                    yield return new WaitForSeconds(1.5f);
                    yield return Travel(high, _home, 2.6f);
                    Fx.Puff(drone.position, 1.2f, 1.2f);
                }
                yield return Ease.Tween(0.8f, k => { _buzz.volume = 0.35f * (1f - k) * Sfx.SfxVolume; }, Ease.Linear, false);
                SetRotors(0f);
            }
            _busy = false;
        }

        IEnumerator Travel(Vector3 from, Vector3 to, float seconds)
        {
            yield return Ease.Tween(seconds, k =>
            {
                var p = Vector3.Lerp(from, to, k);
                p.y += Mathf.Sin(k * Mathf.PI) * 1.5f;
                drone.localPosition = p;
                var dir = to - from;
                float tilt = Mathf.Sin(k * Mathf.PI) * 14f;
                drone.localRotation = Quaternion.Euler(tilt, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
            }, Ease.InOutCubic, false);
            drone.localRotation = Quaternion.identity;
        }

        void Update()
        {
            if (drone == null || !_busy) return;
            // Hover wobble.
            drone.localPosition += new Vector3(0, Mathf.Sin(Time.time * 7f) * 0.0015f, 0);
        }

        static AudioClip Buzz()
        {
            const int rate = 44100;
            int n = rate;   // 1 s loop
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float s = 0f;
                foreach (var f in new[] { 180f, 182f, 360f, 541f }) s += Mathf.Sin(2 * Mathf.PI * f * t) / (f / 180f);
                d[i] = s * 0.18f * (0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 9f * t));
            }
            var clip = AudioClip.Create("drone_buzz", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
