using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Multikulti
{
    /// <summary>
    /// Screen areas of the IMGUI prompts (Sudden rush, Energy boost, rewarded video), so a tap on them does not
    /// also reach the 3D world under them (SCRUM-123). EventSystem.IsPointerOverGameObject sees only uGUI.
    /// Each prompt registers its box in OnGUI; OnGUI runs after Update, so the world input of the next frame
    /// checks the boxes drawn in this one.
    /// </summary>
    public static class ImguiHitAreas
    {
        static readonly List<Rect> s_Areas = new List<Rect>();
        static int s_Frame = -1;

        /// <summary>Adds a box drawn with GUI.matrix = Scale(scale); rect is in that scaled GUI space.</summary>
        public static void Register(Rect guiRect, float scale)
        {
            if (Event.current != null && Event.current.type != EventType.Repaint) return;
            if (s_Frame != Time.frameCount)
            {
                s_Areas.Clear();
                s_Frame = Time.frameCount;
            }
            s_Areas.Add(new Rect(guiRect.x * scale, guiRect.y * scale, guiRect.width * scale, guiRect.height * scale));
        }

        /// <summary>True when a prompt drawn in the last frame covers the screen point (pixels, origin bottom left).</summary>
        public static bool Contains(Vector2 screenPosition)
        {
            if (Time.frameCount - s_Frame > 1) return false;
            var guiPoint = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            foreach (var area in s_Areas)
            {
                if (area.Contains(guiPoint)) return true;
            }
            return false;
        }

        /// <summary>True when a tap at the screen point belongs to UI (uGUI or an IMGUI prompt), not to the world.</summary>
        public static bool IsPointerOverUi(Vector2 screenPosition) =>
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) || Contains(screenPosition);
    }
}
