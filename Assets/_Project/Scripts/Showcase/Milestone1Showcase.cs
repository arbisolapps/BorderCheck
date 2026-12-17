using System.Collections;
using System.Globalization;
using BorderCheck.Core;
using BorderCheck.Player;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Showcase
{
    /// <summary>
    /// Milestone 1 showcase: drives the inspection flow automatically (lift entry barrier, window, hood, trunk, then lift
    /// the exit barrier or wave every third car into the pit bay)
    /// so the scene can be judged on device without touching it. It runs only when launched with <c>-showcase</c> or
    /// <c>-view</c>; otherwise the officer walks the post (<see cref="CameraModeDirector"/>).
    /// For device review shots, the launch argument <c>-view px,py,pz,tx,ty,tz</c> pins the camera at a position looking
    /// at a target (on Android: <c>adb shell am start ... -e unity "-view 1.5,1.7,-9,0,2,12"</c>); cars keep cycling.
    /// </summary>
    public class Milestone1Showcase : MonoBehaviour
    {
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private InspectionCameraRig cameraRig;
        [SerializeField] private float shotSeconds = 2.4f;
        [SerializeField] private float gapBetweenCars = 2.5f;

        private void Start()
        {
            bool fixedView = TryGetFixedView(out var pos, out var target);
            if (!fixedView && !LaunchArgs.Has("-showcase"))
            {
                enabled = false;
                return;
            }
            var director = FindAnyObjectByType<CameraModeDirector>();
            if (director != null) director.HandOverToShowcase();

            if (fixedView && cameraRig != null)
            {
                cameraRig.enabled = false;
                cameraRig.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
                Debug.Log($"[BorderCheck] Fixed review view at {pos} looking at {target}");
            }
            if (queue != null && cameraRig != null) StartCoroutine(Run());
        }

        private static bool TryGetFixedView(out Vector3 pos, out Vector3 target)
        {
            pos = target = Vector3.zero;
            if (LaunchArgs.TryGet("-view", out var view))
            {
                var parts = view.Split(',');
                if (parts.Length != 6) return false;
                var v = new float[6];
                for (int k = 0; k < 6; k++)
                    if (!float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out v[k])) return false;
                pos = new Vector3(v[0], v[1], v[2]);
                target = new Vector3(v[3], v[4], v[5]);
                return true;
            }
            return false;
        }

        private IEnumerator Run()
        {
            var shots = new[]
            {
                InspectionCameraPreset.DriverWindow,
                InspectionCameraPreset.Hood,
                InspectionCameraPreset.Trunk,
                InspectionCameraPreset.PostOverview,
            };

            int carNumber = 0;
            while (true)
            {
                cameraRig.SetPreset(InspectionCameraPreset.PostOverview);
                // A car waved into the pit bay earlier is cleared through the exit barrier first.
                if (queue.VehicleAtPit) queue.LetInFromPit();
                yield return new WaitUntil(() => queue.VehicleAtEntry && queue.CurrentVehicle == null);
                yield return new WaitForSeconds(1.2f);
                queue.LiftEntryBarrier();
                yield return new WaitUntil(() => queue.VehicleAtBooth);
                yield return new WaitForSeconds(0.8f);

                foreach (var shot in shots)
                {
                    cameraRig.SetPreset(shot);
                    yield return new WaitForSeconds(shotSeconds);
                }

                // Every third car is waved aside to the pit bay, so the tour shows both routes out.
                carNumber++;
                if (carNumber % 3 == 0 && queue.PitVehicle == null) queue.SendToPit();
                else queue.LetIn();
                yield return new WaitUntil(() => queue.CurrentVehicle == null);
                yield return new WaitForSeconds(gapBetweenCars);
            }
        }
    }
}
