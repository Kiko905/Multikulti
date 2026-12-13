using Multikulti.Waves;
using UnityEngine;

namespace Multikulti.UI
{
    /// <summary>
    /// Development check of SCRUM-76: warns in the Console when the player sees more than one main CTA at once,
    /// e.g. a new screen opened over Start Wave without hiding it. Runs only in the Editor and development builds,
    /// a few times per second, and warns once for each new combination.
    /// Added to the WaveLoop object at runtime, so the scene does not change.
    /// </summary>
    public sealed class CallToActionCheck : MonoBehaviour
    {
        const float Interval = 0.25f;

        float m_Next;
        string m_Reported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!Debug.isDebugBuild) return;
            var loop = FindAnyObjectByType<WaveLoop>();
            if (loop != null && loop.GetComponent<CallToActionCheck>() == null)
                loop.gameObject.AddComponent<CallToActionCheck>();
        }

        void LateUpdate()
        {
            if (Time.unscaledTime < m_Next) return;
            m_Next = Time.unscaledTime + Interval;

            var primaries = CallToAction.VisiblePrimaries();
            if (primaries.Count <= 1)
            {
                m_Reported = null;
                return;
            }

            var list = string.Join(", ", primaries);
            if (list == m_Reported) return;
            m_Reported = list;
            Debug.LogWarning($"Screen shows {primaries.Count} main CTAs at once: {list} (SCRUM-76). " +
                             "Keep one main action per screen and make the others Secondary or hide them.", this);
        }
    }
}
