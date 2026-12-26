using System;
using System.IO;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Editor.UiKit
{
    /// <summary>
    /// The field-journal UI kit for editor builders (plan section 12): its sprites, fonts and font styles, and
    /// factory methods that make each part the same way every time. Screen builders assemble screens from the
    /// kit's prefabs (Prefabs/UI/Kit), which are made with these methods.
    /// </summary>
    public static class Kit
    {
        public const string FontDir = "Assets/_Game/Art/UI/Fonts";
        public const string PrefabDir = "Assets/_Game/Prefabs/UI/Kit";

        public enum Font { Title, TitleSemi, Body, BodyBold }
        public enum Style { Plain, Outlined }

        static readonly string[] fontFiles = { "ZillaSlab-Bold", "ZillaSlab-SemiBold", "Lato-Regular", "Lato-Bold" };

        // ---------- assets ----------

        public static Sprite Sprite(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{UiKitSprites.SpriteDir}/{name}.png") ?? throw new Exception("kit sprite missing: " + name);

        public static Sprite Icon(string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{UiKitSprites.IconDir}/I_{name}.png") ?? throw new Exception("kit icon missing: " + name);

        public static TMP_FontAsset FontAsset(Font f) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/{fontFiles[(int)f]} SDF.asset");

        public static Material OutlinedMaterial(Font f) => AssetDatabase.LoadAssetAtPath<Material>($"{FontDir}/{fontFiles[(int)f]} SDF - Outlined.mat");

        /// <summary>
        /// Makes the TextMesh Pro font assets (dynamic SDF, mobile shader) and an "Outlined" style for text on wood,
        /// leather and the 3D world (ink outline and a soft drop shadow). Existing assets are kept.
        /// </summary>
        public static string EnsureFonts()
        {
            var made = 0;
            var menu = Type.GetType("TMPro.TMP_FontAsset_CreationMenu, Unity.TextMeshPro.Editor");
            var create = menu?.GetMethod("CreateFontAssetFromSelectedObject", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (create == null) throw new Exception("TextMesh Pro's font asset creator was not found");
            var mobile = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (!mobile) throw new Exception("TextMesh Pro shaders missing: import TMP Essential Resources first");

            foreach (var file in fontFiles)
            {
                string assetPath = $"{FontDir}/{file} SDF.asset";
                var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                if (!fa)
                {
                    var ttf = AssetDatabase.LoadAssetAtPath<UnityEngine.Font>($"{FontDir}/{file}.ttf");
                    create.Invoke(null, new object[] { ttf, GlyphRenderMode.SDFAA });
                    fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
                    if (!fa) throw new Exception("font asset not created: " + assetPath);
                    made++;
                }
                fa.isMultiAtlasTexturesEnabled = true;
                if (fa.material.shader != mobile) { fa.material.shader = mobile; EditorUtility.SetDirty(fa.material); }
                EditorUtility.SetDirty(fa);

                string matPath = $"{FontDir}/{file} SDF - Outlined.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) { mat = new Material(fa.material) { name = $"{file} SDF - Outlined" }; AssetDatabase.CreateAsset(mat, matPath); }
                mat.shader = mobile;
                mat.SetTexture(ShaderUtilities.ID_MainTex, fa.atlasTexture);
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                mat.SetColor(ShaderUtilities.ID_OutlineColor, UiPalette.Ink);
                mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
                mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.5f));
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.7f);
                mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.25f);
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
                EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
            return $"fonts: {fontFiles.Length} TMP font assets ({made} new), mobile SDF shader, outlined styles";
        }

        // ---------- building blocks ----------

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;   // UI
            if (parent) go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Stretch(RectTransform r, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
            return r;
        }

        public static Image Image(RectTransform r, Sprite sprite, Color color, Image.Type type = UnityEngine.UI.Image.Type.Simple, bool raycast = false)
        {
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite; img.color = color; img.type = type; img.raycastTarget = raycast;
            if (type == UnityEngine.UI.Image.Type.Simple) img.preserveAspect = true;
            return img;
        }

        public static TextMeshProUGUI Text(RectTransform r, string text, Font font, float size, Color color,
                                           TextAlignmentOptions align = TextAlignmentOptions.Left, Style style = Style.Plain)
        {
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = FontAsset(font);
            if (style == Style.Outlined) t.fontSharedMaterial = OutlinedMaterial(font);
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static TextMeshProUGUI TextChild(Transform parent, string name, string text, Font font, float size, Color color,
                                                TextAlignmentOptions align = TextAlignmentOptions.Left, Style style = Style.Plain)
            => Text(Rect(name, parent), text, font, size, color, align, style);

        /// <summary>A stitched leather button: size L (main action, 460x120), M (340x104), S (220x84).</summary>
        public static Button Button(Transform parent, string name, string label, char size, Color leather, Color labelColor,
                                    Style labelStyle = Style.Plain, string icon = null)
        {
            var (sprite, w, h, fs) = size switch
            {
                'L' => ("S_Btn_L", 460f, 120f, 52f),
                'S' => ("S_Btn_S", 220f, 84f, 34f),
                _ => ("S_Btn_M", 340f, 104f, 42f),
            };
            var r = Rect(name, parent);
            r.sizeDelta = new Vector2(w, h);
            var img = Image(r, Sprite(sprite), UiPalette.TintFor(leather), UnityEngine.UI.Image.Type.Sliced, true);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.disabledColor = new Color(0.62f, 0.62f, 0.62f, 0.8f);
            b.colors = colors;
            r.gameObject.AddComponent<KitButton>();
            float left = 0f;
            if (icon != null)
            {
                float s = h * 0.62f;
                Place(Rect("Icon", r), new Vector2(0f, 0.5f), new Vector2(h * 0.32f, 0f), new Vector2(s, s), new Vector2(0f, 0.5f));
                Image((RectTransform)r.Find("Icon"), Icon(icon), Color.white);
                left = h * 0.32f + s;
            }
            var t = TextChild(r, "Label", label, size == 'L' ? Font.Title : Font.TitleSemi, fs, labelColor, TextAlignmentOptions.Center, labelStyle);
            Stretch(t.rectTransform, left + 16f, 6f, 16f, 6f);
            return b;
        }

        /// <summary>A round leather button with an icon (settings, close).</summary>
        public static Button RoundButton(Transform parent, string name, Sprite icon, Color leather, Color iconColor, float size = 120f, float iconScale = 0.6f)
        {
            var r = Rect(name, parent);
            r.sizeDelta = new Vector2(size, size);
            var img = Image(r, Sprite("S_Btn_Round"), UiPalette.TintFor(leather), UnityEngine.UI.Image.Type.Simple, true);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            r.gameObject.AddComponent<KitButton>();
            var ic = Rect("Icon", r);
            Place(ic, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * iconScale, size * iconScale), new Vector2(0.5f, 0.5f));
            Image(ic, icon, iconColor);
            return b;
        }

        /// <summary>A sheet in the middle of the screen: drop shadow, parchment, wooden header with the title.</summary>
        public static RectTransform Sheet(Transform parent, string name, Vector2 size, out TextMeshProUGUI title)
        {
            var middle = new Vector2(0.5f, 0.5f);
            var card = Place(Rect(name, parent), middle, Vector2.zero, size, middle);
            var shadow = Stretch(Rect("Shadow", card), -34f, -46f, -34f, -22f);
            Image(shadow, Sprite("S_Shadow"), Color.white, UnityEngine.UI.Image.Type.Sliced);
            var paper = Stretch(Rect("Paper", card));
            Image(paper, Sprite("S_Panel"), Color.white, UnityEngine.UI.Image.Type.Tiled, true);
            var header = Rect("Header", card);
            header.anchorMin = new Vector2(0f, 1f); header.anchorMax = Vector2.one; header.pivot = new Vector2(0.5f, 1f);
            header.offsetMin = new Vector2(5f, -97f); header.offsetMax = new Vector2(-5f, -5f);
            Image(header, Sprite("S_Header"), Color.white, UnityEngine.UI.Image.Type.Tiled);
            title = TextChild(header, "Title", "Title", Font.Title, 52f, UiPalette.Parchment, TextAlignmentOptions.Center, Style.Outlined);
            Stretch(title.rectTransform, 120f, 4f, 120f, 0f);
            return card;
        }

        /// <summary>A progress bar (dark track, tinted fill); the fill's width is set through its anchorMax.x.</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 size, Color fill, float value)
        {
            var r = Rect(name, parent);
            r.sizeDelta = size;
            Image(r, Sprite("S_BarBack"), Color.white, UnityEngine.UI.Image.Type.Sliced);
            var f = Rect("Fill", r);
            f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            f.offsetMin = new Vector2(3f, 3f); f.offsetMax = new Vector2(-3f, -3f);
            Image(f, Sprite("S_BarFill"), fill, UnityEngine.UI.Image.Type.Sliced);
            return r;
        }

        public static void SetRefs(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"[kit] {target.GetType().Name} has no field '{field}'"); continue; }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static GameObject SavePrefab(GameObject go, string name)
        {
            Directory.CreateDirectory(PrefabDir);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }
    }
}
