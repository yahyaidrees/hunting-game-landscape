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
        [Header("After the kill (rescueAfterKill hunts)")]
        [Tooltip("The wounded animal at the kill site, carried home after the kill.")]
        public Transform rescueAnimal;
        [Tooltip("Where it is laid down at home (the goat shelter's table; the lamb: on its feet in the paddock, facing its mother).")]
        public Transform homeSpot;
        [Tooltip("Where the hunter stands after carrying it home (where the farmer walks in from).")]
        public Transform returnSpot;
        [Tooltip("The medicine to fetch (the box on the farmhouse porch). None: no treatment, the hunt ends once it is home.")]
        public Transform medicine;
        [Tooltip("The animal it runs to once it is set down (the lamb's mother, a ewe in the paddock). None: it is laid on the table.")]
        public Transform mother;
        [Tooltip("The light it is played in (the tutorial: dawn, after the night intro's \"First light\").")]
        public EnvTimeOfDay.Mode timeOfDay = EnvTimeOfDay.Mode.Day;
    }
}
