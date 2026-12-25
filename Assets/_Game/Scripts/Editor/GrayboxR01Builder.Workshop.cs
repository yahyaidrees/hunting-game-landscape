using System.Collections.Generic;
using System.Text;
using Game.Core.Audio;
using Game.Hunt;
using Game.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Game.Editor
{
    /// <summary>
    /// The workshop's tools on the hunt (Phase 2 plan, M4; owner, 2026-12-16): <see cref="HuntTools"/> with the
    /// predator call and the wind checker's sounds (ElevenLabs), the powder puff and the scent cone (a decal with a
    /// fan drawn here), and their two HUD buttons beside Sense and the dog. Also the farm's workshop sounds (crafting,
    /// setting the cage trap).
    /// </summary>
    public static partial class GrayboxR01Builder
    {
        internal sealed class ToolSounds { public SoundCue call, puff, trapSet, craft, wood, purchase, collect, build, built, raid; }

        /// <summary>The tools' sounds: the call and the puff on hunts, the trap and the bench on the farm.</summary>
        internal static ToolSounds EnsureToolSounds(StringBuilder log)
        {
            EnsureFolder(CueDir);
            var groups = EnsureMixer(log, out _);
            var player = groups.TryGetValue("Player", out var gp) ? gp : null;
            var ui = groups.TryGetValue("UI", out var gu) ? gu : null;
            AudioClip[] Clips(string folder, params string[] names)
            {
                var list = new List<AudioClip>();
                foreach (var n in names)
                {
                    string path = $"{AudioDir}/{folder}/{n}.mp3";
                    if (AssetImporter.GetAtPath(path) is AudioImporter ai)
                    {
                        var st = ai.defaultSampleSettings;
                        if (!ai.forceToMono || st.loadType != AudioClipLoadType.DecompressOnLoad || st.compressionFormat != AudioCompressionFormat.Vorbis)
                        {
                            ai.forceToMono = true;
                            st.loadType = AudioClipLoadType.DecompressOnLoad; st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = 0.7f;
                            ai.defaultSampleSettings = st;
                            ai.SaveAndReimport();
                        }
                    }
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip) list.Add(clip); else log.AppendLine("WARNING: missing " + path);
                }
                return list.ToArray();
            }
            return new ToolSounds
            {
                // the call carries: heard by the hunter as his own, flat
                call = Cue("Cue_PredatorCall", c => { c.clips = Clips("Tools", "SFX_PredatorCall_01", "SFX_PredatorCall_02"); c.output = player; c.spatialBlend = 0f; c.volume = 0.9f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.97f, 1.03f); c.priority = 20; c.placeholderFor = ""; }, log),
                puff = Cue("Cue_WindChecker", c => { c.clips = Clips("Tools", "SFX_WindChecker_01", "SFX_WindChecker_02"); c.output = player; c.spatialBlend = 0f; c.volume = 0.8f; c.pitch = new Vector2(0.95f, 1.05f); c.priority = 60; c.placeholderFor = ""; }, log),
                trapSet = Cue("Cue_TrapSet", c => { c.clips = Clips("Tools", "SFX_TrapSet_01", "SFX_TrapSet_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.9f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.97f, 1.03f); c.priority = 40; c.placeholderFor = ""; }, log),
                // the woodpile on the farm: logs picked up (ElevenLabs, two takes trimmed and levelled)
                wood = Cue("Cue_WoodCollect", c => { c.clips = Clips("Farm", "SFX_WoodCollect_01", "SFX_WoodCollect_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.85f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.96f, 1.04f); c.priority = 40; c.placeholderFor = ""; }, log),
                // the farm (M2's last): coins into the pouch, a hammer, the bell (ElevenLabs, two takes each, trimmed and levelled)
                collect = Cue("Cue_Collect", c => { c.clips = Clips("Farm", "SFX_Collect_01", "SFX_Collect_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.8f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.97f, 1.04f); c.priority = 40; c.placeholderFor = ""; }, log),
                build = Cue("Cue_Build", c => { c.clips = Clips("Farm", "SFX_Build_01", "SFX_Build_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.8f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.96f, 1.03f); c.priority = 40; c.placeholderFor = ""; }, log),
                built = Cue("Cue_BuildDone", c => { c.clips = Clips("Farm", "SFX_BuildDone_01", "SFX_BuildDone_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.7f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.98f, 1.02f); c.priority = 40; c.placeholderFor = ""; }, log),
                // a raid on the farm: the pack's howl, from beyond the fences
                raid = AssetDatabase.LoadAssetAtPath<SoundCue>(CueDir + "/Cue_Wolf_Howl.asset"),
                // the store: coins on a wooden counter (ElevenLabs, two takes trimmed and levelled)
                purchase = Cue("Cue_Purchase", c => { c.clips = Clips("Farm", "SFX_Purchase_01", "SFX_Purchase_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.85f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.97f, 1.03f); c.priority = 40; c.placeholderFor = ""; }, log),
                craft = Cue("Cue_Craft", c => { c.clips = Clips("Farm", "SFX_Craft_01", "SFX_Craft_02"); c.output = ui; c.spatialBlend = 0f; c.volume = 0.85f; c.volumeJitter = 0.05f; c.pitch = new Vector2(0.97f, 1.03f); c.priority = 40; c.placeholderFor = ""; }, log),
            };
        }

        /// <summary>The tools on the hunt: the sounds, a puff of powder and the scent cone.</summary>
        static void BuildHuntTools(Transform root, StringBuilder log)
        {
            var sounds = EnsureToolSounds(log);
            var go = new GameObject("HuntTools");
            go.transform.SetParent(root, false);
            var tools = go.AddComponent<HuntTools>();

            // the puff: a short burst of pale powder; HuntTools sets its drift from the wind
            var puffGo = new GameObject("WindCheckerPuff");
            puffGo.transform.SetParent(go.transform, false);
            var ps = puffGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new Color(0.93f, 0.9f, 0.82f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28), new ParticleSystem.Burst(0.15f, 12) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.08f;
            var size = ps.sizeOverLifetime;
            size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = puffGo.GetComponent<ParticleSystemRenderer>();
            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            if (smoke) r.sharedMaterial = smoke;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // the scent cone on the ground
            var source = AssetDatabase.LoadAssetAtPath<Material>(UrpDecalMat);
            var coneMat = DecalMaterial("M_ScentCone", "ScentCone_Fan.png", MakeScentFan, source, log, 1);
            var coneGo = new GameObject("ScentCone");
            coneGo.transform.SetParent(go.transform, false);
            var decal = coneGo.AddComponent<DecalProjector>();
            decal.material = coneMat;
            decal.size = new Vector3(30f, 40f, 8f);
            decal.fadeFactor = 0.8f;
            decal.enabled = false;

            SetRefs(tools, ("callCue", sounds.call), ("puffCue", sounds.puff), ("puff", ps), ("scentCone", decal));
            log.AppendLine("hunt tools: predator call, wind checker puff and scent cone");
        }

        /// <summary>
        /// The scent cone: a fan from the bottom middle (the hunter) opening to the top corners (downwind, as far as
        /// the predator smells), strongest near him and fading out at the far end, with brighter edges.
        /// </summary>
        static byte[] MakeScentFan()
        {
            const int n = 256;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n;
                float half = 0.5f * v;                       // the fan's half width at this distance
                float inside = half > 0.001f ? Mathf.Abs(u) / half : 2f;
                float body = Mathf.Clamp01((1f - inside) / 0.12f);   // soft sides
                float edge = Mathf.Exp(-Mathf.Pow((1f - inside) / 0.07f, 2f)) * (inside <= 1f ? 1f : 0f);
                float far = Mathf.Clamp01((1f - v) / 0.25f);         // fades out at the far end
                float near = Mathf.Clamp01(v / 0.04f);
                float a = (0.32f * body * (1f - 0.45f * v) + 0.5f * edge) * far * near;
                px[y * n + x] = new Color(0.98f, 0.78f, 0.36f, Mathf.Clamp01(a));
            }
            return Png(px, n);
        }

        /// <summary>A workshop tool's HUD button (beside Sense and the dog): its icon, the count left, a draining fill.</summary>
        static void AddToolButton(RectTransform safe, string name, HuntTools.Tool tool, Vector2 position, string iconFile,
                                  Font font, Sprite knob, Color tint, Color parchment)
        {
            var holder = NewRect(name, safe);
            Anchor(holder, new Vector2(0f, 0.5f), position, new Vector2(120f, 120f));
            var visual = NewRect("Button", holder);
            Fill(visual, Vector2.zero, Vector2.zero);
            var img = visual.gameObject.AddComponent<Image>();
            img.sprite = knob; img.color = new Color(tint.r, tint.g, tint.b, 0.88f);
            var button = visual.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var icon = NewRect("Icon", visual);
            Anchor(icon, new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(78f, 78f));
            var iconImg = icon.gameObject.AddComponent<Image>();
            iconImg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Game/Art/UI/Icons/{iconFile}.png");
            iconImg.preserveAspect = true; iconImg.raycastTarget = false;
            var fillRect = NewRect("Fill", visual);
            Fill(fillRect, Vector2.zero, Vector2.zero);
            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = knob; fill.color = new Color(0f, 0f, 0f, 0.55f); fill.raycastTarget = false;
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Vertical;
            fill.fillOrigin = (int)Image.OriginVertical.Top; fill.fillAmount = 0f;
            var count = NewText("Count", visual, font, "×3", 24, parchment, TextAnchor.LowerRight);
            count.fontStyle = FontStyle.Bold;
            Fill(count.rectTransform, new Vector2(8f, 6f), new Vector2(-14f, -6f));
            visual.gameObject.SetActive(false);
            var view = holder.gameObject.AddComponent<ToolButtonView>();
            SetRefs(view, ("visual", visual.gameObject), ("button", button), ("fill", fill), ("count", count));
            var so = new SerializedObject(view);
            so.FindProperty("tool").enumValueIndex = (int)tool;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
