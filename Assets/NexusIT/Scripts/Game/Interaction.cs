using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexusIT.Game
{
    public enum InteractKey { Primary, Secondary, Tertiary }

    public struct InteractOption
    {
        public InteractKey key;
        public string label;
        public float holdSeconds;   // 0 = instant press
        public bool enabled;
        public Action action;

        public static InteractOption Make(InteractKey key, string label, Action action, float hold = 0f, bool enabled = true) =>
            new InteractOption { key = key, label = label, action = action, holdSeconds = hold, enabled = enabled };

        public static string KeyName(InteractKey k) => k == InteractKey.Primary ? "E" : k == InteractKey.Secondary ? "F" : "R";
    }

    /// <summary>Anything the player can aim at and use. Options are rebuilt every frame from the live state.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public abstract string Title { get; }
        public virtual string Subtitle => null;
        public abstract void GetOptions(List<InteractOption> options);
    }
}
