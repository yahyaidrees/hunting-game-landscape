using System.Collections;
using System.Linq;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 7's opening (2026-12-21, designed on the owner's word to make the recommended choices): night at the
    /// paddock. The sheep are crowded in the north-east corner; whistles out in the dark; three wild dogs trot out of
    /// the trees to the east, their eyes catching the light, and stop beyond the fence. The flock panics, one dog
    /// circles the fence, testing it. The farmer bangs out of the house with his rifle and shouts, the dogs melt back
    /// into the dark, and at the foot of the watchtower he hands the night to the hunter.
    /// Same spawn-relative layout as the pack's builder: the paddock x 13.4..31.3, z -14.4..-1; the tower at (22.5, 2).
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 7, the pack")]
        [SerializeField] string placePack = "Night, at the paddock";
        [SerializeField] string linePackShout = "Wild dogs! Get away from them! Go on, get!";
        [SerializeField] string linePackVow = "They'll be back before morning... Take the lamp up the tower. Don't let them reach the sheep.";
        [Tooltip("The pack: its lead dog (the predator; its prey is unused) and the two that come with it.")]
        [SerializeField] OpeningCast packCast = new OpeningCast();
        [SerializeField] Animator[] packDogs = new Animator[0];

        // one of the pack's other dogs at a speed: its gait as the lead's (a walk or a run, whole)
        void DogSpeed(Animator dog, float v)
        {
            if (!dog) return;
            Game.Animals.PureGait.For(v, packCast.walkClipSpeed, packCast.runClipSpeed, 2.2f, out float blend, out float playback);
            dog.SetFloat(SpeedId, blend);
            dog.SetFloat(MoveScaleId, playback);
        }

        Coroutine DogTo(Animator dog, float speed, params Vector3[] path) =>
            StartCoroutine(Move(dog.transform, speed, path, onSpeed: v => DogSpeed(dog, v)));

        void HidePack()
        {
            foreach (var d in packDogs) if (d) d.gameObject.SetActive(false);
            if (packCast != null && packCast.predator) packCast.predator.gameObject.SetActive(false);
        }

        IEnumerator PackOpening()
        {
            Caption?.Invoke(placePack, 3.4f);
            var sheep = Herd("Sheep");
            var cows = Herd("Cow");
            const float trot = 3.0f;
            // the three come in from the trees to the east, spread out, round the big rock that stands out there (x 44.5..49,
            // z -9.5..-4): one past its north end, two past its south end (2026-12-23: two of them ran through it)
            var dogs = new[] { wolf, packDogs.Length > 0 ? packDogs[0] : null, packDogs.Length > 1 ? packDogs[1] : null };
            Vector3[] from = { W(54.5f, -11f), W(55.5f, -2f), W(55f, -14f) };
            Vector3[][] way =
            {
                new[] { W(48.5f, -11.3f), W(43.5f, -10.3f), W(39.5f, -8f) },
                new[] { W(49f, -2.2f), W(44f, -2.6f), W(41.5f, -5f) },
                new[] { W(46.5f, -13.4f), W(39.8f, -11.2f) },
            };
            for (int i = 0; i < dogs.Length; i++)
            {
                if (!dogs[i]) continue;
                dogs[i].gameObject.SetActive(true);
                Place(dogs[i].transform, from[i], way[i][0]);
                dogs[i].CrossFadeInFixedTime("Locomotion", 0f);
                if (i > 0) DogSpeed(dogs[i], 0f);
            }
            wolfState = "Locomotion";
            Vector3 corner = W(28f, -4.2f);
            farmer.gameObject.SetActive(false);   // in the house
            // the flock drifts into the corner by the house, as it does when the pack is about
            foreach (var l in sheep.Concat(cows))
                if (l)
                {
                    l.SetArea(corner, new Vector2(3f, 2.5f), Frame.eulerAngles.y);
                    l.Startle(l.transform.position + (l.transform.position - corner));
                }

            // A: the paddock at night from the south-west: the sheep crowded in the far corner, the tower dark beyond
            Shot(G(13.5f, 4.2f, -19f), G(14.5f, 3.8f, -17.5f), 4f, corner + Vector3.up * 0.6f, corner + Vector3.up * 0.5f, fov: 46f);
            yield return Wait(1.2f);
            PlayAt(openingSounds.packCall, W(62f, -6f), 1f);
            yield return At(3.8f);

            // B: low by the east fence: eyes out of the dark, three of them, trotting in
            Shot(G(36.6f, 0.55f, -13.6f), G(36.6f, 0.55f, -13.6f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.35f, 38f);
            PredatorTo(trot, way[0]);
            for (int i = 1; i < dogs.Length; i++) if (dogs[i]) DogTo(dogs[i], trot * (0.92f + 0.06f * i), way[i]);
            PlayAt(openingSounds.packCall, W(50f, -4f), 0.8f, 1.08f);
            yield return Wait(5.2f);

            // C: inside the paddock: the flock presses into the corner, bleating
            foreach (var d in dogs) if (d && d != wolf) Anim(d, 0.25f, "Alert", "Idle");
            WolfGait("Alert", 0f);
            foreach (var s in sheep) if (s) s.Startle(W(36f, -5f));
            foreach (var c in cows) if (c) c.Startle(W(36f, -5f));
            PlayAt(raidSounds.flockPanic, corner, 1f);
            Shot(G(20.6f, 3.3f, -9.8f), G(21.2f, 3.0f, -9.2f), 3f, corner + Vector3.up * 0.4f, corner + Vector3.up * 0.4f, fov: 40f);   // above the flock's heads
            yield return Wait(2.8f);

            // D: the lead dog walks the fence, testing it, low and quick
            WolfGait("Locomotion", 0f);
            PredatorTo(2.2f, W(34.2f, -8f), W(33.8f, -12.5f), W(31.5f, -16.2f));
            Shot(G(37.5f, 1.1f, -15.5f), G(37.5f, 1.1f, -15.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.35f, 42f);
            PlayAt(openingSounds.packSnarl, W(34f, -9f), 0.9f);
            yield return Wait(3.4f);

            // E: the door bangs: the farmer round the house with his rifle, at a run, and he shouts; the dogs turn and go
            Vector3 door = houseDoor ? houseDoor.position : W(21.8f, 13.6f);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            yield return Wait(0.5f);
            farmer.gameObject.SetActive(true);
            if (rifle) rifle.gameObject.SetActive(true);
            Place(farmer.transform, W(24.9f, 10.8f), W(24.4f, 6.5f));
            HoldRifle();
            Shot(G(26.2f, 1.55f, 4.0f), G(26.2f, 1.55f, 4.0f), 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 44f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(24.5f, 6.9f));
            HoldRifle();
            yield return Turn(farmer.transform, W(36f, -8f), 0.35f);
            Shout(linePackShout, farmerVoice.packShout, 2.6f);
            yield return Wait(1.4f);
            // they scatter back east, into the dark
            StopPredator();
            WolfGait("Locomotion", 0f);
            PredatorTo(packCast.runClipSpeed, W(40f, -15f), W(52f, -14f), W(66f, -10f));
            Vector3[][] away = { null, new[] { W(44f, -2.6f), W(50f, -2f), W(66f, -2f) }, new[] { W(50f, -13.2f), W(66f, 2f) } };
            for (int i = 1; i < dogs.Length; i++)
                if (dogs[i])
                {
                    dogs[i].CrossFadeInFixedTime("Locomotion", 0.15f);
                    DogTo(dogs[i], packCast.runClipSpeed * (0.95f + 0.04f * i), away[i]);
                }

            // F: over the fence, east: the dogs into the dark
            Shot(G(33f, 1.3f, -9.5f), G(33f, 1.3f, -9.5f), 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.35f, 40f);
            yield return Wait(2.6f);
            HidePack();

            // G: the farmer at the foot of the watchtower, looking out where they went
            Place(farmer.transform, W(26.3f, 5.2f), W(45f, -8f));
            HoldRifle();
            yield return LookingAfter(farmer, linePackVow, farmerVoice.packVow, clear: true);
            holding = false;
            if (rifle) rifle.gameObject.SetActive(false);
        }
    }
}
