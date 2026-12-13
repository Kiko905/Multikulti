using System;
using System.IO;
using UnityEngine;

namespace Multikulti.Waves
{
    /// <summary>
    /// Saved progress of the game between app starts (SCRUM-85): the next wave, Coins, Energy, Resort Value,
    /// the buildings with their levels (bought areas included) and the Workers' layout.
    /// GameProgress writes it whenever the progress changes and when the app goes to the background or closes,
    /// and puts it back on the next start, so no progress is lost after an interruption of any length.
    ///
    /// The running wave itself is not here: WaveSaveState keeps it (SCRUM-27, "Pozastavená").
    /// </summary>
    [Serializable]
    public sealed class GameProgressSave
    {
        public const string FileName = "game_progress.json";
        public const int SupportedVersion = 1;

        public int version = SupportedVersion;
        /// <summary>Number of the next or running wave; WaveCount + 1 when every wave is finished.</summary>
        public int wave = 1;
        public int coins;
        public int energy;
        public int resort_value;
        /// <summary>
        /// Reward of a finished wave the player did not take yet (the app closed on the Wave Complete screen);
        /// it is credited on the next start.
        /// </summary>
        public int pending_coins;
        public int pending_energy;
        public SavedBuilding[] buildings = Array.Empty<SavedBuilding>();
        public int[] worker_layout = Array.Empty<int>();

        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static bool Exists => File.Exists(FilePath);

        public void Write()
        {
            // Write next to the file first, so an interrupted write never leaves a broken save.
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(this));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temp, FilePath);
        }

        /// <summary>Reads the saved progress; null when there is none or it cannot be read.</summary>
        public static GameProgressSave Read()
        {
            if (!Exists) return null;
            try
            {
                var save = JsonUtility.FromJson<GameProgressSave>(File.ReadAllText(FilePath));
                return save != null && save.version == SupportedVersion ? save : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Game progress: cannot read {FilePath}: {e.Message}");
                return null;
            }
        }

        public static void Delete()
        {
            if (Exists) File.Delete(FilePath);
        }
    }

    /// <summary>One building of the saved progress: its need and level, in the order of WorkerManager.Buildings.</summary>
    [Serializable]
    public sealed class SavedBuilding
    {
        public int need;
        public int level = 1;
    }
}
