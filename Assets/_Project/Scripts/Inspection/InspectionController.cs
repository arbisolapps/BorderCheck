using BorderCheck.Core;
using UnityEngine;

namespace BorderCheck.Inspection
{
    /// <summary>
    /// Scores a decision and books it into the save. A right call pays the base reward; each seized package pays a
    /// bounty; letting a smuggler in with packages still aboard costs the missed bounty; a wrong call costs a fine.
    /// </summary>
    public static class InspectionController
    {
        public static InspectionResult Score(Traveller t, InspectionDecision decision, GameConfig config)
        {
            var expected = t.Expected;
            bool correct = decision == expected;
            int seized = t.SeizedCount;
            int total = t.contraband.Count;
            int missed = decision == InspectionDecision.Approve ? total - seized : 0;

            int money = correct
                ? (config ? config.baseCorrectDecisionReward : 120)
                : -(config ? config.wrongDecisionPenalty : 100);
            money += seized * (config ? config.rewardPerFoundContraband : 85);
            money -= missed * (config ? config.penaltyPerMissedContraband : 60);

            var tier = !correct ? InspectionRewardTier.Bad
                : seized < total ? InspectionRewardTier.Good
                : InspectionRewardTier.Perfect;
            int xp = tier switch
            {
                InspectionRewardTier.Perfect => config ? config.perfectXp : 50,
                InspectionRewardTier.Good => config ? config.goodXp : 30,
                _ => config ? config.badXp : 10
            };

            return new InspectionResult
            {
                travellerName = t.passportName,
                playerDecision = decision,
                expectedDecision = expected,
                violations = t.violations,
                seizedContraband = seized,
                totalContraband = total,
                moneyDelta = money,
                xpEarned = xp,
                tier = tier
            };
        }

        /// <summary>Adds the result to the running save (money never drops below zero) and writes it.</summary>
        public static void Book(InspectionResult result)
        {
            var save = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (save == null) return;
            save.money = Mathf.Max(0, save.money + result.moneyDelta);
            save.experience += result.xpEarned;
            save.totalInspections++;
            save.dailyCheckedCount++;
            if (result.tier == InspectionRewardTier.Perfect) save.perfectInspections++;
            save.storedContrabandCount += result.seizedContraband;
            if (result.playerDecision == InspectionDecision.Arrest) save.storedPrisonersCount++;
            SaveManager.Instance.Save();
        }
    }
}
