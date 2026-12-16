using System;
using BorderCheck.Core;
using BorderCheck.Vehicle;
using UnityEngine;

namespace BorderCheck.Inspection
{
    public class InspectionController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameConfig config;
        [SerializeField] private NPCDataGenerator npcGenerator;
        [SerializeField] private InspectionCameraRig cameraRig;

        public NPCData ActiveNpc { get; private set; }
        public event Action<NPCData> OnInspectionStarted;
        public event Action<InspectionResult> OnInspectionCompleted;

        public void BeginNextInspection()
        {
            int day = SaveManager.Instance != null ? SaveManager.Instance.Data.day : 1;
            ActiveNpc = npcGenerator.Generate(day);

            if (cameraRig != null)
            {
                cameraRig.SetPreset(InspectionCameraPreset.DriverWindow);
            }

            OnInspectionStarted?.Invoke(ActiveNpc);
        }

        public InspectionResult SubmitDecision(InspectionDecision decision)
        {
            if (ActiveNpc == null) return null;

            InspectionDecision expected = ActiveNpc.GetExpectedDecision();
            bool decisionCorrect = decision == expected;

            int found = 0;
            foreach (var c in ActiveNpc.contraband)
            {
                if (c.confiscated) found++;
            }
            int missed = Mathf.Max(0, ActiveNpc.contraband.Count - found);

            int moneyDelta = decisionCorrect
                ? (config ? config.baseCorrectDecisionReward : 120)
                : -(config ? config.wrongDecisionPenalty : 100);

            moneyDelta += found * (config ? config.rewardPerFoundContraband : 85);
            moneyDelta -= missed * (config ? config.penaltyPerMissedContraband : 60);

            InspectionRewardTier tier;
            if (!decisionCorrect)
            {
                tier = InspectionRewardTier.Bad;
            }
            else if (missed == 0)
            {
                tier = InspectionRewardTier.Perfect;
            }
            else
            {
                tier = InspectionRewardTier.Good;
            }

            int xp = tier switch
            {
                InspectionRewardTier.Perfect => config ? config.perfectXp : 50,
                InspectionRewardTier.Good => config ? config.goodXp : 30,
                _ => config ? config.badXp : 10
            };

            var result = new InspectionResult
            {
                playerDecision = decision,
                expectedDecision = expected,
                foundContrabandCount = found,
                totalContrabandCount = ActiveNpc.contraband.Count,
                moneyDelta = moneyDelta,
                xpEarned = xp,
                tier = tier
            };

            ApplyResultToSave(result, decision);

            if (cameraRig != null)
            {
                cameraRig.SetPreset(InspectionCameraPreset.BoothOverview);
            }

            OnInspectionCompleted?.Invoke(result);
            ActiveNpc = null;
            return result;
        }

        private static void ApplyResultToSave(InspectionResult result, InspectionDecision decision)
        {
            if (SaveManager.Instance == null || SaveManager.Instance.Data == null) return;

            var save = SaveManager.Instance.Data;
            save.money = Mathf.Max(0, save.money + result.moneyDelta);
            save.experience += result.xpEarned;
            save.totalInspections++;
            save.dailyCheckedCount++;
            if (result.tier == InspectionRewardTier.Perfect) save.perfectInspections++;
            if (result.foundContrabandCount > 0) save.storedContrabandCount += result.foundContrabandCount;
            if (decision == InspectionDecision.Arrest) save.storedPrisonersCount++;

            SaveManager.Instance.Save();
        }
    }
}
