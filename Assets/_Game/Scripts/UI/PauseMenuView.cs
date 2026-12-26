using System;
using Game.Core.Flow;
using Game.Core.Settings;
using Game.Hunt;
using Game.Save;
using Game.UI.Farm;
using Game.UI.Kit;
using Game.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The pause button (top right of the hunt screen) and the panel it opens: the settings' Sound, Graphics and Controls
    /// pages as on the farm, and the ways out of the hunt under them. The world and its sounds stop while the panel is open.
    /// It also opens from the briefing card (there it is only the settings), by the phone's Back button (Escape in the
    /// editor), and by itself when the phone sends the game to the background in the middle of a hunt.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] Button pauseButton;
        [Tooltip("Other buttons that open the panel (the briefing card's gear).")]
        [SerializeField] Button[] extraOpeners = Array.Empty<Button>();
        [SerializeField] TMP_Text title;
        [SerializeField] SettingsPanel.Page[] pages = Array.Empty<SettingsPanel.Page>();
        [SerializeField] Button resetControlsButton;
        [SerializeField] TMP_Text resetLabel;
        [Header("The ways out")]
        [SerializeField] Button doneButton;
        [SerializeField] TMP_Text doneLabel;
        [SerializeField] Button restartButton;
        [SerializeField] TMP_Text restartLabel;
        [Tooltip("To the farm, once the tutorial is done. It asks with a second tap: the hunt is given up.")]
        [SerializeField] Button leaveButton;
        [SerializeField] TMP_Text leaveLabel;
        [Tooltip("Knows whether the tutorial is done.")]
        [SerializeField] HuntCatalog catalog;

        const float SureSeconds = 3f;

        bool open, leaving;
        float savedTimeScale = 1f, sureUntil;
        KillCamera killCamera;
        SettingsTab tab = SettingsTab.Sound;

        public bool IsOpen => open;

        void Awake()
        {
            pauseButton.onClick.AddListener(Open);
            foreach (var b in extraOpeners) if (b) b.onClick.AddListener(Open);
            foreach (var p in pages) { var t = p.tab; p.button.onClick.AddListener(() => { tab = t; ShowPages(); }); }
            doneButton.onClick.AddListener(Close);
            restartButton.onClick.AddListener(RestartHunt);
            leaveButton.onClick.AddListener(LeaveHunt);
            resetControlsButton.onClick.AddListener(GameSettings.ResetControls);
            panel.Closing += Closed;
            panel.gameObject.SetActive(false);
            killCamera = FindFirstObjectByType<KillCamera>();
        }

        void OnDestroy()
        {
            if (panel) panel.Closing -= Closed;
            if (open) { AudioListener.pause = false; GameSettings.Flush(); }
        }

        void Update()
        {
            var keyboard = Keyboard.current;   // the Android Back button arrives as Escape
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !Ads.Ads.Showing && !SenseOfferView.TakesBack)
            {
                if (open) Close(); else if (InHunt) Open();
            }
            if (sureUntil > 0f && Time.unscaledTime > sureUntil) { sureUntil = 0f; leaveLabel.text = UiStrings.PauseLeave.Text; }
        }

        void OnApplicationPause(bool paused)
        {
            // a real ad pauses the game as if the player had left it; under the Sense offer the hunt stands still already
            if (paused && InHunt && !Ads.Ads.Showing && !SenseOfferView.IsOpen) Open();
            if (paused) GameSettings.Flush();
        }

        static bool InHunt
        {
            get
            {
                var s = HuntSession.Active;
                return !s || (s.Stage != HuntStage.Briefing && s.Stage != HuntStage.Result);
            }
        }

        public void Open()
        {
            if (open || leaving) return;
            if (killCamera && killCamera.IsPlaying) return;   // the shot's slow motion owns the clock; it lasts seconds
            open = true;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            bool inHunt = InHunt, session = HuntSession.Active;
            restartButton.gameObject.SetActive(inHunt && session);
            leaveButton.gameObject.SetActive(inHunt && session && catalog && catalog.TutorialDone(SaveGame.Data) && SceneFlow.CanLoad(SceneFlow.FarmScene));
            title.text = (inHunt ? UiStrings.PauseTitle : UiStrings.SettingsTitle).Text;
            doneLabel.text = (inHunt ? UiStrings.PauseResume : UiStrings.PauseDone).Text;
            restartLabel.text = UiStrings.PauseRestart.Text;
            leaveLabel.text = UiStrings.PauseLeave.Text;
            resetLabel.text = UiStrings.SettingsResetControls.Text;
            sureUntil = 0f;
            panel.Open();
            ShowPages();
        }

        void ShowPages()
        {
            foreach (var p in pages)
            {
                bool on = p.tab == tab;
                p.label.text = UiStrings.SettingsTabName(p.tab);
                p.label.color = on ? UiPalette.Ink : UiPalette.Parchment;
                p.back.color = UiPalette.TintFor(on ? UiPalette.Parchment : UiPalette.Leather);
                p.root.SetActive(on);
            }
        }

        public void Close() => panel.Close();

        // by any of its ways: the hunt goes on at once, under the panel sliding off
        void Closed()
        {
            if (!open) return;
            open = false;
            Time.timeScale = savedTimeScale;
            AudioListener.pause = false;
            GameSettings.Flush();
        }

        void RestartHunt() => Go(s => s.Restart());

        void LeaveHunt()
        {
            if (sureUntil <= 0f)
            {
                sureUntil = Time.unscaledTime + SureSeconds;
                leaveLabel.text = UiStrings.PauseLeaveSure.Text;
                return;
            }
            Go(s => s.ToFarm());
        }

        void Go(Action<HuntSession> where)
        {
            var session = HuntSession.Active;
            if (!session || leaving) return;
            leaving = true;
            open = false;
            AudioListener.pause = false;
            GameSettings.Flush();
            where(session);
        }
    }
}
