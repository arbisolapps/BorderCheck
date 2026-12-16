using System.Collections;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Showcase
{
    /// <summary>
    /// Milestone 1 showcase: drives the inspection flow automatically (arrive, window, hood, trunk, let in)
    /// so the scene can be judged on device before the gameplay UI exists. Remove once Milestone 2 drives decisions.
    /// </summary>
    public class Milestone1Showcase : MonoBehaviour
    {
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private InspectionCameraRig cameraRig;
        [SerializeField] private float shotSeconds = 2.4f;
        [SerializeField] private float gapBetweenCars = 2.5f;

        private void Start()
        {
            if (queue != null && cameraRig != null) StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            var shots = new[]
            {
                InspectionCameraPreset.DriverWindow,
                InspectionCameraPreset.Hood,
                InspectionCameraPreset.Trunk,
                InspectionCameraPreset.BoothOverview,
            };

            while (true)
            {
                cameraRig.SetPreset(InspectionCameraPreset.BoothOverview);
                queue.SpawnNext();
                yield return new WaitUntil(() => queue.VehicleAtBooth);
                yield return new WaitForSeconds(0.8f);

                foreach (var shot in shots)
                {
                    cameraRig.SetPreset(shot);
                    yield return new WaitForSeconds(shotSeconds);
                }

                queue.LetIn();
                yield return new WaitUntil(() => queue.CurrentVehicle == null);
                yield return new WaitForSeconds(gapBetweenCars);
            }
        }
    }
}
