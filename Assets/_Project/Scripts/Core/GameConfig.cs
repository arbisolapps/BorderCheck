using UnityEngine;

namespace BorderCheck.Core
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "BorderCheck/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Starting Economy")]
        public int startMoney = 250;
        public int startPremium = 10;

        [Header("Queue & Pacing")]
        public int baseQueueCapacity = 3;
        public int baseDailyQueueLimit = 10;
        public float minSpawnIntervalSec = 12f;
        public float maxSpawnIntervalSec = 25f;

        [Header("Generation Probabilities")]
        [Range(0f, 1f)] public float documentErrorChance = 0.45f;
        [Range(0f, 1f)] public float contrabandChance = 0.35f;
        [Range(0f, 1f)] public float wantedSmugglerChance = 0.20f;

        [Header("Inspection Rewards & Penalties")]
        public int baseCorrectDecisionReward = 120;
        public int rewardPerCorrectCheck = 15;
        public int penaltyPerWrongCheck = 10;
        public int rewardPerFoundContraband = 85;
        public int penaltyPerMissedContraband = 60;
        public int wrongDecisionPenalty = 100;

        [Header("XP & Tiers")]
        public int perfectXp = 50;
        public int goodXp = 30;
        public int badXp = 10;

        [Header("Auto-Check Energy")]
        public int maxEnergy = 100;
        public int autoCheckEnergyCost = 25;
        public float energyRestorePerMinute = 5f;
    }
}
