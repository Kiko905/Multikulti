using System.Collections.Generic;
using Multikulti.Config;
using UnityEditor;
using UnityEngine;

namespace Multikulti.Buildings.EditorTools
{
    /// <summary>
    /// SCRUM-86 (WR2): checks that every wave is finite, i.e. that a queue can always be drained.
    /// Menu Multikulti/Waves/Check every wave is finite; works without Play mode.
    ///
    /// The worst case: all units of the biggest wave plus the Sudden rush arrive at once at one Lv1 building
    /// without a Worker. The queue is ticked until everything is served; it must finish within the time the
    /// service model allows. The same is checked for broken utilization_empty values (0, negative, NaN),
    /// which UtilizationRules must replace by a safe value.
    /// </summary>
    static class WaveFinitenessCheck
    {
        const float Step = 0.1f;

        [MenuItem("Multikulti/Waves/Check every wave is finite (SCRUM-86)")]
        static void Run()
        {
            var config = WaveConfig.Reload();
            var units = 0;
            foreach (var wave in config.Waves)
                units = Mathf.Max(units, wave.TotalUnits);
            units += Mathf.Max(0, config.SuddenRush.ExtraUnits);
            var capacity = config.Buildings.CapacityByLevel[0];
            var serviceTime = config.Service.ServiceTime;

            var failures = new List<string>();
            CheckDrain("wave_config.json", config.Service, units, capacity, serviceTime, failures);
            foreach (var broken in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            {
                var service = JsonUtility.FromJson<ServiceSettings>(
                    "{\"service_time\":" + serviceTime.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    ",\"utilization_worker\":1}");
                SetUtilizationEmpty(service, broken);
                CheckDrain($"utilization_empty = {broken}", service, units, capacity, serviceTime, failures);
            }

            if (failures.Count == 0)
                Debug.Log($"SCRUM-86: every wave is finite — {units} units on one empty Lv1 building " +
                          "are always served, broken utilization_empty values fall back to a safe value.");
            else
                foreach (var failure in failures)
                    Debug.LogError($"SCRUM-86: {failure}");
        }

        static void CheckDrain(string label, ServiceSettings service, int units, int capacity, float serviceTime,
            List<string> failures)
        {
            var utilization = UtilizationRules.For(false, service);
            if (!UtilizationRules.IsValid(utilization))
            {
                failures.Add($"{label}: utilization of an empty building is {utilization}, the wave would never end.");
                return;
            }

            var queue = new BuildingQueue(Need.Drinks, capacity, serviceTime) { Utilization = utilization };
            for (var i = 0; i < units; i++)
                queue.Enqueue(new Unit(Need.Drinks, 0f), 0f);

            // Seats serve in parallel: ceil(units / capacity) rounds of serviceTime / utilization, plus a margin.
            var rounds = Mathf.CeilToInt(units / (float)capacity);
            var limit = rounds * (serviceTime / utilization) * 1.1f + 1f;
            var now = 0f;
            while (!queue.IsAllServed && now <= limit)
            {
                now += Step;
                queue.Tick(Step, now);
            }

            if (!queue.IsAllServed)
                failures.Add($"{label}: {queue.PendingCount} of {units} units still waiting after {limit:0} s.");
            else
                Debug.Log($"SCRUM-86: {label} → utilization {utilization:0.##}, {units} units drained in {now:0} s.");
        }

        static void SetUtilizationEmpty(ServiceSettings service, float value)
        {
            var field = typeof(ServiceSettings).GetField("utilization_empty",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field.SetValue(service, value);
        }
    }
}
