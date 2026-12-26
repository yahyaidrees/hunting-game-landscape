using Game.Economy;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// The workshop in the farm scene (M4): nothing on the first day, the timber frame on the building day, the
    /// finished workshop after it. Tapping it opens the bench; its tag floats over <see cref="MarkerPoint"/>.
    /// </summary>
    public sealed class FarmWorkshop : MonoBehaviour
    {
        [Tooltip("The timber frame, shown on the building day.")]
        [SerializeField] GameObject frame;
        [Tooltip("The finished workshop.")]
        [SerializeField] GameObject built;
        [Tooltip("Where the floating tag sits (above the roof).")]
        [SerializeField] Transform markerPoint;

        public Vector3 MarkerPoint => markerPoint ? markerPoint.position : transform.position + Vector3.up * 4f;
        /// <summary>Shown at all: the frame or the workshop (nothing to tap before the build starts).</summary>
        public bool Shown => Workshop.Building || Workshop.Built;

        void OnEnable() => Workshop.Changed += Refresh;
        void OnDisable() => Workshop.Changed -= Refresh;
        void Start() => Refresh();

        public void Refresh()
        {
            bool isBuilt = Workshop.Built, building = !isBuilt && Workshop.Building;
            if (frame && frame.activeSelf != building) frame.SetActive(building);
            if (built && built.activeSelf != isBuilt) built.SetActive(isBuilt);
        }
    }
}
