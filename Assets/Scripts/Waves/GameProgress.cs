using System.Collections.Generic;
using Multikulti.Buildings;
using Multikulti.Economy;
using Multikulti.Unlocks;
using Multikulti.Workers;
using UnityEngine;

namespace Multikulti.Waves
{
    /// <summary>
    /// Lossless return after an interruption of any length (SCRUM-85): the progress of the game
    /// (GameProgressSave) survives closing the app, not only the running wave (WaveSaveState, SCRUM-27).
    ///
    /// Saving: whenever the progress changes (a wave starts or ends, Coins/Energy change, an upgrade, a bought area,
    /// a Worker moved) and when the app goes to the background or closes. Nothing is saved before the saved
    /// progress was put back, so a start never overwrites it.
    ///
    /// Restoring: in the first frame, before WaveLoop continues a saved wave (DefaultExecutionOrder), the bought
    /// areas get their buildings again, the buildings their levels, the Workers their places, the player Coins,
    /// Energy and Resort Value, and the wave loop waits in "Čaká na vlnu" for the saved wave. When the app closed on
    /// the Wave Complete screen, the reward the player did not take yet is credited and the next wave is waiting.
    ///
    /// In the Unity Editor it is off unless Multikulti → Save → Keep progress in Editor is checked, so every
    /// Play starts from wave 1. Added to the WaveLoop object at runtime, so the scene does not change.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class GameProgress : MonoBehaviour
    {
        public const string EditorPrefKey = "Multikulti.KeepProgressInEditor";

        WaveLoop m_Loop;
        WorkerManager m_Workers;
        ResortBalances m_Balances;
        ResortValueService m_ResortValue;
        AreaUnlockService m_Unlocks;
        UpgradeService m_Upgrades;
        bool m_Restored;
        bool m_Stopped;
        bool m_Subscribed;

        /// <summary>False in the Editor unless "Keep progress in Editor" is checked; always true in a build.</summary>
        public static bool IsEnabled
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(EditorPrefKey, false);
#else
                return true;
#endif
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var loop = FindAnyObjectByType<WaveLoop>();
            if (loop != null && loop.GetComponent<GameProgress>() == null)
                loop.gameObject.AddComponent<GameProgress>();
        }

        /// <summary>
        /// New game: deletes the saved progress and the saved wave and saves nothing more in this run,
        /// so the next start begins at wave 1.
        /// </summary>
        public static void DeleteSavedGame()
        {
            foreach (var progress in FindObjectsByType<GameProgress>(FindObjectsInactive.Include))
                progress.m_Stopped = true;
            GameProgressSave.Delete();
            WaveSaveState.Delete();
            Debug.Log("Game progress: saved game deleted, the next start begins at wave 1.");
        }

        void Awake()
        {
            m_Loop = GetComponent<WaveLoop>();
            m_Balances = FindAnyObjectByType<ResortBalances>();
            m_Unlocks = FindAnyObjectByType<AreaUnlockService>();
            m_Upgrades = FindAnyObjectByType<UpgradeService>();
        }

        // Start: WaveLoop creates its Machine in Awake, ResortValueService installs itself after the scene loads.
        void Start()
        {
            if (m_Loop == null || m_Loop.Machine == null)
            {
                enabled = false;
                return;
            }
            m_Workers = m_Loop.Workers;
            if (m_Balances != null) m_ResortValue = m_Balances.GetComponent<ResortValueService>();

            m_Loop.Machine.StateChanged += OnWaveStateChanged;
            if (m_Balances != null) m_Balances.Changed += Save;
            if (m_Upgrades != null) m_Upgrades.Upgraded += OnUpgraded;
            if (m_Unlocks != null) m_Unlocks.Bought += OnAreaBought;
            if (m_Workers != null && m_Workers.Roster != null) m_Workers.Roster.WorkerMoved += OnWorkerMoved;
            m_Subscribed = true;
        }

        void OnDestroy()
        {
            if (!m_Subscribed) return;
            if (m_Loop != null && m_Loop.Machine != null) m_Loop.Machine.StateChanged -= OnWaveStateChanged;
            if (m_Balances != null) m_Balances.Changed -= Save;
            if (m_Upgrades != null) m_Upgrades.Upgraded -= OnUpgraded;
            if (m_Unlocks != null) m_Unlocks.Bought -= OnAreaBought;
            if (m_Workers != null && m_Workers.Roster != null) m_Workers.Roster.WorkerMoved -= OnWorkerMoved;
        }

        // Runs before WaveLoop.Update (DefaultExecutionOrder), so a saved wave continues on top of the restored game.
        void Update()
        {
            if (m_Restored) return;
            Restore();
            m_Restored = true;
            Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnApplicationQuit() => Save();

        void OnWaveStateChanged(WaveState previous, WaveState next) => Save();
        void OnUpgraded(Building building) => Save();
        void OnAreaBought(AreaUnlock unlock) => Save();
        void OnWorkerMoved(int worker, int from, int to) => Save();

        void Save()
        {
            if (!m_Restored || m_Stopped || !IsEnabled || m_Loop == null || m_Loop.Machine == null) return;
            try
            {
                Capture().Write();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Game progress: could not be saved: {e.Message}");
            }
        }

        GameProgressSave Capture()
        {
            var machine = m_Loop.Machine;
            var save = new GameProgressSave { wave = machine.Wave };

            // The wave is rated: the progress already counts it, the next start waits for the next wave.
            var state = machine.State;
            if (state == WaveState.WaveResolving || state == WaveState.WaveComplete || state == WaveState.Upgrade)
            {
                save.wave = machine.Wave + 1;
                var result = m_Loop.Hodnotenie;
                if (!m_Loop.IsRewardTaken && result != null)
                {
                    save.pending_coins = result.Coins;
                    save.pending_energy = result.Energy;
                }
            }

            if (m_Balances != null)
            {
                save.coins = m_Balances.Coins;
                save.energy = m_Balances.Energy;
                save.resort_value = m_Balances.ResortValue;
            }

            if (m_Workers != null)
            {
                var buildings = new List<SavedBuilding>();
                foreach (var building in m_Workers.Buildings)
                {
                    if (building != null)
                        buildings.Add(new SavedBuilding { need = (int)building.Need, level = building.Level });
                }
                save.buildings = buildings.ToArray();
                save.worker_layout = m_Workers.CaptureLayout();
            }
            return save;
        }

        void Restore()
        {
            if (!IsEnabled) return;
            var save = GameProgressSave.Read();
            if (save == null) return;

            if (!Fits(save))
            {
                Debug.LogWarning("Game progress: the save does not fit this scene or wave_config.json, starting a new game.");
                GameProgressSave.Delete();
                WaveSaveState.Delete();
                return;
            }

            var machine = m_Loop.Machine;

            // Areas bought before: their buildings come back in the saved order (the wave save relies on it).
            for (var i = m_Workers.Buildings.Count; i < save.buildings.Length; i++)
                m_Unlocks.RestoreBought((Need)save.buildings[i].need);
            if (m_Workers.Buildings.Count != save.buildings.Length)
            {
                Debug.LogWarning("Game progress: bought areas could not be built again, starting a new game.");
                GameProgressSave.Delete();
                WaveSaveState.Delete();
                return;
            }

            for (var i = 0; i < save.buildings.Length; i++)
            {
                var building = m_Workers.Buildings[i];
                while (building.Level < save.buildings[i].level && !building.IsMaxLevel)
                    building.LevelUp();
            }

            if (!m_Workers.RestoreLayout(save.worker_layout))
                Debug.LogWarning("Game progress: the saved Workers do not fit, they stay where they are.");

            if (m_Balances != null)
                m_Balances.RestoreBalances(save.coins + save.pending_coins, save.energy + save.pending_energy);
            if (m_ResortValue != null)
                m_ResortValue.Restore(save.resort_value);

            // A saved wave belongs to the saved progress; one from another wave is left over and dropped.
            var waveSave = WaveSaveState.Read();
            if (waveSave != null && waveSave.wave != save.wave)
                WaveSaveState.Delete();
            if (save.wave != machine.Wave)
                machine.RestoreWave(save.wave);
            if (m_Unlocks != null)
                m_Unlocks.RefreshState();

            var reward = save.pending_coins > 0 || save.pending_energy > 0
                ? $", reward of the last wave credited (+{save.pending_coins} Coins, +{save.pending_energy} Energy)"
                : "";
            Debug.Log($"Game progress restored: wave {save.wave}/{machine.WaveCount}, {save.coins + save.pending_coins} Coins, " +
                      $"{save.energy + save.pending_energy} Energy, Resort Value {save.resort_value}, " +
                      $"{save.buildings.Length} buildings, Workers on [{string.Join(", ", save.worker_layout)}]{reward}");
        }

        /// <summary>
        /// The save fits when its wave exists, the buildings of the scene are its first buildings (same needs)
        /// and every other building is an area that can be bought (Pool, Bungalows).
        /// </summary>
        bool Fits(GameProgressSave save)
        {
            var machine = m_Loop.Machine;
            if (save.wave < 1 || save.wave > machine.WaveCount + 1 || m_Workers == null) return false;
            if (save.buildings.Length < m_Workers.Buildings.Count) return false;
            for (var i = 0; i < save.buildings.Length; i++)
            {
                var need = (Need)save.buildings[i].need;
                if (i < m_Workers.Buildings.Count)
                {
                    if (m_Workers.Buildings[i] == null || m_Workers.Buildings[i].Need != need) return false;
                }
                else if (m_Unlocks == null || !m_Unlocks.Unlocks.Contains(need))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
