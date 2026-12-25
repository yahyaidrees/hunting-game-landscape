using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// A tag floating over something in the farm that is not a building (the workshop, the cage trap): an icon, a
    /// line of text, a bar while something runs and an amber dot when it wants a tap. The farm screen feeds it.
    /// </summary>
    public sealed class WorldTag : FarmTag
    {
        [SerializeField] Button button;
        [SerializeField] Image icon;
        [SerializeField] TMP_Text label;
        [SerializeField] GameObject progress;
        [SerializeField] RectTransform progressFill;
        [SerializeField] GameObject attention;

        Func<Vector3> point;
        Func<bool> shown;
        Action<WorldTag> refresh;

        public event Action Tapped;

        public void Bind(Sprite picture, Func<Vector3> where, Func<bool> isShown, Action<WorldTag> fill)
        {
            point = where; shown = isShown; refresh = fill;
            if (picture) icon.sprite = picture;
            button.onClick.AddListener(() => Tapped?.Invoke());
        }

        public void Set(string text, float progress01, bool wantsTap)
        {
            label.text = text;
            bool bar = progress01 >= 0f;
            if (progress.activeSelf != bar) progress.SetActive(bar);
            if (bar) progressFill.anchorMax = new Vector2(Mathf.Max(0.06f, progress01), 1f);
            if (attention.activeSelf != wantsTap) attention.SetActive(wantsTap);
        }

        public override bool Point(out Vector3 world)
        {
            bool on = point != null && (shown == null || shown());
            world = on ? point() : default;
            return on;
        }

        public override void Refresh() => refresh?.Invoke(this);
    }
}
