using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BorderCheck.Core
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int day = 1;
        public int money = 250;
        public int premiumMoney = 10;
        public int experience = 0;
        public int energy = 100;
        public int totalInspections = 0;
        public int perfectInspections = 0;
        public int dailyCheckedCount = 0;

        // Upgrade levels (0 = base)
        public int queueCapacityLevel = 0;
        public int storageLevel = 0;
        public int prisonLevel = 0;
        public int payoutLevel = 0;

        // Warehouse & Prison counts
        public int storedContrabandCount = 0;
        public int storedPrisonersCount = 0;

        // Flags
        public bool tutorialCompleted = false;
        public bool noAdsPurchased = false;
        public List<string> completedQuestIds = new List<string>();
    }

    /// <summary>Loads first, so every other component can read the save in its own Awake or Start.</summary>
    [DefaultExecutionOrder(-100)]
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }
        public SaveData Data { get; private set; }

        /// <summary>When set (automated tests), saves go to this file instead of the player's real save.</summary>
        public static string PathOverride;

        private string SavePath => !string.IsNullOrEmpty(PathOverride)
            ? PathOverride
            : Path.Combine(Application.persistentDataPath, "bordercheck_save.json");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Load();
        }

        public void Load()
        {
            if (File.Exists(SavePath))
            {
                try
                {
                    string json = File.ReadAllText(SavePath);
                    Data = JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
                    return;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SaveManager] Failed to load save, creating fresh SaveData: {ex.Message}");
                }
            }

            Data = new SaveData();
        }

        public void Save()
        {
            if (Data == null) return;
            try
            {
                string json = JsonUtility.ToJson(Data, true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SaveManager] Failed to write save: {ex.Message}");
            }
        }

        public void ResetSave()
        {
            Data = new SaveData();
            Save();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) Save();
        }

        private void OnApplicationQuit()
        {
            Save();
        }
    }
}
