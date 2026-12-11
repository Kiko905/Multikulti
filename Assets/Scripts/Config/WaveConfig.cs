using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Multikulti.Config
{
    /// <summary>
    /// Tunable parameters of the wave system (SCRUM-90).
    /// The values live in Assets/Resources/Config/wave_config.json, not in code.
    /// A wave_config.json in Application.persistentDataPath overrides them on a device without a new build.
    /// </summary>
    [Serializable]
    public sealed class WaveConfig
    {
        public const string ResourcePath = "Config/wave_config";
        public const string OverrideFileName = "wave_config.json";
        public const int SupportedSchemaVersion = 1;
        public const int RatingCount = 6;
        /// <summary>Number of scripted waves in the prototype (SCRUM-28, build document §4.2).</summary>
        public const int ScriptedWaveCount = 8;
        /// <summary>
        /// How far the volume of a debuting need may be from debut_need_volume_ratio (SCRUM-54, "~50 %").
        /// 0.1 lets the premium Ocean View debut lower (10 of ~24 = 42 %) and still fails a forgotten soft debut.
        /// </summary>
        public const float DebutVolumeTolerance = 0.1f;

        // Needs of a wave in the same order as the columns of the wave table (build document §4.8).
        static readonly string[] k_NeedNames = { "rooms", "drinks", "food", "relax", "ocean_view" };

        static WaveConfig s_Current;

        [SerializeField] int schema_version;
        [SerializeField] WaveSettings wave = new WaveSettings();
        [SerializeField] ServiceSettings service = new ServiceSettings();
        [SerializeField] NeedStateSettings need_states = new NeedStateSettings();
        [SerializeField] SatisfactionSettings satisfaction = new SatisfactionSettings();
        [SerializeField] RewardSettings rewards = new RewardSettings();
        [SerializeField] BuildingSettings buildings = new BuildingSettings();
        [SerializeField] UnlockSettings unlocks = new UnlockSettings();
        [SerializeField] SpeedUpSettings speed_up = new SpeedUpSettings();
        [SerializeField] SuddenRushSettings sudden_rush = new SuddenRushSettings();
        [SerializeField] ResortValueSettings resort_value = new ResortValueSettings();
        [SerializeField] RewardedVideoSettings rewarded_video = new RewardedVideoSettings();
        [SerializeField] WaveDefinition[] waves = Array.Empty<WaveDefinition>();

        public int SchemaVersion => schema_version;
        public WaveSettings Wave => wave;
        public ServiceSettings Service => service;
        public NeedStateSettings NeedStates => need_states;
        public SatisfactionSettings Satisfaction => satisfaction;
        public RewardSettings Rewards => rewards;
        public BuildingSettings Buildings => buildings;
        public UnlockSettings Unlocks => unlocks;
        public SpeedUpSettings SpeedUp => speed_up;
        public SuddenRushSettings SuddenRush => sudden_rush;
        public ResortValueSettings ResortValue => resort_value;
        public RewardedVideoSettings RewardedVideo => rewarded_video;
        /// <summary>Scripted waves, wave 1 first (build document §4.8).</summary>
        public IReadOnlyList<WaveDefinition> Waves => waves;

        /// <summary>The loaded configuration; loads it on first use.</summary>
        public static WaveConfig Current => s_Current ??= Load();

        /// <summary>Reads the configuration again, e.g. after editing the override file during a playtest.</summary>
        public static WaveConfig Reload()
        {
            s_Current = Load();
            return s_Current;
        }

        // Keeps Current correct when Enter Play Mode options skip the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCurrent() => s_Current = null;

        /// <summary>Loads the bundled configuration and applies the persistentDataPath override if it exists.</summary>
        public static WaveConfig Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
                throw new InvalidOperationException($"Wave config not found at Resources/{ResourcePath}.json.");

            var config = FromJson(asset.text);

            var overridePath = Path.Combine(Application.persistentDataPath, OverrideFileName);
            if (File.Exists(overridePath))
            {
                // Overwrite keeps every value the override file does not mention.
                JsonUtility.FromJsonOverwrite(File.ReadAllText(overridePath), config);
                Debug.Log($"Wave config: using override {overridePath}");
            }

            foreach (var problem in config.Validate())
                Debug.LogWarning($"Wave config: {problem}");

            // SCRUM-86 (WR2): a wrong utilization_empty would stop empty buildings and the wave could never end,
            // so it is not only reported: UtilizationRules uses a safe value instead.
            if (!(config.service.UtilizationEmpty > 0f) || float.IsInfinity(config.service.UtilizationEmpty))
                Debug.LogError($"Wave config: service.utilization_empty = {config.service.UtilizationEmpty} " +
                               "would stop buildings without a Worker (WR2); using " +
                               "UtilizationRules.UtilizationEmptyFallback instead.");

            return config;
        }

        public static WaveConfig FromJson(string json)
        {
            var config = JsonUtility.FromJson<WaveConfig>(json);
            if (config == null)
                throw new FormatException("Wave config JSON is empty or invalid.");
            return config;
        }

        /// <summary>Lists invalid values and placeholders (0) that still wait for balance numbers.</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();

            if (schema_version != SupportedSchemaVersion)
                problems.Add($"schema_version is {schema_version}, expected {SupportedSchemaVersion}.");

            RequirePositive(problems, "wave.wave_timer", wave.WaveTimer);
            RequirePositive(problems, "service.service_time", service.ServiceTime);
            RequirePositive(problems, "service.utilization_worker", service.UtilizationWorker);
            // SCRUM-86: a building without a Worker must never stop, otherwise a wave could never end.
            RequirePositive(problems, "service.utilization_empty", service.UtilizationEmpty);
            if (service.UtilizationEmpty > service.UtilizationWorker)
                problems.Add("service.utilization_empty is higher than service.utilization_worker.");

            RequirePositive(problems, "need_states.bottleneck_threshold", need_states.BottleneckThreshold);
            RequirePositive(problems, "need_states.bottleneck_hysteresis_s", need_states.BottleneckHysteresisSeconds);

            // SCRUM-96 (WR1): unit_floor < wave_floor < 3★ threshold.
            if (satisfaction.UnitFloor >= satisfaction.WaveFloor)
                problems.Add("satisfaction.unit_floor must be lower than satisfaction.wave_floor.");
            RequireCount(problems, "satisfaction.rating_thresholds", satisfaction.RatingThresholds, RatingCount);
            RequireAscending(problems, "satisfaction.rating_thresholds", satisfaction.RatingThresholds);
            if (satisfaction.RatingThresholds.Count >= 3 && satisfaction.WaveFloor >= satisfaction.RatingThresholds[2])
                problems.Add("satisfaction.wave_floor must be lower than the 3★ threshold (rating_thresholds[2]).");
            RequirePositive(problems, "satisfaction.patience_grace_s", satisfaction.PatienceGraceSeconds);
            if (satisfaction.PatienceFloorAfterSeconds <= satisfaction.PatienceGraceSeconds)
                problems.Add("satisfaction.patience_floor_after_s must be greater than satisfaction.patience_grace_s.");
            RequirePositive(problems, "satisfaction.ocean_view_weight", satisfaction.OceanViewWeight);

            RequirePositive(problems, "rewards.coins_per_unit", rewards.CoinsPerUnit);
            RequireCount(problems, "rewards.rating_coin_multipliers", rewards.RatingCoinMultipliers, RatingCount);
            RequireNoPlaceholders(problems, "rewards.rating_coin_multipliers", rewards.RatingCoinMultipliers);
            RequireCount(problems, "rewards.energy_per_rating", rewards.EnergyPerRating, RatingCount);

            RequireAscending(problems, "buildings.capacity_by_level", buildings.CapacityByLevel);
            RequireCount(problems, "buildings.upgrade_prices", buildings.UpgradePrices, buildings.CapacityByLevel.Count - 1);
            RequireNoPlaceholders(problems, "buildings.upgrade_prices", buildings.UpgradePrices);

            // SCRUM-57: the boost costs Energy, lasts some seconds and shortens service_time (0 < multiplier < 1).
            RequirePositive(problems, "speed_up.energy_cost", speed_up.EnergyCost);
            RequirePositive(problems, "speed_up.duration_s", speed_up.DurationSeconds);
            if (speed_up.ServiceTimeMultiplier <= 0f || speed_up.ServiceTimeMultiplier >= 1f)
                problems.Add("speed_up.service_time_multiplier must be between 0 and 1.");
            RequirePositive(problems, "speed_up.max_per_building_per_wave", speed_up.MaxPerBuildingPerWave);

            // SCRUM-58: a watched video gives Energy, and only a limited number of videos per wave.
            RequirePositive(problems, "rewarded_video.energy_reward", rewarded_video.EnergyReward);
            RequirePositive(problems, "rewarded_video.max_per_wave", rewarded_video.MaxPerWave);

            RequirePositive(problems, "unlocks.pool_price", unlocks.PoolPrice);
            RequirePositive(problems, "unlocks.bungalows_price", unlocks.BungalowsPrice);

            // SCRUM-56: Resort Value only grows, so every building and every rating is worth something.
            RequirePositive(problems, "resort_value.building_base", resort_value.BuildingBase);
            RequireCount(problems, "resort_value.per_rating", resort_value.PerRating, RatingCount);
            RequireNoPlaceholders(problems, "resort_value.per_rating", resort_value.PerRating);
            RequireAscending(problems, "resort_value.per_rating", resort_value.PerRating);

            // SCRUM-28: exactly 8 scripted waves; finishing a wave unlocks the next, larger one.
            if (waves.Length != ScriptedWaveCount)
                problems.Add($"waves has {waves.Length} waves, expected {ScriptedWaveCount} scripted waves.");
            for (var i = 0; i < waves.Length; i++)
            {
                if (waves[i].Wave != i + 1)
                    problems.Add($"waves[{i}].wave is {waves[i].Wave}, expected {i + 1}.");
                if (waves[i].TotalUnits <= 0)
                    problems.Add($"wave {i + 1} has no units.");
                if (i > 0 && waves[i].TotalUnits <= waves[i - 1].TotalUnits)
                    problems.Add($"wave {i + 1} has {waves[i].TotalUnits} units, " +
                                 $"it must be larger than wave {i} ({waves[i - 1].TotalUnits} units).");
            }

            // SCRUM-54: a new need debuts softly in the first wave after its unlock (growth rules 2 and 3).
            RequirePositive(problems, "unlocks.debut_need_volume_ratio", unlocks.DebutNeedVolumeRatio);
            CheckDebutWave(problems, unlocks.PoolAfterWave + 1, 3);
            CheckDebutWave(problems, unlocks.BungalowsAfterWave + 1, 4);

            return problems;
        }

        /// <summary>True for the first wave after an unlock, in which a new need debuts (SCRUM-54).</summary>
        public bool IsDebutWave(int wave) =>
            wave == unlocks.PoolAfterWave + 1 || wave == unlocks.BungalowsAfterWave + 1;

        /// <summary>
        /// SCRUM-54, build document "Pravidlá rastu":
        /// rule 2 — the new need is not in any earlier wave and in its debut wave has about debut_need_volume_ratio
        /// of the volume of an established need (the average of the other needs of that wave);
        /// rule 3 — in the debut wave the other needs do not grow, they keep the values of the previous wave.
        /// </summary>
        void CheckDebutWave(List<string> problems, int debutWave, int newNeed)
        {
            var name = k_NeedNames[newNeed];
            if (debutWave < 2 || debutWave > waves.Length)
            {
                problems.Add($"debut wave of {name} is {debutWave}, outside the {waves.Length} scripted waves.");
                return;
            }

            for (var i = 0; i < debutWave - 1; i++)
            {
                if (waves[i].Units(newNeed) > 0)
                    problems.Add($"{name} is in wave {i + 1}, before its debut wave {debutWave}.");
            }

            var debut = waves[debutWave - 1];
            var previous = waves[debutWave - 2];
            if (debut.Units(newNeed) <= 0)
            {
                problems.Add($"{name} has no units in its debut wave {debutWave}.");
                return;
            }

            var established = 0;
            var sum = 0;
            for (var need = 0; need < k_NeedNames.Length; need++)
            {
                if (need == newNeed || previous.Units(need) == 0) continue;
                if (debut.Units(need) > previous.Units(need))
                    problems.Add($"{k_NeedNames[need]} grows in debut wave {debutWave} " +
                                 $"({previous.Units(need)} → {debut.Units(need)}); it must keep the value of wave {debutWave - 1}.");
                established++;
                sum += debut.Units(need);
            }

            if (established == 0) return;
            var ratio = debut.Units(newNeed) / (sum / (float)established);
            if (Math.Abs(ratio - unlocks.DebutNeedVolumeRatio) > DebutVolumeTolerance)
                problems.Add($"{name} has {debut.Units(newNeed)} units in debut wave {debutWave}, {ratio:P0} of an " +
                             $"established need; expected about {unlocks.DebutNeedVolumeRatio:P0}.");
        }

        static void RequirePositive(List<string> problems, string name, float value)
        {
            if (float.IsNaN(value))
                problems.Add($"{name} is not a number.");
            else if (value == 0f)
                problems.Add($"{name} is 0 (placeholder, waiting for a balance value).");
            else if (value < 0f)
                problems.Add($"{name} must be greater than 0.");
        }

        static void RequireCount<T>(List<string> problems, string name, IReadOnlyList<T> values, int expected)
        {
            if (values.Count != expected)
                problems.Add($"{name} has {values.Count} values, expected {expected}.");
        }

        static void RequireAscending(List<string> problems, string name, IReadOnlyList<float> values)
        {
            for (var i = 1; i < values.Count; i++)
            {
                if (values[i] <= values[i - 1])
                {
                    problems.Add($"{name} must be in ascending order.");
                    return;
                }
            }
        }

        static void RequireAscending(List<string> problems, string name, IReadOnlyList<int> values)
        {
            for (var i = 1; i < values.Count; i++)
            {
                if (values[i] <= values[i - 1])
                {
                    problems.Add($"{name} must be in ascending order.");
                    return;
                }
            }
        }

        static void RequireNoPlaceholders(List<string> problems, string name, IReadOnlyList<float> values)
        {
            foreach (var value in values)
            {
                if (value == 0f)
                {
                    problems.Add($"{name} contains 0 (placeholder, waiting for balance values).");
                    return;
                }
            }
        }

        static void RequireNoPlaceholders(List<string> problems, string name, IReadOnlyList<int> values)
        {
            foreach (var value in values)
            {
                if (value == 0)
                {
                    problems.Add($"{name} contains 0 (placeholder, waiting for balance values).");
                    return;
                }
            }
        }
    }

    /// <summary>Arrival phase of a wave (SCRUM-24, SCRUM-25).</summary>
    [Serializable]
    public sealed class WaveSettings
    {
        [SerializeField] float wave_timer;

        /// <summary>Length of the arrival phase in seconds; demand is released at demand_total ÷ wave_timer.</summary>
        public float WaveTimer => wave_timer;
    }

    /// <summary>Service speed of buildings (SCRUM-31, SCRUM-38, SCRUM-86).</summary>
    [Serializable]
    public sealed class ServiceSettings
    {
        [SerializeField] float service_time;
        [SerializeField] float utilization_worker;
        [SerializeField] float utilization_empty;

        /// <summary>Seconds to serve one unit at utilization 1.0; actual time is service_time ÷ utilization.</summary>
        public float ServiceTime => service_time;
        /// <summary>Utilization of a building with a Worker.</summary>
        public float UtilizationWorker => utilization_worker;
        /// <summary>Utilization of a building without a Worker; must stay above 0.</summary>
        public float UtilizationEmpty => utilization_empty;
    }

    /// <summary>Switching between OK, BOTTLENECK, RECOVERING and SATISFIED (SCRUM-32).</summary>
    [Serializable]
    public sealed class NeedStateSettings
    {
        [SerializeField] float bottleneck_threshold;
        [SerializeField] float bottleneck_hysteresis_s;

        /// <summary>Queue length at which a need becomes BOTTLENECK.</summary>
        public float BottleneckThreshold => bottleneck_threshold;
        /// <summary>Seconds a state must hold before the need switches, to avoid flickering.</summary>
        public float BottleneckHysteresisSeconds => bottleneck_hysteresis_s;
    }

    /// <summary>Wave Satisfaction and rating (SCRUM-43, SCRUM-44).</summary>
    [Serializable]
    public sealed class SatisfactionSettings
    {
        [SerializeField] float unit_floor;
        [SerializeField] float wave_floor;
        [SerializeField] float[] rating_thresholds = Array.Empty<float>();
        [SerializeField] float patience_grace_s;
        [SerializeField] float patience_floor_after_s;
        [SerializeField] float ocean_view_weight;

        /// <summary>Lowest contribution of one unit, as a fraction.</summary>
        public float UnitFloor => unit_floor;
        /// <summary>Lowest Wave Satisfaction, as a fraction.</summary>
        public float WaveFloor => wave_floor;
        /// <summary>Satisfaction thresholds for the ratings, lowest first, as fractions.</summary>
        public IReadOnlyList<float> RatingThresholds => rating_thresholds;
        /// <summary>Waiting up to this many seconds (arrival → seated) contributes 100 %.</summary>
        public float PatienceGraceSeconds => patience_grace_s;
        /// <summary>From this many seconds of waiting a unit contributes only unit_floor; linear in between.</summary>
        public float PatienceFloorAfterSeconds => patience_floor_after_s;
        /// <summary>Satisfaction weight of an Ocean View unit; volume needs weigh 1.0.</summary>
        public float OceanViewWeight => ocean_view_weight;
    }

    /// <summary>Coins and Energy after a wave (SCRUM-45).</summary>
    [Serializable]
    public sealed class RewardSettings
    {
        [SerializeField] float coins_per_unit;
        [SerializeField] float[] rating_coin_multipliers = Array.Empty<float>();
        [SerializeField] int[] energy_per_rating = Array.Empty<int>();

        /// <summary>Coins = wave units × coins_per_unit × rating multiplier.</summary>
        public float CoinsPerUnit => coins_per_unit;
        /// <summary>Coin multiplier per rating, same order as the rating thresholds.</summary>
        public IReadOnlyList<float> RatingCoinMultipliers => rating_coin_multipliers;
        /// <summary>Energy granted per rating, same order as the rating thresholds.</summary>
        public IReadOnlyList<int> EnergyPerRating => energy_per_rating;
    }

    /// <summary>Building levels and upgrade prices (SCRUM-50).</summary>
    [Serializable]
    public sealed class BuildingSettings
    {
        [SerializeField] int[] capacity_by_level = Array.Empty<int>();
        [SerializeField] int[] upgrade_prices = Array.Empty<int>();

        /// <summary>Capacity (seats) per building level, level 1 first.</summary>
        public IReadOnlyList<int> CapacityByLevel => capacity_by_level;
        /// <summary>Coins price of each upgrade; index 0 is level 1 → 2.</summary>
        public IReadOnlyList<int> UpgradePrices => upgrade_prices;
    }

    /// <summary>
    /// Resort Value (SCRUM-56, build document §5.5): the status of the resort, it only grows. A building is worth
    /// building_base (a bought area: its unlock price) plus every upgrade paid for it; every finished wave adds
    /// per_rating of its rating.
    /// </summary>
    [Serializable]
    public sealed class ResortValueSettings
    {
        [SerializeField] int building_base;
        [SerializeField] int[] per_rating = Array.Empty<int>();

        /// <summary>Resort Value of a level 1 building the resort starts with (Reception, Beach Bar, Restaurant).</summary>
        public int BuildingBase => building_base;
        /// <summary>Resort Value a finished wave adds, per rating, same order as the rating thresholds.</summary>
        public IReadOnlyList<int> PerRating => per_rating;
    }

    /// <summary>Area Unlocks and debut waves (SCRUM-51, SCRUM-54).</summary>
    [Serializable]
    public sealed class UnlockSettings
    {
        [SerializeField] int pool_after_wave;
        [SerializeField] int pool_price;
        [SerializeField] int bungalows_after_wave;
        [SerializeField] int bungalows_price;
        [SerializeField] float debut_need_volume_ratio;

        public int PoolAfterWave => pool_after_wave;
        public int PoolPrice => pool_price;
        public int BungalowsAfterWave => bungalows_after_wave;
        public int BungalowsPrice => bungalows_price;
        /// <summary>Volume of a new need in its debut wave relative to an established need.</summary>
        public float DebutNeedVolumeRatio => debut_need_volume_ratio;
    }

    /// <summary>Energy boost Speed Up (SCRUM-57).</summary>
    [Serializable]
    public sealed class SpeedUpSettings
    {
        [SerializeField] int energy_cost;
        [SerializeField] float duration_s;
        [SerializeField] float service_time_multiplier;
        [SerializeField] int max_per_building_per_wave;

        public int EnergyCost => energy_cost;
        public float DurationSeconds => duration_s;
        /// <summary>Factor applied to service_time while the boost runs (0.5 = half the time).</summary>
        public float ServiceTimeMultiplier => service_time_multiplier;
        public int MaxPerBuildingPerWave => max_per_building_per_wave;
    }

    /// <summary>Rewarded video offered instead of a Speed Up the player cannot afford (SCRUM-58).</summary>
    [Serializable]
    public sealed class RewardedVideoSettings
    {
        [SerializeField] int energy_reward;
        [SerializeField] int max_per_wave;

        /// <summary>Energy for a video watched to the end.</summary>
        public int EnergyReward => energy_reward;
        /// <summary>Videos with a reward per wave.</summary>
        public int MaxPerWave => max_per_wave;
    }

    /// <summary>Mini-event Sudden rush (SCRUM-60).</summary>
    [Serializable]
    public sealed class SuddenRushSettings
    {
        [SerializeField] int wave;
        [SerializeField] float time_s;
        [SerializeField] int extra_units;
        [SerializeField] float duration_s;

        /// <summary>Wave number in which the event starts.</summary>
        public int Wave => wave;
        /// <summary>Seconds into the arrival phase when the rush starts.</summary>
        public float TimeSeconds => time_s;
        public int ExtraUnits => extra_units;
        public float DurationSeconds => duration_s;
    }

    /// <summary>One scripted wave: demand_total per need, 0 = the need is not in this wave (build document §4.8).</summary>
    [Serializable]
    public sealed class WaveDefinition
    {
        [SerializeField] int wave;
        [SerializeField] int rooms;
        [SerializeField] int drinks;
        [SerializeField] int food;
        [SerializeField] int relax;
        [SerializeField] int ocean_view;

        public int Wave => wave;
        public int Rooms => rooms;
        public int Drinks => drinks;
        public int Food => food;
        public int Relax => relax;
        public int OceanView => ocean_view;

        /// <summary>All units of the wave (sum over every need); "jednotky vlny" for the reward (SCRUM-45).</summary>
        public int TotalUnits => rooms + drinks + food + relax + ocean_view;

        /// <summary>Units of one need by its column index: 0 rooms, 1 drinks, 2 food, 3 relax, 4 ocean_view.</summary>
        public int Units(int need) => need switch
        {
            0 => rooms,
            1 => drinks,
            2 => food,
            3 => relax,
            4 => ocean_view,
            _ => 0
        };
    }
}
