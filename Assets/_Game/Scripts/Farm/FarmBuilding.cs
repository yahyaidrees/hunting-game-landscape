using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// A building in the farm scene: tapping it opens its panel, its marker floats over <see cref="MarkerPoint"/>,
    /// and it shows its level: as many animals as the level has, and the building site while an upgrade runs.
    /// </summary>
    public sealed class FarmBuilding : MonoBehaviour
    {
        [SerializeField] BuildingDefinition definition;
        [Tooltip("Where the floating marker sits (above the roof or the fence).")]
        [SerializeField] Transform markerPoint;
        [Tooltip("Where the camera looks when the building is opened. Uses this transform when empty.")]
        [SerializeField] Transform focusPoint;
        [Tooltip("The animals, in the order they join: the first N are shown, N from the level.")]
        [SerializeField] GameObject[] animals = System.Array.Empty<GameObject>();
        [Tooltip("Shown while an upgrade runs (scaffold, planks, a sign).")]
        [SerializeField] GameObject buildingSite;

        public BuildingDefinition Definition => definition;
        public Vector3 MarkerPoint => markerPoint ? markerPoint.position : transform.position + Vector3.up * 3f;
        public Vector3 FocusPoint => focusPoint ? focusPoint.position : transform.position;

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
            if (def == definition) Refresh();
        }

        public void Refresh()
        {
            var state = Farm.State(definition);
            if (state == null) return;
            if (definition.kind == BuildingKind.Livestock && animals.Length > 0)
            {
                int shown = Mathf.Clamp(definition.Level(state.level).animals, 1, animals.Length);
                for (int i = 0; i < animals.Length; i++)
                    if (animals[i] && animals[i].activeSelf != i < shown) animals[i].SetActive(i < shown);
            }
            if (buildingSite && buildingSite.activeSelf != state.Upgrading) buildingSite.SetActive(state.Upgrading);
        }
    }
}
