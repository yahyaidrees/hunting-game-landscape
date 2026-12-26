using System.IO;
using System.Text;
using Game.Cloud;
using Game.Core.Consent;
using Game.Core.Settings;
using Game.Editor.UiKit;
using Game.UI;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Settings on the farm (Phase 2 plan, M5): the panel behind the gear, with the pages Sound, Graphics, Controls,
    /// Account (M6) and Privacy, and the assets that hold the privacy policy's address and the cloud save's values.
    /// </summary>
    public static partial class FarmSceneBuilder
    {
        const string PrivacyConfigPath = "Assets/_Game/Data/Settings/Resources/" + PrivacyConfig.ResourceName + ".asset";
        const string CloudConfigPath = "Assets/_Game/Data/Settings/Resources/" + CloudConfig.ResourceName + ".asset";

        /// <summary>Creates the cloud save's values once (what is typed into the asset is kept).</summary>
        static void EnsureCloudConfig(StringBuilder log)
        {
            var config = AssetDatabase.LoadAssetAtPath<CloudConfig>(CloudConfigPath);
            if (!config)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CloudConfigPath));
                AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(config = ScriptableObject.CreateInstance<CloudConfig>(), CloudConfigPath);
                AssetDatabase.SaveAssets();
                log.Append("cloud config created; ");
            }
            if (!config.HasId) log.Append("NOTE: no Play Games number yet, builds have no cloud save; ");
        }

        /// <summary>Creates the Privacy page's values once (the address typed into the asset is kept).</summary>
        static void EnsurePrivacyConfig(StringBuilder log)
        {
            var config = AssetDatabase.LoadAssetAtPath<PrivacyConfig>(PrivacyConfigPath);
            if (!config)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PrivacyConfigPath));
                AssetDatabase.Refresh();
                AssetDatabase.CreateAsset(config = ScriptableObject.CreateInstance<PrivacyConfig>(), PrivacyConfigPath);
                AssetDatabase.SaveAssets();
                log.Append("privacy config created; ");
            }
            if (!PrivacyConfig.IsWebAddress(config.policyUrl)) log.Append("NOTE: no privacy policy address yet, Settings shows no link to it; ");
        }

        /// <summary>A row of tabs along the top of a panel's body, with an empty page under each (the first one shown).
        /// <paramref name="foot"/> is left free under the pages.</summary>
        internal static (Button[] buttons, RectTransform[] pages) Tabs(Transform body, float width, float foot, params (string name, string icon)[] tabs)
        {
            const float height = 92f, gap = 12f;
            float w = (width - gap * (tabs.Length - 1)) / tabs.Length;
            var buttons = new Button[tabs.Length];
            var pages = new RectTransform[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                var b = Kit.Button(body, "Tab" + tabs[i].name, tabs[i].name, 'S', UiPalette.Leather, Parchment, Kit.Style.Plain, tabs[i].icon);
                var r = (RectTransform)b.transform;
                Kit.Place(r, new Vector2(0f, 1f), new Vector2(i * (w + gap), 6f), new Vector2(w, height), new Vector2(0f, 1f));
                Kit.Place((RectTransform)r.Find("Icon"), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(68f, 68f), new Vector2(0f, 0.5f));
                var l = Child<TMP_Text>(r, "Label");
                l.fontSize = 40f;
                Kit.Stretch(l.rectTransform, 96f, 6f, 34f, 6f);
                FitOneLine(l, 24f);
                buttons[i] = b;
                pages[i] = Kit.Rect("Page" + tabs[i].name, body);
                Kit.Stretch(pages[i], 0f, foot, 0f, height + 26f);
                pages[i].gameObject.SetActive(i == 0);
            }
            return (buttons, pages);
        }

        // ---------- the rows ----------

        internal const float SettingsWidth = 1624f, SettingRowHeight = 96f;
        const float PrivacyRowHeight = 110f, WideControl = 800f, ButtonControl = 230f;
        /// <summary>Small print on parchment: a mixed colour, because see-through ink comes out much paler.</summary>
        internal static Color SoftInk => Color.Lerp(Ink, UiPalette.Parchment, 0.22f);

        struct SettingRowRefs { public RectTransform row, control; public TMP_Text title, note; }

        /// <summary>A row across the page: the name on the left with a small line under it, room for the control on the right.</summary>
        static SettingRowRefs SettingRow(RectTransform page, string name, float height, float controlWidth, bool hasNote)
        {
            var r = Kit.Rect(name, page);
            r.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            Kit.Image(r, null, new Color(Ink.r, Ink.g, Ink.b, 0.07f)).preserveAspect = false;
            float textWidth = SettingsWidth - 28f - controlWidth - 60f;
            var title = Kit.TextChild(r, "Title", name, Kit.Font.BodyBold, 34f, Ink, hasNote ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.MidlineLeft);
            title.rectTransform.anchorMin = new Vector2(0f, hasNote ? 0.5f : 0f);
            title.rectTransform.anchorMax = new Vector2(0f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 0.5f);
            title.rectTransform.offsetMin = new Vector2(28f, 0f);
            title.rectTransform.offsetMax = new Vector2(28f + textWidth, 0f);
            FitOneLine(title, 22f);
            TMP_Text note = null;
            if (hasNote)
            {
                note = Kit.TextChild(r, "Note", "", Kit.Font.Body, 26f, SoftInk, TextAlignmentOptions.TopLeft);
                note.rectTransform.anchorMin = Vector2.zero;
                note.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                note.rectTransform.pivot = new Vector2(0f, 0.5f);
                note.rectTransform.offsetMin = new Vector2(28f, 4f);
                note.rectTransform.offsetMax = new Vector2(28f + textWidth, -2f);
                FitOneLine(note, 18f);
            }
            var control = Kit.Rect("Control", r);
            control.anchorMin = new Vector2(1f, 0f); control.anchorMax = Vector2.one; control.pivot = new Vector2(1f, 0.5f);
            control.offsetMin = new Vector2(-16f - controlWidth, 6f); control.offsetMax = new Vector2(-16f, -6f);
            return new SettingRowRefs { row = r, control = control, title = title, note = note };
        }

        static void SetKey(Component c, SettingKey key)
        {
            var so = new SerializedObject(c);
            so.FindProperty("key").enumValueIndex = (int)key;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static SettingRowRefs OptionRow(RectTransform page, SettingKey key, float height, float controlWidth)
        {
            var r = SettingRow(page, key.ToString(), height, controlWidth, UiStrings.SettingNote(key) != "");
            var label = r.row.gameObject.AddComponent<SettingLabel>();
            Kit.SetRefs(label, ("title", r.title), ("note", r.note));
            SetKey(label, key);
            return r;
        }

        internal static void SliderOption(RectTransform page, SettingKey key)
        {
            var r = OptionRow(page, key, SettingRowHeight, WideControl);
            // the whole height of the row takes the thumb, not just the thin bar
            var area = Kit.Stretch(Kit.Rect("Slider", r.control), 0f, 0f, 130f, 0f);
            Kit.Image(area, null, Color.clear, Image.Type.Simple, true).preserveAspect = false;
            RectTransform Line(string name, Transform parent, float height, float side)
            {
                var l = Kit.Rect(name, parent);
                l.anchorMin = new Vector2(0f, 0.5f); l.anchorMax = new Vector2(1f, 0.5f);
                l.sizeDelta = new Vector2(-2f * side, height);
                return l;
            }
            Kit.Image(Line("Back", area, 28f, 0f), Kit.Sprite("S_BarBack"), Color.white, Image.Type.Sliced);
            var fill = Kit.Rect("Fill", Line("FillArea", area, 22f, 3f));
            fill.sizeDelta = Vector2.zero;
            Kit.Image(fill, Kit.Sprite("S_BarFill"), UiPalette.Forest, Image.Type.Sliced);
            var handle = Kit.Rect("Handle", Line("HandleArea", area, 64f, 32f));
            handle.sizeDelta = new Vector2(64f, 0f);
            var knob = Kit.Image(handle, Kit.Sprite("S_Circle"), UiPalette.Amber);
            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            var value = Kit.TextChild(r.control, "Value", "100%", Kit.Font.BodyBold, 34f, Ink, TextAlignmentOptions.MidlineRight);
            value.rectTransform.anchorMin = new Vector2(1f, 0f); value.rectTransform.anchorMax = Vector2.one; value.rectTransform.pivot = new Vector2(1f, 0.5f);
            value.rectTransform.offsetMin = new Vector2(-114f, 0f); value.rectTransform.offsetMax = new Vector2(-10f, 0f);
            FitOneLine(value, 22f);
            var comp = r.row.gameObject.AddComponent<SettingSliderRow>();
            Kit.SetRefs(comp, ("slider", slider), ("valueText", value));
            SetKey(comp, key);
        }

        static void SetColors(Component c, params (string field, Color color)[] colors)
        {
            var so = new SerializedObject(c);
            foreach (var (field, color) in colors) so.FindProperty(field).colorValue = color;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static GameObject ToggleOption(RectTransform page, SettingKey key, float height)
        {
            var r = OptionRow(page, key, height, ButtonControl);
            var (button, label) = RowButton(r.control, "Off");
            var comp = r.row.gameObject.AddComponent<SettingToggleRow>();
            Kit.SetRefs(comp, ("button", button), ("stateText", label), ("background", button.image));
            SetColors(comp, ("onColor", UiPalette.TintFor(UiPalette.Amber)), ("offColor", UiPalette.TintFor(UiPalette.Leather)), ("onText", Ink), ("offText", Parchment));
            SetKey(comp, key);
            return r.row.gameObject;
        }

        /// <summary>The leather button that fills a row's control.</summary>
        static (Button button, TMP_Text label) RowButton(RectTransform control, string text)
        {
            var b = Kit.Button(control, "Button", text, 'S', UiPalette.Leather, Parchment);
            Kit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ButtonControl, 84f), new Vector2(0.5f, 0.5f));
            var label = Child<TMP_Text>(b.transform, "Label");
            FitOneLine(label, 20f);
            return (b, label);
        }

        internal static void ChoiceOption(RectTransform page, SettingKey key, params int[] values)
        {
            var r = OptionRow(page, key, SettingRowHeight, WideControl);
            const float gap = 12f;
            float w = (WideControl - gap * (values.Length - 1)) / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                var b = Kit.Button(r.control, "Option" + i, "", 'S', UiPalette.Leather, Parchment);
                Kit.Place((RectTransform)b.transform, new Vector2(0f, 0.5f), new Vector2(i * (w + gap), 0f), new Vector2(w, 84f), new Vector2(0f, 0.5f));
                var label = Child<TMP_Text>(b.transform, "Label");
                label.font = Kit.FontAsset(Kit.Font.BodyBold);   // the titles' font has old-style figures
                FitOneLine(label, 18f);
                var o = b.gameObject.AddComponent<SettingChoiceOption>();
                Kit.SetRefs(o, ("label", label));
                var so = new SerializedObject(o);
                so.FindProperty("value").intValue = values[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var comp = r.row.gameObject.AddComponent<SettingChoiceRow>();
            SetColors(comp, ("chosenColor", UiPalette.TintFor(UiPalette.Amber)), ("otherColor", UiPalette.TintFor(UiPalette.Leather)), ("chosenText", Ink), ("otherText", Parchment));
            SetKey(comp, key);
        }

        static (SettingRowRefs row, Button button, TMP_Text label) ButtonRow(RectTransform page, string name, float height)
        {
            var r = SettingRow(page, name, height, ButtonControl, true);
            var (button, label) = RowButton(r.control, name);
            return (r, button, label);
        }

        /// <summary>A few lines at the top of a page, over its rows.</summary>
        static TMP_Text PageIntro(RectTransform page)
        {
            var intro = Kit.TextChild(page, "Intro", "", Kit.Font.Body, 30f, Ink, TextAlignmentOptions.MidlineLeft);
            intro.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;
            intro.margin = new Vector4(28f, 0f, 28f, 0f);
            intro.enableAutoSizing = true; intro.fontSizeMin = 22f; intro.fontSizeMax = 30f;
            return intro;
        }

        // ---------- the Account page (M6) ----------

        const float AccountRowHeight = 200f;

        static void AccountPageUi(RectTransform page)
        {
            var intro = PageIntro(page);
            var (row, button, label) = ButtonRow(page, "Cloud", AccountRowHeight);
            // under the name: who is signed in, and how the farm is doing there
            row.title.rectTransform.anchorMin = new Vector2(0f, 0.68f);
            row.note.rectTransform.anchorMax = new Vector2(0f, 0.68f);
            row.note.textWrappingMode = TextWrappingModes.Normal;
            row.note.fontSizeMin = 22f; row.note.fontSizeMax = 30f;
            var (off, offButton, offLabel) = ButtonRow(page, "TurnOff", PrivacyRowHeight);
            Kit.SetRefs(page.gameObject.AddComponent<AccountPage>(), ("intro", intro),
                ("title", row.title), ("note", row.note), ("label", label), ("button", button),
                ("off", off.row.gameObject), ("offTitle", off.title), ("offNote", off.note), ("offLabel", offLabel), ("offButton", offButton));
        }

        // ---------- the panel ----------

        static SettingsPanel SettingsPanelUi(RectTransform root)
        {
            var p = Instance("Kit_Panel", root, "SettingsPanel");
            Kit.Stretch(p);
            var card = (RectTransform)p.Find("Card");
            card.sizeDelta = new Vector2(1720f, 900f);
            var body = card.Find("Body");
            var kinds = new[] { SettingsTab.Sound, SettingsTab.Graphics, SettingsTab.Controls, SettingsTab.Account, SettingsTab.Privacy };
            var (buttons, pages) = Tabs(body, SettingsWidth, 0f, ("Sound", "Sound"), ("Graphics", "Picture"), ("Controls", "Controls"), ("Account", "Cloud"), ("Privacy", "Privacy"));
            foreach (var page in pages)
            {
                var v = page.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 8f;
                v.childControlWidth = v.childControlHeight = v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;
            }

            SliderOption(pages[0], SettingKey.MusicVolume);
            SliderOption(pages[0], SettingKey.SoundVolume);
            SliderOption(pages[0], SettingKey.VoiceVolume);
            ToggleOption(pages[0], SettingKey.Notifications, SettingRowHeight);

            ChoiceOption(pages[1], SettingKey.QualityTier, GameSettings.AutoTier, (int)QualityTier.Low, (int)QualityTier.Medium, (int)QualityTier.High);
            ChoiceOption(pages[1], SettingKey.FrameRate, 0, 30, 45, 60);
            ToggleOption(pages[1], SettingKey.Blood, SettingRowHeight);
            var info = Kit.TextChild(pages[1], "Info", "", Kit.Font.Body, 26f, SoftInk, TextAlignmentOptions.Midline);
            info.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            FitOneLine(info, 18f);
            Kit.SetRefs(info.gameObject.AddComponent<SettingsInfoView>(), ("text", info));

            SliderOption(pages[2], SettingKey.LookSensitivity);
            SliderOption(pages[2], SettingKey.ScopeSensitivity);
            SliderOption(pages[2], SettingKey.ButtonScale);
            ToggleOption(pages[2], SettingKey.InvertLook, SettingRowHeight);
            ToggleOption(pages[2], SettingKey.LeftHanded, SettingRowHeight);
            var foot = Kit.Rect("Foot", pages[2]);
            foot.gameObject.AddComponent<LayoutElement>().preferredHeight = 90f;
            var reset = Kit.Button(foot, "Reset", "Reset controls", 'S', UiPalette.Leather, Parchment);
            Kit.Place((RectTransform)reset.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 80f), new Vector2(0.5f, 0.5f));
            var resetLabel = Child<TMP_Text>(reset.transform, "Label");
            FitOneLine(resetLabel, 20f);

            AccountPageUi(pages[3]);

            var intro = PageIntro(pages[4]);
            ToggleOption(pages[4], SettingKey.Statistics, PrivacyRowHeight);
            var personal = ToggleOption(pages[4], SettingKey.PersonalAds, PrivacyRowHeight);
            var choices = ButtonRow(pages[4], "AdChoices", PrivacyRowHeight);
            var policy = ButtonRow(pages[4], "Policy", PrivacyRowHeight);
            var support = ButtonRow(pages[4], "Support", PrivacyRowHeight);
            // the number takes a line of its own above what it is for
            support.row.note.textWrappingMode = TextWrappingModes.Normal;
            support.row.note.enableAutoSizing = false;
            support.row.note.fontSize = 24f;
            support.row.row.GetComponent<LayoutElement>().preferredHeight = 124f;
            support.row.title.rectTransform.anchorMin = new Vector2(0f, 0.6f);
            support.row.note.rectTransform.anchorMax = new Vector2(0f, 0.6f);

            var comp = p.gameObject.AddComponent<SettingsPanel>();
            Kit.SetRefs(comp, ("panel", p.GetComponent<KitPanel>()), ("title", Child<TMP_Text>(card, "Header/Title")),
                ("reset", reset), ("resetLabel", resetLabel), ("intro", intro), ("personalAds", personal),
                ("adChoices", choices.row.row.gameObject), ("adChoicesTitle", choices.row.title), ("adChoicesNote", choices.row.note),
                ("adChoicesLabel", choices.label), ("adChoicesButton", choices.button),
                ("policy", policy.row.row.gameObject), ("policyTitle", policy.row.title), ("policyNote", policy.row.note),
                ("policyLabel", policy.label), ("policyButton", policy.button),
                ("support", support.row.row.gameObject), ("supportTitle", support.row.title), ("supportNote", support.row.note),
                ("supportLabel", support.label), ("supportButton", support.button));
            var so = new SerializedObject(comp);
            var list = so.FindProperty("pages");
            list.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("tab").enumValueIndex = (int)kinds[i];
                e.FindPropertyRelative("button").objectReferenceValue = buttons[i];
                e.FindPropertyRelative("back").objectReferenceValue = buttons[i].image;
                e.FindPropertyRelative("label").objectReferenceValue = Child<TMP_Text>(buttons[i].transform, "Label");
                e.FindPropertyRelative("root").objectReferenceValue = pages[i].gameObject;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            p.gameObject.SetActive(false);
            return comp;
        }
    }
}
