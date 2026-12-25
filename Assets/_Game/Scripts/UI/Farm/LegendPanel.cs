using System;
using Game.Core.Audio;
using Game.Economy;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// A page of the farmer's journal about a sign of the legend (Gate C: the track of Three-Toes): the drawing, what he
    /// made of it, and how many signs there are. It opens by itself on the farm visit after the hunt that found the sign,
    /// with the farmer's voice; afterwards from the hunt board's page about the pine forest.
    /// </summary>
    public sealed class LegendPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title, heading, note, count, buttonLabel;
        [Tooltip("A small track for each sign the legend leaves: the found ones in ink, the others faint.")]
        [SerializeField] Image[] signs;
        [SerializeField] Button button;
        [Tooltip("The farmer, thinking aloud over the track (the first time only).")]
        [SerializeField] SoundCue voice;

        AudioSource speaking;

        /// <summary>On to the hunt board's page about the pine forest.</summary>
        public event Action ToBoard;

        public bool IsOpen => panel && panel.IsOpen;

        void Awake() => button.onClick.AddListener(() => { panel.Close(); ToBoard?.Invoke(); });

        public void Open(string from)
        {
            bool first = LegendClues.Read(LegendClues.ThreeToesTrack, from);
            title.text = UiStrings.LegendJournal.Text;
            heading.text = UiStrings.LegendTrackTitle.Text;
            note.text = UiStrings.LegendTrackNote.Text;
            count.text = UiStrings.LegendCount.Format(UiStrings.LegendThreeToes.Text, LegendClues.ThreeToesFound, LegendClues.ThreeToesTotal);
            buttonLabel.text = (first ? UiStrings.LegendPin : UiStrings.LegendBack).Text;
            for (int i = 0; i < signs.Length; i++)
            {
                signs[i].gameObject.SetActive(i < LegendClues.ThreeToesTotal);
                signs[i].color = new Color(1f, 1f, 1f, i < LegendClues.ThreeToesFound ? 1f : 0.22f);
            }
            panel.Open();
            if (first && voice && voice.IsPlayable) speaking = AudioService.Play(voice, transform.position, 0.4f);
        }

        // closed before he has finished: he stops too (the source belongs to the pool: only while it is still his)
        void OnDisable()
        {
            if (speaking && speaking.isPlaying && voice && Array.IndexOf(voice.clips, speaking.clip) >= 0) speaking.Stop();
            speaking = null;
        }
    }
}
