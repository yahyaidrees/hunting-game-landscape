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
    /// <summary>What saving the animal takes, after the kill (owner, 2026-12-11).</summary>
    public enum RescueKind
    {
        /// <summary>The farmer carries it home: to the treatment table (then medicine and treatment, the tutorial's goat),
        /// or set down by its own kind (the lamb to its mother, the hen to the flock).</summary>
        Carry,
        /// <summary>It needs water: fetch the bucket from the pond (a cutscene fills it), bring it back (a cutscene: it
        /// stands and drinks). The jackal's lamb.</summary>
        Water,
        /// <summary>The farmer leads it home on its rope; it collapses on the way. Fetch the vaccine, give it (a
        /// cutscene), and it walks to its mother. The grey wolf's calf.</summary>
        Lead,
    }

    /// <summary>The attack shown before a hunt's briefing, the first time it is played (owner, 2026-12-11). Hunt 6
    /// (owner, 2026-12-21): the vixen raiding the hen run at dusk before part one, and the farmer finding the trap
    /// sprung and empty at first light before part two.</summary>
    public enum OpeningKind { None, Fox, Jackal, Wolf, Vixen, VixenMorning, PackRaid, JackalCache, FoxGrass, GoatRaid }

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
        [Tooltip("What saving it takes. Water: the medicine field is the bucket at the pond. Lead: the home spot is where " +
                 "it collapses on the way home, the medicine is the vaccine, the mother waits in the paddock.")]
        public RescueKind rescueKind = RescueKind.Carry;
        [Tooltip("Water: where the bucket is filled (at the water's edge). Lead: the spot inside the paddock it walks to.")]
        public Transform storySpot;
        [Tooltip("The light it is played in (the tutorial: dawn, after the night intro's \"First light\").")]
        public EnvTimeOfDay.Mode timeOfDay = EnvTimeOfDay.Mode.Day;
        [Tooltip("The attack shown before the briefing the first time this hunt is played (hunts 3 to 5).")]
        public OpeningKind opening = OpeningKind.None;

        [Header("Trap and survey (hunt 6, the vixen)")]
        [Tooltip("The first visit of a two-part hunt (its hunt's surveyWaitHours above 0): a set-up of its own, played " +
                 "until the trap and the camera are set. Not in the session's list.")]
        public HuntSetup partOne;
        [Tooltip("Part one: where the hunter stands to set the cage trap, and the trap shown once set.")]
        public Transform trapSpot;
        public GameObject trapSet;
        [Tooltip("Part one: where the hunter stands to strap on the camera, the camera shown once strapped, and the " +
                 "point on her path it looks at (its night photo is taken there; its forward is the way she walks).")]
        public Transform cameraSpot;
        public GameObject cameraSet;
        public Transform cameraLook;
        [Tooltip("Part one: the trap being set (TL-03) and the camera strapped on (TL-02).")]
        public Game.Core.Audio.SoundCue trapSound, cameraSound;
        [Tooltip("Part two: the old trail beside the fresh one. Reading a sign on it costs the fresh-trail goal.")]
        public Trail wrongTrail;
    }
}
