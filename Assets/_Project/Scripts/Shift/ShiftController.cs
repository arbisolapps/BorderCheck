using System;
using System.Collections;
using System.Collections.Generic;
using BorderCheck.Contraband;
using BorderCheck.Core;
using BorderCheck.Inspection;
using BorderCheck.Vehicle;
using BorderCheck.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Random = System.Random;

namespace BorderCheck.Shift
{
    public enum ShiftState
    {
        /// <summary>The decree is on the desk; the queue waits at the closed barrier.</summary>
        Briefing,

        /// <summary>Cars are being inspected.</summary>
        Open,

        /// <summary>Every car has a decision; the summary is up.</summary>
        Summary
    }

    /// <summary>Which car a decision is for: the one at the stop or the one waved into the pit bay.</summary>
    public enum CarSpot
    {
        Stop,
        Pit
    }

    /// <summary>
    /// Runs one shift end to end: builds the day's decree and the plan of who is in each car, gives every car its
    /// driver, papers, plate and hidden packages as it is created, takes the officer's decisions (scoring and saving
    /// each one), and ends with a summary and the next day. Owns no UI; views read it and call its commands.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class ShiftController : MonoBehaviour
    {
        [SerializeField] private VehicleQueueController queue;
        [SerializeField] private ShiftAtmosphereController atmosphere;
        [SerializeField] private GameConfig config;
        [SerializeField] private int carsPerShift = 5;

        [Header("Car dressing")]
        [SerializeField] private TMP_FontAsset plateFont;
        [SerializeField] private Material plateBacking;
        [Tooltip("Package props by ContrabandType: index 0 Cash, 1 Alcohol, 2 Tobacco, 3 Drugs.")]
        [SerializeField] private GameObject[] contrabandProps;
        [Tooltip("Realistic driver models; without them cars keep their simple silhouette drivers.")]
        [SerializeField] private DriverRoster drivers;

        /// <summary>Pause between the last decision and the summary, so the last car visibly moves off.</summary>
        private const float SummaryBeat = 1.6f;

        public ShiftState State { get; private set; } = ShiftState.Briefing;
        public int Day { get; private set; } = 1;
        public DailyDecree Decree { get; private set; }
        /// <summary>Today's rolled weather (<see cref="WeatherFor"/>); a <c>-weather</c> launch argument still overrides what shows.</summary>
        public Weather ShiftWeather { get; private set; }
        public int CarsTotal => carsPerShift;
        public int CarsDecided => _results.Count;
        public IReadOnlyList<InspectionResult> Results => _results;
        public int MoneyEarned { get; private set; }

        /// <summary>Money in the save, or the starting purse when no save manager is present.</summary>
        public int Money => SaveManager.Instance != null && SaveManager.Instance.Data != null
            ? SaveManager.Instance.Data.money
            : (config ? config.startMoney : 250);

        public event Action<ShiftState> StateChanged;

        /// <summary>A car stopped at the stop (false) or over the pit (true) with this driver.</summary>
        public event Action<Traveller, CarSpot> TravellerArrived;

        public event Action<InspectionResult> Decided;
        public event Action<WantedBulletin> BulletinAired;

        /// <summary>A package was seized; the count is how many that car had left.</summary>
        public event Action<ContrabandEntry, int> Seized;

        private readonly Dictionary<VehiclePathMover, Traveller> _travellers = new Dictionary<VehiclePathMover, Traveller>();
        private readonly Dictionary<ContrabandEntry, GameObject> _props = new Dictionary<ContrabandEntry, GameObject>();
        private readonly List<InspectionResult> _results = new List<InspectionResult>();
        private readonly HashSet<string> _usedNames = new HashSet<string>();
        private List<Violation> _plan;
        private Random _rng;
        private int _assigned;
        private bool _managing;

        private void Awake()
        {
            // The automatic review tour and fixed review views drive the queue themselves.
            _managing = !LaunchArgs.Has("-showcase") && !LaunchArgs.Has("-view");
            if (_managing && queue != null) queue.ManagedByShift = true;
            else enabled = false;
        }

        private void Start()
        {
            if (!_managing) return;
            var save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            Day = save != null ? Mathf.Max(1, save.day) : 1;
            _rng = new Random(Day * 7919 + 17);
            Decree = NPCDataGenerator.MakeDecree(Day, _rng);
            _plan = NPCDataGenerator.PlanShift(Day, carsPerShift, Decree, _rng);
            if (ForceShowcaseFaults) ShowcaseFaults();

            ShiftWeather = WeatherFor(Day, MoodFor(Day));
            if (atmosphere != null && !LaunchArgs.Has("-mood")) atmosphere.ApplyMood(MoodFor(Day), ShiftWeather);

            queue.OnVehicleSpawned += Assign;
            queue.OnVehicleArrivedAtBooth += car => Arrived(car, CarSpot.Stop);
            queue.OnVehicleAtPit += car => Arrived(car, CarSpot.Pit);
            queue.BeginShift(carsPerShift, firstPrefab: Day - 1);
            Debug.Log($"[BorderCheck] Shift day {Day} ({GameCalendar.Format(Decree.date)}): {MoodFor(Day)}, {ShiftWeather}; plan {string.Join(", ", _plan)}");
        }

        /// <summary>The approved golden-hour look opens the game; later days rotate through the other moods.</summary>
        public static ShiftMood MoodFor(int day) => ((day - 1) % 4) switch
        {
            0 => ShiftMood.GoldenHour,
            1 => ShiftMood.Morning,
            2 => ShiftMood.Dusk,
            _ => ShiftMood.NightStorm
        };

        /// <summary>One shift in this many is wet (owner, 2026-12-19: most of the time there is no rain).</summary>
        public const int RainEveryDays = 5;

        /// <summary>
        /// The shift's weather: exactly one wet day in each block of <see cref="RainEveryDays"/> days, at a position
        /// that changes from block to block, so rain is unpredictable but never clusters or vanishes for weeks. Day 1
        /// is always dry (the approved first look). Worked out from the day alone, so a reload keeps the same weather
        /// and the shift's own random draws (decree, travellers) are untouched.
        /// </summary>
        public static Weather WeatherFor(int day, ShiftMood mood)
        {
            int index = Mathf.Max(1, day) - 1;
            int block = index / RainEveryDays;
            int first = block == 0 ? 1 : 0;
            uint slot = (uint)first + Hash(unchecked((uint)block * 2654435761u + 0x9e3779b9u)) % (uint)(RainEveryDays - first);
            return index % RainEveryDays == slot ? ShiftAtmosphereController.WetWeatherFor(mood) : Weather.Dry;
        }

        private static uint Hash(uint x)
        {
            unchecked
            {
                x ^= x >> 16; x *= 0x7feb352du;
                x ^= x >> 15; x *= 0x846ca68bu;
                x ^= x >> 16;
            }
            return x;
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Leaves the decree on the desk and opens the post; the radio reads the day's bulletins.</summary>
        public void BeginShift()
        {
            if (State != ShiftState.Briefing) return;
            SetState(ShiftState.Open);
            foreach (var b in Decree.bulletins) BulletinAired?.Invoke(b);
        }

        /// <summary>
        /// Development smoke test only (set by <see cref="ShiftAutoPlay"/>): on a day that allows searches, the first
        /// car with both a bonnet and a boot carries a package in each, so every run shows a search on device.
        /// </summary>
        public bool ForceSearchCar { get; set; }

        /// <summary>Development smoke test only (set by <see cref="ShiftAutoPlay"/>): see <see cref="ShowcaseFaults"/>.</summary>
        public bool ForceShowcaseFaults { get; set; }

        private bool _forcedSearch;

        public Traveller TravellerAt(CarSpot spot)
        {
            if (queue == null) return null;
            var car = spot == CarSpot.Stop ? (queue.VehicleAtBooth ? queue.CurrentVehicle : null)
                                           : (queue.VehicleAtPit ? queue.PitVehicle : null);
            return car != null && _travellers.TryGetValue(car, out var t) ? t : null;
        }

        public Traveller TravellerOf(VehiclePathMover car) =>
            car != null && _travellers.TryGetValue(car, out var t) ? t : null;

        public bool CanSendToPit => State == ShiftState.Open && queue.VehicleAtBooth && queue.PitVehicle == null;

        /// <summary>Waves the car at the stop aside into the pit bay so the next car can come in.</summary>
        public void SendToPit()
        {
            if (!CanSendToPit) return;
            queue.SendToPit();
        }

        /// <summary>Final decision for the car at <paramref name="spot"/>: scores it, saves it and moves the car.</summary>
        public InspectionResult Decide(CarSpot spot, InspectionDecision decision)
        {
            if (State != ShiftState.Open || decision == InspectionDecision.None) return null;
            if (decision == InspectionDecision.Arrest && !Decree.arrestsAllowed)
            {
                Debug.LogWarning($"[BorderCheck] Arrest refused at the {spot}: today's decree does not allow arrests");
                return null;
            }
            var t = TravellerAt(spot);
            if (t == null) return null;

            var result = InspectionController.Score(t, decision, config);
            InspectionController.Book(result);
            _results.Add(result);
            MoneyEarned += result.moneyDelta;
            Debug.Log($"[BorderCheck] Decision {decision} for {t.passportName} at the {spot}: expected {result.expectedDecision} ({TravellerRules.Describe(t.violations)}), {result.moneyDelta:+0;-0} money");

            switch (decision)
            {
                case InspectionDecision.Approve:
                    if (spot == CarSpot.Stop) queue.LetIn(); else queue.LetInFromPit();
                    break;
                case InspectionDecision.Deny:
                    if (spot == CarSpot.Stop) queue.TurnBack(); else queue.TurnBackFromPit();
                    break;
                case InspectionDecision.Arrest:
                    if (spot == CarSpot.Stop) queue.Arrest(); else queue.ArrestFromPit();
                    break;
            }

            Decided?.Invoke(result);
            if (_results.Count >= carsPerShift) StartCoroutine(EndShift());
            return result;
        }

        /// <summary>Packages behind <paramref name="stashId"/> of the car at the stop that are still aboard.</summary>
        public int PackagesIn(string stashId)
        {
            var t = TravellerAt(CarSpot.Stop);
            if (t == null) return 0;
            int n = 0;
            foreach (var c in t.contraband) if (c.stashId == stashId && !c.seized) n++;
            return n;
        }

        /// <summary>Seizes every package behind <paramref name="stashId"/> of the car at the stop.</summary>
        public int SeizeIn(string stashId)
        {
            var t = TravellerAt(CarSpot.Stop);
            if (t == null || !Decree.searchesAllowed) return 0;
            int n = 0;
            foreach (var c in t.contraband)
            {
                if (c.stashId != stashId || c.seized) continue;
                c.seized = true;
                n++;
                if (_props.TryGetValue(c, out var prop) && prop != null) Destroy(prop);
                Seized?.Invoke(c, t.contraband.Count - t.SeizedCount);
            }
            if (n > 0) Debug.Log($"[BorderCheck] Seized {n} package(s) from the {stashId} of {t.passportName}'s car");
            return n;
        }

        /// <summary>Books the day as finished and loads the next shift.</summary>
        public void NextDay()
        {
            if (State != ShiftState.Summary) return;
            if (SaveManager.Instance != null && SaveManager.Instance.Data != null)
            {
                SaveManager.Instance.Data.day = Day + 1;
                SaveManager.Instance.Data.dailyCheckedCount = 0;
                SaveManager.Instance.Save();
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ------------------------------------------------------------------ internals

        private IEnumerator EndShift()
        {
            yield return new WaitForSeconds(SummaryBeat);
            SetState(ShiftState.Summary);
            Debug.Log($"[BorderCheck] Shift day {Day} complete: {CountCorrect()}/{carsPerShift} correct, {MoneyEarned:+0;-0} money");
        }

        public int CountCorrect()
        {
            int n = 0;
            foreach (var r in _results) if (r.Correct) n++;
            return n;
        }

        private void Arrived(VehiclePathMover car, CarSpot spot)
        {
            var t = TravellerOf(car);
            // The driver winds the window down to hand over the papers.
            if (spot == CarSpot.Stop && car.TryGetComponent<DriverWindowGlass>(out var window)) window.RollDown();
            if (t != null) TravellerArrived?.Invoke(t, spot);
        }

        /// <summary>Gives a newly created car its driver, papers, plate and any hidden packages.</summary>
        private void Assign(VehiclePathMover car)
        {
            if (_assigned >= _plan.Count) return;
            var stashes = car.GetComponentsInChildren<ContrabandStash>(true);
            var ids = new List<string>();
            foreach (var s in stashes)
                if (Searchable(s.stashId) && !ids.Contains(s.stashId)) ids.Add(s.stashId);
            var look = car.GetComponent<VehicleAppearance>();

            var info = new CarInfo { model = ModelName(car.name), muddy = look != null && look.IsMuddy, stashIds = ids };
            var t = NPCDataGenerator.Generate(_plan[_assigned], info, Decree, _usedNames, _rng);
            _assigned++;
            if (ForceSearchCar && !_forcedSearch && Decree.searchesAllowed && ids.Contains("Hood") && ids.Contains("Trunk"))
            {
                _forcedSearch = true;
                // Bonnet and boot only: the back seat waits for its own day (NPCDataGenerator.CabinFromDay).
                foreach (var id in new[] { "Hood", "Trunk" })
                    if (!t.contraband.Exists(c => c.stashId == id))
                        t.contraband.Add(new ContrabandEntry { type = id == "Hood" ? ContrabandType.Cash : ContrabandType.Alcohol, stashId = id });
                t.violations |= Violation.Contraband;
            }
            _travellers[car] = t;
            car.name = $"{car.name.Replace("(Clone)", "")} [{t.physicalPlate}]";

            VehiclePlate.Apply(car.transform, t.physicalPlate, plateFont, plateBacking);
            if (drivers != null && car.TryGetComponent<DriverSeat>(out var seat)) seat.Seat(drivers, t);
            HideAndCover(car.transform, stashes, t);
        }

        /// <summary>
        /// Lays the three search covers in each bay (bonnet, boot) and puts any package under one of them, picked at
        /// random, so finding it takes checking the bay place by place (or the UV torch).
        /// </summary>
        /// <summary>Bays a package can be hidden in, each laid with search covers: bonnet, boot and back seat.</summary>
        private static bool Searchable(string stashId) => stashId == "Hood" || stashId == "Trunk" || stashId == "Cabin";

        private void HideAndCover(Transform car, ContrabandStash[] stashes, Traveller t)
        {
            foreach (var s in stashes)
            {
                if (!Searchable(s.stashId)) continue;
                if (car.Find("SearchCovers_" + s.stashId) != null) continue;
                var entry = t.contraband.Find(c => c.stashId == s.stashId);
                var spot = car.Find("StashSpot_" + s.stashId);
                if (spot == null)
                {
                    if (entry != null) Debug.LogWarning($"[BorderCheck] {car.name}: no StashSpot_{s.stashId}; the {entry.type} package is left out.");
                    continue;
                }
                var places = SearchCovers.Places(spot);
                int at = _rng.Next(places.Length);
                var hidden = entry != null ? PlaceProp(car, s, entry, places[at], spot.rotation) : null;
                var holder = new GameObject("SearchCovers_" + s.stashId);
                holder.transform.SetParent(car, false);
                holder.AddComponent<SearchCovers>().Build(s, spot, places, hidden, hidden != null ? at : -1);
            }
        }

        /// <summary>
        /// Seats a package at <paramref name="at"/> on the bay's floor (the StashSpot patch found when the vehicle prefab
        /// was built) and hands it to the stash, which keeps it hidden until the lid starts to open.
        /// </summary>
        private GameObject PlaceProp(Transform car, ContrabandStash stash, ContrabandEntry entry, Vector3 at, Quaternion facing)
        {
            int index = (int)entry.type - 1;
            if (contrabandProps == null || index < 0 || index >= contrabandProps.Length || contrabandProps[index] == null) return null;
            var prop = Instantiate(contrabandProps[index], car);
            prop.transform.SetPositionAndRotation(at, facing * Quaternion.Euler(0f, (_props.Count * 7) % 14 - 7, 0f));
            prop.name = $"Contraband_{entry.type}_{entry.stashId}";
            _props[entry] = prop;
            stash.Hold(prop);
            return prop;
        }

        /// <summary>
        /// Development autoplay: makes sure the shift has a forged passport and a driver whose story does not match
        /// (when the decree checks them), taking the place of other paper faults, else of one honest driver.
        /// </summary>
        private void ShowcaseFaults()
        {
            var wanted = new List<Violation>();
            if (Decree.sealRequired) wanted.Add(Violation.ForgedPassport);
            if (Decree.questioning) wanted.Add(Violation.StoryMismatch);
            foreach (var w in wanted)
            {
                if (_plan.Contains(w)) continue;
                int at = _plan.FindIndex(v => v != Violation.None && v != Violation.Wanted && v != Violation.Contraband && !wanted.Contains(v));
                if (at < 0) at = _plan.IndexOf(Violation.None);
                if (at >= 0) _plan[at] = w;
            }
        }

        /// <summary>
        /// Names shown on the papers for models whose file name hints at a real maker or country; the game's countries
        /// and makers are all fictional.
        /// </summary>
        private static readonly System.Collections.Generic.Dictionary<string, string> ShownModelNames =
            new System.Collections.Generic.Dictionary<string, string>
            {
                { "Gaz53", "Tarvan 53" },
                { "Ukrainer79", "Brosk 79" },
            };

        private static string ModelName(string objectName)
        {
            string n = objectName.Replace("(Clone)", "").Replace("Veh_", "").Trim();
            int space = n.IndexOf(' ');
            if (ShownModelNames.TryGetValue(space < 0 ? n : n.Substring(0, space), out var shown)) return shown;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < n.Length; i++)
            {
                char c = n[i];
                bool boundary = i > 0 && (char.IsUpper(c) && char.IsLower(n[i - 1]) || char.IsDigit(c) && char.IsLetter(n[i - 1]) && !char.IsUpper(n[i - 1]));
                if (boundary) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        private void SetState(ShiftState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
