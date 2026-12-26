using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace Game.Tests
{
    /// <summary>The hunt screen as built (2026-12-25): its parts are there, the thumbs find their controls on every phone and
    /// with every layout option, the words fit, and its pictures come from one sheet.</summary>
    public sealed class HuntScreenTests
    {
        const string PrefabPath = "Assets/_Game/Prefabs/UI/HUD_Hunt.prefab";
        const float High = 1080f;   // the canvas is 1080 units high on every phone

        static readonly string[] round =
            { "NoiseMeter", "FireButton", "ScopeButton", "CrouchButton", "ReloadButton", "BreathButton", "HunterSense", "Dog", "PredatorCall", "WindChecker",
              "MapButton", "PauseButton" };
        static readonly string[] square = { "NoiseWord", "Inspect", "Objective", "Wind" };

        GameObject prefab;
        readonly List<GameObject> made = new List<GameObject>();

        [SetUp]
        public void Load()
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
        }

        [TearDown]
        public void Clean()
        {
            foreach (var g in made) if (g) Object.DestroyImmediate(g);
            made.Clear();
        }

        GameObject Copy()
        {
            var g = Object.Instantiate(prefab);
            made.Add(g);
            return g;
        }

        // the controls on a screen of this shape, without a canvas (which would take the editor's own shape)
        RectTransform Controls(float aspect, bool left, float size)
        {
            var holder = new GameObject("Screen", typeof(RectTransform));
            made.Add(holder);
            var screen = (RectTransform)holder.transform;
            screen.sizeDelta = new Vector2(High * aspect, High);
            var safe = (RectTransform)Object.Instantiate(prefab.transform.Find("SafeArea").gameObject, screen).transform;
            safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            safe.GetComponent<HudLayout>().Place(left, size);
            return safe;
        }

        static Rect Area(RectTransform screen, RectTransform part)
        {
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            Vector2 a = screen.InverseTransformPoint(c[0]), b = screen.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        static IEnumerable<(float aspect, bool left, float size)> Screens() =>
            from aspect in new[] { 4f / 3f, 16f / 9f, 19.5f / 9f, 21f / 9f }
            from left in new[] { false, true }
            from size in new[] { 0.8f, 1f, 1.3f }
            select (aspect, left, size);

        [Test]
        public void NothingOfTheOldPlainScreenIsLeft()
        {
            Assert.AreEqual(0, prefab.GetComponentsInChildren<Text>(true).Length, "old text parts");
        }

        [Test]
        public void EveryPartIsThere()
        {
            // parts that are found or filled while playing, or that this place has no use for
            var may = new HashSet<string> { "TouchSurface.m_Material", "TrailMapGraphic.m_Material", "NoiseMeterView.noise", "SettingLabel.note",
                                            "GunRackView.coinsPlus" };
            var wrong = new List<string>();
            foreach (var m in prefab.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!m) { wrong.Add("a script is missing"); continue; }
                bool own = (m.GetType().Namespace ?? "").StartsWith("Game");
                var p = new SerializedObject(m).GetIterator();
                while (p.NextVisible(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script" || p.objectReferenceValue) continue;
                    if (p.objectReferenceInstanceIDValue == 0 && (!own || may.Contains(m.GetType().Name + "." + p.name) || p.propertyPath.EndsWith("].fresh"))) continue;
                    wrong.Add($"{m.GetType().Name}.{p.propertyPath} on {m.name}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void ControlsKeepClearOfEachOther()
        {
            var wrong = new List<string>();
            foreach (var (aspect, left, size) in Screens())
            {
                var safe = Controls(aspect, left, size);
                var screen = (RectTransform)safe.parent;
                var parts = round.Concat(square).Select(n => (name: n, disc: round.Contains(n), area: Area(screen, (RectTransform)safe.Find(n)))).ToArray();
                string where = $" at {aspect:0.00}{(left ? ", left-handed" : "")}, size {size}";
                foreach (var p in parts)
                    if (p.area.xMin < screen.rect.xMin - 1f || p.area.xMax > screen.rect.xMax + 1f || p.area.yMin < screen.rect.yMin - 1f || p.area.yMax > screen.rect.yMax + 1f)
                        wrong.Add(p.name + " leaves the screen" + where);
                for (int i = 0; i < parts.Length; i++)
                    for (int j = i + 1; j < parts.Length; j++)
                    {
                        float gap = Gap(parts[i].area, parts[i].disc, parts[j].area, parts[j].disc);
                        if (gap < 0f) wrong.Add($"{parts[i].name} and {parts[j].name} by {-gap:0}{where}");
                    }
                Object.DestroyImmediate(screen.gameObject);
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        static float Gap(Rect a, bool aDisc, Rect b, bool bDisc)
        {
            float ra = aDisc ? a.width * 0.5f : 0f, rb = bDisc ? b.width * 0.5f : 0f;
            Vector2 half = (aDisc ? Vector2.zero : a.size * 0.5f) + (bDisc ? Vector2.zero : b.size * 0.5f);
            Vector2 apart = a.center - b.center;
            float x = Mathf.Abs(apart.x) - half.x, y = Mathf.Abs(apart.y) - half.y;
            float d = x > 0f && y > 0f ? new Vector2(x, y).magnitude : Mathf.Max(x, y);
            return d - ra - rb;
        }

        [Test]
        public void EveryControlIsLargeEnoughForAFinger()
        {
            var safe = Controls(16f / 9f, false, 1f);
            var screen = (RectTransform)safe.parent;
            foreach (var name in new[] { "MoveStick", "FireButton", "ScopeButton", "CrouchButton", "ReloadButton", "BreathButton", "HunterSense", "Dog", "PredatorCall",
                                         "WindChecker", "MapButton", "PauseButton", "Inspect" })
            {
                float widest = 0f;
                foreach (var g in safe.Find(name).GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget))
                {
                    var r = Area(screen, g.rectTransform);
                    var pad = g.raycastPadding;   // less than none: it takes touches beyond its picture
                    widest = Mathf.Max(widest, Mathf.Min(r.width - pad.x - pad.z, r.height - pad.y - pad.w));
                }
                Assert.GreaterOrEqual(widest, name == "Inspect" ? 99f : 123f, name);
            }
        }

        [Test]
        public void PicturesComeFromTheHuntsSheet()
        {
            Assert.AreEqual(SpritePackerMode.SpriteAtlasV2, EditorSettings.spritePackerMode, "sheets are packed only in this mode");
            var sheet = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(UiAtlas.HuntPath);
            Assert.IsNotNull(sheet, UiAtlas.HuntPath);
            var outside = new SortedSet<string>();
            foreach (var image in prefab.GetComponentsInChildren<Image>(true))
            {
                if (!image.sprite) continue;
                string path = AssetDatabase.GetAssetPath(image.sprite), name = Path.GetFileNameWithoutExtension(path);
                if (!path.StartsWith(UiKitSprites.SpriteDir) && !path.StartsWith(UiKitSprites.IconDir)) continue;
                if (name == "S_ScopeQuarter" || name == "S_Vignette" || name.EndsWith("Rifle")) continue;   // shown large and alone
                if (!sheet.CanBindTo(image.sprite)) outside.Add(name);
            }
            Assert.IsEmpty(outside, "add these to UiAtlas.huntIcons: " + string.Join(", ", outside));
        }

        [Test]
        public void EveryBriefingFitsItsCard()
        {
            var hud = Copy();
            var card = hud.transform.Find("HuntFlow/Briefing/Card");
            for (var t = card; t; t = t.parent) t.gameObject.SetActive(true);
            var body = card.Find("Body").GetComponent<TMP_Text>();
            var title = card.parent.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Title");
            var catalog = AssetDatabase.LoadAssetAtPath<HuntCatalog>("Assets/_Game/Data/Hunts/HuntCatalog_Story.asset");
            Assert.GreaterOrEqual(catalog.story.Length, 10);
            foreach (var e in catalog.story)
            {
                Fits(body, e.hunt.briefing, 26f, e.hunt.huntId + " briefing");
                Fits(title, e.hunt.title, 34f, e.hunt.huntId + " title");
            }
        }

        [Test]
        public void EveryResultFitsItsCard()
        {
            var hud = Copy();
            var card = hud.transform.Find("HuntFlow/Result/Card");
            for (var t = card; t; t = t.parent) t.gameObject.SetActive(true);
            var body = card.Find("Body").GetComponent<TMP_Text>();
            var catalog = AssetDatabase.LoadAssetAtPath<HuntCatalog>("Assets/_Game/Data/Hunts/HuntCatalog_Story.asset");
            foreach (var h in catalog.story.Select(e => e.hunt))
                foreach (var words in new[] { h.cleanKillText, h.killText, h.escapedText, h.setResultText, h.heldText, h.overrunText })
                    Fits(body, words, 24f, h.huntId + " result");
            var level = card.Find("Level").GetComponent<TMP_Text>();
            Fits(level, "Daily hunt won: +3 gems, streak day 6 of 7\n+250 hunter XP   ·   Hunter level 4!\nNext: Quiet boots (workshop) at hunter level 5\n" +
                        "Daily mission done: Make a clean kill\nHunter pass: +60", 24f, "the most a result says below the pay");
        }

        static void Fits(TMP_Text t, string words, float least, string what)
        {
            t.text = words;
            t.ForceMeshUpdate(true, true);
            Assert.IsFalse(t.isTextOverflowing, $"{what} is cut: {words}");
            Assert.GreaterOrEqual(t.fontSize, least, $"{what} has small letters: {words}");
        }

        [Test]
        public void TheScenesUseTheFogThatDrawsClean()
        {
            // linear fog leaves white specks on some graphics chips, and a build keeps only the kinds its scenes were saved with
            foreach (var scene in new[] { "Farm/Farm.unity", "Graybox/R01_Meadow_Graybox.unity" })
            {
                var line = File.ReadLines("Assets/_Game/Scenes/" + scene).Take(40).First(l => l.Contains("m_FogMode"));
                Assert.AreEqual("m_FogMode: 3", line.Trim(), scene);
            }
        }
    }
}
