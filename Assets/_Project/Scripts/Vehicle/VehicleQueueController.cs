using System;
using System.Collections;
using System.Collections.Generic;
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
    /// A car in the pit bay leaves through the exit barrier with <see cref="LetInFromPit"/>, is refused with
    /// <see cref="TurnBackFromPit"/>, or is arrested. Arrested cars are driven to the search hangar.
    /// There are no spawn timers: a shift's cars fill the queue at once, and a freed slot is refilled straight away
    /// while the shift still has cars to come (<see cref="BeginShift"/>). Without a shift the queue never runs dry.
    /// </summary>
    public class VehicleQueueController : MonoBehaviour
    {
        [Header("Vehicles")]
        [SerializeField] private VehiclePathMover[] vehiclePrefabs;

        [Header("Queue")]
        [Tooltip("Far down the road; new cars appear here and drive to the back of the queue.")]
        [SerializeField] private Transform spawnPoint;
        [Tooltip("Queue positions in front of the entry barrier, nearest first. Slot 0 is the hold point at the barrier.")]
        [SerializeField] private Transform[] queueSlots;
        [SerializeField] private bool prefillQueue = true;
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
        [Tooltip("Pit bay, across the lane north of the stop, round the island and away down the outbound lane.")]
        [SerializeField] private Transform[] pitTurnBackPath;
        [Tooltip("Inspection stop to the search hangar apron, where arrested cars are impounded.")]
        [SerializeField] private Transform[] arrestPath;
        [Tooltip("Pit bay to the search hangar apron.")]
        [SerializeField] private Transform[] pitArrestPath;
        [Tooltip("Parking bays in the impound lot. Arrested cars drive to one and stay; empty = removed at the path end.")]
        [SerializeField] private Transform[] impoundBays;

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

        /// <summary>The car at (or moving up to) the entry barrier, or null.</summary>
        public VehiclePathMover HeadVehicle => _queue.Count > 0 ? _queue[0] : null;

        public event Action<VehiclePathMover> OnVehicleAtEntry;
        public event Action<VehiclePathMover> OnVehicleArrivedAtBooth;
        public event Action<VehiclePathMover> OnVehicleAtPit;
        public event Action<VehiclePathMover> OnVehicleDeparted;

        /// <summary>Raised for every car as it is created, before it moves.</summary>
        public event Action<VehiclePathMover> OnVehicleSpawned;

        /// <summary>Set before Start by a shift that will call <see cref="BeginShift"/> itself.</summary>
        public bool ManagedByShift { get; set; }

        /// <summary>Cars of this shift not yet created.</summary>
        public int CarsToCome => _budget;

        private readonly List<VehiclePathMover> _queue = new List<VehiclePathMover>();
        private readonly HashSet<VehiclePathMover> _settled = new HashSet<VehiclePathMover>();
        private int _spawnCount;
        private bool _entryBusy;
        private bool _exitBusy;
        private int _budget;

        // Headlamps: every car on the road, after dark.
        private readonly List<VehicleLights> _lights = new List<VehicleLights>();

        // Impounded cars stay parked in their bay until a newer arrest needs it.
        private VehiclePathMover[] _parked;
        private int _nextBay;
        private ShiftAtmosphereController _atmosphere;
        private bool _night;
        private float _nextLights;
        private const float LightsRefresh = 0.25f;

        private void Start()
        {
            _atmosphere = FindFirstObjectByType<ShiftAtmosphereController>();
            if (_atmosphere != null)
            {
                _atmosphere.MoodChanged += OnMoodChanged;
                OnMoodChanged(_atmosphere.CurrentMood);
            }
            if (!ManagedByShift) BeginShift(int.MaxValue, firstPrefab: 0);
            if (autoDemoLoop) StartCoroutine(DemoLoop());
        }

        private void OnDestroy()
        {
            if (_atmosphere != null) _atmosphere.MoodChanged -= OnMoodChanged;
        }

        private void OnMoodChanged(ShiftMood mood)
        {
            _night = mood == ShiftMood.Dusk || mood == ShiftMood.NightStorm;
            _nextLights = 0f;
        }

        private void Update()
        {
            if (Time.time < _nextLights) return;
            _nextLights = Time.time + LightsRefresh;
            // Lamps glow on every car after dark; road beams only on the cars around the booth (the one at the barrier,
            // the one at the stop and the one in the pit bay), so at most six spot lights are ever on.
            var head = HeadVehicle;
            for (int i = _lights.Count - 1; i >= 0; i--)
            {
                var l = _lights[i];
                if (l == null)
                {
                    _lights.RemoveAt(i);
                    continue;
                }
                var car = l.GetComponent<VehiclePathMover>();
                bool near = car == head || car == CurrentVehicle || car == PitVehicle;
                l.Set(_night, _night && near);
            }
        }

        /// <summary>
        /// Starts a shift of <paramref name="cars"/> cars: the queue fills at once (no timers) and each car that
        /// leaves the queue is replaced while cars remain. <paramref name="firstPrefab"/> picks which model leads.
        /// </summary>
        public void BeginShift(int cars, int firstPrefab)
        {
            if (queueSlots == null || queueSlots.Length == 0 || vehiclePrefabs == null || vehiclePrefabs.Length == 0)
            {
                Debug.LogWarning("[BorderCheck] Vehicle queue has no slots or vehicle prefabs; no cars will arrive.");
                return;
            }
            _budget = cars;
            _spawnCount = Mathf.Max(0, firstPrefab);
            for (int i = 0; i < queueSlots.Length && _budget > 0; i++)
            {
                if (prefillQueue) SpawnInto(i, queueSlots[i].position);
                else DriveToSlot(SpawnInto(i, SpawnPosition), i);
            }
        }

        private Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : queueSlots[queueSlots.Length - 1].position;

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
            if (_budget > 0)
            {
                // The freed back slot is refilled from down the road straight away.
                var next = SpawnInto(_queue.Count, SpawnPosition);
                DriveToSlot(next, _queue.Count - 1);
            }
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

        /// <summary>Refuses the car in the pit bay: it crosses north of the stop and leaves down the outbound lane.</summary>
        public void TurnBackFromPit()
        {
            if (!VehicleAtPit) return;
            var car = PitVehicle;
            VehicleAtPit = false;
            PitVehicle = null;
            Debug.Log($"[BorderCheck] Turned back from the pit: {car.name}");
            car.FollowPath(pitTurnBackPath, () => Depart(car));
        }

        /// <summary>Arrests the driver at the stop: the car is driven off to the search hangar and impounded.</summary>
        public void Arrest()
        {
            if (!VehicleAtBooth) return;
            var car = CurrentVehicle;
            VehicleAtBooth = false;
            CurrentVehicle = null;
            Debug.Log($"[BorderCheck] Arrested at the stop: {car.name}");
            Impound(car, arrestPath);
        }

        /// <summary>Arrests the driver of the car in the pit bay.</summary>
        public void ArrestFromPit()
        {
            if (!VehicleAtPit) return;
            var car = PitVehicle;
            VehicleAtPit = false;
            PitVehicle = null;
            Debug.Log($"[BorderCheck] Arrested in the pit: {car.name}");
            Impound(car, pitArrestPath);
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
            // Rolls straight on from the exit path into the departure (no second stop past the barrier).
            car.FollowPath(path, () =>
            {
                if (exitBarrier != null) exitBarrier.Close();
                _exitBusy = false;
                car.FollowPath(departPath, () => Depart(car));
            }, stopAtEnd: false);
        }

        /// <summary>Drives an arrested car to the impound lot's gate, then into a free bay where it stays parked.</summary>
        private void Impound(VehiclePathMover car, Transform[] path)
        {
            if (impoundBays == null || impoundBays.Length == 0)
            {
                car.FollowPath(path, () => Depart(car));
                return;
            }
            if (_parked == null || _parked.Length != impoundBays.Length) _parked = new VehiclePathMover[impoundBays.Length];
            int bay = _nextBay++ % impoundBays.Length;
            car.FollowPath(path, () => StartCoroutine(ParkRoutine(car, bay)));
        }

        private IEnumerator ParkRoutine(VehiclePathMover car, int bay)
        {
            // The shift moves on as soon as the car is at the gate. The oldest impounded car leaves its bay only
            // while nobody is looking at it, so no car ever vanishes in view; the new one waits at the gate till then.
            OnVehicleDeparted?.Invoke(car);
            var old = _parked[bay];
            while (old != null && IsSeen(old)) yield return null;
            if (old != null) Destroy(old.gameObject);
            _parked[bay] = car;
            if (car == null) yield break;
            car.FollowPath(BayPath(impoundBays[bay]), () => Park(car));
        }

        /// <summary>The way into a bay: its child points in order (the turn off the yard road that squares the car up), then the bay.</summary>
        private static Transform[] BayPath(Transform bay)
        {
            var path = new Transform[bay.childCount + 1];
            for (int i = 0; i < bay.childCount; i++) path[i] = bay.GetChild(i);
            path[bay.childCount] = bay;
            return path;
        }

        private void Park(VehiclePathMover car)
        {
            Debug.Log($"[BorderCheck] Impounded: {car.name}");
            car.EngineRunning = false;
            if (car.TryGetComponent<VehicleLights>(out var lights))
            {
                lights.Set(false, false);
                _lights.Remove(lights);
            }
            if (car.TryGetComponent<DriverSeat>(out var seat)) seat.Vacate();
        }

        /// <summary>Inside the gameplay camera's view (Renderer.isVisible also counts shadow and Scene-view rendering).</summary>
        private static bool IsSeen(VehiclePathMover car)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (var r in car.GetComponentsInChildren<Renderer>())
                if (r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)) return true;
            return false;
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

        /// <summary>Instantiates the next prefab at a position facing up the lane and appends it to the queue.</summary>
        private VehiclePathMover SpawnInto(int slot, Vector3 position)
        {
            var prefab = vehiclePrefabs[_spawnCount % vehiclePrefabs.Length];
            _spawnCount++;
            Vector3 lookDir = queueSlots[0].position - queueSlots[queueSlots.Length - 1].position;
            lookDir.y = 0f;
            var rot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir) : Quaternion.identity;
            var car = Instantiate(prefab, position, rot, transform);
            _lights.Add(car.TryGetComponent<VehicleLights>(out var lights) ? lights : car.gameObject.AddComponent<VehicleLights>());
            if (!car.TryGetComponent<VehicleEngineFx>(out _)) car.gameObject.AddComponent<VehicleEngineFx>();
            _nextLights = 0f;
            _queue.Add(car);
            if (_budget != int.MaxValue) _budget--;
            OnVehicleSpawned?.Invoke(car);
            if ((position - queueSlots[slot].position).sqrMagnitude < 0.01f) MarkSettled(car);
            return car;
        }

        private void DriveToSlot(VehiclePathMover car, int slot)
        {
            _settled.Remove(car);
            // The real driver takes over as the car moves up to the barrier, well down the lane from the booth.
            if (slot == 0) FeatureDriver(car);
            car.FollowPath(new[] { queueSlots[slot] }, () => MarkSettled(car));
        }

        private void MarkSettled(VehiclePathMover car)
        {
            _settled.Add(car);
            if (_queue.Count > 0 && _queue[0] == car)
            {
                FeatureDriver(car);
                OnVehicleAtEntry?.Invoke(car);
            }
        }

        private static void FeatureDriver(VehiclePathMover car)
        {
            if (car != null && car.TryGetComponent<DriverSeat>(out var seat)) seat.Feature();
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
