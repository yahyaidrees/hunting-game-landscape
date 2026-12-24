#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;

namespace Game.Ads
{
    /// <summary>
    /// Plain parts for the editor's stand-ins (<see cref="TestAds"/>, <see cref="TestConsentForm"/>): a screen over
    /// everything, in none of the game's own colours or fonts, so nobody takes one for a part of the game.
    /// </summary>
    static class TestScreen
    {
        public static readonly Color Dark = new Color(0.09f, 0.11f, 0.14f), Light = new Color(0.85f, 0.87f, 0.9f);

        /// <summary>A canvas over the whole game with a dark back that catches every tap.</summary>
        public static GameObject Open(string name)
        {
            var root = new GameObject(name, typeof(RectTransform));
            Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            Box("Back", root.transform, Dark, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return root;
        }

        public static Image Box(string name, Transform parent, Color color, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max;
            r.anchoredPosition = pos; r.sizeDelta = size;
            var image = r.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        /// <summary>A line across the parent, <paramref name="y"/> from its middle.</summary>
        public static Text Write(string name, Transform parent, string text, int size, float y, float height)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = new Vector2(0f, 0.5f); r.anchorMax = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(0f, y); r.sizeDelta = new Vector2(0f, height);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.text = text; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>A light button with black text, placed from the middle of the screen.</summary>
        public static Button Button(string name, Transform parent, string text, Vector2 pos, Vector2 size, out Text label)
        {
            var box = Box(name, parent, Light, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            label = Write("Label", box.transform, text, 40, 0f, size.y);
            label.color = Color.black;
            return box.gameObject.AddComponent<Button>();
        }
    }
}
#endif
