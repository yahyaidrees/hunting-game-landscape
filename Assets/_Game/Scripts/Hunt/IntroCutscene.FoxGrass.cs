using System.Collections;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 9's opening (2026-12-22, designed on the owner's word to make the recommended choices; staged anew
    /// 2026-12-23, owner: "the fox rotates and walks toward the hen enclosure", "not good and not realistic"):
    /// mid-morning, a hen scratching outside the run's north side. A fox comes along the foot of the field wall at a
    /// trot, sees her, sinks, and creeps up on her a paw at a time, its eyes never leaving her; the rush, the pounce, and
    /// it is away with her round the wall's end and north past the field. It goes one way all through: it never turns on
    /// the spot, and nothing stands in its line. The farmer bangs out of the house and shouts, too late, then turns to
    /// the hunter: it's a bold one, and it will lie up somewhere with her. Same spawn-relative layout as the hunt's
    /// builder: the run x 15..19.8, z 12..16.4; the farmhouse's north wall from (21.5, 17.6) to (28, 19.9), its door at
    /// (23.6, 18.8); the field's dry-stone wall x 15.4..30.6, z 20.9..21.9, with a lane between the two.
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 9, the fox in the long grass")]
        [SerializeField] string placeFoxGrass = "Mid-morning, by the hen run";
        [SerializeField] string lineGrassShout = "Hey! Drop her! Go on, get out of it!";
        [SerializeField] string lineGrassVow = "In broad daylight... It's a bold one. It'll lie up somewhere with her. Go after it.";

        const float FoxTrotting = 1.45f, FoxCreeping = 0.32f, FoxRushing = 4.4f;   // m/s

        IEnumerator FoxGrassOpening()
        {
            boltSpeed = 2.2f;
            ShowSigns(false);   // no feathers and no prints yet
            Caption?.Invoke(placeFoxGrass, 3.4f);
            var hens = Herd("Chicken");
            Vector3 henAt = W(17.75f, 17.9f);
            Place(goat.transform, henAt, W(16.9f, 18.8f));
            Anim(goat, 0f, "Idle1");
            Place(wolf.transform, W(26.5f, 20.25f), W(25f, 20.1f));   // in the lane, on its way
            var fox = Bend(wolf);
            Vector3 door = houseDoor ? houseDoor.position : W(23.6f, 18.8f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : Vector3.forward;
            farmer.gameObject.SetActive(false);   // in the house

            // A: the hen scratching in the sun outside the run
            Shot(G(14.8f, 1.2f, 19.9f), G(15.2f, 1.05f, 19.6f), 4f, henAt + Vector3.up * 0.25f, henAt + Vector3.up * 0.2f, fov: 28f);
            PlayAt(openingSounds.henCluck, henAt, 0.8f);
            yield return At(3.2f);

            // B: low in the lane between the field wall and the house: a fox, coming along the wall at a trot. It sees
            // her: its head comes round, and it sinks out of the trot into a crawl
            WolfGait("Trot", 0f, 0f);
            speeds[wolf.transform] = wolfSpeed = FoxTrotting;
            Vector3 laneCam = G(20.5f, 0.42f, 18.95f);
            Shot(laneCam, laneCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.26f, 30f);
            StartCoroutine(After(1.7f, () => { if (fox) fox.Look(goat.transform); }));
            yield return Move(wolf.transform, FoxTrotting, new[] { W(25f, 20.1f), W(23f, 19.95f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);
            WolfGait("Sneak", FoxCreeping, 0.45f);
            yield return Move(wolf.transform, FoxCreeping, new[] { W(22.5f, 19.85f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // C: beside it, low against the wall: the stalk, one paw at a time, the head level and still
            Place(wolf.transform, W(21.75f, 19.65f), W(20.6f, 19.2f));
            Vector3 creepCam = G(20.45f, 0.3f, 17.6f);
            Shot(creepCam, creepCam + (W(20.1f, 17.6f) - W(20.45f, 17.6f)), 4f, Vector3.zero, Vector3.zero, wolf.transform, 0.2f, 32f);
            yield return Move(wolf.transform, FoxCreeping, new[] { W(20.6f, 19.2f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);

            // D: past the hen, who has seen nothing: it creeps in behind her, beside a tuft of grass, and stops in mid-step
            Place(wolf.transform, W(20.55f, 19.65f), henAt);
            Vector3 henCam = G(16.1f, 0.42f, 18.75f), both = Vector3.Lerp(henAt, W(20.3f, 19.5f), 0.3f) + Vector3.up * 0.18f;
            Shot(henCam, henCam, 0f, both, both, fov: 28f);
            yield return Move(wolf.transform, FoxCreeping, new[] { W(20.3f, 19.5f) }, onSpeed: v => wolfSpeedTarget = v);
            Anim(goat, 0.2f, "Idle2", "IdleLookAround");   // her head comes up
            yield return Wait(0.55f);

            // the rush: out of the crouch into a run; the hen bolts along the run, the others beat about inside it
            foreach (var h in hens) if (h) h.Startle(wolf.transform.position);
            PlayAt(openingSounds.henPanic, henAt, 1f);
            kidRun = StartCoroutine(Bolt(W(15.4f, 17.6f)));
            WolfGait("Locomotion", 0f, 0.14f);
            // E: across the yard, side on
            Vector3 chaseCam = G(17.5f, 0.55f, 20.55f);
            StartCoroutine(After(0.3f, () => Shot(chaseCam, chaseCam, 0f, Vector3.zero, Vector3.zero, goat.transform, 0.16f, 40f)));
            yield return Chase(wolf.transform, goat.transform, FoxRushing, 1.5f, 1.4f);
            yield return Pounce();
            StartGrab();
            PlayOn(openingSounds.henSquawk, goat.transform, 1f);
            yield return Wait(0.22f);   // its head comes up with her

            // F: away with her, on round the wall's end and north past the field
            WolfGait("Locomotion", 0f, 0.22f);
            if (fox) fox.LookAhead();
            PredatorTo(3.8f, W(15.4f, 18.5f), W(14.2f, 20.4f), W(13.7f, 23.5f), W(13.6f, 27.5f), W(15.2f, 33.5f), W(19.5f, 41f), W(25f, 50f));
            yield return Wait(0.45f);
            ShowSigns(true);   // what it has left behind
            Vector3 northCam = G(10.7f, 0.8f, 23.2f);
            Shot(northCam, northCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 40f);
            yield return Wait(2.1f);

            // G: the farmer bursts out of the house and shouts after it, over the field (from up the lane ahead of him:
            // his face, and the door he came out of)
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 lane = G(18.6f, 1.45f, 19.3f);
            Shot(lane, lane, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.35f, 34f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(23.1f, 19.6f), W(22.4f, 19.9f));
            StartCoroutine(Turn(farmer.transform, W(14.5f, 28f), 0.3f));
            Shout(lineGrassShout, farmerVoice.grassShout, 2.4f);
            yield return Wait(1.25f);
            PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f);
            var run = StartCoroutine(FarmerTo(FarmerRunClipSpeed, "Run", W(20.8f, 20.15f), W(18.2f, 20.1f), W(15.6f, 19.6f)));
            yield return Wait(0.95f);
            StopCoroutine(run);
            StopPredator();
            wolf.gameObject.SetActive(false);
            if (goat) goat.gameObject.SetActive(false);

            // H: he comes to the wall's end and stops, looking north where it went
            Place(farmer.transform, W(17.3f, 19.4f), W(15.6f, 19.6f));
            speeds[farmer.transform] = FarmerRunClipSpeed;
            Shot(G(13.6f, 1.6f, 23.0f), G(13.9f, 1.6f, 22.8f), 5f, Vector3.zero, Vector3.zero, farmer.transform, 1.4f, 38f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(15.6f, 19.6f), W(14.5f, 20.2f));
            yield return Turn(farmer.transform, W(19.5f, 41f), 0.5f);
            yield return LookingAfter(farmer, lineGrassVow, farmerVoice.grassVow, clear: true);
        }

        // The pounce, at a run: up and over onto her, wherever she has got to, so that its jaws are on her as the clip
        // bites (0.54 s in, as it lands; it bit at the top of its leap). It leaves the ground at the speed it comes in at
        // and lands nearly still.
        IEnumerator Pounce()
        {
            const float bite = 0.54f, reach = 0.34f;   // when the jaws close, and how far ahead of its middle
            var me = wolf.transform; var prey = goat.transform;
            speeds.TryGetValue(me, out float v);
            Vector3 from = me.position, last = prey.position, run = Vector3.zero;
            Quaternion r0 = me.rotation;
            WolfGait("Attack", v, 0.1f);
            for (float t = 0f; t < bite; t += Time.deltaTime)
            {
                float dt = Mathf.Max(1e-4f, Time.deltaTime), u = t / bite;
                run = Vector3.Lerp(run, (prey.position - last) / dt, 1f - Mathf.Exp(-dt / 0.08f));
                last = prey.position;
                Vector3 at = prey.position + run * (bite - t), dir = Flat(at - from).normalized, to = at - dir * reach;
                float far = Mathf.Max(0.3f, Vector3.Dot(to - from, dir));
                float leave = Mathf.Min(3f, v * bite / far), u2 = u * u, u3 = u2 * u;
                float s = (u3 - 2f * u2 + u) * leave + (3f * u2 - 2f * u3) + (u3 - u2) * 0.25f;
                Vector3 p = Ground(from + dir * (far * s)) + Vector3.up * (0.07f * Mathf.Sin(u * Mathf.PI));
                me.SetPositionAndRotation(p, Quaternion.Slerp(r0, Quaternion.LookRotation(dir), Mathf.SmoothStep(0f, 1f, u / 0.5f)));
                yield return null;
            }
            me.position = Ground(me.position);
            speeds[me] = 1f;
        }
    }
}
