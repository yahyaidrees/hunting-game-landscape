using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Core.Settings
{
    /// <summary>
    /// What each graphics tier changes (plan section 13, "Quality tiers and budgets"). The render pipeline asset
    /// holds render scale and shadows; the rest is applied by QualityTierApplier. Starting values, to confirm on
    /// the three test phones.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Settings/Quality Tier Set", fileName = "QualityTiers")]
    public sealed class QualityTierSet : ScriptableObject
    {
        [Serializable]
        public sealed class Tier
        {
            [Tooltip("Render scale and shadows live here (one copy of the phone pipeline asset per tier).")]
            public UniversalRenderPipelineAsset pipeline;
            [Tooltip("Frame rate cap when the player has not chosen one.")]
            public int frameRate = 30;
            [Tooltip("0 = full size textures, 1 = half size.")]
            [Range(0, 2)] public int textureMipLimit;
            [Tooltip("Fraction of grass, flowers and small bushes drawn.")]
            [Range(0.1f, 1f)] public float detailDensity = 1f;
            [Tooltip("Multiplies level-of-detail and scatter cull distances.")]
            public float lodBias = 1f;
            [Tooltip("The colour grade (post-processing: tonemapping, grade, vignette, bloom) on the game cameras. Off on Low: on the Galaxy A30s it was what kept the game from holding 30 fps (29.5 with a dip every few seconds, a locked 30 without).")]
            public bool postProcessing = true;
            [Tooltip("Bloom on the colour grade volume, when the grade is on.")]
            public bool bloom = true;
            [Tooltip("Sun intensity multiplier (1 = the scene's own). Without the grade the picture is flatter and darker, so Low lifts the light a little instead.")]
            [Range(0.8f, 1.4f)] public float sunScale = 1f;
            [Tooltip("Sky, horizon and ground ambient multiplier (1 = the scene's own).")]
            [Range(0.8f, 1.4f)] public float ambientScale = 1f;
            [Tooltip("Multiplies the sun's colour: a slight warm tint stands in for the grade's white balance.")]
            public Color sunTint = Color.white;
            [Tooltip("Extra saturation for the ground, sky and backdrop shaders (0 = none). Without the grade the meadow reads greyer; this is a few instructions in those shaders instead of a full-screen pass.")]
            [Range(0f, 0.5f)] public float extraSaturation;
            [Tooltip("Multiplies the gloss of the normal-mapped gun in the hunter's hands (1 = as made). At low render scales its metal sparkles pixel by pixel as it moves.")]
            [Range(0.2f, 1f)] public float viewModelGloss = 1f;
            [Tooltip("Draw decals (clue glows, prints, blood, kill site, blob shadow) as meshes draped on the ground instead of URP screen-space decals. On for tiers whose pipeline leaves out the decal feature: its depth pre-pass cost about 3 ms on the Galaxy A30s.")]
            public bool meshDecals;
            [Tooltip("FXAA edge smoothing on the game cameras. Off on Low: on a 720p phone it blurs more than it smooths (about 1.5 ms on a Mali-G71).")]
            public bool fxaa = true;
            [Tooltip("Render scale while a cinematic plays (the kill camera), 0 = unchanged. The close-up wolf fills the screen with layered fur: on the Galaxy A30s it dipped to 25-28 fps at the Low scale. Slow motion hides the softer image.")]
            [Range(0f, 1f)] public float cinematicRenderScale;
        }

        public Tier low = new Tier { frameRate = 30, textureMipLimit = 1, detailDensity = 0.3f, lodBias = 0.7f, postProcessing = false, bloom = false, fxaa = false,
                                     sunScale = 1.1f, ambientScale = 1.06f, sunTint = new Color(1f, 0.98f, 0.94f), extraSaturation = 0.2f,
                                     viewModelGloss = 0.6f, meshDecals = true };
        public Tier medium = new Tier { frameRate = 30, detailDensity = 0.6f, lodBias = 0.85f };
        public Tier high = new Tier { frameRate = 60, detailDensity = 1f, lodBias = 1f };

        public Tier Get(QualityTier tier) => tier switch { QualityTier.Low => low, QualityTier.Medium => medium, _ => high };
    }

    /// <summary>The tier in use, for systems that cannot hold a reference to the applier.</summary>
    public static class QualityTiers
    {
        /// <summary>Fraction of detail scatter to draw, or -1 before any tier is applied (renderers keep their own).</summary>
        public static float DetailDensity { get; internal set; } = -1f;
        public static QualityTier Current { get; internal set; } = QualityTier.High;
        public static bool HasApplied { get; internal set; }
        /// <summary>The tier's gloss multiplier for the gun in the hunter's hands (1 = as made).</summary>
        public static float ViewModelGloss { get; internal set; } = 1f;
        /// <summary>
        /// True while the player is actually playing (a hunt step, not a briefing, result card or menu). Auto measures
        /// the phone only then, because menus draw far less than the hunt. Set by the hunt session.
        /// </summary>
        public static bool MeasurementAllowed { get; set; }
        /// <summary>A cinematic shot is playing (the kill camera): tiers may render it at a lower scale.</summary>
        public static bool Cinematic { get; private set; }
        public static event Action<bool> CinematicChanged;

        public static void SetCinematic(bool on)
        {
            if (Cinematic == on) return;
            Cinematic = on;
            CinematicChanged?.Invoke(on);
        }
        /// <summary>Raised after a tier is applied (also when only the frame rate changed).</summary>
        public static event Action<QualityTier> Applied;

        internal static void RaiseApplied() => Applied?.Invoke(Current);

        /// <summary>The tier's lift on the scene's light: sun (or moon) brightness and tint, ambient brightness.</summary>
        public static float SunScale { get; internal set; } = 1f;
        public static UnityEngine.Color SunTint { get; internal set; } = UnityEngine.Color.white;
        public static float AmbientScale { get; internal set; } = 1f;

        /// <summary>
        /// Raised when the light lift changes. A time-of-day system that owns the scene's light listens and applies the
        /// lift to its current preset; while something listens, the applier leaves the light to it (it used to restore a
        /// copy of the light taken at load, which brought the DAY light back at night when Auto re-applied the tier).
        /// </summary>
        public static event Action LightLiftChanged;

        /// <summary>Tells the light's owner the lift changed; false when nothing owns the light.</summary>
        internal static bool RaiseLightLift()
        {
            if (LightLiftChanged == null) return false;
            LightLiftChanged();
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Applied = null; DetailDensity = -1f; HasApplied = false; ViewModelGloss = 1f; Current = QualityTier.High; MeasurementAllowed = false; Cinematic = false; CinematicChanged = null;
            SunScale = 1f; SunTint = UnityEngine.Color.white; AmbientScale = 1f; LightLiftChanged = null;
        }
    }
}
