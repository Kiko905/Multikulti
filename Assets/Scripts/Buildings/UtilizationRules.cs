using Multikulti.Config;

namespace Multikulti.Buildings
{
    /// <summary>
    /// Utilization of a building with and without a Worker (SCRUM-31, SCRUM-38).
    ///
    /// SCRUM-86 (WR2): every wave is finite, because a building without a Worker never runs at 0.
    /// WaveConfig.Validate only reports a wrong value, so the rule is kept here, where the value is used:
    /// a utilization that is not above 0 (0, negative or NaN, e.g. from a broken override wave_config.json)
    /// is replaced by a safe value, and the queue can always be drained.
    /// </summary>
    public static class UtilizationRules
    {
        /// <summary>Utilization of an empty building from the build document (§4.8, utilization_empty 0.33).</summary>
        public const float UtilizationEmptyFallback = 0.33f;
        /// <summary>Utilization of a building with a Worker from the build document (§4.8).</summary>
        public const float UtilizationWorkerFallback = 1f;

        public static float For(bool hasWorker, ServiceSettings service)
            => hasWorker
                ? Safe(service.UtilizationWorker, UtilizationWorkerFallback)
                : Safe(service.UtilizationEmpty, UtilizationEmptyFallback);

        /// <summary>True when the value keeps a building serving: above 0 and finite.</summary>
        public static bool IsValid(float utilization)
            => utilization > 0f && !float.IsInfinity(utilization);

        static float Safe(float utilization, float fallback)
            => IsValid(utilization) ? utilization : fallback;
    }
}
