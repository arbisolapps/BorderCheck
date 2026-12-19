using System;
using System.Collections.Generic;
using System.Globalization;

namespace BorderCheck.Inspection
{
    public enum EntryReason
    {
        Work,
        Tourism,
        Visit,
        Trade,
        Transit
    }

    public enum ContrabandType
    {
        None,
        Cash,
        Alcohol,
        Tobacco,
        Drugs
    }

    /// <summary>The officer's final word on a traveller. Waving a car to the pit bay only postpones it.</summary>
    public enum InspectionDecision
    {
        None,
        Approve,
        Deny,
        Arrest
    }

    public enum InspectionRewardTier
    {
        Bad,
        Good,
        Perfect
    }

    /// <summary>
    /// Everything that can be wrong with a traveller. Each one has evidence the officer can see: a field on the
    /// passport, registration card or entry permit, the plate on the car, a line of the daily decree, a radio
    /// bulletin, the state seal under UV light, what the driver says when questioned, or a package in the car.
    /// </summary>
    [Flags]
    public enum Violation
    {
        None = 0,
        PassportExpired = 1 << 0,
        NameMismatch = 1 << 1,
        PlateMismatch = 1 << 2,
        BannedReason = 1 << 3,
        BannedCountry = 1 << 4,
        Wanted = 1 << 5,
        Contraband = 1 << 6,
        /// <summary>No state seal on the passport under UV light (from the day the decree asks for it).</summary>
        ForgedPassport = 1 << 7,
        /// <summary>The entry permit ran out before today.</summary>
        PermitExpired = 1 << 8,
        /// <summary>Asked why they are travelling, the driver gives a different purpose from the registration card.</summary>
        StoryMismatch = 1 << 9
    }

    /// <summary>Calendar of the shifts: day 1 is 14 March 1993, and each shift is the next day.</summary>
    public static class GameCalendar
    {
        private static readonly DateTime DayOne = new DateTime(1993, 3, 14);

        public static DateTime DateOf(int day) => DayOne.AddDays(Math.Max(0, day - 1));

        /// <summary>Document style: "14 MAR 1993".</summary>
        public static string Format(DateTime date) =>
            date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture).ToUpperInvariant();
    }

    [Serializable]
    public class ContrabandEntry
    {
        public ContrabandType type;

        /// <summary>The <see cref="Contraband.ContrabandStash.stashId"/> it hides behind: "Hood", "Trunk" or "Cabin".</summary>
        public string stashId;

        public bool seized;
    }

    /// <summary>
    /// One driver and their papers, generated for the car they arrive in. Display values are what the officer
    /// reads; <see cref="violations"/> is what the generator built in, and <see cref="TravellerRules.Judge"/>
    /// must reach the same answer from the display values alone.
    /// </summary>
    [Serializable]
    public class Traveller
    {
        // Passport
        public string passportName;
        /// <summary>Taken from the first name; picks a matching driver model and passport photo.</summary>
        public bool female;
        public string country;
        public string passportNumber;
        public int birthYear;
        public DateTime passportExpiry;

        // Vehicle registration card and declared purpose
        public string registrationName;
        public string vehicleModel;
        public string documentPlate;
        public EntryReason reason;

        /// <summary>The plate actually bolted to the car.</summary>
        public string physicalPlate;

        // Entry permit
        public string permitName;
        public DateTime permitExpiry;

        /// <summary>Genuine passports carry the state seal, which shows only under UV light.</summary>
        public bool passportSealed = true;

        // Questioning at the window
        /// <summary>The purpose the driver gives when asked; differs from <see cref="reason"/> when they lie.</summary>
        public EntryReason statedReason;
        public int stayDays;
        /// <summary>A shaky answer to "anything to declare?": a tell, never proof.</summary>
        public bool nervous;

        public bool muddy;
        public List<ContrabandEntry> contraband = new List<ContrabandEntry>();
        public Violation violations;

        public InspectionDecision Expected => TravellerRules.DecisionFor(violations);

        public int SeizedCount
        {
            get
            {
                int n = 0;
                foreach (var c in contraband) if (c.seized) n++;
                return n;
            }
        }
    }

    /// <summary>A wanted smuggler read out over the booth radio.</summary>
    [Serializable]
    public class WantedBulletin
    {
        public string name;
        public string country;
        public string plateEnding;
        public string message;
    }

    /// <summary>The rules pinned to the booth desk for one shift, and the radio bulletins heard during it.</summary>
    [Serializable]
    public class DailyDecree
    {
        public int day;
        public DateTime date;
        public bool hasBannedReason;
        public EntryReason bannedReason;
        public string bannedCountry;
        public bool searchesAllowed;
        public bool arrestsAllowed;
        /// <summary>Entry permits are checked: valid today and in the passport holder's name.</summary>
        public bool permitsRequired;
        /// <summary>Drivers are questioned: the purpose they give must match the registration card.</summary>
        public bool questioning;
        /// <summary>Passports must show the state seal under UV light.</summary>
        public bool sealRequired;
        public List<WantedBulletin> bulletins = new List<WantedBulletin>();
        public List<string> rules = new List<string>();
    }

    /// <summary>What a decision earned, for the summary and the save.</summary>
    [Serializable]
    public class InspectionResult
    {
        public string travellerName;
        public InspectionDecision playerDecision;
        public InspectionDecision expectedDecision;
        public Violation violations;
        public int seizedContraband;
        public int totalContraband;
        public int moneyDelta;
        public int xpEarned;
        public InspectionRewardTier tier;
        public bool Correct => playerDecision == expectedDecision;
    }

    /// <summary>The rules of the border, applied to what the officer can see.</summary>
    public static class TravellerRules
    {
        public static InspectionDecision DecisionFor(Violation v)
        {
            if ((v & (Violation.Wanted | Violation.Contraband)) != 0) return InspectionDecision.Arrest;
            return v == Violation.None ? InspectionDecision.Approve : InspectionDecision.Deny;
        }

        /// <summary>
        /// Works out what is wrong from the papers, the plate, the decree, the bulletins and the hidden packages:
        /// exactly the evidence the game shows. The generator's answer must always match this.
        /// </summary>
        public static Violation Judge(Traveller t, DailyDecree decree)
        {
            var v = Violation.None;
            if (t.passportExpiry < decree.date) v |= Violation.PassportExpired;
            if (!string.Equals(t.passportName, t.registrationName, StringComparison.Ordinal)) v |= Violation.NameMismatch;
            if (decree.permitsRequired && !string.Equals(t.passportName, t.permitName, StringComparison.Ordinal)) v |= Violation.NameMismatch;
            if (decree.permitsRequired && t.permitExpiry < decree.date) v |= Violation.PermitExpired;
            if (decree.sealRequired && !t.passportSealed) v |= Violation.ForgedPassport;
            if (decree.questioning && t.statedReason != t.reason) v |= Violation.StoryMismatch;
            if (!string.Equals(t.documentPlate, t.physicalPlate, StringComparison.Ordinal)) v |= Violation.PlateMismatch;
            if (decree.hasBannedReason && t.reason == decree.bannedReason) v |= Violation.BannedReason;
            if (!string.IsNullOrEmpty(decree.bannedCountry) && t.country == decree.bannedCountry) v |= Violation.BannedCountry;
            foreach (var b in decree.bulletins)
                if (b.name == t.passportName) v |= Violation.Wanted;
            if (t.contraband.Count > 0) v |= Violation.Contraband;
            return v;
        }

        /// <summary>One short line per violation, for the shift summary.</summary>
        public static string Describe(Violation v)
        {
            if (v == Violation.None) return "Papers in order";
            var parts = new List<string>();
            if ((v & Violation.PassportExpired) != 0) parts.Add("expired passport");
            if ((v & Violation.NameMismatch) != 0) parts.Add("name mismatch");
            if ((v & Violation.PlateMismatch) != 0) parts.Add("wrong plate");
            if ((v & Violation.BannedReason) != 0) parts.Add("banned purpose");
            if ((v & Violation.BannedCountry) != 0) parts.Add("banned country");
            if ((v & Violation.Wanted) != 0) parts.Add("wanted smuggler");
            if ((v & Violation.Contraband) != 0) parts.Add("contraband");
            if ((v & Violation.ForgedPassport) != 0) parts.Add("forged passport");
            if ((v & Violation.PermitExpired) != 0) parts.Add("permit expired");
            if ((v & Violation.StoryMismatch) != 0) parts.Add("story did not match");
            string s = string.Join(", ", parts);
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
