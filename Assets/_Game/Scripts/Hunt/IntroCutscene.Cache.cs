using System.Collections;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 8's opening (2026-12-21, designed on the owner's word to make the recommended choices): in the first grey
    /// light a jackal digs at the foot of the big rock north of the farm, pushes earth over something, looks up, and
    /// trots off west. That dusk the farmer kneels at the hen run's west side by a hole dug under the wire, then
    /// looks out west: it buried the hen, and it will be back for it. Same spawn-relative layout as the cache's builder:
    /// the cache at (-9.6, 25.2) in the rock's lee, the hen run x 15..19.8, z 12..16.4.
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
            Place(wolf.transform, feedAt, mound);
            if (digDirt) { digDirt.transform.position = Vector3.Lerp(feedAt, mound, 0.6f); digDirt.gameObject.SetActive(false); }

            // A: low from the south-east, the rock behind: it digs, earth flying
            Vector3 lowCam = G(-6.0f, 0.6f, 22.4f);   // (from 6 m the dig read as a dog standing about)
            Shot(lowCam, G(-6.5f, 0.55f, 22.9f), 5f, mound + Vector3.up * 0.3f, mound + Vector3.up * 0.25f, fov: 38f);
            WolfGait("Sniff", 0f);
            yield return Wait(0.6f);
            if (digDirt) { digDirt.gameObject.SetActive(true); digDirt.Play(); }
            PlayAt(openingSounds.dig, mound, 1f);
            wolf.speed = 1.6f;
            yield return Wait(2.8f);
            wolf.speed = 1f;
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

            // B: dusk at the hen run: the farmer walks up and kneels at the hole under the west wire
            Caption?.Invoke(placeCacheDusk, 3.2f);
            Vector3 hole = W(15.15f, 14.2f);
            Vector3 kneel = W(14.35f, 14.05f);
            farmer.gameObject.SetActive(true);
            // he comes from the house's side, north-west, across the frame (from the south he passed the lens)
            Place(farmer.transform, W(10.2f, 17.4f), kneel);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            Vector3 cam = G(9.2f, 1.5f, 13.0f);   // west of the run, clear of the goat shelter (from beside it its wall filled half the frame)
            Shot(cam, cam + new Vector3(0.4f, 0f, 0.1f), 5f, kneel + Vector3.up * 0.9f, hole + Vector3.up * 0.3f, fov: 42f);
            yield return Wait(0.4f);
            yield return FarmerTo(1.1f, "Walk", kneel);
            yield return Turn(farmer.transform, hole, 0.3f);
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            StartCoroutine(After(1.3f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            yield return Wait(1.4f);
            // close, from the north along the wire: his hands at the hole, the earth it threw out
            Vector3 close = G(13.75f, 1.05f, 16.5f);   // (low at 1.4 m his head was out of frame)
            Vector3 hands = Vector3.Lerp(kneel, hole, 0.55f);
            Shot(close, close + new Vector3(0.1f, 0f, -0.1f), 3f, hands + Vector3.up * 0.45f, hands + Vector3.up * 0.35f, fov: 40f);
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
