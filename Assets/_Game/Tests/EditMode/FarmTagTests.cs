using System.Collections.Generic;
using System.Linq;
using Game.Editor;
using Game.UI.Farm;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The tags floating over the farm: inside the screen and beside its buttons on every shape of phone, wherever the
    /// player drags the farm to, and never with a hop.</summary>
    public sealed class FarmTagTests
    {
        const float High = 1080f;   // the canvas is 1080 units high on every phone
        /// <summary>The size of a building's tag, and of the workshop's, the trap's and the woodpile's.</summary>
        static readonly Vector2[] sizes = { new Vector2(300f, 68f), new Vector2(320f, 68f) };
        static readonly float[] aspects = { 4f / 3f, 16f / 9f, 19.5f / 9f, 21f / 9f };

        readonly List<RectTransform> left = new List<RectTransform>(), right = new List<RectTransform>();
        readonly List<Rect> leftBoxes = new List<Rect>(), rightBoxes = new List<Rect>();

        /// <summary>The farm's screen at this shape, with every button and card on it, also those that come and go.</summary>
        RectTransform Screen(RectTransform farm, float aspect)
        {
            var screen = (RectTransform)new GameObject("Screen", typeof(RectTransform)).transform;
            screen.sizeDelta = new Vector2(High * aspect, High);
            var safe = (RectTransform)Object.Instantiate(farm.gameObject, screen).transform;
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            foreach (Transform t in safe) t.gameObject.SetActive(true);
            TagPlace.AtEdges(safe, left, right);
            TagPlace.Boxes(left, screen, leftBoxes);
            TagPlace.Boxes(right, screen, rightBoxes);
            return screen;
        }

        // all of a tag, with what hangs under it and sticks out of it
        static Rect Whole(Vector2 at, Vector2 size)
            => Rect.MinMaxRect(at.x - size.x * 0.5f, at.y - TagPlace.BarHangs, at.x + size.x * 0.5f + TagPlace.DotSticksOut, at.y + size.y + TagPlace.DotSticksOut);

        [Test]
        public void TagsStandBesideTheButtonsAndNeverHop()
        {
            var scene = EditorSceneManager.OpenPreviewScene(GameScenes.Farm);
            var wrong = new List<string>();
            try
            {
                var farm = (RectTransform)scene.GetRootGameObjects().First(g => g.name == "FarmCanvas").transform.Find("SafeArea");
                foreach (float aspect in aspects)
                {
                    var screen = Screen(farm, aspect);
                    var area = screen.rect;
                    CollectionAssert.IsSubsetOf(new[] { "Income", "DailyButton", "LoginButton", "CameraButton", "PassButton" }, left.Select(r => r.name), "at the left");
                    CollectionAssert.IsSubsetOf(new[] { "HuntButton", "NextHunt", "RaidAlert", "RaidTrapHint", "StoreButton", "GunsButton", "StarterTag" },
                                                right.Select(r => r.name), "at the right");
                    var boxes = leftBoxes.Concat(rightBoxes).ToArray();
                    var names = left.Concat(right).Select(r => r.name).ToArray();
                    foreach (var size in sizes)
                        for (float x = area.xMin - 100f; x <= area.xMax + 100f; x += 20f)
                        {
                            float before = float.NaN;
                            for (float y = area.yMin; y <= area.yMax; y += 4f)
                            {
                                void Wrong(string what) => wrong.Add($"{what} with the tag at {x:0},{y:0} on a screen of {aspect:0.00}");
                                var at = TagPlace.Clear(size, area, new Vector2(x, y), leftBoxes, rightBoxes);
                                var tag = Whole(at, size);
                                if (tag.xMin < area.xMin || tag.xMax > area.xMax || tag.yMax > area.yMax) Wrong("it leaves the screen");
                                for (int i = 0; i < boxes.Length; i++) if (boxes[i].Overlaps(tag)) Wrong(names[i] + " lies over it");
                                if (Mathf.Abs(at.x - before) > 60f) Wrong($"it hops by {at.x - before:0}");
                                before = at.x;
                            }
                        }
                    Object.DestroyImmediate(screen.gameObject);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            Assert.IsEmpty(wrong, wrong.Count + " times, first:\n" + string.Join("\n", wrong.Take(20)));
        }

        [Test]
        public void ATagWithNothingBesideItStaysWhereItBelongs()
        {
            var area = new Rect(-960f, -540f, 1920f, 1080f);
            var store = new List<Rect> { Rect.MinMaxRect(670f, 248f, 920f, 352f) };
            var none = new List<Rect>();
            Assert.AreEqual(new Vector2(100f, 200f), TagPlace.Clear(sizes[0], area, new Vector2(100f, 200f), none, store));
            Assert.AreEqual(new Vector2(700f, -100f), TagPlace.Clear(sizes[0], area, new Vector2(700f, -100f), none, store), "far under the button");
        }
    }
}
