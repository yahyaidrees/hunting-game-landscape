using System;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// One hunt on the hunt board's map (plan section 12): the predator's picture in a round tag, the stars earned
    /// under it, a ring when selected. A locked hunt (the one before it is not won yet) shows dimmed; the next hunt
    /// to play gently bobs.
    /// </summary>
    public sealed class HuntPin : MonoBehaviour
    {
        public enum State { Locked, Open, Done }

        [SerializeField] Button button;
        [SerializeField] Image disc;
        [SerializeField] Image icon;
        [SerializeField] Image[] stars;
        [SerializeField] GameObject selectedRing;
        [SerializeField] TMP_Text number;
        [SerializeField] RectTransform body;
        [Tooltip("In place of the stars, for a pin that is not a story hunt (the daily hunt).")]
        [SerializeField] GameObject labelPill;
        [SerializeField] TMP_Text labelText;

        public event Action<HuntPin> Tapped;
        public int Index { get; private set; }
        public State Current { get; private set; }

        void Awake() => button.onClick.AddListener(() => Tapped?.Invoke(this));

        /// <summary>Shows a hunt; a label in place of the number marks a pin that is not a story hunt (the daily hunt, leather).</summary>
        public void Bind(int index, Sprite predator, State state, int starsMask, string label = null)
        {
            Index = index;
            Current = state;
            if (predator) icon.sprite = predator;
            number.text = (index + 1).ToString();
            number.transform.parent.gameObject.SetActive(label == null);
            if (labelPill) labelPill.SetActive(label != null);
            if (labelText) labelText.text = label ?? "";
            bool locked = state == State.Locked;
            if (stars.Length > 0 && stars[0]) stars[0].transform.parent.gameObject.SetActive(label == null && !locked);   // (with the strip they lie on)
            var open = label != null ? UiPalette.Leather : UiPalette.Amber;
            disc.color = locked ? UiPalette.Slate : state == State.Done ? UiPalette.Forest : open;
            icon.color = locked ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
            for (int i = 0; i < stars.Length; i++)
            {
                bool on = (starsMask & (1 << i)) != 0;
                stars[i].color = on ? UiPalette.Amber : new Color(UiPalette.Parchment.r, UiPalette.Parchment.g, UiPalette.Parchment.b, 0.3f);
            }
        }

        /// <summary>Shows a place instead of a hunt (the region that comes next): its picture fills the tag, its name is under it.</summary>
        public void BindPlace(int index, Sprite picture, string name)
        {
            Bind(index, picture, State.Done, 0, name);
            disc.color = UiPalette.Parchment;
            ((RectTransform)icon.transform).sizeDelta = new Vector2(112f, 112f);
            if (labelPill) ((RectTransform)labelPill.transform).sizeDelta = new Vector2(180f, 46f);
        }

        public void Select(bool on)
        {
            if (selectedRing) selectedRing.SetActive(on);
        }

        void Update()
        {
            if (!body) return;
            // the hunt to play next bobs a little, so the eye finds it
            float y = Current == State.Open ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.6f)) * 10f : 0f;
            body.anchoredPosition = new Vector2(0f, y);
        }
    }
}
