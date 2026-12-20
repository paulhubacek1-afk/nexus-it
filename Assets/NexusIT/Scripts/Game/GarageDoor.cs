using System.Collections;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>The roll-up door: it opens a bit when a customer drops off or picks up a computer, letting daylight in.</summary>
    public class GarageDoor : MonoBehaviour
    {
        public Light outsideLight;
        public float openHeight = 1.5f;

        Vector3 _closed;
        float _lightMax;
        float _open;          // 0 closed .. 1 open
        float _holdUntil;
        Coroutine _run;

        void Awake()
        {
            _closed = transform.localPosition;
            if (outsideLight != null) { _lightMax = outsideLight.intensity; outsideLight.intensity = 0f; }
        }

        public void Cycle(float hold = 2.4f)
        {
            _holdUntil = Time.time + hold;
            if (_run == null) _run = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Sfx.PlayAt(SfxId.Door, transform.position + Vector3.up, 0.6f);
            while (_open < 1f) { _open = Mathf.MoveTowards(_open, 1f, Time.deltaTime / 1.1f); Apply(); yield return null; }
            while (Time.time < _holdUntil) yield return null;
            Sfx.PlayAt(SfxId.Door, transform.position + Vector3.up, 0.5f);
            while (_open > 0f) { _open = Mathf.MoveTowards(_open, 0f, Time.deltaTime / 1.3f); Apply(); yield return null; }
            Sfx.PlayAt(SfxId.Clunk, transform.position, 0.6f);
            _run = null;
        }

        void Apply()
        {
            float k = Ease.OutCubic(_open);
            transform.localPosition = _closed + Vector3.up * openHeight * k;
            if (outsideLight != null) outsideLight.intensity = _lightMax * k;
        }
    }
}
