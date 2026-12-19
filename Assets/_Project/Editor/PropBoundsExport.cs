using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Writes the open scene's prop footprints and vehicle waypoints to CSV, so Tools/Dev/real_clear.py can replay
    /// every vehicle path against the props as built instead of a hand-kept obstacle list.
    /// Builds/prop_bounds.csv: one row per active renderer that could touch a car body (hierarchy path, world x/z
    /// footprint, y range). Builds/paths.csv: every point under the Waypoints_* and ImpoundBays objects, in order.
    /// </summary>
    public static class PropBoundsExport
    {
        private const string BoundsPath = "Builds/prop_bounds.csv";
        private const string PathsPath = "Builds/paths.csv";
        // A car body spans roughly 0.15-2.6 m above the road; ground-sized pieces are roads, aprons and lots.
        private const float MinTop = 0.15f, MaxBottom = 2.6f, GroundSize = 8f;

        [MenuItem("BorderCheck/Dev/Export Prop Bounds")]
        public static void Export()
        {
            var scene = SceneManager.GetActiveScene();
            var ci = CultureInfo.InvariantCulture;
            var rows = new StringBuilder("path,minx,minz,maxx,maxz,miny,maxy\n");
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                    var b = r.bounds;
                    if (b.max.y < MinTop || b.min.y > MaxBottom) continue;
                    if (b.size.x > GroundSize && b.size.z > GroundSize) continue;
                    rows.Append(Csv(PathOf(r.transform))).Append(',')
                        .Append(string.Format(ci, "{0:F2},{1:F2},{2:F2},{3:F2},{4:F2},{5:F2}\n",
                            b.min.x, b.min.z, b.max.x, b.max.z, b.min.y, b.max.y));
                    count++;
                }
            }
            Directory.CreateDirectory("Builds");
            File.WriteAllText(BoundsPath, rows.ToString());

            var paths = new StringBuilder("path,index,point,x,z\n");
            int points = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Waypoints_"))
                        points += AppendPoints(paths, t.name, Children(t), ci);
                    else if (t.name == "ImpoundBays")
                    {
                        // A bay's path is its approach points (its children), then the bay itself.
                        for (int i = 0; i < t.childCount; i++)
                        {
                            var bay = t.GetChild(i);
                            var list = Children(bay);
                            list.Add(bay);
                            points += AppendPoints(paths, bay.name, list, ci);
                        }
                    }
                }
            }
            File.WriteAllText(PathsPath, paths.ToString());
            Debug.Log($"[BorderCheck] Prop bounds: {count} rows to {BoundsPath}; {points} waypoints to {PathsPath}");
        }

        private static List<Transform> Children(Transform t)
        {
            var list = new List<Transform>();
            for (int i = 0; i < t.childCount; i++) list.Add(t.GetChild(i));
            return list;
        }

        private static int AppendPoints(StringBuilder sb, string path, List<Transform> points, CultureInfo ci)
        {
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i].position;
                sb.Append(string.Format(ci, "{0},{1},{2},{3:F3},{4:F3}\n", path, i, Csv(points[i].name), p.x, p.z));
            }
            return points.Count;
        }

        private static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Csv(string s) => s.Contains(",") || s.Contains("\"") ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
