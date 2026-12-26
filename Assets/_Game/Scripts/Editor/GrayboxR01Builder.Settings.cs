using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Settings;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>
    /// The three graphics tiers (plan section 13) with their pipeline assets, and the soft shadow under animals on Low.
    /// (The pause menu and the left-handed layout are the hunt screen's: HuntHudBuilder.)
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        const string SettingsDataDir = Data + "/Settings";
        const string QualityTiersPath = SettingsDataDir + "/QualityTiers.asset";
        const string MobilePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        const string BlobShadowTexPath = DecalTexDir + "/T_BlobShadow.png";
        const string BlobShadowMatPath = GrayboxMatDir + "/M_BlobShadow.mat";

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
    }
}
