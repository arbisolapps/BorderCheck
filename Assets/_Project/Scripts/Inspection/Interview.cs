namespace BorderCheck.Inspection
{
    /// <summary>The questions the officer can put to a driver at the window.</summary>
    public enum Question
    {
        Purpose,
        Stay,
        Declare
    }

    /// <summary>
    /// What a driver says at the window. Pure: the same traveller always gives the same words, picked from their
    /// passport number, so asking twice gets the same answer. The purpose they give is <see cref="Traveller.statedReason"/>,
    /// which differs from the registration card when their story is the fault.
    /// </summary>
    public static class Interview
    {
        public static string Asked(Question q) => q switch
        {
            Question.Purpose => "Purpose of your visit?",
            Question.Stay => "How long are you staying?",
            _ => "Anything to declare?"
        };

        public static string ButtonLabel(Question q) => q switch
        {
            Question.Purpose => "PURPOSE?",
            Question.Stay => "HOW LONG?",
            _ => "DECLARE?"
        };

        public static string Answer(Traveller t, Question q)
        {
            int pick = Pick(t);
            switch (q)
            {
                case Question.Purpose:
                    return Purpose(t.statedReason, pick);
                case Question.Stay:
                    if (t.statedReason == EntryReason.Transit) return "Only today. I'll be through by tonight.";
                    return pick % 2 == 0 ? $"{t.stayDays} days." : $"About {t.stayDays} days, officer.";
                default:
                    if (t.nervous)
                        return pick % 2 == 0 ? "N-nothing... nothing, officer. Just my things." : "Declare? No. No, nothing. Why?";
                    return pick % 3 == 0 ? "A few cigarettes for myself. That's all." : pick % 3 == 1 ? "Nothing to declare." : "Only my suitcase. Nothing else.";
            }
        }

        private static string Purpose(EntryReason r, int pick) => r switch
        {
            EntryReason.Work => pick % 2 == 0 ? "Work. I drive for the timber yard across the border." : "Work, officer. A contract at the cannery.",
            EntryReason.Tourism => pick % 2 == 0 ? "Holiday. The lakes, the old town." : "A holiday. First one in four years.",
            EntryReason.Visit => pick % 2 == 0 ? "Visiting my sister. She has a new baby." : "Family. My mother is not well.",
            EntryReason.Trade => pick % 2 == 0 ? "Business. I sell cloth at the Saturday market." : "Trade. Spare parts for a garage in town.",
            _ => pick % 2 == 0 ? "Just passing through. On to the coast." : "Transit. I don't stop, I go straight on."
        };

        private static int Pick(Traveller t)
        {
            int h = 17;
            foreach (char c in t.passportNumber ?? "") h = h * 31 + c;
            return h & 0x7fffffff;
        }
    }
}
