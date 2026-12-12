using System.Collections.Generic;
using Multikulti.Buildings;
using Multikulti.Economy;
using Multikulti.Waves;
using UnityEngine;

namespace Multikulti.UI
{
    /// <summary>
    /// Offer of the Energy boost Speed Up (SCRUM-57): for every overloaded building a row
    /// "Beach Bar is overloaded" with a Speed Up button and its Energy price. Without enough Energy the button is
    /// disabled and the row shows how much Energy is missing. A running boost shows its remaining seconds.
    /// Without enough Energy the button offers a voluntary rewarded video instead, when one is available (SCRUM-58).
    ///
    /// The boost is optional, so its buttons are Secondary, never the main CTA (SCRUM-76). The building of an open
    /// Sudden rush prompt is left out (the prompt offers the same boost), and while a rewarded video plays its card
    /// is the screen, so the panel waits behind it.
    ///
    /// Shown only in WaveActive. Added to the WaveLoop object at runtime, so the scene does not change.
    /// Graybox IMGUI until the S2 art.
    /// </summary>
    public sealed class SpeedUpPrompt : MonoBehaviour
    {
        const float ReferenceHeight = 720f;
        const float Width = 300f;
        const float RowHeight = 34f;

        WaveLoop m_Loop;
        SpeedUpService m_Service;
        RewardedVideoService m_Video;
        SuddenRushPrompt m_Rush;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var loop = FindAnyObjectByType<WaveLoop>();
            if (loop != null && loop.GetComponent<SpeedUpPrompt>() == null)
                loop.gameObject.AddComponent<SpeedUpPrompt>();
        }

        void Awake() => m_Loop = GetComponent<WaveLoop>();

        void Start()
        {
            m_Service = GetComponent<SpeedUpService>();
            m_Video = GetComponent<RewardedVideoService>();
            m_Rush = GetComponent<SuddenRushPrompt>();
        }

        /// <summary>True when the panel may show: the wave runs and no rewarded video covers the screen.</summary>
        public bool CanShow => m_Loop != null && m_Service != null && m_Loop.Machine != null && m_Loop.Workers != null &&
                               m_Loop.State == WaveState.WaveActive && (m_Video == null || !m_Video.IsPlaying);

        /// <summary>Speed Up offers in the panel: overloaded buildings without the one of an open Sudden rush prompt.</summary>
        public List<Building> VisibleOffers()
        {
            var offers = new List<Building>();
            if (!CanShow) return offers;
            var rush = m_Rush != null && m_Rush.IsShowing ? m_Rush.Target : null;
            foreach (var building in m_Service.Offers())
            {
                if (building != rush)
                    offers.Add(building);
            }
            return offers;
        }

        void OnGUI()
        {
            if (!CanShow) return;

            var offers = VisibleOffers();
            var running = 0;
            foreach (var building in m_Loop.Workers.Buildings)
            {
                if (m_Service.IsActive(building)) running++;
            }
            if (offers.Count == 0 && running == 0) return;

            var scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var screenWidth = Screen.width / scale;
            var rows = offers.Count + running;
            var area = new Rect(screenWidth - Width - 12f, 200f, Width, 34f + rows * RowHeight);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 6f, area.width - 20f, area.height - 12f));
            GUILayout.Label($"<b>Energy boost</b>  ({m_Service.Energy} Energy)", RichLabel(13));

            foreach (var building in m_Loop.Workers.Buildings)
            {
                if (m_Service.IsActive(building))
                    GUILayout.Label($"{building.name}: Speed Up {Mathf.CeilToInt(m_Service.RemainingSeconds(building))} s",
                        RichLabel(12), GUILayout.Height(RowHeight - 4f));
            }

            foreach (var building in offers)
                DrawOffer(building);

            GUILayout.EndArea();
            GUI.matrix = Matrix4x4.identity;
        }

        void DrawOffer(Building building)
        {
            var block = m_Service.BlockOf(building);
            // SCRUM-58: without enough Energy the button offers a voluntary rewarded video instead of the boost.
            var video = block == SpeedUpBlock.NotEnoughEnergy ? m_Video : null;
            var offerVideo = video != null && video.CanWatch(building);

            GUILayout.BeginHorizontal(GUILayout.Height(RowHeight - 4f));
            var text = block != SpeedUpBlock.NotEnoughEnergy ? $"{building.name} is overloaded"
                : offerVideo ? $"{building.name} is overloaded\n<size=10>Out of Energy: watch a video for +{video.EnergyReward}</size>"
                : $"{building.name} is overloaded\n<size=10>Missing: {m_Service.MissingEnergy} Energy</size>";
            GUILayout.Label(text, RichLabel(12));

            if (offerVideo)
            {
                if (CallToAction.Button($"Watch ad (+{video.EnergyReward})", CtaRole.Secondary, GUILayout.Width(110f), GUILayout.Height(28f)))
                    video.TryWatch(building);
            }
            else
            {
                GUI.enabled = block == SpeedUpBlock.None;
                if (CallToAction.Button($"Speed Up ({m_Service.Rules.EnergyCost})", CtaRole.Secondary, GUILayout.Width(110f), GUILayout.Height(28f)))
                    m_Service.TrySpeedUp(building);
                GUI.enabled = true;
            }
            GUILayout.EndHorizontal();
        }

        static GUIStyle RichLabel(int size) =>
            new GUIStyle(GUI.skin.label) { richText = true, fontSize = size, wordWrap = true };
    }
}
