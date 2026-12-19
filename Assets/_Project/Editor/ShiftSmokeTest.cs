using System.Collections.Generic;
using BorderCheck.Inspection;
using UnityEditor;
using UnityEngine;

namespace BorderCheck.EditorTools
{
    /// <summary>
    /// Checks that every shift the generator makes is fair: for days 1 to 6 and many seeds, what the screens show
    /// (papers, plate, decree, radio, hidden packages) must give exactly the fault the generator planted, the right
    /// call must be one the player can stamp that day, and every hidden package must sit in a lid the car has.
    /// </summary>
    public static class ShiftSmokeTest
    {
        private static readonly CarInfo[] Cars =
        {
            new CarInfo { model = "Brosk 79", muddy = false, stashIds = new[] { "Hood", "Trunk", "Cabin" } },
            new CarInfo { model = "Fairheaven LT80", muddy = true, stashIds = new[] { "Hood", "Trunk", "Cabin" } },
            new CarInfo { model = "Tarvan 53", muddy = true, stashIds = new[] { "Hood" } },
            new CarInfo { model = "Shvan 92", muddy = false, stashIds = new string[0] },
        };

        [MenuItem("BorderCheck/Run Shift Fairness Check")]
        public static void Run()
        {
            int shifts = 0, travellers = 0, failures = 0;
            var tally = new Dictionary<InspectionDecision, int>();
            for (int day = 1; day <= 6; day++)
            {
                for (int seed = 0; seed < 40; seed++)
                {
                    var rng = new System.Random(day * 7919 + seed);
                    var decree = NPCDataGenerator.MakeDecree(day, rng);
                    var plan = NPCDataGenerator.PlanShift(day, 5, decree, rng);
                    var used = new HashSet<string>();
                    shifts++;
                    for (int i = 0; i < plan.Count; i++)
                    {
                        var t = NPCDataGenerator.Generate(plan[i], Cars[(seed + i) % Cars.Length], decree, used, rng);
                        travellers++;
                        string problem = Check(t, decree, Cars[(seed + i) % Cars.Length]);
                        tally[t.Expected] = tally.TryGetValue(t.Expected, out int n) ? n + 1 : 1;
                        if (problem == null) continue;
                        failures++;
                        if (failures <= 12)
                            Debug.LogError($"[BorderCheck] Unfair traveller (day {day}, seed {seed}, car {i}): {problem}");
                    }
                }
            }

            string mix = string.Join(", ", tally);
            if (failures == 0)
                Debug.Log($"[BorderCheck] Shift fairness check passed: {shifts} shifts, {travellers} travellers ({mix})");
            else
                Debug.LogError($"[BorderCheck] Shift fairness check failed: {failures} of {travellers} travellers unfair");
        }

        private static string Check(Traveller t, DailyDecree decree, CarInfo car)
        {
            var seen = TravellerRules.Judge(t, decree);
            if (seen != t.violations) return $"{t.passportName}: planted {t.violations}, screens show {seen}";
            var call = t.Expected;
            if (call == InspectionDecision.Arrest && !decree.arrestsAllowed) return $"{t.passportName}: needs an arrest before arrests are allowed";
            if (t.contraband.Count > 0 && !decree.searchesAllowed) return $"{t.passportName}: carries contraband before searches are allowed";
            foreach (var c in t.contraband)
            {
                bool lid = false;
                foreach (var id in car.stashIds) lid |= id == c.stashId;
                if (!lid) return $"{t.passportName}: package in '{c.stashId}', which {car.model} cannot open";
                if (c.stashId == "Cabin" && decree.day < NPCDataGenerator.CabinFromDay)
                    return $"{t.passportName}: package on the back seat on day {decree.day}, before day {NPCDataGenerator.CabinFromDay}";
            }
            if (string.IsNullOrEmpty(t.physicalPlate) || string.IsNullOrEmpty(t.documentPlate)) return $"{t.passportName}: missing plate";
            return null;
        }
    }
}
