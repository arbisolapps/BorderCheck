using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>
    /// The walk points of the post and the legs between them. Finds the shortest route between two points
    /// (Dijkstra over a dozen nodes, so no NavMesh is needed) and snaps a ground position to the nearest point.
    /// </summary>
    public class WalkGraph : MonoBehaviour
    {
        [SerializeField] private WalkPoint[] points;
        [SerializeField] private WalkPoint startPoint;

        private readonly Dictionary<WalkPoint, List<WalkPoint>> _links = new Dictionary<WalkPoint, List<WalkPoint>>();

        public IReadOnlyList<WalkPoint> Points => points;
        public WalkPoint StartPoint => startPoint;

        private void Awake()
        {
            foreach (var p in points) Link(p, null);
            foreach (var p in points)
                foreach (var n in p.Neighbours)
                {
                    if (n == null) continue;
                    Link(p, n);
                    Link(n, p);
                }
        }

        private void Link(WalkPoint a, WalkPoint b)
        {
            if (!_links.TryGetValue(a, out var list)) _links[a] = list = new List<WalkPoint>();
            if (b != null && !list.Contains(b)) list.Add(b);
        }

        /// <summary>Points to walk through from <paramref name="from"/> to <paramref name="to"/>, excluding the start; null if unreachable.</summary>
        public List<WalkPoint> FindPath(WalkPoint from, WalkPoint to)
        {
            if (from == null || to == null) return null;
            if (from == to) return new List<WalkPoint>();

            var dist = new Dictionary<WalkPoint, float> { [from] = 0f };
            var prev = new Dictionary<WalkPoint, WalkPoint>();
            var open = new List<WalkPoint> { from };
            var done = new HashSet<WalkPoint>();
            while (open.Count > 0)
            {
                int best = 0;
                for (int i = 1; i < open.Count; i++)
                    if (dist[open[i]] < dist[open[best]]) best = i;
                var u = open[best];
                open.RemoveAt(best);
                if (u == to) break;
                done.Add(u);
                if (!_links.TryGetValue(u, out var next)) continue;
                foreach (var v in next)
                {
                    if (done.Contains(v)) continue;
                    float d = dist[u] + Vector3.Distance(u.transform.position, v.transform.position);
                    if (dist.TryGetValue(v, out float old) && old <= d) continue;
                    dist[v] = d;
                    prev[v] = u;
                    if (!open.Contains(v)) open.Add(v);
                }
            }
            if (!prev.ContainsKey(to)) return null;

            var path = new List<WalkPoint>();
            for (var p = to; p != from; p = prev[p]) path.Add(p);
            path.Reverse();
            return path;
        }

        /// <summary>Length of the walk from <paramref name="start"/> through each point's eye position.</summary>
        public static float RouteLength(Vector3 start, List<WalkPoint> route)
        {
            float length = 0f;
            var at = start;
            foreach (var p in route)
            {
                length += Vector3.Distance(at, p.Eye);
                at = p.Eye;
            }
            return length;
        }

        /// <summary>The selectable point nearest to a ground position, within <paramref name="maxDistance"/> metres.</summary>
        public WalkPoint NearestSelectable(Vector3 ground, float maxDistance)
        {
            WalkPoint best = null;
            float bestSqr = maxDistance * maxDistance;
            foreach (var p in points)
            {
                if (!p.Selectable) continue;
                var d = p.transform.position - ground;
                d.y = 0f;
                if (d.sqrMagnitude < bestSqr)
                {
                    bestSqr = d.sqrMagnitude;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Shows every walk marker except <paramref name="except"/>, or hides them all.</summary>
        public void SetMarkersVisible(bool visible, WalkPoint except = null)
        {
            foreach (var p in points) p.SetMarkerVisible(visible && p != except);
        }
    }
}
