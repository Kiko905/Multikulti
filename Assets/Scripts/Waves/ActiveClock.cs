using UnityEngine;

namespace Multikulti.Waves
{
    /// <summary>
    /// SCRUM-87: time the player actually spends in the app. Like Time.unscaledTime, but one frame never adds more
    /// than Time.maximumDeltaTime, so the time the app was in the background (or the frame after a long hitch)
    /// does not count. UI timers that do not run on WaveLoop.WaveTime use it, so a toast, an animation or the
    /// rewarded video does not expire or finish while the player is away.
    ///
    /// The game itself already stops while the player is away: a running wave goes to WavePaused (SCRUM-27),
    /// buildings and Speed Up run on WaveTime, and Run in background is off, so nothing is updated in the background.
    ///
    /// Updated once per frame by a hidden object that runs before every other script.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class ActiveClock : MonoBehaviour
    {
        static float s_Now;
        static float s_DeltaTime;

        /// <summary>Active seconds since the game started; stands in for Time.unscaledTime.</summary>
        public static float Now => s_Now;

        /// <summary>Active seconds of this frame; stands in for Time.unscaledDeltaTime.</summary>
        public static float DeltaTime => s_DeltaTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Now = 0f;
            s_DeltaTime = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            // HideInHierarchy only: HideAndDontSave would keep the object after Play mode ends in the Editor.
            var host = new GameObject(nameof(ActiveClock)) { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(host);
            host.AddComponent<ActiveClock>();
        }

        void Update()
        {
            s_DeltaTime = Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            s_Now += s_DeltaTime;
        }
    }
}
