using UnityEngine;

namespace Multikulti.UI
{
    /// <summary>
    /// Role of a uGUI button on its screen (SCRUM-76), added by <see cref="CallToAction.Mark"/>.
    /// Counts as visible while the button is active and its canvas is enabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CallToActionTag : MonoBehaviour
    {
        public CtaRole Role;
        public string Action;

        Canvas m_Canvas;

        public bool IsVisible
        {
            get
            {
                if (!isActiveAndEnabled) return false;
                if (m_Canvas == null)
                    m_Canvas = GetComponentInParent<Canvas>();
                return m_Canvas == null || m_Canvas.isActiveAndEnabled;
            }
        }

        void OnEnable() => CallToAction.Add(this);

        void OnDisable() => CallToAction.Remove(this);
    }
}
