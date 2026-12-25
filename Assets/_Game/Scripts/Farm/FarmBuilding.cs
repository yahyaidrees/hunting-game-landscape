using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// A building in the farm scene: tapping it opens its panel, its marker floats over <see cref="MarkerPoint"/>,
    /// and it shows its level: as many animals as the level has, the parts that came with its levels (the mended pen, a
    /// barn, red flags against the wolves), and the building site while an upgrade runs.
    /// </summary>
    public sealed class FarmBuilding : MonoBehaviour
    {
        /// <summary>A part of the building that comes with a level, and may go again after a later one.</summary>
        [System.Serializable]
        public struct Look
        {
            public GameObject part;
            [Tooltip("Shown from this level on.")]
            public int from;
            [Tooltip("And up to this one (0: for good).")]
            public int to;
            [Tooltip("It takes the place of one that goes, unchanged: it does not rise out of the ground.")]
            public bool still;

            public readonly bool ShownAt(int level) => level >= from && (to <= 0 || level <= to);
        }

        [SerializeField] BuildingDefinition definition;
        [Tooltip("Where the floating marker sits (above the roof or the fence).")]
        [SerializeField] Transform markerPoint;
        [Tooltip("Where the camera looks when the building is opened. Uses this transform when empty.")]
        [SerializeField] Transform focusPoint;
        [Tooltip("The animals, in the order they join: the first N are shown, N from the level.")]
        [SerializeField] GameObject[] animals = System.Array.Empty<GameObject>();
        [Tooltip("What its levels bring, each from its level on.")]
        [SerializeField] Look[] looks = System.Array.Empty<Look>();
        [Tooltip("Shown while an upgrade runs (scaffold, planks, a sign).")]
        [SerializeField] GameObject buildingSite;

        /// <summary>A new part rises out of the ground in this time (s).</summary>
        const float RiseSeconds = 0.55f;

        public BuildingDefinition Definition => definition;
        public Vector3 MarkerPoint => markerPoint ? markerPoint.position : transform.position + Vector3.up * 3f;
        public Vector3 FocusPoint => focusPoint ? focusPoint.position : transform.position;
        public IReadOnlyList<Look> Looks => looks;

        void OnEnable()
        {
            Farm.Changed += Refresh;
            Farm.UpgradeFinished += OnFinished;
        }

        void OnDisable()
        {
            Farm.Changed -= Refresh;
            Farm.UpgradeFinished -= OnFinished;
        }

        void Start() => Refresh();

        void OnFinished(BuildingDefinition def, int level)
        {
            if (def == definition) Refresh(Time.timeSinceLevelLoad > 1f);   // done while the player was away: it just stands there
        }

        /// <summary>Where the part that came with a level is; false when that level brought none.</summary>
        public bool NewAt(int level, out Vector3 point)
        {
            point = FocusPoint;
            Bounds? all = null;
            foreach (var look in looks)
            {
                if (look.from != level || level <= 1 || !look.part) continue;
                foreach (var r in look.part.GetComponentsInChildren<Renderer>(true))
                {
                    if (all is Bounds b) { b.Encapsulate(r.bounds); all = b; }
                    else all = r.bounds;
                }
            }
            if (all is not Bounds found) return false;
            point = new Vector3(found.center.x, transform.position.y, found.center.z);
            return true;
        }

        public void Refresh() => Refresh(false);

        void Refresh(bool rising)
        {
            var state = Farm.State(definition);
            if (state == null) return;
            foreach (var look in looks)
            {
                bool show = look.ShownAt(state.level);
                if (!look.part || look.part.activeSelf == show) continue;
                look.part.SetActive(show);
                if (show && rising && !look.still) StartCoroutine(Rise(look.part.transform));
            }
            if (definition.kind == BuildingKind.Livestock && animals.Length > 0)
            {
                int shown = Mathf.Clamp(definition.Level(state.level).animals, 1, animals.Length);
                for (int i = 0; i < animals.Length; i++)
                    if (animals[i] && animals[i].activeSelf != i < shown) animals[i].SetActive(i < shown);
            }
            if (buildingSite && buildingSite.activeSelf != state.Upgrading) buildingSite.SetActive(state.Upgrading);
        }

        // up out of the ground, a little too high, and back
        static IEnumerator Rise(Transform part)
        {
            for (float t = 0f; t < 1f && part; t += Time.unscaledDeltaTime / RiseSeconds)
            {
                float left = t - 1f;
                part.localScale = new Vector3(1f, Mathf.Max(0.02f, 1f + 2.7f * left * left * left + 1.7f * left * left), 1f);
                yield return null;
            }
            if (part) part.localScale = Vector3.one;
        }
    }
}
