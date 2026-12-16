using System.Collections.Generic;
using System.IO;
using BorderCheck.UI;
using UnityEditor;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Builds the <see cref="CreditsList"/> asset from the markdown tables in CREDITS.md, so the in-game
    /// credits screen always lists exactly what the repository file lists.
    /// </summary>
    public static class CreditsImporter
    {
        /// <summary>Where the generated credits asset lives.</summary>
        public const string AssetPath = "Assets/_Project/Settings/CreditsList.asset";

        private const string LicenceNote =
            "Models marked below are licensed under Creative Commons Attribution 4.0 (CC BY 4.0), " +
            "creativecommons.org/licenses/by/4.0. They have been modified for BorderCheck: re-textured, " +
            "decimated and given levels of detail.";

        private const string Footer = "Skies and props from Poly Haven (polyhaven.com), CC0.";

        /// <summary>Parses CREDITS.md and writes or updates the credits asset. Returns the asset.</summary>
        [MenuItem("BorderCheck/Update Credits")]
        public static CreditsList Build()
        {
            string mdPath = Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, "CREDITS.md");
            var entries = Parse(File.ReadAllLines(mdPath));
            if (entries.Count == 0) throw new InvalidDataException("CREDITS.md has no credit table rows.");

            var list = AssetDatabase.LoadAssetAtPath<CreditsList>(AssetPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<CreditsList>();
                AssetDatabase.CreateAsset(list, AssetPath);
            }
            list.licenceNote = LicenceNote;
            list.footer = Footer;
            list.entries = entries.ToArray();
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BorderCheck] Credits updated from CREDITS.md ({entries.Count} entries)");
            return list;
        }

        /// <summary>
        /// Reads every "| Model | Author | Source |" table row, grouped under the nearest "## " heading.
        /// Header and separator rows are skipped.
        /// </summary>
        private static List<CreditsList.Entry> Parse(string[] lines)
        {
            var result = new List<CreditsList.Entry>();
            string section = "";
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.StartsWith("## ")) { section = line.Substring(3).Trim(); continue; }
                if (!line.StartsWith("|")) continue;

                string[] cells = line.Trim('|').Split('|');
                if (cells.Length < 3) continue;
                string work = cells[0].Trim(), author = cells[1].Trim(), source = cells[2].Trim();
                if (work == "Model" || work.StartsWith("---")) continue;

                result.Add(new CreditsList.Entry
                {
                    section = section,
                    work = work,
                    author = author,
                    source = source.Replace("https://", ""),
                });
            }
            return result;
        }
    }
}
