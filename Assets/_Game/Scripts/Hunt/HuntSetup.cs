using Game.Animals;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// One hunt laid out in a region scene: its data, its animal, its signs and what exists only while it is the
    /// hunt being played (its trail and its animal). A region holds several hunts in the same place; the
    /// HuntSession switches the chosen one on and the others off before anything starts.
    /// </summary>
    public sealed class HuntSetup : MonoBehaviour
    {
        public HuntDefinition hunt;
        public AnimalBrain target;
        [Tooltip("Signs at the attack scene, read in the Investigate step.")]
        public Clue[] attackScene;
        [Tooltip("Finding it means the animal is near: the Stalk step.")]
        public Clue killSite;
        [Tooltip("The centre of the hunter's map for this hunt.")]
        public Transform mapCentre;
        [Tooltip("Only there in this hunt: its trail (with its signs) and its animal.")]
        public GameObject[] parts;
    }
}
