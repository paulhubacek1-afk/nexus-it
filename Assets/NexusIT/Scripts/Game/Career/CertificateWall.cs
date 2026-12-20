using NexusIT.Core;
using TMPro;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Framed certificates on the garage wall: one per career unlock, so progress is visible in the room.</summary>
    public class CertificateWall : MonoBehaviour
    {
        public GameObject[] frames;      // in Perks.All order
        public TextMeshPro[] labels;
        public Renderer[] seals;
        public Material masterSeal;

        int _shown = -1;

        void Update()
        {
            var sim = GameRoot.Instance?.Sim;
            if (sim == null || frames == null) return;
            int count = sim.State.company.perks.Count;
            if (count == _shown) return;
            bool popped = _shown >= 0 && count > _shown;
            _shown = count;
            for (int i = 0; i < frames.Length && i < Perks.All.Count; i++)
            {
                var p = Perks.All[i];
                bool on = sim.HasPerk(p.id);
                bool wasOff = !frames[i].activeSelf;
                frames[i].SetActive(on);
                if (!on) continue;
                labels[i].text = $"<size=60%>URKUNDE</size>\n<b>{p.name}</b>\n<size=55%>{Perks.BranchName(p.branch)}</size>";
                if (p.tier == 3 && masterSeal != null) seals[i].sharedMaterial = masterSeal;
                if (popped && wasOff)
                {
                    var t = frames[i].transform;
                    StartCoroutine(Ease.Tween(0.5f, k => t.localScale = Vector3.one * Mathf.Max(0.01f, k), Ease.OutBack));
                }
            }
        }
    }
}
