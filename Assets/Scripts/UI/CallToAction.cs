using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Multikulti.UI
{
    /// <summary>Role of a button on a screen (SCRUM-76).</summary>
    public enum CtaRole
    {
        /// <summary>The one main action of the screen: filled, in the accent colour, the most visible button.</summary>
        Primary,
        /// <summary>Another choice the player may take: a plain button, less visible than the main one.</summary>
        Secondary,
        /// <summary>A way out (Ignore, Close): only text, the least visible.</summary>
        Tertiary
    }

    /// <summary>An IMGUI screen or prompt that shows a main action while it is visible (SCRUM-76).</summary>
    public interface ICallToActionScreen
    {
        /// <summary>Label of the main action shown now; null when the screen is not shown or has no main action.</summary>
        string PrimaryAction { get; }
    }

    /// <summary>
    /// SCRUM-76: every screen has exactly one main CTA. A screen marks its buttons with a role: one Primary,
    /// the others Secondary or Tertiary, so the player always sees one obvious next step.
    ///
    /// uGUI screens mark their buttons with <see cref="Mark"/>; IMGUI prompts implement
    /// <see cref="ICallToActionScreen"/> and draw their buttons with <see cref="Button"/>.
    /// <see cref="VisiblePrimaries"/> lists the main actions visible now, so a test or
    /// <see cref="CallToActionCheck"/> can tell when two of them compete.
    ///
    /// The wave itself (S2/S3) has no main button: its main action is moving a Worker with a tap on a building.
    /// Its prompts (Energy boost, rewarded video) are Secondary, the Sudden rush prompt has its own main action.
    /// </summary>
    public static class CallToAction
    {
        /// <summary>Accent of a main action in the IMGUI prompts; the same green as Start Wave.</summary>
        public static readonly Color PrimaryColor = new Color(0.16f, 0.55f, 0.32f, 1f);

        static readonly Color k_PrimaryHover = new Color(0.2f, 0.65f, 0.38f, 1f);
        static readonly Color k_TertiaryText = new Color(1f, 1f, 1f, 0.7f);

        static readonly List<CallToActionTag> s_Tags = new List<CallToActionTag>();
        static readonly List<ICallToActionScreen> s_Screens = new List<ICallToActionScreen>();

        static GUIStyle s_Primary;
        static GUIStyle s_Secondary;
        static GUIStyle s_Tertiary;
        static Texture2D s_PrimaryTexture;
        static Texture2D s_PrimaryHoverTexture;

        /// <summary>Marks a uGUI button of a screen with its role; the action is the label used in checks and logs.</summary>
        public static CallToActionTag Mark(Button button, CtaRole role, string action)
        {
            var tag = button.GetComponent<CallToActionTag>();
            if (tag == null)
                tag = button.gameObject.AddComponent<CallToActionTag>();
            tag.Role = role;
            tag.Action = action;
            return tag;
        }

        /// <summary>An IMGUI screen tells it exists (OnEnable); its main action counts only while it is shown.</summary>
        public static void Register(ICallToActionScreen screen)
        {
            if (screen != null && !s_Screens.Contains(screen))
                s_Screens.Add(screen);
        }

        public static void Unregister(ICallToActionScreen screen) => s_Screens.Remove(screen);

        internal static void Add(CallToActionTag tag)
        {
            if (!s_Tags.Contains(tag))
                s_Tags.Add(tag);
        }

        internal static void Remove(CallToActionTag tag) => s_Tags.Remove(tag);

        /// <summary>Main actions the player sees now: active Primary buttons on an enabled canvas and shown IMGUI prompts.</summary>
        public static List<string> VisiblePrimaries()
        {
            var visible = new List<string>();
            foreach (var tag in s_Tags)
            {
                if (tag != null && tag.Role == CtaRole.Primary && tag.IsVisible)
                    visible.Add(tag.Action);
            }
            foreach (var screen in s_Screens)
            {
                if (screen is Object unityObject && unityObject == null) continue;
                var action = screen.PrimaryAction;
                if (!string.IsNullOrEmpty(action))
                    visible.Add(action);
            }
            return visible;
        }

        /// <summary>IMGUI button in the style of its role (graybox prompts until the S2 art).</summary>
        public static bool Button(string text, CtaRole role, params GUILayoutOption[] options) =>
            GUILayout.Button(text, StyleOf(role), options);

        public static GUIStyle StyleOf(CtaRole role)
        {
            EnsureStyles();
            return role switch
            {
                CtaRole.Primary => s_Primary,
                CtaRole.Secondary => s_Secondary,
                _ => s_Tertiary
            };
        }

        static void EnsureStyles()
        {
            // GUI.skin changes between play sessions, so the styles are rebuilt when it is a new skin.
            if (s_Primary != null && s_Secondary != null && s_PrimaryTexture != null && s_Secondary.font == GUI.skin.button.font)
                return;

            s_PrimaryTexture = Solid(PrimaryColor);
            s_PrimaryHoverTexture = Solid(k_PrimaryHover);

            s_Primary = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, richText = true };
            s_Primary.normal.background = s_PrimaryTexture;
            s_Primary.hover.background = s_PrimaryHoverTexture;
            s_Primary.active.background = s_PrimaryTexture;
            s_Primary.focused.background = s_PrimaryTexture;
            s_Primary.normal.textColor = s_Primary.hover.textColor = s_Primary.active.textColor = s_Primary.focused.textColor = Color.white;

            s_Secondary = new GUIStyle(GUI.skin.button) { fontSize = 12, richText = true };

            s_Tertiary = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, richText = true };
            s_Tertiary.normal.textColor = k_TertiaryText;
            s_Tertiary.hover.textColor = Color.white;
            s_Tertiary.active.textColor = Color.white;
        }

        static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
