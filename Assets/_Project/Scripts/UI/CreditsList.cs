using System;
using UnityEngine;

namespace BorderCheck.UI
{
    /// <summary>
    /// Third-party attributions shown on the in-game credits screen. Generated from CREDITS.md
    /// by the editor (BorderCheck/Update Credits) so the in-game list and the repository file never drift.
    /// </summary>
    [CreateAssetMenu(menuName = "BorderCheck/Credits List", fileName = "CreditsList")]
    public class CreditsList : ScriptableObject
    {
        /// <summary>One attributed work.</summary>
        [Serializable]
        public struct Entry
        {
            /// <summary>Heading the entry is grouped under, for example "Vehicles".</summary>
            public string section;
            /// <summary>Title of the work as its author published it.</summary>
            public string work;
            /// <summary>Author credited by the licence.</summary>
            public string author;
            /// <summary>Where the work was obtained.</summary>
            public string source;
        }

        [Tooltip("Licence statement shown above the list.")]
        [TextArea(2, 5)] public string licenceNote;

        [Tooltip("Line shown below the list, for assets that need no attribution.")]
        [TextArea(1, 3)] public string footer;

        public Entry[] entries = Array.Empty<Entry>();
    }
}
