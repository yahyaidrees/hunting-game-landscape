using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Game.Core.Rendering
{
    /// <summary>
    /// Decals without URP's decal feature, for the graphics tiers that leave it out (Low): URP's screen-space decals
    /// need a depth pre-pass of the whole scene, about 3 ms a frame on the Galaxy A30s (measured 2026-12-01). While
    /// active, every DecalProjector in the scene (clue glows, kill site, drag marks, footprints, blood drops, the
    /// wolf's blob shadow) gets a <see cref="GroundDecalMesh"/>: a small mesh draped over the ground under the
    /// projector, with the decal's texture, fading with its fade factor. New projectors (pooled prints and drops)
    /// are picked up within half a second; they start hidden, so nothing is missed.
    /// </summary>
    public sealed class GroundDecalMeshes : MonoBehaviour
    {
        [SerializeField] Shader shader;

        /// <summary>Set by the graphics tier (QualityTierApplier).</summary>
        public static bool Active { get; set; }

        static GroundDecalMeshes instance;
        readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
        float nextScan;
        bool wasActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = false; instance = null; }

        void OnEnable() => instance = this;
        void OnDisable() { if (instance == this) instance = null; }

        void Update()
        {
            if (Active != wasActive)
            {
                wasActive = Active;
                nextScan = 0f;
                foreach (var m in FindObjectsByType<GroundDecalMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None)) m.SetShown(Active);
            }
            if (!Active || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            foreach (var p in FindObjectsByType<DecalProjector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!p.TryGetComponent<GroundDecalMesh>(out _))
                    p.gameObject.AddComponent<GroundDecalMesh>();
        }

        /// <summary>The draped-mesh material for a decal material (its Base_Map, same draw order).</summary>
        internal static Material MaterialFor(Material decal)
        {
            if (!instance || !instance.shader || !decal) return null;
            if (instance.materials.TryGetValue(decal, out var m)) return m;
            m = new Material(instance.shader) { name = decal.name + " (ground mesh)" };
            if (decal.HasProperty("Base_Map")) m.SetTexture("_BaseMap", decal.GetTexture("Base_Map"));
            else if (decal.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", decal.GetTexture("_BaseMap"));
            int order = decal.HasProperty("_DrawOrder") ? Mathf.RoundToInt(decal.GetFloat("_DrawOrder")) : 0;
            m.renderQueue = 2900 + Mathf.Clamp(order, 0, 99);
            instance.materials[decal] = m;
            return m;
        }

        internal static bool IsActive => Active && instance;
    }
}

