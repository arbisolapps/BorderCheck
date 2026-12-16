using System;
using System.Collections;
using BorderCheck.Core;
using BorderCheck.World;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Spawns vehicles one at a time, drives them to the booth, and sends them on after a decision.
    /// Milestone 1 runs an automatic demo loop (arrive, hold, let in) until gameplay drives decisions.
    /// </summary>
    public class VehicleQueueController : MonoBehaviour
    {
        [Header("Vehicles")]
        [SerializeField] private VehiclePathMover[] vehiclePrefabs;
        [SerializeField] private GameConfig config;

        [Header("Paths")]
        [SerializeField] private Transform[] arrivePath;
        [SerializeField] private Transform[] letInPath;
        [SerializeField] private Transform[] turnBackPath;

        [Header("Checkpoint")]
        [SerializeField] private BarrierArm barrier;

        [Header("Demo Loop (Milestone 1)")]
        [SerializeField] private bool autoDemoLoop = true;
        [SerializeField] private float demoHoldSeconds = 4f;
        [SerializeField] private float fallbackSpawnInterval = 3f;

        public VehiclePathMover CurrentVehicle { get; private set; }
        public bool VehicleAtBooth { get; private set; }

        public event Action<VehiclePathMover> OnVehicleArrivedAtBooth;
        public event Action<VehiclePathMover> OnVehicleDeparted;

        private int _spawnCount;

        private void Start()
        {
            if (autoDemoLoop) StartCoroutine(DemoLoop());
        }

        /// <summary>Spawns the next vehicle and drives it to the booth stop line.</summary>
        public void SpawnNext()
        {
            if (CurrentVehicle != null || vehiclePrefabs == null || vehiclePrefabs.Length == 0) return;
            if (arrivePath == null || arrivePath.Length == 0) return;

            var prefab = vehiclePrefabs[_spawnCount % vehiclePrefabs.Length];
            _spawnCount++;

            Vector3 start = arrivePath[0].position;
            Vector3 lookDir = arrivePath.Length > 1 ? arrivePath[1].position - start : arrivePath[0].forward;
            lookDir.y = 0f;
            Quaternion rot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir) : Quaternion.identity;

            CurrentVehicle = Instantiate(prefab, start, rot, transform);
            VehicleAtBooth = false;
            CurrentVehicle.FollowPath(arrivePath, HandleArrivedAtBooth);
        }

        /// <summary>Opens the barrier and drives the current vehicle through.</summary>
        public void LetIn()
        {
            if (!VehicleAtBooth) return;
            VehicleAtBooth = false;
            StartCoroutine(LetInRoutine());
        }

        private IEnumerator LetInRoutine()
        {
            if (barrier != null)
            {
                barrier.Open();
                yield return new WaitUntil(() => !barrier.IsMoving);
            }
            CurrentVehicle.FollowPath(letInPath, HandleDeparted);
        }

        /// <summary>Sends the current vehicle back the way it came. The barrier stays closed.</summary>
        public void TurnBack()
        {
            if (!VehicleAtBooth) return;
            VehicleAtBooth = false;
            CurrentVehicle.FollowPath(turnBackPath, HandleDeparted);
        }

        private void HandleArrivedAtBooth()
        {
            VehicleAtBooth = true;
            OnVehicleArrivedAtBooth?.Invoke(CurrentVehicle);
        }

        private void HandleDeparted()
        {
            var departed = CurrentVehicle;
            CurrentVehicle = null;
            if (barrier != null) barrier.Close();
            OnVehicleDeparted?.Invoke(departed);
            if (departed != null) Destroy(departed.gameObject);
        }

        private float NextSpawnDelay()
        {
            if (config == null) return fallbackSpawnInterval;
            return UnityEngine.Random.Range(config.minSpawnIntervalSec, config.maxSpawnIntervalSec);
        }

        private IEnumerator DemoLoop()
        {
            while (true)
            {
                SpawnNext();
                yield return new WaitUntil(() => VehicleAtBooth);
                yield return new WaitForSeconds(demoHoldSeconds);
                LetIn();
                yield return new WaitUntil(() => CurrentVehicle == null);
                yield return new WaitForSeconds(NextSpawnDelay());
            }
        }
    }
}
