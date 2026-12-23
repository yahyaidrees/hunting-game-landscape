using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Animals;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 10's opening (2026-12-22, designed on the owner's word to make the recommended choices; staged anew
    /// 2026-12-23, owner: the dogs and goats ran through the wood rails and the farmer through the walls): noon at the
    /// goat pen, whose west side is still torn from the first night. The scarred leader and two of his dogs come down
    /// from the north, bold in daylight, and stare in over the rail. They go round the pen's ends; the goats break out
    /// through the torn side, one behind another, and run south-east between the pond and the paddock with the dogs
    /// after them, toward the woods. The farmer bursts out of the house and comes round it to an empty pen, and turns to
    /// the hunter. Nobody goes through or over a rail: the way out is the gap by the pen's south-west post, between it
    /// and the hanging rail (z 4.1..4.7). Same spawn-relative layout as the hunt's builder: the pen x 5..9, z 4..8; the
    /// trough and the hay along its east side; the camp's logs to x 3.2; the pond x 2.6..9.4, z -9.5..-4.5; the
    /// paddock's west fence x 13.4..14 down to z -13.4; the woods about (66, -60).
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

        const float DogLope = 4f, DogChase = 4.8f, GoatBolt = 4.3f, GoatRunClipSpeed = 3.2f;   // m/s

        // the runs under way: stopped at a cut, where everyone is put on ahead
        readonly List<Coroutine> runs = new List<Coroutine>();
        void StopRuns()
        {
            foreach (var r in runs) if (r != null) StopCoroutine(r);
            runs.Clear();
            StopPredator();
        }

        IEnumerator GoatsOpening()
        {
            ShowSigns(false);   // no hair on the post and no prints yet
            Caption?.Invoke(placeGoats, 3.4f);
            var goats = Herd("Goat").Take(3).ToArray();
            Vector3 pen = W(7f, 6f);
            // the lead dog is the scarred one today: his coat, a little bigger
            if (leaderCoat)
                foreach (var r in wolf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    r.sharedMaterials = r.sharedMaterials.Select(_ => leaderCoat).ToArray();
            wolf.transform.localScale *= 1.12f;
            var dogs = new[] { wolf, packDogs.Length > 0 ? packDogs[0] : null, packDogs.Length > 1 ? packDogs[1] : null };
            farmer.gameObject.SetActive(false);   // in the house
            foreach (var d in dogs) if (d) d.gameObject.SetActive(false);   // not here yet
            Vector3[] stand = { W(5.9f, 5.3f), W(8.0f, 6.5f), W(6.3f, 7.0f) };
            for (int i = 0; i < goats.Length; i++) goats[i].PlaceAt(stand[i], Frame.eulerAngles.y + 60f + 110f * i, new Vector2(0.5f, 0.5f));

            // A: the pen in the noon sun from the camp side, its torn rails, the goats in it, the house beyond
            Shot(G(1.2f, 1.7f, 2.2f), G(1.8f, 1.6f, 2.8f), 4f, pen + Vector3.up * 0.4f, pen + Vector3.up * 0.4f, fov: 44f);
            PlayAt(goatBleat, pen, 0.6f, 1.1f);
            yield return At(2.9f);

            // B: low on the grass north of it: three dogs come loping in between the rocks, the scarred one ahead
            PlayAt(openingSounds.packCall, W(5f, 16f), 0.9f);
            Vector3[] from = { W(5.0f, 21.4f), W(6.9f, 22.6f), W(3.2f, 23.0f) };
            Vector3[] mid = { W(5.2f, 17f), W(6.4f, 17.6f), W(3.3f, 18f) }, near = { W(6.0f, 11.8f), W(8.2f, 12.6f), W(4.2f, 12.4f) };
            var bend = new BodyBend[dogs.Length];
            for (int i = 0; i < dogs.Length; i++)
            {
                if (!dogs[i]) continue;
                dogs[i].gameObject.SetActive(true);
                bend[i] = Bend(dogs[i]);
                RunOn(dogs[i], from[i], mid[i], DogLope);
                if (i == 0) PredatorTo(DogLope, mid[i], near[i]);
                else runs.Add(DogTo(dogs[i], DogLope * (0.97f + 0.02f * i), mid[i], near[i]));
            }
            Vector3 low = G(2.4f, 0.7f, 12.2f);   // (west of their way: nothing stands between, and they come on past it)
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.45f, 30f);
            yield return Wait(2.2f);

            // C: past his shoulder: he stands at the rail and stares in; the goats have drawn back, their eyes on him
            StopRuns();
            Vector3[] rail = { W(7.0f, 9.3f), W(9.0f, 10.3f), W(4.8f, 9.9f) };
            Vector3[] huddle = { W(5.9f, 5.0f), W(6.9f, 5.1f), W(7.8f, 5.6f) };
            var herd = new Animator[goats.Length];
            for (int i = 0; i < goats.Length; i++)
            {
                // the goats' own day stops here (they get it back when the opening ends)
                goats[i].enabled = false;
                heldStill.Add(goats[i]);
                herd[i] = goats[i].GetComponentInChildren<Animator>();
                Place(goats[i].transform, huddle[i], rail[0] + (huddle[i] - huddle[1]) * 0.6f);
                herd[i].speed = 1f;
                Anim(herd[i], 0f, i == 1 ? "IdleBaaa" : "IdleBreathe", "IdleLookAround");
                var eyes = Bend(herd[i]);
                if (eyes) eyes.Look(wolf.transform);
            }
            for (int i = 0; i < dogs.Length; i++)
            {
                if (!dogs[i]) continue;
                Place(dogs[i].transform, rail[i], huddle[1]);
                speeds[dogs[i].transform] = 0f;
                if (i > 0) { DogSpeed(dogs[i], 0f); Anim(dogs[i], 0f, "Alert", "Idle"); }
                if (bend[i]) bend[i].Look(goats.Length > 1 ? goats[1].transform : null);
            }
            wolfSpeed = 0f;
            WolfGait("Alert", 0f, 0f);
            Vector3 shoulder = G(8.15f, 1.0f, 11.0f);
            Shot(shoulder, shoulder + (W(8.05f, 10.8f) - W(8.15f, 11.0f)), 2f, W(6.7f, 6.2f) + Vector3.up * 0.55f, W(6.7f, 6.2f) + Vector3.up * 0.55f, fov: 38f);
            PlayAt(goatBleat, pen, 0.9f, 1.15f);
            yield return Wait(0.8f);
            PlayAt(openingSounds.packSnarl, wolf.transform.position, 1f);
            yield return Wait(0.7f);

            // the rush: he breaks for the pen's end, and the goats turn
            Vector3[] round = { W(5.6f, 9.3f), W(4.3f, 8.5f), W(3.95f, 7.0f), W(3.9f, 5.2f), W(3.9f, 3.0f), W(4.6f, 0.8f), W(7.0f, -1.8f), W(10.2f, -4.4f) };
            WolfGait("Locomotion", 0f, 0.15f);
            PredatorTo(DogLope, round);
            for (int i = 0; i < goats.Length; i++) StartCoroutine(Turn(goats[i].transform, W(4f, 4.4f), 0.45f + 0.06f * i));
            yield return Wait(0.5f);

            // D: low by the gap: out they come one behind another, and he is round the corner after them, his dogs too
            StopRuns();
            PlayAt(goatBleat, W(5f, 4.5f), 1f, 1.2f);
            Vector3 gap = W(5.0f, 4.42f), gapOut = W(4.3f, 4.0f);
            Vector3[] start = { W(5.9f, 4.65f), W(7.7f, 4.9f), W(8.35f, 6.6f) };
            Vector3[] inside = { W(5.45f, 4.5f), W(6.2f, 4.6f), W(6.7f, 4.8f) };
            for (int i = 0; i < goats.Length; i++)
            {
                var eyes = Bend(herd[i]);
                if (eyes) eyes.LookAhead();
                Place(goats[i].transform, start[i], inside[i]);
                speeds[goats[i].transform] = GoatBolt * 0.8f;
                float side = 0.35f * (i - 1);   // not all in one another's steps
                runs.Add(GoatTo(goats[i], herd[i], GoatBolt * (1f + 0.02f * i), inside[i], gap, gapOut, W(3.95f + side * 0.4f, 2.8f), W(4.6f + side, 0.8f - side),
                                W(7.0f + side, -1.8f - side), W(10.2f + side, -4.4f)));
            }
            if (dogs[0]) { RunOn(dogs[0], W(6.3f, 9.35f), round[0], 2.8f); PredatorTo(DogLope * 1.05f, round); }
            if (dogs[2]) { RunOn(dogs[2], W(7.7f, 9.6f), W(6.3f, 9.45f), 2.8f); runs.Add(DogTo(dogs[2], DogLope, new[] { W(6.3f, 9.45f) }.Concat(round).ToArray())); }
            if (dogs[1])
            {
                RunOn(dogs[1], W(9.6f, 9.9f), W(10.6f, 9.0f), 2.8f);
                runs.Add(DogTo(dogs[1], DogLope, W(10.6f, 9.0f), W(11.7f, 7.4f), W(11.85f, 5.0f), W(11.2f, 2.6f), W(9.8f, 0.2f), W(10.4f, -3.5f), W(11.4f, -7f)));
            }
            foreach (var b in bend) if (b) b.LookAhead();
            Vector3 gapCam = G(1.7f, 0.85f, 0.7f);
            Shot(gapCam, gapCam, 0f, Vector3.zero, Vector3.zero, goats.Length > 1 ? goats[1].transform : wolf.transform, 0.45f, 42f);
            yield return Wait(2.1f);

            // E: down the lane between the pond and the paddock: they stream past, the dogs behind, and away to the woods
            StopRuns();
            Vector3[] laneAt = { W(10.6f, -6.2f), W(10.0f, -4.6f), W(11.3f, -3.4f) };
            for (int i = 0; i < goats.Length; i++)
            {
                float side = 0.4f * (i - 1);
                RunOn(goats[i].transform, laneAt[i], W(11.3f + side, -9f), GoatBolt);
                runs.Add(GoatTo(goats[i], herd[i], GoatBolt * (1f + 0.02f * i), W(11.3f + side, -9f), W(12.0f + side * 0.6f, -13.5f), W(14.4f + side, -18f), W(21f + side, -25f), W(48f, -46f)));
            }
            Vector3[] behind = { W(9.9f, -1.6f), W(11.2f, 0.2f), W(9.4f, 0.9f) };
            for (int i = 0; i < dogs.Length; i++)
            {
                if (!dogs[i]) continue;
                float side = 0.45f * (i == 0 ? 0f : i == 1 ? 1f : -1f);
                Vector3[] lane = { W(11.2f + side, -8f), W(11.9f + side * 0.6f, -13.5f), W(14.2f + side, -18f), W(21f + side, -25f), W(48f, -46f) };
                RunOn(dogs[i], behind[i], lane[0], DogChase);
                if (i == 0) PredatorTo(DogChase, lane); else runs.Add(DogTo(dogs[i], DogChase * (0.96f + 0.03f * i), lane));
            }
            PlayAt(openingSounds.packCall, W(11f, -6f), 0.9f, 1.05f);
            Vector3 laneCam = G(9.6f, 0.9f, -18.5f);
            Shot(laneCam, laneCam, 0f, Vector3.zero, Vector3.zero, goats.Length > 1 ? goats[1].transform : wolf.transform, 0.5f, 40f);
            yield return Wait(3.4f);
            StopRuns();
            HidePack();
            HideGoats();
            ShowSigns(true);   // what they have left behind

            // F: the farmer bursts out of the house, runs to where he can see the pen, and shouts after them
            Vector3 door = houseDoor ? houseDoor.position : W(23.6f, 18.8f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : Vector3.forward;
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 yard = G(18.5f, 1.45f, 19.6f);
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.35f, 36f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(22.5f, 19.75f), W(21.1f, 19.3f));
            StartCoroutine(Turn(farmer.transform, W(12f, 10f), 0.3f));
            Shout(lineGoatShout, farmerVoice.goatShout, 2.4f);
            yield return Wait(1.0f);
            PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f);
            var run = StartCoroutine(FarmerTo(FarmerRunClipSpeed, "Run", W(18.6f, 17.9f), W(14.4f, 17.6f)));
            yield return Wait(1.05f);
            StopCoroutine(run);

            // G: the pen as we first saw it, empty now: he runs up to its far rail and looks in, then away south-east,
            // where they went
            Place(farmer.transform, W(11.0f, 12.2f), W(9.6f, 10.5f));
            speeds[farmer.transform] = FarmerRunClipSpeed;
            Shot(G(2.4f, 1.65f, 2.4f), G(3.0f, 1.55f, 3.0f), 4f, W(7.6f, 7.4f) + Vector3.up * 0.75f, W(7.9f, 7.9f) + Vector3.up * 0.9f, fov: 36f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(9.6f, 10.5f), W(8.3f, 9.1f));
            yield return Turn(farmer.transform, W(7.2f, 5.5f), 0.35f);
            yield return Wait(0.6f);
            yield return Turn(farmer.transform, W(40f, -40f), 0.6f);
            yield return LookingAfter(farmer, lineGoatVow, farmerVoice.goatVow, clear: true);
        }

        // They are out in the woods now: the hunt puts them there as it begins. Also when this opening is skipped, or was
        // seen before: else they stood in the pen while the briefing says they have run.
        void HideGoats()
        {
            foreach (var g in Herd("Goat")) g.gameObject.SetActive(false);
        }

        // put somewhere already running (after a cut)
        void RunOn(Transform who, Vector3 at, Vector3 toward, float speed)
        {
            Place(who, at, toward);
            speeds[who] = speed;
        }

        void RunOn(Animator dog, Vector3 at, Vector3 toward, float speed)
        {
            RunOn(dog.transform, at, toward, speed);
            if (dog == wolf)
            {
                wolfSpeed = wolfSpeedTarget = speed;
                wolfState = "Locomotion";
            }
            else DogSpeed(dog, speed);
            dog.CrossFadeInFixedTime("Locomotion", 0f);
        }

        // one of the pen's goats at a run, along a curve like the others' (its own runs are straight lines, over the rails)
        Coroutine GoatTo(Livestock goat, Animator body, float speed, params Vector3[] path)
        {
            Anim(body, 0.15f, "Run");
            return StartCoroutine(Move(goat.transform, speed, path, stop: false, onSpeed: v => body.speed = Mathf.Clamp(v / GoatRunClipSpeed, 0.7f, 1.6f)));
        }
    }
}
