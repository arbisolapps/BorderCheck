using System.Collections.Generic;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Measures how a seated driver model sits in a car: how far its skin pokes through the driver-side door
    /// (the left, -X side of the car) and how far its hands are from the steering wheel. Used by the vehicle
    /// prefab builder to place the seat and by the close-up capture to report the result.
    /// </summary>
    public static class DriverFit
    {
        public struct Result
        {
            /// <summary>How far the driver pokes out through the near-side skin (door, pillar, seat side), in metres (0 = clear).</summary>
            public float DoorDepth;
            /// <summary>The bone nearest that deepest point (for the log).</summary>
            public string Part;
            /// <summary>Where the deepest point is and which surface the ray met first (for the log).</summary>
            public string Detail;
            /// <summary>Wheel centre minus the midpoint of the two hands, in the car's space; null without a wheel.</summary>
            public Vector3? HandsToWheel;
        }

        private static readonly HumanBodyBones[] Parts =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head,
        };

        /// <summary>
        /// Measures <paramref name="driver"/> (already posed) inside <paramref name="car"/>. Temporary mesh
        /// colliders are put on the car's body for the door rays and removed again.
        /// </summary>
        public static Result Measure(GameObject car, GameObject driver)
        {
            var result = new Result { Part = "-" };
            var animator = driver.GetComponent<Animator>();
            var carT = car.transform;

            var wheel = WheelCentre(car, driver);
            if (wheel.HasValue && animator != null && animator.isHuman)
            {
                var l = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                var r = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (l != null && r != null)
                    result.HandsToWheel = carT.InverseTransformPoint(wheel.Value) - carT.InverseTransformPoint((l.position + r.position) * 0.5f);
            }

            var temp = new List<MeshCollider>();
            try
            {
                foreach (var mf in car.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (mf.sharedMesh == null || mf.transform.IsChildOf(driver.transform)) continue;
                    // Only the car's own skin: not the stand-in silhouette, and not the underbody below the doors.
                    // Glass (wound down inside the door) and the wheel rim the hands hold are not skin either.
                    string n = mf.name.ToLowerInvariant();
                    if (UnderSilhouette(mf.transform) || n.Contains("bottom") || n.Contains("glass") || n.Contains("steer")) continue;
                    if (!mf.TryGetComponent<MeshRenderer>(out var mr) || !mr.enabled) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    temp.Add(mc);
                }
                Physics.SyncTransforms();

                var bodyBounds = BodyBounds(car, driver);
                float outside = bodyBounds.min.x - 0.5f;
                var colliders = new HashSet<Collider>(temp);
                // The door's outer skin, found once at hip height. Only surfaces within a hand's width of it count as
                // the side of the car; a ray through the window opening would otherwise meet the seat or the far door.
                float doorX = bodyBounds.center.x - 0.2f;
                var hipsBone = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
                if (hipsBone != null)
                {
                    var hips = carT.InverseTransformPoint(hipsBone.position);
                    float first = OutermostHit(carT, colliders, new Vector3(outside, hips.y, hips.z), bodyBounds.center.x - outside, out _);
                    if (first < float.MaxValue) doorX = first;
                }
                float nearSkin = doorX + 0.12f;
                var baked = new Mesh();
                foreach (var smr in driver.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    smr.BakeMesh(baked, true);
                    var verts = baked.vertices;
                    var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    for (int i = 0; i < verts.Length; i += 7)
                    {
                        var w = m.MultiplyPoint3x4(verts[i]);
                        var local = carT.InverseTransformPoint(w);
                        if (local.x > nearSkin) continue;
                        float skin = OutermostHit(carT, colliders, new Vector3(outside, local.y, local.z), nearSkin - outside, out string skinName);
                        if (skin == float.MaxValue) continue;
                        // Positive when this point of the driver lies outside the first surface the ray meets.
                        float depth = skin - local.x;
                        if (depth > result.DoorDepth)
                        {
                            result.DoorDepth = depth;
                            result.Part = NearestPart(animator, w);
                            result.Detail = $"point {local.x:F2},{local.y:F2},{local.z:F2} vs {skinName} at x {skin:F2}, door skin x {doorX:F2}";
                        }
                    }
                }
                Object.DestroyImmediate(baked);
            }
            finally
            {
                foreach (var mc in temp) if (mc != null) Object.DestroyImmediate(mc);
                Physics.SyncTransforms();
            }
            return result;
        }

        /// <summary>Clearance kept between a driver and the door skin after fitting, in metres.</summary>
        private const float SeatMargin = 0.03f;

        /// <summary>
        /// Moves a seat inboard until none of the roster's drivers pokes out through the door. Starts from
        /// <paramref name="head"/> (world space, where the head bone goes) and returns the fitted head position.
        /// </summary>
        public static Vector3 FitSeat(GameObject car, Vector3 head, DriverRoster roster, out string report)
        {
            report = "no driver models";
            if (roster == null || !roster.HasModels || roster.seated == null) return head;
            var models = new List<GameObject>();
            if (roster.male != null) models.AddRange(roster.male);
            if (roster.female != null) models.AddRange(roster.female);
            models.RemoveAll(m => m == null);

            var start = head;
            float worst = 0f;
            string worstWho = "-";
            for (int pass = 0; pass < 3; pass++)
            {
                worst = 0f;
                worstWho = "-";
                foreach (var model in models)
                {
                    var driver = (GameObject)Object.Instantiate(model, car.transform);
                    try
                    {
                        Pose(driver, roster.seated, head, car.transform.rotation);
                        var fit = Measure(car, driver);
                        if (fit.DoorDepth > worst) { worst = fit.DoorDepth; worstWho = $"{model.name} {fit.Part}"; }
                    }
                    finally
                    {
                        Object.DestroyImmediate(driver);
                    }
                }
                if (worst <= 0f) break;
                // Inboard is +X: the driver sits on the car's left, the side the booth faces.
                head += car.transform.right * (worst + SeatMargin);
            }
            float moved = car.transform.InverseTransformVector(head - start).x;
            report = worst <= 0f
                ? $"seat moved inboard {moved * 100f:F0} cm, all {models.Count} drivers clear of the door"
                : $"seat moved inboard {moved * 100f:F0} cm, {worstWho} still {worst * 100f:F1} cm through the door";
            return head;
        }

        /// <summary>
        /// Gives a model the seated pose and puts its head bone on <paramref name="head"/>. Edit mode runs no
        /// Animator, so the seated clip is sampled straight onto the skeleton, where it stays.
        /// </summary>
        public static void Pose(GameObject model, RuntimeAnimatorController seated, Vector3 head, Quaternion facing)
        {
            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = seated;
            animator.applyRootMotion = false;
            model.transform.SetPositionAndRotation(head, facing);
            var clips = seated != null ? seated.animationClips : null;
            var bone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (clips == null || clips.Length == 0 || bone == null) return;
            clips[0].SampleAnimation(model, clips[0].length * 0.5f);
            model.transform.SetPositionAndRotation(model.transform.position, facing);
            // The same leg bend DriverSeat applies over the animation at runtime.
            if (animator.isHuman) DriverSeat.LegsForward(animator, facing);
            model.transform.position += head - bone.position;
        }

        /// <summary>Centre of the car's steering-wheel meshes, if the model has them.</summary>
        public static Vector3? WheelCentre(GameObject car, GameObject driver)
        {
            bool any = false;
            Bounds b = default;
            foreach (var r in car.GetComponentsInChildren<Renderer>(false))
            {
                if (driver != null && r.transform.IsChildOf(driver.transform)) continue;
                if (!r.name.ToLowerInvariant().Contains("steer")) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? b.center : (Vector3?)null;
        }

        private static Bounds BodyBounds(GameObject car, GameObject driver)
        {
            var carT = car.transform;
            bool any = false;
            Bounds b = default;
            foreach (var r in car.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r.transform.IsChildOf(driver.transform)) continue;
                var c = carT.InverseTransformPoint(r.bounds.center);
                var e = r.bounds.extents;
                var local = new Bounds(c, 2f * e);
                if (!any) { b = local; any = true; }
                else b.Encapsulate(local);
            }
            return b;
        }

        /// <summary>
        /// X (car space) of the first car surface a ray meets going inboard from <paramref name="start"/>
        /// (car space), or float.MaxValue when it meets none within <paramref name="length"/>.
        /// </summary>
        private static float OutermostHit(Transform carT, HashSet<Collider> colliders, Vector3 start, float length, out string name)
        {
            float best = float.MaxValue;
            name = null;
            foreach (var hit in Physics.RaycastAll(carT.TransformPoint(start), carT.right, length, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!colliders.Contains(hit.collider)) continue;
                float hx = carT.InverseTransformPoint(hit.point).x;
                if (hx < best) { best = hx; name = hit.collider.name; }
            }
            return best;
        }

        private static bool UnderSilhouette(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == "DriverSilhouette") return true;
            return false;
        }

        private static string NearestPart(Animator animator, Vector3 point)
        {
            if (animator == null || !animator.isHuman) return "?";
            string best = "?";
            float bestD = float.MaxValue;
            foreach (var p in Parts)
            {
                var t = animator.GetBoneTransform(p);
                if (t == null) continue;
                float d = (t.position - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p.ToString(); }
            }
            return best;
        }
    }
}
