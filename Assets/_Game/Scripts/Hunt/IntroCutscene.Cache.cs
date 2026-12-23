using System.Collections;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 8's opening (2026-12-21, designed on the owner's word to make the recommended choices): in the first grey
    /// light a jackal digs at the foot of the big rock north of the farm, pushes earth over something, looks up, and
    /// trots off west. That dusk the farmer kneels at the hen run's north side by a hole dug under the wire, then
    /// looks out west: it buried the hen, and it will be back for it. Same spawn-relative layout as the cache's builder:
    /// the cache at (-9.6, 25.2) in the rock's lee, the dig at (17, 16.45), the hen run x 15..19.8, z 11..16.4.
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 8, the cache")]
        [SerializeField] string placeCacheDawn = "First light, by the big rock";
        [SerializeField] string placeCacheDusk = "That evening, at the hen run";
        [SerializeField] string lineCacheFind = "Dug right under the wire... and not a feather plucked. It carried her off whole.";
        [SerializeField] string lineCacheVow = "It's buried her somewhere, to come back for. Find where... and be there first.";

        IEnumerator CacheOpening()
        {
            Caption?.Invoke(placeCacheDawn, 3.4f);
            farmer.gameObject.SetActive(false);
            Vector3 mound = W(-9.6f, 25.2f), feedAt = W(-8.75f, 25.2f);
            // a step nearer the mound than where it feeds, so its front paws come down on the heap's edge
            Vector3 digAt = Vector3.Lerp(feedAt, mound, 0.25f);
            Place(wolf.transform, digAt, mound);
            // the earth goes up and back from under its chest, between the front paws, past its hind legs
            if (digDirt) DigDirtAt(Vector3.Lerp(digAt, mound, 0.4f), feedAt - mound);

            // A: low and side-on from the south, the rock behind: its front paws going in turn, earth flying (from the
            // south-east, behind its shoulder, the paws were hidden and it read as a dog standing about)
            Vector3 digCam = G(-8.7f, 0.42f, 23.0f), lowCam = G(-6.0f, 0.6f, 22.4f);
            Vector3 paws = Vector3.Lerp(digAt, mound, 0.35f);
            Shot(digCam, digCam + new Vector3(0.35f, 0f, 0.1f), 5f, paws + Vector3.up * 0.28f, paws + Vector3.up * 0.24f, fov: 36f);
            // nose down at the earth, then the front paws going in turn (the builder's Jackal_Dig: Meshy has no dig)
            WolfGait("Sniff", 0f);
            yield return Wait(0.5f);
            WolfGait("Dig", 0f, 0.25f);
            yield return Wait(0.2f);
            if (digDirt) { digDirt.gameObject.SetActive(true); digDirt.Play(); }
            PlayAt(openingSounds.dig, mound, 1f);
            yield return Wait(3f);
            if (digDirt) digDirt.Stop();

            // its head comes up; it looks round, and goes, north of the rock and away west
            WolfGait("Alert", 0.2f);
            yield return Wait(1.3f);
            WolfGait("Locomotion", 0f);
            PredatorTo(2.4f, W(-8.4f, 29.6f), W(-16f, 32f), W(-30f, 37f));
            Shot(lowCam + Vector3.up * 0.2f, lowCam + Vector3.up * 0.2f, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 40f);
            yield return Wait(3.2f);
            StopPredator();
            wolf.gameObject.SetActive(false);
            if (digDirt) digDirt.gameObject.SetActive(false);

            // B: dusk at the hen run: the farmer comes out from the house and kneels beside the hole under the north wire.
            // Owner's review, 2026-12-22: at the west wire, square to it with the hole under him and the hen house right
            // behind the wire, he seemed to be looking into the coop. Now the dig is on the open north side, he kneels at
            // its east edge with the hole in front of him, and the close shot looks along the wire, the coop out of frame
            Caption?.Invoke(placeCacheDusk, 3.2f);
            Vector3 hole = W(17.0f, 16.45f);
            Vector3 kneel = W(17.65f, 16.95f);
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, W(21.2f, 18.4f), kneel);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            // from the west along the run's north side, the house behind: he walks toward us to the hole
            Vector3 cam = G(11.8f, 1.4f, 18.6f);
            Shot(cam, cam + new Vector3(0.4f, 0f, -0.1f), 5f, kneel + Vector3.up * 0.9f, hole + Vector3.up * 0.3f, fov: 40f);
            yield return Wait(0.4f);
            yield return FarmerTo(1.1f, "Walk", kneel);
            yield return Turn(farmer.transform, hole, 0.3f);
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            StartCoroutine(After(1.3f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            yield return Wait(1.4f);
            // close and low from the north-west: the scrape and its spoil in front, his hands in the dug earth, his face
            // over it, the wire running away behind (from the north along the west wire his back hid the hole and the hen
            // house filled the frame)
            Vector3 close = G(14.95f, 1.0f, 17.6f);   // (from 2 m and 0.8 m up his head was cut off)
            Vector3 hands = Vector3.Lerp(kneel, hole, 0.5f);
            Shot(close, close + new Vector3(0.1f, 0f, 0.1f), 3f, hands + Vector3.up * 0.5f, hands + Vector3.up * 0.46f, fov: 42f);
            Say(lineCacheFind, 3f, farmerVoice.cacheFind);
            yield return Wait(farmerVoice.cacheFind ? farmerVoice.cacheFind.length + 0.4f : 3.4f);

            // C: up on his feet, he looks west toward the rock
            farmer.CrossFadeInFixedTime("Idle", 0.4f);
            yield return Wait(0.5f);
            yield return Turn(farmer.transform, mound, 0.6f);
            yield return LookingAfter(farmer, lineCacheVow, farmerVoice.cacheVow, clear: true);
        }
    }
}
