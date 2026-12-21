using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NexusIT.Game
{
    /// <summary>Makes &lt;link&gt; tags in a preview text clickable (links of the player's website).</summary>
    public class WebLinkClick : MonoBehaviour, IPointerClickHandler
    {
        public Action<string> onLink;

        public void OnPointerClick(PointerEventData e)
        {
            var text = GetComponent<TMP_Text>();
            if (text == null) return;
            int i = TMP_TextUtilities.FindIntersectingLink(text, e.position, e.pressEventCamera);
            if (i < 0) return;
            onLink?.Invoke(text.textInfo.linkInfo[i].GetLinkID());
        }
    }
}
