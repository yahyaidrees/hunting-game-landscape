using Game.Core.Settings;
using Game.Editor.UiKit;
using Game.Hunt;
using Game.UI;
using Game.UI.Farm;
using Game.UI.Kit;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>The pause menu: the farm's settings pages that matter in a hunt, with the ways out under them.</summary>
    internal static partial class HuntHudBuilder
    {
        static void PauseMenu(RectTransform root, Button pause, Button gear)
        {
            var holder = Kit.Stretch(Kit.Rect("PauseMenu", root));
            var screen = Kit.Stretch(FarmSceneBuilder.Instance("Kit_Panel", holder, "Screen"));
            var card = (RectTransform)screen.Find("Card");
            card.sizeDelta = new Vector2(1720f, 980f);
            var body = card.Find("Body");
            const float foot = 142f, high = 108f;
            var kinds = new[] { SettingsTab.Sound, SettingsTab.Graphics, SettingsTab.Controls };
            var (buttons, pages) = FarmSceneBuilder.Tabs(body, FarmSceneBuilder.SettingsWidth, foot, ("Sound", "Sound"), ("Graphics", "Picture"), ("Controls", "Controls"));
            foreach (var page in pages)
            {
                var v = page.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 8f;
                v.childControlWidth = v.childControlHeight = v.childForceExpandWidth = true;   // rows give a little when a page is full
                v.childForceExpandHeight = false;
            }
            FarmSceneBuilder.SliderOption(pages[0], SettingKey.MusicVolume);
            FarmSceneBuilder.SliderOption(pages[0], SettingKey.SoundVolume);
            FarmSceneBuilder.SliderOption(pages[0], SettingKey.VoiceVolume);
            FarmSceneBuilder.ToggleOption(pages[0], SettingKey.Notifications, FarmSceneBuilder.SettingRowHeight);

            FarmSceneBuilder.ChoiceOption(pages[1], SettingKey.QualityTier, GameSettings.AutoTier, (int)QualityTier.Low, (int)QualityTier.Medium, (int)QualityTier.High);
            FarmSceneBuilder.ChoiceOption(pages[1], SettingKey.FrameRate, 0, 30, 45, 60);
            FarmSceneBuilder.ToggleOption(pages[1], SettingKey.Blood, FarmSceneBuilder.SettingRowHeight);
            var info = Kit.TextChild(pages[1], "Info", "", Kit.Font.Body, 26f, FarmSceneBuilder.SoftInk, TextAlignmentOptions.Midline);
            info.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            FarmSceneBuilder.FitOneLine(info, 18f);
            Kit.SetRefs(info.gameObject.AddComponent<SettingsInfoView>(), ("text", info));

            FarmSceneBuilder.SliderOption(pages[2], SettingKey.LookSensitivity);
            FarmSceneBuilder.SliderOption(pages[2], SettingKey.ScopeSensitivity);
            FarmSceneBuilder.SliderOption(pages[2], SettingKey.ButtonScale);
            FarmSceneBuilder.ToggleOption(pages[2], SettingKey.InvertLook, FarmSceneBuilder.SettingRowHeight);
            FarmSceneBuilder.ToggleOption(pages[2], SettingKey.LeftHanded, FarmSceneBuilder.SettingRowHeight);
            var last = Kit.Rect("Reset", pages[2]);
            var room = last.gameObject.AddComponent<LayoutElement>();
            room.minHeight = 84f; room.preferredHeight = 88f;
            var reset = Kit.Button(last, "ResetControlsButton", UiStrings.SettingsResetControls.english, 'S', UiPalette.Leather, Parchment);
            Kit.Place((RectTransform)reset.transform, Middle, Vector2.zero, new Vector2(400f, 80f), Middle);
            FarmSceneBuilder.FitOneLine(LabelOf(reset), 20f);

            // the ways out, in a row under the pages: back to the hunt on the right, where the thumb is
            Button Out(string name, Str words, float x, float wide, bool main)
            {
                var b = main ? Kit.Button(body, name, words.english, 'M', UiPalette.Amber, Ink) : Kit.Button(body, name, words.english, 'M', UiPalette.Leather, Parchment, Kit.Style.Outlined);
                Kit.Place((RectTransform)b.transform, BottomLeft, new Vector2(x, 0f), new Vector2(wide, high), BottomLeft);
                FarmSceneBuilder.FitOneLine(LabelOf(b), 24f);
                return b;
            }
            const float gap = 24f, third = (FarmSceneBuilder.SettingsWidth - 2f * gap) / 3f;
            var restart = Out("RestartButton", UiStrings.PauseRestart, 0f, third, false);
            var leave = Out("LeaveButton", UiStrings.PauseLeave, third + gap, third, false);
            var done = Out("DoneButton", UiStrings.PauseResume, 2f * (third + gap), third, true);

            var view = holder.gameObject.AddComponent<PauseMenuView>();
            Kit.SetRefs(view, ("panel", screen.GetComponent<KitPanel>()), ("pauseButton", pause), ("title", FarmSceneBuilder.Child<TMP_Text>(card, "Header/Title")),
                ("resetControlsButton", reset), ("resetLabel", LabelOf(reset)), ("doneButton", done), ("doneLabel", LabelOf(done)),
                ("restartButton", restart), ("restartLabel", LabelOf(restart)), ("leaveButton", leave), ("leaveLabel", LabelOf(leave)),
                ("catalog", AssetDatabase.LoadAssetAtPath<HuntCatalog>(CatalogPath)));
            var so = new SerializedObject(view);
            SetArray(so.FindProperty("extraOpeners"), gear);
            var list = so.FindProperty("pages");
            list.arraySize = kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("tab").enumValueIndex = (int)kinds[i];
                e.FindPropertyRelative("button").objectReferenceValue = buttons[i];
                e.FindPropertyRelative("back").objectReferenceValue = buttons[i].image;
                e.FindPropertyRelative("label").objectReferenceValue = LabelOf(buttons[i]);
                e.FindPropertyRelative("root").objectReferenceValue = pages[i].gameObject;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            screen.gameObject.SetActive(false);
        }
    }
}
