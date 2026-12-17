using System.Collections.Generic;
using UnityEngine;

namespace BorderCheck.Player
{
    /// <summary>What the officer can do at a walk point. <see cref="Waypoint"/> is a hidden corner on a route.</summary>
    public enum WalkPointKind
    {
        Waypoint,
        DriverWindow,
        CarFront,
        CarRear,
        EntryLever,
        ExitLever,
        Booth,
        PitSide,
        Kiosk,
        Impound,
        Office
    }

    /// <summary>
    /// A spot on the ground the officer can stand on. The transform sits at floor level; the camera stands
    /// <see cref="EyeHeight"/> above it and faces <see cref="DefaultLook"/> on arrival. Neighbour links are
    /// straight walkable legs and are treated as two-way by <see cref="WalkGraph"/>.
    /// </summary>
    public class WalkPoint : MonoBehaviour
    {
        public const float EyeHeight = 1.7f;

        [SerializeField] private WalkPointKind kind;
        [SerializeField] private string label;
        [Tooltip("World position the camera looks at when the officer arrives here.")]
        [SerializeField] private Vector3 lookTarget;
        [SerializeField] private WalkPoint[] neighbours;
        [Tooltip("Ground ring shown where the officer can tap; none for hidden waypoints.")]
        [SerializeField] private GameObject marker;

        public WalkPointKind Kind => kind;
        public string Label => label;
        public bool Selectable => kind != WalkPointKind.Waypoint;
        public IReadOnlyList<WalkPoint> Neighbours => neighbours ?? System.Array.Empty<WalkPoint>();
        public Vector3 Eye => transform.position + Vector3.up * EyeHeight;
        public Quaternion DefaultLook => Quaternion.LookRotation(lookTarget - Eye, Vector3.up);

        public void SetMarkerVisible(bool visible)
        {
            if (marker != null && marker.activeSelf != visible) marker.SetActive(visible);
        }
    }
}
