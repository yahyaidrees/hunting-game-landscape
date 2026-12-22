using System.Collections;
using System.Linq;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 10's opening (2026-12-22, designed on the owner's word to make the recommended choices): noon at the goat
    /// pen. The three goats graze; the scarred leader and two of his dogs come down from the north, bold in daylight,
    /// and rush the pen. The goats jump the low south rail and bolt south-east past the pond and the paddock, the dogs
    /// after them, toward the woods. The farmer runs out of the house shouting, to an empty pen, and turns to the
    /// hunter. Same spawn-relative layout as the hunt's builder: the pen at (7, 6), 4 m square; the woods about (66, -60).
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 10, the pack leader")]
        [SerializeField] string placeGoats = "Noon, at the goat pen";
        [SerializeField] string lineGoatShout = "Hey! Get off them! Go on, get away!";
        [SerializeField] string lineGoatVow = "That was him. The scarred one, in broad daylight... He's run my goats into the woods. " +
                                              "Take the dog and bring them home, all three. Then finish him.";
        [Tooltip("The scarred leader's coat, put on the pack's lead dog for this opening.")]
        [SerializeField] Material leaderCoat;

        IEnumerator GoatsOpening()
        {
            Caption?.Invoke(placeGoats, 3.4f);
            var goats = Herd("Goat");
            Vector3 pen = W(7f, 6f);
            // the lead dog is the scarred one today: his coat, a little bigger
            if (leaderCoat)
                foreach (var r in wolf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(_ => leaderCoat).ToArray();
            wolf.transform.localScale *= 1.12f;

            var dogs = new[] { wolf, packDogs.Length > 0 ? packDogs[0] : null, packDogs.Length > 1 ? packDogs[1] : null };
            Vector3[] from = { W(5.5f, 24f), W(8.5f, 25.5f), W(2.5f, 23f) };
            Vector3[] stop = { W(6.8f, 9.4f), W(8.8f, 10.1f), W(4.9f, 9.6f) };   // up to the north rail
            for (int i = 0; i < dogs.Length; i++)
            {
                if (!dogs[i]) continue;
                dogs[i].gameObject.SetActive(true);
                Place(dogs[i].transform, from[i], stop[i]);
                dogs[i].CrossFadeInFixedTime("Locomotion", 0f);
                if (i > 0) DogSpeed(dogs[i], 0f);
            }
            wolfState = "Locomotion";
            farmer.gameObject.SetActive(false);   // in the house
            // the goats spread over the pen, grazing
            Vector3[] graze = { W(5.8f, 5.2f), W(8.2f, 6.4f), W(6.0f, 7.0f) };   // (clear of shot B's line)
            for (int i = 0; i < goats.Length && i < graze.Length; i++)
                if (goats[i]) goats[i].PlaceAt(graze[i], Frame.eulerAngles.y + 60f + 110f * i, new Vector2(1.4f, 1.4f));

            // they are on their way from the start (shot A is long enough for them to reach the rail in B)
            const float trot = 3.0f;
            PredatorTo(trot, stop[0]);
            for (int i = 1; i < dogs.Length; i++) if (dogs[i]) DogTo(dogs[i], trot * (0.94f + 0.05f * i), stop[i]);

            // A: the pen in the noon sun from the camp side, the goats grazing, the house beyond
            Shot(G(1.2f, 1.7f, 2.2f), G(1.8f, 1.6f, 2.8f), 4f, pen + Vector3.up * 0.4f, pen + Vector3.up * 0.4f, fov: 44f);
            PlayAt(goatBleat, pen, 0.6f, 1.1f);
            yield return At(2.6f);

            // B: over the pen's south rail, the goats below: three dogs coming down from the north, the scarred one leading
            PlayAt(openingSounds.packCall, W(5f, 16f), 0.9f);
            Vector3 low = G(8.1f, 1.45f, 2.0f);   // over the south rail, off its middle post, the goats below
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.35f, 33f);
            yield return Wait(3.8f);

            // C: the rush: the goats bolt over the low south rail, away from them
            foreach (var g in goats) if (g) g.Startle(wolf.transform.position);
            PlayAt(openingSounds.packSnarl, wolf.transform.position, 1f);
            PlayAt(goatBleat, pen, 1f, 1.2f);
            StopPredator();
            WolfGait("Locomotion", 0f);
            PredatorTo(packCast.runClipSpeed * 0.8f, W(7.2f, 8.6f));
            for (int i = 1; i < dogs.Length; i++)
                if (dogs[i]) DogTo(dogs[i], packCast.runClipSpeed * 0.75f, stop[i] + (pen - stop[i]).normalized * 2.2f);
            yield return Wait(0.35f);
            Vector3[] over = { W(5.9f, 2.6f), W(7.6f, 2.4f), W(6.8f, 2.9f) };
            Vector3[] away = { W(9.5f, -6f), W(11.2f, -5.2f), W(10.4f, -7.4f) };
            for (int i = 0; i < goats.Length && i < over.Length; i++)
                if (goats[i]) StartCoroutine(GoatBolt(goats[i], 0.12f * i, over[i], away[i], W(22f + 2f * i, -26f - 1.5f * i), W(48f, -46f - 3f * i)));
            Vector3 railCam = G(3.4f, 0.9f, -0.6f);
            Shot(railCam, railCam, 0f, Vector3.zero, Vector3.zero, goats.Length > 1 && goats[1] ? goats[1].transform : wolf.transform, 0.45f, 46f);
            yield return Wait(1.1f);
            // over the rail after them
            StopPredator();
            PredatorTo(packCast.runClipSpeed * 0.85f, W(7f, 2f), W(10f, -6f), W(22f, -25f), W(48f, -46f));
            for (int i = 1; i < dogs.Length; i++)
                if (dogs[i]) DogTo(dogs[i], packCast.runClipSpeed * (0.8f + 0.04f * i), W(5f + 3f * i, 2.4f), W(9f + 1.5f * i, -6.5f), W(22f, -27f), W(48f, -48f));
            yield return Wait(1.6f);

            // D: wide, from the pond's bank: goats and dogs streaming away south-east past the paddock, toward the woods
            Shot(G(1.0f, 1.9f, -14.5f), G(1.4f, 2.1f, -14.8f), 3.5f, W(8f, -1f) + Vector3.up * 0.6f, W(24f, -25f) + Vector3.up * 0.6f, fov: 46f);
            yield return Wait(3.5f);
            StopPredator();
            HidePack();
            foreach (var g in goats) if (g) g.gameObject.SetActive(false);   // out in the woods now (the hunt puts them there)

            // E: the farmer out of the house at a run, shouting after them
            Vector3 door = houseDoor ? houseDoor.position : W(21.8f, 13.6f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : (W(18f, 14f) - door).normalized;
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 side = Vector3.Cross(Vector3.up, doorOut);
            Vector3 head = door + Vector3.up * 1.45f;
            Vector3 yard = ClearShot(head, door + doorOut * 3.4f + side * 1.8f + Vector3.up * 1.45f, door + doorOut * 3.4f - side * 1.8f + Vector3.up * 1.45f,
                                     door + doorOut * 4.2f + Vector3.up * 1.5f);
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            yield return Turn(farmer.transform, W(10f, -6f), 0.35f);
            Shout(lineGoatShout, farmerVoice.goatShout, 2.4f);
            StartCoroutine(After(0.8f, () => PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f)));
            var run = StartCoroutine(YellThenRun(0.8f, W(13f, 9.6f), W(9.6f, 8.4f)));
            yield return Wait(2.2f);   // off toward the pen: cut before he is out of the frame
            StopCoroutine(run);

            // F: at the empty pen, looking south-east where they went
            Place(farmer.transform, W(9.6f, 8.4f), W(40f, -40f));
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.25f);
            yield return Turn(farmer.transform, W(40f, -40f), 0.5f);
            yield return LookingAfter(farmer, lineGoatVow, farmerVoice.goatVow, clear: true);
        }

        // a goat jumps the rail and runs, leg by leg of its way, after a moment's start
        IEnumerator GoatBolt(Game.Animals.Livestock goat, float delay, params Vector3[] path)
        {
            yield return Wait(delay);
            foreach (var p in path)
            {
                if (!goat || !goat.gameObject.activeInHierarchy) yield break;
                Vector3 d = p - goat.transform.position; d.y = 0f;
                float seconds = d.magnitude / 3f + 0.5f;
                goat.RunTo(p, seconds);
                float until = Time.time + seconds;
                while (Time.time < until && goat && (Flat(goat.transform.position - p)).magnitude > 0.6f) yield return null;
            }
        }
    }
}
