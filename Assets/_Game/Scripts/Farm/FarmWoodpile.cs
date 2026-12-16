using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// The firewood pile against the farmhouse: it gathers a wood every few hours (<see cref="Farm.WoodReady"/>);
    /// a tap on it or its tag collects what is waiting.
    /// </summary>
    public sealed class FarmWoodpile : MonoBehaviour
    {
        [Tooltip("Where the floating tag sits.")]
        [SerializeField] Transform markerPoint;

        public Vector3 MarkerPoint => markerPoint ? markerPoint.position : transform.position + Vector3.up * 1.6f;
    }
}
