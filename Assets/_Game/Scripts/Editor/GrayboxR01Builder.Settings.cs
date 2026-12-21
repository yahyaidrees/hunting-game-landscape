using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Settings;
using Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// Controls and settings (plan sections 12 and 13): the pause button and settings panel of the hunt HUD, the
    /// left-handed layout and button size (HudLayout), and the three graphics tiers with their pipeline assets.
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string SettingsDataDir = Data + "/Settings";
        const string QualityTiersPath = SettingsDataDir + "/QualityTiers.asset";
        const string MobilePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        const string BlobShadowTexPath = DecalTexDir + "/T_BlobShadow.png";
        const string BlobShadowMatPath = GrayboxMatDir + "/M_BlobShadow.mat";

        // Thumb controls that the button size option scales (direct children of the HUD's SafeArea).
        static readonly string[] ThumbControls =
            { "MoveStick", "CrouchButton", "FireButton", "ScopeButton", "ReloadButton", "BreathButton", "Ammo", "HunterSense", "Inspect" };

        // ---------- graphics tiers ----------

        const string MobileRendererPath = "Assets/Settings/Mobile_Renderer.asset";
        const string LowRendererPath = SettingsDataDir + "/Mobile_Renderer_Low.asset";

        // The phone renderer for the Low tier: a copy with the decal feature switched off (Low draws decals as
        // meshes on the ground, GroundDecalMeshes). Copied once; if the phone renderer gains features later, delete
        // this copy and build again so it picks them up.
        static ScriptableRendererData EnsureLowRenderer(StringBuilder log)
        {
            if (!File.Exists(LowRendererPath))
            {
                if (!AssetDatabase.CopyAsset(MobileRendererPath, LowRendererPath)) { log.AppendLine("WARNING: could not copy " + MobileRendererPath); return null; }
                log.AppendLine("created " + LowRendererPath);
            }
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(LowRendererPath);
            if (!data) return null;
            foreach (var f in data.rendererFeatures)
                if (f is DecalRendererFeature && f.isActive) { f.SetActive(false); EditorUtility.SetDirty(f); }
            EditorUtility.SetDirty(data);
            return data;
        }

        // One copy of the phone pipeline asset per tier, re-synced from it on every build, then given the tier's
        // render scale and shadows (plan section 13). Low uses its own renderer (no decal feature).
        static QualityTierSet EnsureQualityTiers(StringBuilder log)
        {
            EnsureFolder(SettingsDataDir);
            var mobile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobilePipelinePath);
            if (!mobile) { log.AppendLine("WARNING: " + MobilePipelinePath + " not found; no graphics tiers"); return null; }

            UniversalRenderPipelineAsset Tier(string name, float renderScale, bool shadows, float distance, int cascades, bool soft, bool hdr, int msaa = 1, ScriptableRendererData renderer = null)
            {
                string path = $"{SettingsDataDir}/URP_{name}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!asset)
                {
                    AssetDatabase.CopyAsset(MobilePipelinePath, path);
                    asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                    log.AppendLine("created " + path);
                }
                else EditorUtility.CopySerialized(mobile, asset);
                if (renderer)
                {
                    var rso = new SerializedObject(asset);
                    var list = rso.FindProperty("m_RendererDataList");
                    list.arraySize = 1;
                    list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
                    rso.FindProperty("m_DefaultRendererIndex").intValue = 0;
                    rso.ApplyModifiedPropertiesWithoutUndo();
                }
                asset.name = "URP_" + name;
                asset.renderScale = renderScale;
                asset.shadowDistance = distance;
                asset.shadowCascadeCount = cascades;
                asset.supportsHDR = hdr;
                asset.msaaSampleCount = msaa;
                var so = new SerializedObject(asset);
                so.FindProperty("m_MainLightShadowsSupported").boolValue = shadows;
                so.FindProperty("m_SoftShadowsSupported").boolValue = soft;
                var split = so.FindProperty("m_Cascade2Split");
                if (split != null) split.floatValue = 0.3f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                return asset;
            }

            var set = EnsureAsset<QualityTierSet>(QualityTiersPath, log);
            // Low: no HDR (measured 2.5 ms a frame on the Galaxy A30s); FXAA off is set on the tier itself
            // Low: no real-time shadows, but done with shadow distance 0, NOT by switching shadow support off: with
            // support off, the Mali-G52 MC2 driver on Android 15 (VGO TEL New 26 Lite) hangs the whole GPU (found
            // 2026-11-26; switching the tier at runtime and starting on Low both froze the phone's display).
            // Distance 0 draws no shadow map either, so the cost and the look are the same. Animals get a blob.
            // render scale 0.6 (owner approved 2026-11-26): on the Galaxy A30s at the 30 cap, 29.1 -> 29.7 fps and the
            // worst 1% 18 -> 20 fps; on its 720p screen 0.7 vs 0.6 is hard to tell apart (the HUD stays full resolution)
            // No MSAA on Low (2026-12-01): 2x measured free standing at the start view on the Galaxy A30s, but walking round
            // the farm (leaf and fur edges on screen) it pushed the graphics chip over the frame (profiler: main thread
            // waiting on present) and the owner felt the lag; off, the lag went. Fence rails are thicker instead.
            // Earlier note: at 0.6 scale with no edge smoothing, fence rails, branches and leaf edges crawled
            // as the view moved. On the Galaxy A30s 2x measured free (29.3-29.5 fps, as without); 4x cost 6-7 ms (28 fps).
            // The foliage shader (SV_Baked) uses alpha to coverage, so cut-out leaf edges are smoothed too.
            // render scale 0.85 (owner chose 2026-12-01 after trying 0.6, 0.7, 0.85 and 1.0 on the A30s; 0.7 still flickered
            // too much for them): with the decal
            // feature off and post-processing off there was room; at the farm view it held 29.2-29.9 fps capped, and far
            // rails, branches and leaf edges flicker much less than at 0.6; 1.0 held 28.6-29.3
            set.low.pipeline = Tier("Low", 0.85f, true, 0f, 1, false, false, 1, EnsureLowRenderer(log));
            set.medium.pipeline = Tier("Medium", 0.85f, true, 25f, 1, false, true);
            set.high.pipeline = Tier("High", 1f, true, 50f, 2, true, true);
            set.low.fxaa = false; set.medium.fxaa = true; set.high.fxaa = true;
            // kill camera on Low: the close-up wolf dipped the Galaxy A30s to 25-28 fps (owner approved 2026-11-27)
            set.low.cinematicRenderScale = 0.45f; set.medium.cinematicRenderScale = 0f; set.high.cinematicRenderScale = 0f;
            // Low without the colour grade (owner approved 2026-11-27): with the farm and livestock in, the Galaxy A30s
            // ran 29.5 fps with a dip every few seconds while post-processing was on, and a locked 30 (scope, close
            // wolf and kill camera too) with it off; render scale 0.45 or no scatter did not fix it. The light is
            // lifted and warmed a little to make up for the grade's exposure and white balance, and the ground, sky
            // and backdrop shaders take back the grade's +20% saturation (EnvNight.cginc, _EnvLowSat).
            set.low.postProcessing = false; set.medium.postProcessing = true; set.high.postProcessing = true;
            set.low.sunScale = 1.1f; set.low.ambientScale = 1.06f; set.low.sunTint = new Color(1f, 0.98f, 0.94f);
            set.medium.sunScale = set.high.sunScale = 1f; set.medium.ambientScale = set.high.ambientScale = 1f;
            set.medium.sunTint = set.high.sunTint = Color.white;
            set.low.extraSaturation = 0.2f; set.medium.extraSaturation = set.high.extraSaturation = 0f;
            // the normal-mapped rifle sparkled pixel by pixel on the A30s at 0.6 scale (owner video 2026-12-01)
            set.low.viewModelGloss = 0.6f; set.medium.viewModelGloss = set.high.viewModelGloss = 1f;
            // Low draws decals as meshes on the ground: its renderer has the decal feature off, which drops the depth
            // pre-pass the screen-space decals need (3 ms a frame at the farm on the Galaxy A30s, measured 2026-12-01)
            set.low.meshDecals = true; set.medium.meshDecals = set.high.meshDecals = false;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            log.AppendLine("graphics tiers: Low 0.85 no real-time shadows, no HDR, no FXAA, no colour grade (light lifted); Medium 0.85 shadows 25 m; High 1.0 soft shadows 50 m in 2 cascades");
            return set;
        }

        static void AddQualityTiers(Transform root, StringBuilder log)
        {
            var set = EnsureQualityTiers(log);
            if (!set) return;
            var go = new GameObject("QualityTiers");
            go.transform.SetParent(root, false);
            SetRefs(go.AddComponent<QualityTierApplier>(), ("tiers", set));
            var decalShader = Shader.Find("Game/GroundDecal");
            if (!decalShader) log.AppendLine("WARNING: shader Game/GroundDecal not found; Low has no decals");
            SetRefs(go.AddComponent<Game.Core.Rendering.GroundDecalMeshes>(), ("shader", decalShader));
            go.AddComponent<AutoTierCalibrator>();   // Auto measures the phone during the first hunt
        }

        // A soft dark oval under an animal for the Low tier, where real-time shadows are off.
        static void AddBlobShadow(Transform animal, Vector2 size, StringBuilder log)
        {
            var mat = EnsureBlobShadowMaterial(log);
            if (!mat) return;
            var go = new GameObject("BlobShadow");
            go.transform.SetParent(animal, false);
            go.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // project straight down
            var projector = go.AddComponent<DecalProjector>();
            projector.material = mat;
            projector.size = new Vector3(size.x, size.y, 1.4f);
            projector.pivot = new Vector3(0f, 0f, 0.7f);
            projector.drawDistance = 80f;
            projector.startAngleFade = 50f; projector.endAngleFade = 80f;
            go.SetActive(false);
            SetRefs(animal.gameObject.AddComponent<QualityTierObject>(), ("target", go));
        }

        static Material EnsureBlobShadowMaterial(StringBuilder log)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(UrpDecalMat);
            if (!source) { log.AppendLine("WARNING: URP Decal.mat not found; no blob shadows"); return null; }
            if (!File.Exists(BlobShadowTexPath))
            {
                const int N = 128;
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a) * 0.55f;   // soft all the way to the middle, never black
                    px[y * N + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                File.WriteAllBytes(BlobShadowTexPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(BlobShadowTexPath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(BlobShadowTexPath);
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(BlobShadowMatPath);
            if (!mat)
            {
                mat = new Material(source) { name = "M_BlobShadow" };
                AssetDatabase.CreateAsset(mat, BlobShadowMatPath);
                log.AppendLine("created " + BlobShadowMatPath);
            }
            mat.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(BlobShadowTexPath));
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- HUD layout ----------

        static void AddHudLayout(RectTransform safe)
        {
            var thumbs = ThumbControls.Select(n => safe.Find(n)).Where(t => t).Cast<Object>().ToArray();
            var layout = safe.gameObject.AddComponent<HudLayout>();
            var so = new SerializedObject(layout);
            SetArray(so.FindProperty("thumbControls"), thumbs);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- pause button and settings panel ----------

        static void AddSettingsHud(RectTransform root, RectTransform safe, Font font, Sprite knob, Color parchment, Color forest)
        {
            Color ink = new Color32(0x24, 0x2A, 0x22, 0xFF);
            Color amber = new Color32(0xE9, 0xA2, 0x3B, 0xFF);
            Color slate = new Color32(0x5F, 0x7C, 0x8A, 0xFF);
            Color bark = new Color32(0x4A, 0x37, 0x28, 0xFF);

            // Top right, as in the plan's HUD: pause (the map button sits to its left).
            var pauseRect = NewRect("PauseButton", safe);
            Anchor(pauseRect, new Vector2(1f, 1f), new Vector2(-62f, -70f), new Vector2(96f, 80f));
            var pauseImg = pauseRect.gameObject.AddComponent<Image>();
            pauseImg.color = new Color(forest.r, forest.g, forest.b, 0.85f);
            var pauseButton = pauseRect.gameObject.AddComponent<Button>(); pauseButton.targetGraphic = pauseImg;
            var bars = NewText("Label", pauseRect, font, "II", 38, parchment, TextAnchor.MiddleCenter);
            bars.fontStyle = FontStyle.Bold;
            Fill(bars.rectTransform, Vector2.zero, Vector2.zero);

            // The panel: full-screen dim (catches touches) and a parchment card.
            var menu = NewRect("PauseMenu", root);
            Stretch(menu);
            var screen = NewRect("Screen", menu);
            Stretch(screen);
            screen.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);
            var card = NewRect("Card", screen);
            Anchor(card, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1600f, 900f));
            card.gameObject.AddComponent<Image>().color = new Color(parchment.r, parchment.g, parchment.b, 0.98f);
            card.gameObject.AddComponent<Outline>().effectColor = new Color(bark.r, bark.g, bark.b, 0.9f);
            var band = NewRect("Header", card);
            band.anchorMin = new Vector2(0f, 1f); band.anchorMax = Vector2.one; band.pivot = new Vector2(0.5f, 1f);
            band.anchoredPosition = Vector2.zero; band.sizeDelta = new Vector2(0f, 96f);
            band.gameObject.AddComponent<Image>().color = forest;
            var title = NewText("Title", band, font, "Paused", 46, parchment, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;
            Fill(title.rectTransform, new Vector2(40f, 0f), new Vector2(-40f, 0f));

            const float ColW = 740f, Left = 40f, Right = 820f, Top = 130f, RowH = 86f;
            const float LabelW = 270f, ValueW = 110f;

            Text Label(RectTransform parent, string text, float x, float y, float w, int size, Color c, TextAnchor a, FontStyle style = FontStyle.Normal)
            {
                var t = NewText(text.Replace(' ', '_'), parent, font, text, size, c, a);
                t.fontStyle = style;
                var r = t.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, 60f);
                return t;
            }
            RectTransform Row(string name, float x, int index, string label)
            {
                var r = NewRect(name, card);
                r.anchorMin = r.anchorMax = new Vector2(0f, 1f); r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(x, -(Top + 60f + index * RowH)); r.sizeDelta = new Vector2(ColW, 72f);
                var t = NewText("Label", r, font, label, 30, ink, TextAnchor.MiddleLeft);
                var tr = t.rectTransform;
                tr.anchorMin = new Vector2(0f, 0f); tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 0.5f);
                tr.anchoredPosition = Vector2.zero; tr.sizeDelta = new Vector2(LabelW, 0f);
                return r;
            }
            RectTransform Area(RectTransform row, float from, float width)
            {
                var a = NewRect("Control", row);
                a.anchorMin = new Vector2(0f, 0f); a.anchorMax = new Vector2(0f, 1f); a.pivot = new Vector2(0f, 0.5f);
                a.anchoredPosition = new Vector2(from, 0f); a.sizeDelta = new Vector2(width, 0f);
                return a;
            }
            Image Box(RectTransform r, Color c)
            {
                var img = r.gameObject.AddComponent<Image>(); img.color = c; return img;
            }
            void SliderRow(float x, int index, string label, SettingKey key)
            {
                var row = Row(label.Replace(' ', '_'), x, index, label);
                var area = Area(row, LabelW, ColW - LabelW - ValueW);
                var bg = NewRect("Background", area);
                Fill(bg, new Vector2(0f, 28f), new Vector2(0f, -28f));
                Box(bg, new Color(bark.r, bark.g, bark.b, 0.35f)).raycastTarget = false;
                var fillArea = NewRect("Fill Area", area);
                Fill(fillArea, new Vector2(0f, 28f), new Vector2(-20f, -28f));
                var fill = NewRect("Fill", fillArea);
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f); fill.sizeDelta = new Vector2(20f, 0f);
                Box(fill, forest).raycastTarget = false;
                var handleArea = NewRect("Handle Slide Area", area);
                Fill(handleArea, new Vector2(20f, 0f), new Vector2(-20f, 0f));
                var handle = NewRect("Handle", handleArea);
                handle.anchorMin = new Vector2(0f, 0f); handle.anchorMax = new Vector2(0f, 1f); handle.sizeDelta = new Vector2(52f, -12f);
                var hImg = handle.gameObject.AddComponent<Image>(); hImg.sprite = knob; hImg.color = amber;
                var slider = area.gameObject.AddComponent<Slider>();
                slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = hImg;
                slider.direction = Slider.Direction.LeftToRight;
                // the whole row height is the touch target (48 dp or more), not just the thin track
                Box(area, new Color(0f, 0f, 0f, 0f));
                var value = NewText("Value", row, font, "", 30, ink, TextAnchor.MiddleRight);
                var vr = value.rectTransform;
                vr.anchorMin = new Vector2(1f, 0f); vr.anchorMax = Vector2.one; vr.pivot = new Vector2(1f, 0.5f);
                vr.anchoredPosition = Vector2.zero; vr.sizeDelta = new Vector2(ValueW - 10f, 0f);
                var comp = row.gameObject.AddComponent<SettingSliderRow>();
                SetRefs(comp, ("slider", slider), ("valueLabel", value));
                SetEnum(comp, "key", (int)key);
            }
            void ToggleRow(float x, int index, string label, SettingKey key)
            {
                var row = Row(label.Replace(' ', '_'), x, index, label);
                var area = Area(row, LabelW, 170f);
                area.sizeDelta = new Vector2(170f, -12f);
                var img = Box(area, slate);
                var b = area.gameObject.AddComponent<Button>(); b.targetGraphic = img;
                var state = NewText("State", area, font, "Off", 30, ink, TextAnchor.MiddleCenter);
                state.fontStyle = FontStyle.Bold;
                Fill(state.rectTransform, Vector2.zero, Vector2.zero);
                var comp = row.gameObject.AddComponent<SettingToggleRow>();
                SetRefs(comp, ("button", b), ("stateLabel", state), ("background", img));
                SetEnum(comp, "key", (int)key);
            }
            void ChoiceRow(float x, int index, string label, SettingKey key, (string text, int value)[] options)
            {
                var row = Row(label.Replace(' ', '_'), x, index, label);
                float w = (ColW - LabelW - 10f * (options.Length - 1)) / options.Length;
                for (int i = 0; i < options.Length; i++)
                {
                    var o = NewRect(options[i].text, row);
                    o.anchorMin = new Vector2(0f, 0f); o.anchorMax = new Vector2(0f, 1f); o.pivot = new Vector2(0f, 0.5f);
                    o.anchoredPosition = new Vector2(LabelW + i * (w + 10f), 0f); o.sizeDelta = new Vector2(w, -12f);
                    var img = Box(o, slate);
                    o.gameObject.AddComponent<Button>().targetGraphic = img;
                    var t = NewText("Label", o, font, options[i].text, 28, ink, TextAnchor.MiddleCenter);
                    t.fontStyle = FontStyle.Bold;
                    Fill(t.rectTransform, Vector2.zero, Vector2.zero);
                    var opt = o.gameObject.AddComponent<SettingChoiceOption>();
                    var so = new SerializedObject(opt);
                    so.FindProperty("value").intValue = options[i].value;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                SetEnum(row.gameObject.AddComponent<SettingChoiceRow>(), "key", (int)key);
            }

            Label(card, "CONTROLS", Left, Top, ColW, 28, forest, TextAnchor.MiddleLeft, FontStyle.Bold);
            SliderRow(Left, 0, "Look speed", SettingKey.LookSensitivity);
            SliderRow(Left, 1, "Scope look speed", SettingKey.ScopeSensitivity);
            SliderRow(Left, 2, "Button size", SettingKey.ButtonScale);
            ToggleRow(Left, 3, "Invert look", SettingKey.InvertLook);
            ToggleRow(Left, 4, "Left-handed", SettingKey.LeftHanded);
            ToggleRow(Left, 5, "Farm alerts", SettingKey.Notifications);

            Label(card, "GRAPHICS AND SOUND", Right, Top, ColW, 28, forest, TextAnchor.MiddleLeft, FontStyle.Bold);
            ChoiceRow(Right, 0, "Quality", SettingKey.QualityTier,
                new[] { ("Auto", GameSettings.AutoTier), ("Low", 0), ("Medium", 1), ("High", 2) });
            ChoiceRow(Right, 1, "Frame rate", SettingKey.FrameRate, new[] { ("Auto", 0), ("30", 30), ("45", 45), ("60", 60) });
            SliderRow(Right, 2, "Music", SettingKey.MusicVolume);
            SliderRow(Right, 3, "Sound", SettingKey.SoundVolume);
            SliderRow(Right, 4, "Voice", SettingKey.VoiceVolume);
            ToggleRow(Right, 5, "Blood", SettingKey.Blood);

            var info = NewText("Info", card, font, "", 24, new Color(ink.r, ink.g, ink.b, 0.7f), TextAnchor.MiddleCenter);
            var ir = info.rectTransform;
            ir.anchorMin = new Vector2(0f, 0f); ir.anchorMax = new Vector2(1f, 0f); ir.pivot = new Vector2(0.5f, 0f);
            ir.anchoredPosition = new Vector2(0f, 150f); ir.sizeDelta = new Vector2(-80f, 40f);
            SetRefs(info.gameObject.AddComponent<SettingsInfoView>(), ("label", info));

            Button Footer(string name, string label, float x, float width, Color color)
            {
                var r = NewRect(name, card);
                Anchor(r, new Vector2(0.5f, 0f), new Vector2(x, 76f), new Vector2(width, 96f));
                var img = Box(r, color);
                var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
                var t = NewText("Label", r, font, label, 36, ink, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                Fill(t.rectTransform, Vector2.zero, Vector2.zero);
                return b;
            }
            var restart = Footer("RestartButton", "Restart hunt", -520f, 340f, slate);
            var reset = Footer("ResetControlsButton", "Reset controls", 0f, 340f, slate);
            var done = Footer("DoneButton", "Done", 520f, 340f, amber);

            // The briefing card gets its own way in, so controls can be set before the first hunt starts.
            var brief = root.Find("HuntFlow/Briefing/Card") as RectTransform;
            Button briefSettings = null;
            if (brief)
            {
                var r = NewRect("SettingsButton", brief);
                Anchor(r, new Vector2(1f, 1f), new Vector2(-130f, -70f), new Vector2(200f, 72f));
                var img = Box(r, slate);
                briefSettings = r.gameObject.AddComponent<Button>(); briefSettings.targetGraphic = img;
                var t = NewText("Label", r, font, "Settings", 30, ink, TextAnchor.MiddleCenter);
                t.fontStyle = FontStyle.Bold;
                Fill(t.rectTransform, Vector2.zero, Vector2.zero);
            }

            var view = menu.gameObject.AddComponent<PauseMenuView>();
            SetRefs(view, ("panel", screen.gameObject), ("pauseButton", pauseButton), ("doneButton", done),
                ("restartButton", restart), ("resetControlsButton", reset), ("title", title));
            var vso = new SerializedObject(view);
            SetArray(vso.FindProperty("extraOpeners"), briefSettings ? new Object[] { briefSettings } : new Object[0]);
            vso.ApplyModifiedPropertiesWithoutUndo();
            screen.gameObject.SetActive(false);
        }

        // Panels that fade to nothing (scope overlay, messages, subtitles, the alarm marker) get a nested Canvas that
        // is switched off while invisible, and every graphic skips fully transparent geometry: on a low-end phone
        // each full-screen layer costs, drawn or not.
        static void CullFadedPanels(RectTransform root)
        {
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true))
            {
                if (group.blocksRaycasts) continue;   // only display-only panels (they take no touches)
                if (!group.TryGetComponent<Canvas>(out _)) group.gameObject.AddComponent<Canvas>();
                if (!group.TryGetComponent<HiddenWhenFaded>(out _)) group.gameObject.AddComponent<HiddenWhenFaded>();
            }
            foreach (var cr in root.GetComponentsInChildren<CanvasRenderer>(true)) cr.cullTransparentMesh = true;
        }

        static void SetEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
