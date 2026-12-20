using NexusIT.Core;
using UnityEngine;

namespace NexusIT.Game
{
    /// <summary>Designer-editable wrapper around the engine-free ContentDatabase (parts, tools, PC models, customers).</summary>
    [CreateAssetMenu(menuName = "NEXUS IT/Content Database", fileName = "ContentDatabase")]
    public class ContentDatabaseAsset : ScriptableObject
    {
        public ContentDatabase content = new ContentDatabase();

        public ContentDatabase Get()
        {
            if (content == null || content.parts.Count == 0) content = DefaultContent.Build();
            content.Reindex();
            return content;
        }

        [ContextMenu("Mit Standardinhalten überschreiben")]
        public void ResetToDefaults() => content = DefaultContent.Build();
    }
}
