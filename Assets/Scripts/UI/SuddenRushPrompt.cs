using Multikulti.Buildings;
using Multikulti.Economy;
using Multikulti.Waves;
using UnityEngine;

namespace Multikulti.UI
{
    /// <summary>
    /// Prompt of the mini-event Sudden rush (SCRUM-60, UI handoff D): "Sudden rush at Beach Bar!" with
    /// Move Worker here / Ignore. The wave keeps running while it is shown. It closes on a choice, when a Worker
    /// reaches the building another way, or when the wave leaves WaveActive.
    ///
    /// Move Worker here takes the Worker from the staffed building with the fewest pending units; the Worker goes
    /// to the only building without one, which is the building of the rush (WorkerRoster.ChooseTarget).
    /// Use Energy to serve faster starts the Energy boost Speed Up at the building of the rush (SCRUM-57).
    /// Without enough Energy it becomes Watch ad, a voluntary rewarded video for Energy (SCRUM-58).
    /// When neither can be used now (no Energy and no video left, or the building already used its boost), the prompt
    /// shows only Move Worker here and Ignore: no greyed-out Energy button that would only say what is missing (SCRUM-89).
    ///
    /// One main CTA (SCRUM-76): Move Worker here is the filled main button, because moving a Worker is the core action
    /// and costs nothing. Use Energy / Watch ad is a plain Secondary button, Ignore only text. While a rewarded video
    /// plays, its card is the screen and the prompt waits behind it.
    ///
    /// Added to the WaveLoop object at runtime, so the scene does not change. Graybox IMGUI until the S2 art.
    /// </summary>
    public sealed class SuddenRushPrompt : MonoBehaviour, ICallToActionScreen
    {
        public const string MainAction = "Move Worker here";

        const float ReferenceHeight = 720f;
        const float Width = 340f;

        WaveLoop m_Loop;
        Building m_Target;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var loop = FindAnyObjectByType<WaveLoop>();
            if (loop != null && loop.GetComponent<SuddenRushPrompt>() == null)
                loop.gameObject.AddComponent<SuddenRushPrompt>();
        }

        void Awake()
        {
            m_Loop = GetComponent<WaveLoop>();
            if (m_Loop != null)
                m_Loop.SuddenRushStarted += OnRushStarted;
        }

        void OnDestroy()
        {
            if (m_Loop != null)
                m_Loop.SuddenRushStarted -= OnRushStarted;
        }

        void OnEnable() => CallToAction.Register(this);

        void OnDisable() => CallToAction.Unregister(this);

        void OnRushStarted(Building building) => m_Target = building;

        /// <summary>Building of the rush while the prompt is open, otherwise null.</summary>
        public Building Target => m_Target;

        /// <summary>True while the player sees the prompt: open, wave running and no rewarded video over it.</summary>
        public bool IsShowing
        {
            get
            {
                if (m_Target == null || m_Loop == null || m_Loop.State != WaveState.WaveActive) return false;
                var video = GetComponent<RewardedVideoService>();
                return video == null || !video.IsPlaying;
            }
        }

        public string PrimaryAction => IsShowing ? MainAction : null;

        /// <summary>The optional Energy action the prompt offers now (SCRUM-89): Use Energy, Watch ad or none.</summary>
        public RushEnergyOffer EnergyOffer
        {
            get
            {
                if (!IsShowing) return RushEnergyOffer.None;
                var speedUp = GetComponent<SpeedUpService>();
                if (speedUp == null) return RushEnergyOffer.None;
                if (speedUp.CanSpeedUp(m_Target)) return RushEnergyOffer.UseEnergy;
                var video = GetComponent<RewardedVideoService>();
                return speedUp.BlockOf(m_Target) == SpeedUpBlock.NotEnoughEnergy && video != null && video.CanWatch(m_Target)
                    ? RushEnergyOffer.WatchAd
                    : RushEnergyOffer.None;
            }
        }

        void Update()
        {
            if (m_Target == null) return;
            var state = m_Loop.State;
            if (state != WaveState.WaveActive && state != WaveState.WavePaused)
                Close("wave over");
            else if (m_Target.HasWorker)
                Close("Worker already there");
        }

        void Close(string reason)
        {
            Debug.Log($"Wave {m_Loop.Wave}: Sudden rush prompt closed ({reason})");
            m_Target = null;
        }

        void OnGUI()
        {
            if (!IsShowing) return;

            var scale = Screen.height / ReferenceHeight;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            var screenWidth = Screen.width / scale;
            var area = new Rect((screenWidth - Width) / 2f, 70f, Width, 118f);
            // SCRUM-126: opaque background, so building labels and HUD markers do not show through the text.
            GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0f, new Color(0.1f, 0.12f, 0.16f, 1f), 0f, 6f);
            GUI.Box(area, GUIContent.none);
            ImguiHitAreas.Register(area, scale);
            GUILayout.BeginArea(new Rect(area.x + 12f, area.y + 8f, area.width - 24f, area.height - 16f));
            GUILayout.Label($"<b>Sudden rush at {m_Target.name}!</b>", RichLabel(16));
            GUILayout.Label($"Extra guests want {m_Target.Need}. The wave keeps going.", RichLabel(13));
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (CallToAction.Button(MainAction, CtaRole.Primary, GUILayout.Height(32f), GUILayout.Width(140f)))
                MoveWorkerHere();
            switch (EnergyOffer)
            {
                case RushEnergyOffer.WatchAd:
                {
                    // SCRUM-58: without Energy a voluntary rewarded video instead; the prompt stays for the boost after it.
                    var video = GetComponent<RewardedVideoService>();
                    if (CallToAction.Button($"Watch ad (+{video.EnergyReward} Energy)", CtaRole.Secondary, GUILayout.Height(32f)))
                        video.TryWatch(m_Target);
                    break;
                }
                case RushEnergyOffer.UseEnergy:
                {
                    var speedUp = GetComponent<SpeedUpService>();
                    if (CallToAction.Button($"Use Energy ({speedUp.Rules.EnergyCost})", CtaRole.Secondary, GUILayout.Height(32f)) &&
                        speedUp.TrySpeedUp(m_Target))
                        Close("Use Energy");
                    break;
                }
            }
            GUILayout.FlexibleSpace();
            if (CallToAction.Button("Ignore", CtaRole.Tertiary, GUILayout.Height(32f), GUILayout.Width(60f)))
                Close("Ignore");
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            GUI.matrix = Matrix4x4.identity;
        }

        void MoveWorkerHere()
        {
            var workers = m_Loop.Workers;
            Building source = null;
            if (workers != null)
            {
                foreach (var building in workers.Buildings)
                {
                    if (building == null || building == m_Target || !building.HasWorker || building.Queue == null) continue;
                    if (source == null || building.Queue.PendingCount < source.Queue.PendingCount)
                        source = building;
                }
            }

            if (source != null && workers.TryMoveFrom(source))
                Close($"Move Worker here, Worker from {source.name}");
            else
                Debug.LogWarning($"Wave {m_Loop.Wave}: Sudden rush, no Worker could be moved to {m_Target.name}.");
        }

        static GUIStyle RichLabel(int size) =>
            new GUIStyle(GUI.skin.label) { richText = true, fontSize = size, wordWrap = true };
    }

    /// <summary>Optional Energy action of the Sudden rush prompt (SCRUM-89); None means the prompt shows no Energy button.</summary>
    public enum RushEnergyOffer
    {
        None,
        UseEnergy,
        WatchAd
    }
}
