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
    public sealed class WorldTag : MonoBehaviour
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
        Camera cam;
        RectTransform rect, parent;
        RectTransform[] beside;
        float nextText;

        public event Action Tapped;

        /// <param name="leftButtons">The farm's buttons the tag keeps clear of.</param>
        public void Bind(Camera camera, Sprite picture, Func<Vector3> where, Func<bool> isShown, Action<WorldTag> fill, RectTransform[] leftButtons)
        {
            cam = camera; point = where; shown = isShown; refresh = fill; beside = leftButtons;
            if (picture) icon.sprite = picture;
            rect = (RectTransform)transform;
            parent = (RectTransform)rect.parent;
            button.onClick.AddListener(() => Tapped?.Invoke());
            nextText = 0f;
        }

        public void Set(string text, float progress01, bool wantsTap)
        {
            label.text = text;
            bool bar = progress01 >= 0f;
            if (progress.activeSelf != bar) progress.SetActive(bar);
            if (bar) progressFill.anchorMax = new Vector2(Mathf.Max(0.06f, progress01), 1f);
            if (attention.activeSelf != wantsTap) attention.SetActive(wantsTap);
        }

        void LateUpdate()
        {
            if (!cam || point == null) return;
            bool on = shown == null || shown();
            Vector3 sp = cam.WorldToScreenPoint(point());
            bool visible = on && sp.z > 0f;
            if (visible) TagPlace.Put(rect, parent, sp, beside);
            rect.localScale = visible ? Vector3.one : Vector3.zero;
            if (visible && Time.unscaledTime >= nextText)
            {
                nextText = Time.unscaledTime + 0.25f;
                refresh?.Invoke(this);
            }
        }
    }
}
