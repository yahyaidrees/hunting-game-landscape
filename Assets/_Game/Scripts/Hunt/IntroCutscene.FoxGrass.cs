using System.Collections;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 9's opening (2026-12-22, designed on the owner's word to make the recommended choices): mid-morning, a hen
    /// scratching outside the run's north side. A fox slips out from the edge of the wheat field, rushes her and takes
    /// her, and runs north with her past the field. The farmer bangs out of the house and shouts, too late, then turns
    /// to the hunter: it's a bold one, and it will lie up somewhere with her. Same spawn-relative layout as the hunt's
    /// builder: the run x 15..19.8, z 12..16.4; the wheat field x 16.5..29.5, z 22.2..28.8.
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 9, the fox in the long grass")]
        [SerializeField] string placeFoxGrass = "Mid-morning, by the hen run";
        [SerializeField] string lineGrassShout = "Hey! Drop her! Go on, get out of it!";
        [SerializeField] string lineGrassVow = "In broad daylight... It's a bold one. It'll lie up somewhere with her. Go after it.";

        IEnumerator FoxGrassOpening()
        {
            boltSpeed = 2.2f;
            Caption?.Invoke(placeFoxGrass, 3.4f);
            var hens = Herd("Chicken");
            Vector3 henAt = W(16.9f, 17.8f);
            Place(goat.transform, henAt, W(15.9f, 18.3f));
            Anim(goat, 0f, "Idle1");
            Place(wolf.transform, W(15.3f, 24.6f), W(15.6f, 21f));
            Vector3 door = houseDoor ? houseDoor.position : W(21.8f, 13.6f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : (W(18f, 14f) - door).normalized;
            farmer.gameObject.SetActive(false);   // in the house

            // A: the hen scratching in the sun outside the run, the field beyond
            Shot(G(12.6f, 1.7f, 14.4f), G(13.0f, 1.5f, 14.9f), 4f, henAt + Vector3.up * 0.4f, henAt + Vector3.up * 0.3f, fov: 44f);
            PlayAt(openingSounds.henCluck, henAt, 0.8f);
            yield return At(3.2f);

            // B: low at the field's edge: something red slips out of the wheat, at a careful walk
            WolfGait("Locomotion", 0f);
            Vector3 fieldCam = G(13.2f, 0.45f, 19.6f);
            Shot(fieldCam, fieldCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.25f, 42f);
            yield return Move(wolf.transform, FoxProwl, new[] { W(15.6f, 21.8f), W(16.2f, 19.6f) }, onSpeed: v => wolfSpeedTarget = v);
            WolfGait("Sniff", 0f);
            yield return Wait(0.6f);

            // C: the rush: the hen bolts for the run, the fox runs her down and takes her
            foreach (var h in hens) if (h) h.Startle(wolf.transform.position);
            PlayAt(openingSounds.henPanic, henAt, 1f);
            kidRun = StartCoroutine(Bolt(henAt, W(17.6f, 16.9f)));
            Vector3 chaseCam = G(19.6f, 0.8f, 19.4f);
            Shot(chaseCam, chaseCam, 0f, Vector3.zero, Vector3.zero, goat.transform, 0.2f, 42f);
            yield return Wait(0.15f);
            WolfGait("Locomotion", 0f);
            yield return Chase(wolf.transform, goat.transform, 3.6f, 0.6f, 1.6f);
            Vector3 toHen = Flat(goat.transform.position - wolf.transform.position).normalized;
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, Ground(goat.transform.position - toHen * 0.3f), 0.35f, 0.15f));
            yield return Wait(0.22f);
            StartGrab();
            PlayOn(openingSounds.henSquawk, goat.transform, 1f);
            yield return Wait(0.5f);

            // D: away north with her, past the field's west end
            WolfGait("Locomotion", predatorRunClip);
            PredatorTo(predatorRunClip, W(14.2f, 21.5f), W(13.6f, 27.5f), W(15.2f, 33.5f), W(19.5f, 41f), W(25f, 50f));
            Vector3 northCam = G(11.4f, 1.1f, 19.2f);
            Shot(northCam, northCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 46f);
            yield return Wait(1.6f);

            // E: the farmer bursts out of the house and shouts after it
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 side = Vector3.Cross(Vector3.up, doorOut);
            // out in the yard, on whichever side the house's wall leaves open (from one side its corner filled half the frame)
            Vector3 head = door + Vector3.up * 1.45f;
            Vector3 yard = ClearShot(head, door + doorOut * 3.4f + side * 1.8f + Vector3.up * 1.45f, door + doorOut * 3.4f - side * 1.8f + Vector3.up * 1.45f,
                                     door + doorOut * 4.2f + Vector3.up * 1.5f);
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            yield return Turn(farmer.transform, W(15f, 30f), 0.35f);
            Shout(lineGrassShout, farmerVoice.grassShout, 2.4f);
            StartCoroutine(After(0.8f, () => PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f)));
            // he runs to the run's corner, too late (the whole run: the last shot starts where it ends)
            yield return YellThenRun(0.8f, W(18.5f, 19.0f), W(16.8f, 19.6f));
            StopPredator();
            wolf.gameObject.SetActive(false);
            if (goat) goat.gameObject.SetActive(false);

            // F: at the run's corner, looking north where it went
            farmer.CrossFadeInFixedTime("Idle", 0.25f);
            yield return Turn(farmer.transform, W(19.5f, 41f), 0.5f);
            yield return LookingAfter(farmer, lineGrassVow, farmerVoice.grassVow, clear: true);
        }
    }
}
