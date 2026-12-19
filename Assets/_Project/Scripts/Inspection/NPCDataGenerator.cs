using System;
using System.Collections.Generic;
using System.Text;

namespace BorderCheck.Inspection
{
    /// <summary>What the generator needs to know about the car a traveller arrives in.</summary>
    public struct CarInfo
    {
        public string model;
        public bool muddy;

        /// <summary>Stash ids the car really has and the officer can search ("Hood", "Trunk", "Cabin").</summary>
        public IReadOnlyList<string> stashIds;
    }

    /// <summary>
    /// Builds each shift: the daily decree with its radio bulletins, a plan of what is wrong with each car
    /// (so every shift mixes honest drivers with each kind of fault the day teaches), and the travellers themselves.
    /// Pure and seeded: the same day and seed always give the same shift.
    /// </summary>
    public static class NPCDataGenerator
    {
        private static readonly string[] FirstNames =
        {
            "Viktor", "Marek", "Elena", "Tomasz", "Irina", "Dmitri", "Katya", "Pavel", "Nadia", "Anton",
            "Oleg", "Mila", "Bogdan", "Vera", "Stefan", "Lidia", "Yuri", "Zofia", "Arkady", "Galina"
        };

        private static readonly HashSet<string> FemaleFirstNames = new HashSet<string>
        {
            "Elena", "Irina", "Katya", "Nadia", "Mila", "Vera", "Lidia", "Zofia", "Galina"
        };

        /// <summary>True when the first name of <paramref name="fullName"/> is a woman's name.</summary>
        public static bool IsFemaleName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return false;
            int space = fullName.IndexOf(' ');
            return FemaleFirstNames.Contains(space < 0 ? fullName : fullName.Substring(0, space));
        }

        private static readonly string[] LastNames =
        {
            "Kovacs", "Novak", "Petrov", "Volkov", "Sokolov", "Kaminski", "Orlov", "Moroz", "Kozlov", "Varga",
            "Lebedev", "Horvath", "Zielinski", "Belov", "Dvorak", "Malinov", "Rusnak", "Tarasov", "Kral", "Grigor"
        };

        private static readonly (string name, string demonym, string code)[] Countries =
        {
            ("Acaristan", "Acaristani", "AC"),
            ("Korsovia", "Korsovian", "KR"),
            ("Velka", "Velkan", "VK"),
            ("Ostrovia", "Ostrovian", "OS"),
            ("Zemlya", "Zemlyan", "ZM")
        };

        private static readonly EntryReason[] BannableReasons = { EntryReason.Trade, EntryReason.Tourism, EntryReason.Transit };

        private static readonly Violation[] DayOneFaults = { Violation.PassportExpired, Violation.NameMismatch, Violation.PlateMismatch };

        /// <summary>Chance that a muddy car on a search day also hides a package, on top of the plan.</summary>
        public const float MudContrabandChance = 0.35f;

        public static DailyDecree MakeDecree(int day, Random rng)
        {
            var decree = new DailyDecree
            {
                day = day,
                date = GameCalendar.DateOf(day),
                searchesAllowed = day >= 2,
                arrestsAllowed = day >= 2
            };
            decree.rules.Add("Passports must be valid on today's date.");
            decree.rules.Add("The name and plate on the vehicle registration must match the passport and the car.");

            if (day >= 2)
            {
                decree.permitsRequired = true;
                decree.questioning = true;
                decree.rules.Add("Entry permits must be valid today and in the passport holder's name.");
                decree.rules.Add("Question every driver. The purpose they give must match their registration card.");
                decree.hasBannedReason = true;
                decree.bannedReason = BannableReasons[rng.Next(BannableReasons.Length)];
                decree.rules.Add($"No entry for {ReasonText(decree.bannedReason).ToUpperInvariant()}.");
                decree.rules.Add(day >= CabinFromDay
                    ? "Search bonnets, boots and back seats. Arrest anyone carrying contraband or named on the radio."
                    : "Search bonnets and boots. Arrest anyone carrying contraband or named on the radio.");
            }
            if (day >= 3)
            {
                var banned = Countries[rng.Next(Countries.Length)];
                decree.bannedCountry = banned.name;
                decree.rules.Add($"Citizens of {banned.name.ToUpperInvariant()} are refused entry.");
                decree.sealRequired = true;
                decree.rules.Add("Passports must show the state seal under the UV lamp. No seal: forged.");
            }

            int bulletins = day >= 4 ? 2 : day >= 2 ? 1 : 0;
            var used = new HashSet<string>();
            for (int i = 0; i < bulletins; i++)
            {
                var c = Countries[rng.Next(Countries.Length)];
                if (c.name == decree.bannedCountry) c = Countries[(Array.IndexOf(Countries, c) + 1) % Countries.Length];
                string name = UniqueName(rng, used);
                string ending = rng.Next(10, 100).ToString();
                decree.bulletins.Add(new WantedBulletin
                {
                    name = name,
                    country = c.name,
                    plateEnding = ending,
                    message = $"...all posts... wanted: {name.ToUpperInvariant()}, {c.demonym}, plate ending {ending[0]}-{ending[1]}. Detain on sight..."
                });
            }
            return decree;
        }

        /// <summary>
        /// What each car of the shift should carry, shuffled: day 1 teaches the three paper checks, day 2 adds the
        /// banned purpose, a search and a wanted driver, later days mix everything. At least two drivers are honest.
        /// </summary>
        public static List<Violation> PlanShift(int day, int cars, DailyDecree decree, Random rng)
        {
            var plan = new List<Violation> { Violation.None, Violation.None };
            var paperFaults = new List<Violation>(DayOneFaults);
            if (decree.hasBannedReason) paperFaults.Add(Violation.BannedReason);
            if (!string.IsNullOrEmpty(decree.bannedCountry)) paperFaults.Add(Violation.BannedCountry);
            if (decree.permitsRequired) paperFaults.Add(Violation.PermitExpired);
            if (decree.questioning) paperFaults.Add(Violation.StoryMismatch);
            if (decree.sealRequired) paperFaults.Add(Violation.ForgedPassport);
            Shuffle(paperFaults, rng);
            // The day a rule arrives, its fault is in the shift (it takes the one paper-fault place from day 2): day 2
            // brings permits and questioning, day 3 the UV seal. Later days give a newer fault that place half the time.
            Violation lead = Violation.None;
            if (day == 2) lead = rng.Next(2) == 0 ? Violation.PermitExpired : Violation.StoryMismatch;
            else if (day == 3) lead = Violation.ForgedPassport;
            else if (day > 3 && rng.NextDouble() < 0.5)
                lead = new[] { Violation.PermitExpired, Violation.StoryMismatch, Violation.ForgedPassport }[rng.Next(3)];
            if (lead != Violation.None && paperFaults.Remove(lead)) paperFaults.Insert(0, lead);

            if (day == 1)
            {
                plan.AddRange(paperFaults);
            }
            else
            {
                if (decree.bulletins.Count > 0) plan.Add(Violation.Wanted);
                plan.Add(Violation.Contraband);
                plan.AddRange(paperFaults);
            }

            while (plan.Count < cars) plan.Add(paperFaults[rng.Next(paperFaults.Count)]);
            if (plan.Count > cars) plan.RemoveRange(cars, plan.Count - cars);
            Shuffle(plan, rng);
            return plan;
        }

        /// <summary>First day a package may be hidden on the back seat.</summary>
        public const int CabinFromDay = 4;

        /// <summary>
        /// A traveller for <paramref name="car"/> carrying exactly <paramref name="planned"/> (plus, on search days,
        /// sometimes a package in a muddy car). Names already used this shift are passed in so nobody shares one
        /// with another driver or a wanted bulletin by accident.
        /// </summary>
        public static Traveller Generate(Violation planned, CarInfo car, DailyDecree decree, HashSet<string> usedNames, Random rng)
        {
            if (usedNames.Count == 0)
                foreach (var b in decree.bulletins) usedNames.Add(b.name);

            // The back seat is a harder place to think of: smugglers use it from day 4.
            var hideIn = new List<string>();
            if (car.stashIds != null)
                foreach (var id in car.stashIds)
                    if (id != "Cabin" || decree.day >= CabinFromDay) hideIn.Add(id);

            // A package needs somewhere to hide; a car without a place gets a paper fault instead.
            bool canHide = decree.searchesAllowed && hideIn.Count > 0;
            if (planned == Violation.Contraband && !canHide) planned = Violation.PlateMismatch;

            var t = new Traveller
            {
                vehicleModel = car.model,
                muddy = car.muddy,
                birthYear = rng.Next(1931, 1973)
            };

            WantedBulletin wanted = planned == Violation.Wanted && decree.bulletins.Count > 0
                ? decree.bulletins[rng.Next(decree.bulletins.Count)]
                : null;
            if (planned == Violation.Wanted && wanted == null) planned = Violation.NameMismatch;

            // Identity
            (string name, string demonym, string code) country;
            if (wanted != null)
            {
                t.passportName = wanted.name;
                country = Array.Find(Countries, c => c.name == wanted.country);
            }
            else
            {
                t.passportName = UniqueName(rng, usedNames);
                if (planned == Violation.BannedCountry) country = Array.Find(Countries, c => c.name == decree.bannedCountry);
                else
                {
                    do country = Countries[rng.Next(Countries.Length)];
                    while (country.name == decree.bannedCountry);
                }
            }
            t.country = country.name;
            t.female = IsFemaleName(t.passportName);
            t.passportNumber = $"{country.code} {rng.Next(100000, 1000000)}";
            // A misspelt name is on the registration card, or (once permits are checked) sometimes on the permit.
            bool permitTypo = planned == Violation.NameMismatch && decree.permitsRequired && rng.Next(2) == 0;
            t.registrationName = planned == Violation.NameMismatch && !permitTypo ? Misspell(t.passportName, rng) : t.passportName;
            t.permitName = permitTypo ? Misspell(t.passportName, rng) : t.passportName;
            t.permitExpiry = planned == Violation.PermitExpired
                ? decree.date.AddDays(-rng.Next(1, 40))
                : decree.date.AddDays(rng.Next(2, 90));
            t.passportSealed = planned != Violation.ForgedPassport;

            // Dates: valid passports run months to years ahead; expired ones ran out weeks to years ago.
            t.passportExpiry = planned == Violation.PassportExpired
                ? decree.date.AddDays(-rng.Next(12, 900))
                : decree.date.AddDays(rng.Next(45, 2400));

            // Plates
            string plate = MakePlate(country.code, rng, wanted?.plateEnding, decree.bulletins);
            t.documentPlate = plate;
            t.physicalPlate = planned == Violation.PlateMismatch ? AlterPlate(plate, rng) : plate;

            // Declared purpose
            if (planned == Violation.BannedReason) t.reason = decree.bannedReason;
            else
            {
                do t.reason = (EntryReason)rng.Next(Enum.GetValues(typeof(EntryReason)).Length);
                while (decree.hasBannedReason && t.reason == decree.bannedReason);
            }

            // What they say at the window: the truth, unless their story is the planned fault.
            if (planned == Violation.StoryMismatch)
            {
                do t.statedReason = (EntryReason)rng.Next(Enum.GetValues(typeof(EntryReason)).Length);
                while (t.statedReason == t.reason);
            }
            else t.statedReason = t.reason;
            t.stayDays = t.reason == EntryReason.Transit ? 1 : rng.Next(2, 22);

            // Packages: the planned smuggler, or now and then a muddy car that came by the forest track.
            bool smuggling = planned == Violation.Contraband
                             || (canHide && car.muddy && planned != Violation.Wanted && rng.NextDouble() < MudContrabandChance);
            if (smuggling)
            {
                var stashes = hideIn;
                Shuffle(stashes, rng);
                int count = decree.day >= 3 && stashes.Count > 1 && rng.NextDouble() < 0.4 ? 2 : 1;
                for (int i = 0; i < count; i++)
                    t.contraband.Add(new ContrabandEntry { type = (ContrabandType)rng.Next(1, 5), stashId = stashes[i] });
            }

            // Most smugglers stumble over "anything to declare?"; now and then an honest driver does too.
            t.nervous = rng.NextDouble() < (t.contraband.Count > 0 ? 0.6 : 0.12);

            t.violations = planned | (t.contraband.Count > 0 ? Violation.Contraband : Violation.None);
            return t;
        }

        public static string ReasonText(EntryReason r) => r switch
        {
            EntryReason.Work => "Work",
            EntryReason.Tourism => "Tourism",
            EntryReason.Visit => "Family visit",
            EntryReason.Trade => "Trade",
            EntryReason.Transit => "Transit",
            _ => r.ToString()
        };

        public static string Demonym(string country)
        {
            foreach (var c in Countries) if (c.name == country) return c.demonym;
            return country;
        }

        private static string UniqueName(Random rng, HashSet<string> used)
        {
            for (int i = 0; i < 200; i++)
            {
                string n = $"{FirstNames[rng.Next(FirstNames.Length)]} {LastNames[rng.Next(LastNames.Length)]}";
                if (used.Add(n)) return n;
            }
            throw new InvalidOperationException("Ran out of unique traveller names.");
        }

        /// <summary>Drops or doubles one letter of the surname, so the mistake is visible side by side.</summary>
        private static string Misspell(string fullName, Random rng)
        {
            int space = fullName.IndexOf(' ');
            string first = fullName.Substring(0, space + 1);
            string last = fullName.Substring(space + 1);
            int i = rng.Next(1, last.Length - 1);
            string changed = rng.Next(2) == 0 ? last.Remove(i, 1) : last.Insert(i, last[i].ToString());
            return first + changed;
        }

        /// <summary>
        /// Two-letter country code and four digits, e.g. "KR 4173". A wanted driver's plate ends as broadcast;
        /// nobody else's ends that way, so the radio clue never points at an innocent driver.
        /// </summary>
        private static string MakePlate(string code, Random rng, string ending, List<WantedBulletin> bulletins)
        {
            if (ending != null) return $"{code} {rng.Next(10, 100)}{ending}";
            while (true)
            {
                string digits = rng.Next(1000, 10000).ToString();
                if (!bulletins.Exists(b => digits.EndsWith(b.plateEnding, StringComparison.Ordinal))) return $"{code} {digits}";
            }
        }

        /// <summary>Changes one digit of the plate number, never to the same digit.</summary>
        private static string AlterPlate(string plate, Random rng)
        {
            var sb = new StringBuilder(plate);
            int i = plate.Length - 1 - rng.Next(4);
            int d = sb[i] - '0';
            sb[i] = (char)('0' + (d + rng.Next(1, 10)) % 10);
            return sb.ToString();
        }

        private static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
