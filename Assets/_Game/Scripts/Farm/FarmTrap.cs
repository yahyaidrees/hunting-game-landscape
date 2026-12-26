using Game.Core.Audio;
using Game.Economy;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// The cage trap by the paddock (M4, workshop): hidden until it is made; its door up while it is set and down
    /// once it has sprung (tap it to set it again).
    /// </summary>
    public sealed class FarmTrap : MonoBehaviour
    {
        [SerializeField] GameObject model;
        [SerializeField] GameObject doorOpen;
        [SerializeField] GameObject doorShut;
        [SerializeField] SoundCue setCue;
        [Tooltip("Where the floating tag sits.")]
        [SerializeField] Transform markerPoint;

        bool wasActive;
        float nextCheck;

        public Vector3 MarkerPoint => markerPoint ? markerPoint.position : transform.position + Vector3.up * 1.2f;
        public bool Shown => Farm.HasTrap;

        void OnEnable()
        {
            Farm.TrapChanged += OnSet;
            Workshop.Changed += Refresh;
        }

        void OnDisable()
        {
            Farm.TrapChanged -= OnSet;
            Workshop.Changed -= Refresh;
        }

        void Start() => Refresh();

        void OnSet()
        {
            if (Farm.TrapActive && setCue) AudioService.Play(setCue, transform.position + Vector3.up * 0.3f);
            Refresh();
        }

        // the trap springs while the farm is open: checked now and then, not every frame
        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 1f;
            if (Farm.TrapActive != wasActive) Refresh();
        }

        public void Refresh()
        {
            bool has = Farm.HasTrap, set = Farm.TrapActive;
            wasActive = set;
            if (model && model.activeSelf != has) model.SetActive(has);
            if (doorOpen && doorOpen.activeSelf != set) doorOpen.SetActive(set);
            if (doorShut && doorShut.activeSelf == set) doorShut.SetActive(!set);
        }
    }
}
