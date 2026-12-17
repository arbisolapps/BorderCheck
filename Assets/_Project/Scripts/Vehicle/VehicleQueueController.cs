using System;
using System.Collections;
using System.Collections.Generic;
using BorderCheck.Core;
using BorderCheck.World;
using UnityEngine;

namespace BorderCheck.Vehicle
{
    /// <summary>
    /// Runs the two-barrier checkpoint. Cars wait in a visible queue of slots in front of the closed entry barrier.
    /// The officer lifts the entry barrier (<see cref="LiftEntryBarrier"/>) and the head car drives to the inspection
    /// stop while the rest move up. From the stop the officer lifts the exit barrier (<see cref="LetIn"/>), waves the
    /// car aside into the pit bay (<see cref="SendToPit"/>) so the next car can come in, or refuses it
    /// (<see cref="TurnBack"/>), which sends it round the island and back down the outbound lane.
    /// A car in the pit bay leaves through the exit barrier with <see cref="LetInFromPit"/>.
    /// </summary>
    public class VehicleQueueController : MonoBehaviour
    {
        [Header("Vehicles")]
        [SerializeField] private VehiclePathMover[] vehiclePrefabs;
        [SerializeField] private GameConfig config;

        [Header("Queue")]
        [Tooltip("Far down the road; new cars appear here and drive to the back of the queue.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Queue positions in front of the entry barrier, nearest first. Slot 0 is the hold point at the barrier.")]
        [SerializeField] private Transform[] queueSlots;
        [SerializeField] private bool prefillQueue = true;
        [SerializeField] private float fallbackSpawnInterval = 15f;
        [Tooltip("Delay between each waiting car starting to move up, so the queue creeps forward rather than moving as a block.")]
        [SerializeField] private float advanceStagger = 0.6f;

        [Header("Paths")]
        [Tooltip("Hold point at the entry barrier to the inspection stop.")]
        [SerializeField] private Transform[] enterPath;
        [Tooltip("Inspection stop to just past the exit barrier.")]
        [SerializeField] private Transform[] letInPath;
        [Tooltip("Inspection stop to the pit bay.")]
        [SerializeField] private Transform[] pitPath;
        [Tooltip("Pit bay back onto the lane and just past the exit barrier.")]
        [SerializeField] private Transform[] pitExitPath;
        [Tooltip("Just past the exit barrier to the despawn point inland.")]
        [SerializeField] private Transform[] departPath;
        [Tooltip("Inspection stop, round the island and away down the outbound lane.")]
        [SerializeField] private Transform[] turnBackPath;

        [Header("Checkpoint")]
        [SerializeField] private BarrierArm entryBarrier;
        [SerializeField] private BarrierArm exitBarrier;

        [Header("Demo Loop")]
        [SerializeField] private bool autoDemoLoop = true;
        [SerializeField] private float demoHoldSeconds = 4f;

        /// <summary>The car stopped at, or driving in to, the inspection stop.</summary>
        public VehiclePathMover CurrentVehicle { get; private set; }

        /// <summary>The car in, or driving to, the pit bay.</summary>
        public VehiclePathMover PitVehicle { get; private set; }

        /// <summary>The head of the queue is waiting at the closed entry barrier.</summary>
        public bool VehicleAtEntry => _queue.Count > 0 && _settled.Contains(_queue[0]);

        /// <summary>The current car is stopped at the inspection point, waiting for a decision.</summary>
        public bool VehicleAtBooth { get; private set; }

        /// <summary>The pit car is stopped over the pit.</summary>
        public bool VehicleAtPit { get; private set; }

        /// <summary>Cars waiting in the queue, the one at the barrier included.</summary>
        public int QueueCount => _queue.Count;

        public event Action<VehiclePathMover> OnVehicleAtEntry;
        public event Action<VehiclePathMover> OnVehicleArrivedAtBooth;
        public event Action<VehiclePathMover> OnVehicleAtPit;
        public event Action<VehiclePathMover> OnVehicleDeparted;

        private readonly List<VehiclePathMover> _queue = new List<VehiclePathMover>();
        private readonly HashSet<VehiclePathMover> _settled = new HashSet<VehiclePathMover>();
        private int _spawnCount;
        private bool _entryBusy;
        private bool _exitBusy;

        private void Start()
        {
            if (queueSlots == null || queueSlots.Length == 0 || vehiclePrefabs == null || vehiclePrefabs.Length == 0)
            {
                Debug.LogWarning("[BorderCheck] Vehicle queue has no slots or vehicle prefabs; no cars will arrive.");
                return;
            }
            if (prefillQueue)
                for (int i = 0; i < queueSlots.Length; i++)
                    SpawnInto(i, queueSlots[i].position);
            StartCoroutine(FillQueue());
            if (autoDemoLoop) StartCoroutine(DemoLoop());
        }

        /// <summary>Officer lifts the entry barrier: the head car drives in to the inspection stop.</summary>
        public void LiftEntryBarrier()
        {
            if (!VehicleAtEntry || CurrentVehicle != null || _entryBusy) return;
            var car = _queue[0];
            _queue.RemoveAt(0);
            _settled.Remove(car);
            CurrentVehicle = car;
            Debug.Log($"[BorderCheck] Entry barrier lifted for {car.name}");
            StartCoroutine(LiftEntryRoutine(car));
            StartCoroutine(AdvanceQueue());
        }

        /// <summary>Officer lifts the exit barrier: the inspected car drives on into the country.</summary>
        public void LetIn()
        {
            if (!VehicleAtBooth) return;
            VehicleAtBooth = false;
            Debug.Log($"[BorderCheck] Let through: {CurrentVehicle.name}");
            StartCoroutine(ExitRoutine(CurrentVehicle, letInPath, fromPit: false));
        }

        /// <summary>Wave the inspected car aside into the pit bay, freeing the stop for the next car.</summary>
        public void SendToPit()
        {
            if (!VehicleAtBooth || PitVehicle != null) return;
            var car = CurrentVehicle;
            VehicleAtBooth = false;
            CurrentVehicle = null;
            PitVehicle = car;
            Debug.Log($"[BorderCheck] Waved to the pit: {car.name}");
            car.FollowPath(pitPath, () =>
            {
                VehicleAtPit = true;
                OnVehicleAtPit?.Invoke(car);
            });
        }

        /// <summary>Officer lifts the exit barrier for the car in the pit bay.</summary>
        public void LetInFromPit()
        {
            if (!VehicleAtPit) return;
            VehicleAtPit = false;
            Debug.Log($"[BorderCheck] Let through from the pit: {PitVehicle.name}");
            StartCoroutine(ExitRoutine(PitVehicle, pitExitPath, fromPit: true));
        }

        /// <summary>Refused: the car turns round the island and drives back down the outbound lane.</summary>
        public void TurnBack()
        {
            if (!VehicleAtBooth) return;
            var car = CurrentVehicle;
            VehicleAtBooth = false;
            CurrentVehicle = null;
            Debug.Log($"[BorderCheck] Turned back: {car.name}");
            car.FollowPath(turnBackPath, () => Depart(car));
        }

        private IEnumerator LiftEntryRoutine(VehiclePathMover car)
        {
            _entryBusy = true;
            if (entryBarrier != null)
            {
                entryBarrier.Open();
                yield return new WaitUntil(() => !entryBarrier.IsMoving);
            }
            car.FollowPath(enterPath, () =>
            {
                if (entryBarrier != null) entryBarrier.Close();
                _entryBusy = false;
                VehicleAtBooth = true;
                OnVehicleArrivedAtBooth?.Invoke(car);
            });
        }

        private IEnumerator ExitRoutine(VehiclePathMover car, Transform[] path, bool fromPit)
        {
            // One car through the exit barrier at a time; the other waits where it is.
            yield return new WaitUntil(() => !_exitBusy);
            _exitBusy = true;
            if (exitBarrier != null)
            {
                exitBarrier.Open();
                yield return new WaitUntil(() => !exitBarrier.IsMoving);
            }
            // The stop or bay is released only once the car moves off, so the next car never drives into it.
            if (fromPit) PitVehicle = null;
            else CurrentVehicle = null;
            car.FollowPath(path, () =>
            {
                if (exitBarrier != null) exitBarrier.Close();
                _exitBusy = false;
                car.FollowPath(departPath, () => Depart(car));
            });
        }

        private void Depart(VehiclePathMover car)
        {
            Debug.Log($"[BorderCheck] Departed: {car.name}");
            OnVehicleDeparted?.Invoke(car);
            if (car != null) Destroy(car.gameObject);
        }

        private IEnumerator AdvanceQueue()
        {
            var moving = new List<VehiclePathMover>(_queue);
            for (int i = 0; i < moving.Count; i++)
            {
                yield return new WaitForSeconds(advanceStagger);
                var car = moving[i];
                int slot = _queue.IndexOf(car);
                if (slot >= 0) DriveToSlot(car, slot);
            }
        }

        private IEnumerator FillQueue()
        {
            while (true)
            {
                yield return new WaitForSeconds(NextSpawnDelay());
                if (_queue.Count < queueSlots.Length)
                {
                    var start = spawnPoint != null ? spawnPoint.position : queueSlots[queueSlots.Length - 1].position;
                    var car = SpawnInto(_queue.Count, start);
                    DriveToSlot(car, _queue.Count - 1);
                }
            }
        }

        /// <summary>Instantiates the next prefab at a position facing up the lane and appends it to the queue.</summary>
        private VehiclePathMover SpawnInto(int slot, Vector3 position)
        {
            var prefab = vehiclePrefabs[_spawnCount % vehiclePrefabs.Length];
            _spawnCount++;
            Vector3 lookDir = queueSlots[0].position - queueSlots[queueSlots.Length - 1].position;
            lookDir.y = 0f;
            var rot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir) : Quaternion.identity;
            var car = Instantiate(prefab, position, rot, transform);
            _queue.Add(car);
            if ((position - queueSlots[slot].position).sqrMagnitude < 0.01f) MarkSettled(car);
            return car;
        }

        private void DriveToSlot(VehiclePathMover car, int slot)
        {
            _settled.Remove(car);
            car.FollowPath(new[] { queueSlots[slot] }, () => MarkSettled(car));
        }

        private void MarkSettled(VehiclePathMover car)
        {
            _settled.Add(car);
            if (_queue.Count > 0 && _queue[0] == car) OnVehicleAtEntry?.Invoke(car);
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
                yield return new WaitUntil(() => VehicleAtEntry && CurrentVehicle == null);
                yield return new WaitForSeconds(1f);
                LiftEntryBarrier();
                yield return new WaitUntil(() => VehicleAtBooth);
                yield return new WaitForSeconds(demoHoldSeconds);
                LetIn();
            }
        }
    }
}
