using System;
using System.Collections;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Saving the animal after hunts 3 to 5 (owner, 2026-12-11). The hen is carried home to the run (the lamb's story,
    /// set down by its own kind). The jackal's lamb needs water: the farmer fills the bucket at the pond, brings it back,
    /// and the lamb gets up and drinks. The grey wolf's calf is led home on its rope and collapses on the way; with the
    /// rabies vaccine from the porch the farmer, kneeling, gives it the injection, and it walks back to its mother.
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Serializable]
        public class RescueSounds
        {
            public AudioClip bucketDip, bucketDown, lambDrink, calfMoo;
        }

        [Header("Rescues (hunts 3 to 5)")]
        [SerializeField] RescueSounds rescueSounds = new RescueSounds();
        [Tooltip("The bucket the farmer carries (a copy of the one by the pond); its pivot on the ground at its middle.")]
        [SerializeField] Transform storyBucket;
        [Tooltip("The water in it, shown once it is filled.")]
        [SerializeField] GameObject bucketWater;
        [Tooltip("The top of the bucket's handle above its base (m): where his hand holds it.")]
        [SerializeField] float bucketGrip = 0.42f;
        [Tooltip("How far ahead of its feet the lamb's mouth reaches with its head down (m): the bucket goes there.")]
        [SerializeField] float lambDrinkReach = 0.38f;
        [Tooltip("A point in the farmer's right palm: the rope's end, held.")]
        [SerializeField] Transform farmerGrip;
        [SerializeField] string lineHenLift = "Easy, girl. I've got you.";
        [SerializeField] string lineHenHome = "Back you go. Stay with the others now.";
        [SerializeField] string lineBucketFill = "That's plenty. Hold on, little one.";
        [SerializeField] string lineLambDrink = "There you go. Drink up... that's it.";
        [SerializeField] string lineCalfRope = "Come on, boy. Up you get. Let's get you home.";
        [SerializeField] string lineCalfDown = "Whoa, whoa... He's down. He's shaking all over.";
        [SerializeField] string lineCalfInject = "Easy now. This will keep you safe.";
        [SerializeField] string lineCalfHome = "Go on, then. Back to your mother.";

        /// <summary>The farmer fills the bucket at the pond's edge.</summary>
        public void PlayFetchWater(Action done) => StartStory(FetchWaterStory(), done, null);

        /// <summary>The farmer sets the bucket down by the lamb; it gets up and drinks.</summary>
        public void PlayGiveWater(Action done) => StartStory(GiveWaterStory(), done, GiveWaterSkipped);

        /// <summary>The farmer picks up the calf's rope and leads it home; it collapses on the way.</summary>
        public void PlayLead(Action done) => StartStory(LeadStory(), done, LeadSkipped);

        /// <summary>The farmer, kneeling, gives the calf the vaccine; it gets up and walks back to its mother.</summary>
        public void PlayVaccinate(Action done) => StartStory(VaccinateStory(), done, VaccinateSkipped);

        static OpeningKind StoryHunt => HuntSession.Active ? HuntSession.Active.Opening : OpeningKind.None;
        static HuntSetup Setup => HuntSession.Active ? HuntSession.Active.Setup : null;

        // the hen's story borrows the lamb's: its own words and its own kind's calls. Hunts 3 and 9 both carry a hen
        // home (owner, 2026-12-22: hunt 9's hen bleated like a goat, as it was taken for the lamb)
        static bool HenStory => StoryHunt == OpeningKind.Fox || StoryHunt == OpeningKind.FoxGrass;
        (string, AudioClip) LiftLine() => HenStory ? (lineHenLift, farmerVoice.henLift) : (lineLift, farmerVoice.lift);
        (string, AudioClip) HomeLine() => HenStory ? (lineHenHome, farmerVoice.henHome) : (lineLambHome, farmerVoice.lambHome);
        AudioClip MotherCall => HenStory ? openingSounds.henCluck : raidSounds.eweBleat;
        AudioClip YoungCall => HenStory ? openingSounds.henCluck : raidSounds.lambCall;

        // ---------- the bucket ----------

        enum BucketHold { None, InHand, Placed }
        BucketHold bucketHold;
        // while it moves between his hand and somewhere else: 0 his hand, 1 the other place
        float bucketBlend;
        Vector3 bucketPlacePos;
        Quaternion bucketPlaceRot = Quaternion.identity;
        // how far out to his right it hangs, clear of his leg (the cage trap is wider than the bucket)
        float carrySide = 0.05f;

        // the middle of his right palm
        Vector3 RightPalm()
        {
            var h = farmer.GetBoneTransform(HumanBodyBones.RightHand);
            var k = farmer.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            return h && k ? Vector3.Lerp(h.position, k.position, 0.55f) : h ? h.position : farmer.transform.position + Vector3.up * 0.8f;
        }

        // Every frame while there is a bucket in the story: hanging from his hand by its handle (a slight lean with his
        // stride), or where it is put, or on its way between the two; his right hand reaches the handle when it is not
        // in his hand (picking it up, dipping it, setting it down).
        void UpdateBucket()
        {
            if (!storyBucket || bucketHold == BucketHold.None) return;
            Vector3 palm = RightPalm();
            Quaternion hang = Quaternion.LookRotation(Flat(farmer.transform.forward));
            Vector3 hanging = palm - Vector3.up * bucketGrip + farmer.transform.right * carrySide;   // clear of his leg
            Vector3 pos = Vector3.Lerp(hanging, bucketPlacePos, bucketBlend);
            Quaternion rot = Quaternion.Slerp(hang, bucketPlaceRot, bucketBlend);
            storyBucket.SetPositionAndRotation(pos, rot);
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            if (handsIK && handsWeight > 0f)
            {
                handsIK.weight = handsWeight;
                handsIK.leftScale = 0f; handsIK.rightScale = 1f;
                handsIK.rotationWeight = 0f;
                handsIK.rightPosition = pos + rot * Vector3.up * bucketGrip;
                handsIK.hintWeight = 0f;
                handsIK.lookWeight = handsWeight * 0.8f; handsIK.lookBody = 0.2f; handsIK.lookHead = 0.8f;
                handsIK.lookPosition = pos + Vector3.up * 0.2f;
            }
        }

        // squats and takes the bucket from the ground by its handle, stands up with it hanging from his hand
        IEnumerator TakeBucket(Transform pail)
        {
            storyBucket.gameObject.SetActive(true);
            if (bucketWater) bucketWater.SetActive(false);
            bucketPlacePos = pail.position; bucketPlaceRot = pail.rotation;
            if (pail) pail.gameObject.SetActive(false);
            bucketHold = BucketHold.Placed; bucketBlend = 1f;
            farmer.CrossFadeInFixedTime("PickUp", 0.25f);
            farmer.speed = 1.8f;
            yield return null;
            for (float guard = 0f; guard < 8f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                handsWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PickReachFrom, PickReachTo, n));
                if (n >= PickReachTo) break;
                yield return null;
            }
            handsWeight = 1f;
            // up with it: in his hand from here, hanging as he rises
            bucketHold = BucketHold.InHand;
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.9f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.9f);
                bucketBlend = 1f - e; handsWeight = 1f - e;
                yield return null;
            }
            bucketBlend = 0f; handsWeight = 0f;
            if (handsIK) handsIK.Clear();
        }

        // squats at the water's edge, dips the bucket in, tipped, and lifts it out full
        IEnumerator DipBucket(Vector3 water, Vector3 toWater)
        {
            farmer.CrossFadeInFixedTime("PickUp", 0.3f);
            farmer.speed = 1.6f;
            yield return null;
            for (float guard = 0f; guard < 8f && StateTime("PickUp") < PickReachTo; guard += Time.deltaTime) yield return null;
            farmer.speed = 0f;   // held in the squat
            Vector3 from = storyBucket.position;
            Quaternion upright = Quaternion.LookRotation(Flat(toWater));
            Quaternion tipped = upright * Quaternion.Euler(32f, 0f, 0f);   // mouth toward the water
            // within his reach from the squat: the lip under the surface, the handle still in his hand
            Vector3 under = water - Vector3.up * 0.07f - Flat(toWater).normalized * 0.08f;
            bucketHold = BucketHold.Placed;
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                bucketPlacePos = Vector3.Lerp(from, under, e); bucketPlaceRot = Quaternion.Slerp(upright, tipped, e);
                handsWeight = e; bucketBlend = 1f;
                yield return null;
            }
            PlayAt(rescueSounds.bucketDip, water, 1f);
            yield return Wait(0.6f);
            if (bucketWater) bucketWater.SetActive(true);
            // out, upright, full
            Vector3 lifted = water + Vector3.up * 0.05f - Flat(toWater).normalized * 0.15f;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                bucketPlacePos = Vector3.Lerp(under, lifted, e); bucketPlaceRot = Quaternion.Slerp(tipped, upright, e);
                yield return null;
            }
            // and up with it
            bucketHold = BucketHold.InHand;
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.9f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 0.9f);
                bucketBlend = 1f - e; handsWeight = 1f - e;
                yield return null;
            }
            bucketBlend = 0f; handsWeight = 0f;
            if (handsIK) handsIK.Clear();
        }

        // down into the squat with it and sets it on the ground in front of him, then stands up without it
        IEnumerator SetBucketDown(Vector3 at, Quaternion facing)
        {
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("PickUp", SetCrouch, 0, SetEnter * ClipLength("PickUp"));
            yield return Wait(SetCrouch * 0.6f);
            farmer.speed = SetSpeed;
            Vector3 from = storyBucket.position;
            Quaternion fromRot = storyBucket.rotation;
            bucketHold = BucketHold.Placed;
            for (float guard = 0f; guard < 8f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                float e = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SetEnter + 0.02f, SetLowerTo, n));
                bucketPlacePos = Vector3.Lerp(from, at, e); bucketPlaceRot = Quaternion.Slerp(fromRot, facing, e);
                bucketBlend = 1f;
                handsWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SetLowerTo, SetLetGo, n));
                if (n >= SetLetGo) break;
                yield return null;
            }
            bucketPlacePos = at; bucketPlaceRot = facing; handsWeight = 0f;
            if (handsIK) handsIK.Clear();
            PlayAt(rescueSounds.bucketDown, at, 0.9f);
            yield return WaitStateTime("PickUp", SetStood);
            farmer.CrossFadeInFixedTime("Idle", 0.6f);
        }

        // ---------- lying down and getting up ----------

        // lying on its side (as the builder lays the animals at the kills): the yaw, then a roll onto its side
        static Quaternion LyingRotation(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, 82f);
        float storyLift;   // how far the lying animal's pivot is above the ground (its feet stick out sideways)

        // its body on the slope where it lies: tilted with the ground under it, turned to `yaw`
        Quaternion OnGround(Vector3 at, float yaw)
        {
            const float r = 0.35f;
            Vector3 a = Ground(at + Vector3.forward * r), b = Ground(at - Vector3.forward * r);
            Vector3 c = Ground(at + Vector3.right * r), d = Ground(at - Vector3.right * r);
            Vector3 n = Vector3.Cross(a - b, c - d).normalized;
            if (n.y < 0f) n = -n;
            if (n.y < 0.5f) n = Vector3.up;
            return Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f);
        }

        // from lying where it is to standing on the same spot, its head the way it lay: up from its side onto its
        // feet, the pack's lying clip backward (the hen, without one: rolled upright)
        IEnumerator GetUp(Transform a, Animator anim, float seconds)
        {
            Vector3 p0 = a.position; Quaternion r0 = a.rotation;
            Vector3 p1 = Ground(p0); Quaternion r1 = Quaternion.Euler(0f, r0.eulerAngles.y, 0f);
            if (a == storyKid && CanLie)
            {
                var up = StartCoroutine(storyLying.StandUp(seconds, KidIdles));
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                    kidLie = 1f - u;
                    a.SetPositionAndRotation(Vector3.Lerp(p0, p1, u), Quaternion.Slerp(r0, r1, u));
                    yield return null;
                }
                kidLie = 0f;
                a.SetPositionAndRotation(p1, r1);
                yield return up;
                yield break;
            }
            if (anim) { anim.speed = 1f; Anim(anim, 0.2f, "IdleBreathe", "IdleLookAround", "Idle1"); }
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                // the forequarters come up first: a quicker roll than the rise
                float u = t / seconds;
                a.SetPositionAndRotation(Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.25f - 0.1f))),
                                         Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f))));
                yield return null;
            }
            a.SetPositionAndRotation(p1, r1);
        }

        // its legs give way where it stands and it goes down onto its side (the pack's lying clip)
        IEnumerator Collapse(Transform a, Animator anim, float seconds)
        {
            Vector3 p0 = a.position; Quaternion r0 = a.rotation;
            if (a == storyKid && CanLie)
            {
                Quaternion r1d = OnGround(p0, r0.eulerAngles.y);
                Vector3 p1d = Ground(p0);
                var down = StartCoroutine(storyLying.GoDown(seconds));
                for (float t = 0f; t < seconds; t += Time.deltaTime)
                {
                    float u = Mathf.SmoothStep(0f, 1f, t / seconds);
                    kidLie = u;
                    a.SetPositionAndRotation(Vector3.Lerp(p0, p1d, u), Quaternion.Slerp(r0, r1d, u));
                    yield return null;
                }
                kidLie = 1f;
                a.SetPositionAndRotation(p1d, r1d);
                yield return down;
                yield break;
            }
            Quaternion r1 = LyingRotation(r0.eulerAngles.y);
            Vector3 p1 = Ground(p0) + Vector3.up * storyLift;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                a.SetPositionAndRotation(Vector3.Lerp(p0, p1, u * u), Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, u)));
                yield return null;
            }
            a.SetPositionAndRotation(p1, r1);
            if (anim) { Anim(anim, 0.3f, "IdleBreathe", "Idle1"); anim.speed = 0.35f; }   // slow, shallow breathing
        }

        // the young one walks behind the farmer on the rope, keeping its distance, at his pace
        bool following;
        IEnumerator Follow(Transform a, Animator anim, Transform leader, float gap, float walkClip)
        {
            following = true;
            float v = 0f;
            string state = null;
            while (following)
            {
                float dt = Time.deltaTime;
                Vector3 want = leader.position - Flat(leader.forward).normalized * gap;
                Vector3 to = Flat(want - a.position);
                float d = to.magnitude;
                float target = d < 0.05f ? 0f : Mathf.Min(1.6f, d * 1.6f);
                v = Mathf.MoveTowards(v, target, 2.5f * dt);
                if (d > 0.02f) a.rotation = Quaternion.RotateTowards(a.rotation, Quaternion.LookRotation(to), 160f * dt);
                a.position = Ground(a.position + a.forward * v * dt);
                string s = v > 0.08f ? "Walk" : "IdleBreathe";
                if (anim)
                {
                    if (s != state) { Anim(anim, 0.25f, s, "IdleLookAround"); state = s; }
                    anim.speed = s == "Walk" ? Mathf.Clamp(v / walkClip, 0.6f, 2.3f) : 1f;
                }
                yield return null;
            }
            if (anim) anim.speed = 1f;
        }

        LeadRope Rope => storyKid ? FindFirstObjectByType<LeadRope>() : null;

        // ---------- the lamb's water (hunt 4) ----------

        IEnumerator FetchWaterStory()
        {
            var setup = Setup;
            var pail = setup.medicine;
            var edge = setup.storySpot;
            Vector3 toWater = Flat(edge.forward).normalized;
            Vector3 dipStand = Ground(edge.position - toWater * 0.42f);   // squatting, his hands are about this far ahead
            Vector3 waterAt = edge.position + toWater * 0.12f;             // the surface, just past the bank
            var hunter = playerCamera ? playerCamera.transform.root : null;
            Vector3 from = hunter ? Ground(hunter.position) : pail.position - toWater * 3f;
            if (Vector3.Distance(Flat(from), Flat(pail.position)) < 1.6f) from = Ground(pail.position + Flat(from - pail.position).normalized * 2.2f);
            Vector3 toPail = Flat(pail.position - from).normalized;
            Place(farmer.transform, from, pail.position);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            Vector3 side = Vector3.Cross(Vector3.up, toPail);
            // beside him as he walks up to the bucket on the bank, the pond beyond
            Vector3 cam = pail.position + side * 2.4f - toPail * 0.6f + Vector3.up * 1.2f;
            Shot(cam, cam + toPail * 0.4f, 5f, from + Vector3.up * 1f, pail.position + Vector3.up * 0.5f, fov: 44f);
            yield return FarmerTo(1.1f, "Walk", Ground(pail.position - toPail * 0.4f));
            yield return Turn(farmer.transform, pail.position, 0.25f);
            yield return TakeBucket(pail);
            // to the water's edge: wide from the side, the whole of him and the pond
            Vector3 ws = Vector3.Cross(Vector3.up, toWater);
            Vector3 camW = waterAt + ws * 2.7f + toWater * 0.4f + Vector3.up * 1.3f;
            Shot(camW, camW + toWater * 0.3f, 3f, farmer.transform.position + Vector3.up * 0.95f, dipStand + Vector3.up * 0.95f, fov: 46f);
            yield return FarmerTo(0.8f, "Walk", dipStand);
            yield return Turn(farmer.transform, waterAt, 0.3f);
            // low, across the water's edge, his face and the bucket going in
            Vector3 cam2 = waterAt + toWater * 1.1f + ws * 1.3f + Vector3.up * 0.55f;
            Vector3 look2 = Vector3.Lerp(dipStand, waterAt, 0.6f) + Vector3.up * 0.45f;
            Shot(cam2, cam2 - ws * 0.25f, 4f, look2, look2, fov: 44f);
            yield return DipBucket(waterAt, toWater);
            // standing with it full: at his height, from the bank, so he turns from the water toward us
            Vector3 cam3 = dipStand - toWater * 2.3f + ws * 1.3f + Vector3.up * 1.45f;
            Vector3 look3 = dipStand + Vector3.up * 1.05f;
            Shot(cam3, cam3 + ws * 0.2f, 4f, look3, look3 - toWater * 0.3f, fov: 42f);
            Say(lineBucketFill, 2.6f, farmerVoice.bucketFill);
            yield return Turn(farmer.transform, farmer.transform.position - toWater, 0.6f);
            yield return Wait(1.4f);
        }

        // the lamb as it is left standing at its water (also when the story is skipped)
        void LambAtWater(Vector3 feet, Quaternion facing, Vector3 bucketAt)
        {
            storyKid.SetPositionAndRotation(feet, facing);
            if (storyKidAnim) { storyKidAnim.speed = 1f; Anim(storyKidAnim, 0.3f, "IdleGraze", "Idle1"); }
            if (storyBucket)
            {
                storyBucket.gameObject.SetActive(true);
                if (bucketWater) bucketWater.SetActive(true);
                storyBucket.SetPositionAndRotation(bucketAt, facing);
                bucketHold = BucketHold.None;
            }
        }

        void DrinkSpots(out Vector3 feet, out Quaternion facing, out Vector3 bucketAt)
        {
            facing = Quaternion.Euler(0f, storyKid.rotation.eulerAngles.y, 0f);
            feet = Ground(storyKid.position);
            bucketAt = Ground(feet + facing * Vector3.forward * lambDrinkReach * storyKid.lossyScale.z / 0.55f);
        }

        void GiveWaterSkipped()
        {
            if (!storyKid) return;
            DrinkSpots(out var feet, out var facing, out var bucketAt);
            LambAtWater(feet, facing, bucketAt);
        }

        IEnumerator GiveWaterStory()
        {
            DrinkSpots(out var feet, out var facing, out var bucketAt);
            Vector3 ahead = facing * Vector3.forward;
            // he comes to its head from in front of it, the bucket in his hand
            Vector3 stand = Ground(bucketAt + ahead * SetDownReach);
            Vector3 from = Ground(stand + ahead * 3.6f + Vector3.Cross(Vector3.up, ahead) * 0.8f);
            Place(farmer.transform, from, stand);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            storyBucket.gameObject.SetActive(true);
            if (bucketWater) bucketWater.SetActive(true);
            bucketHold = BucketHold.InHand; bucketBlend = 0f; handsWeight = 0f;
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            // from beside the lamb, low: him coming in with the water
            Vector3 cam = feet + side * 2.2f - ahead * 0.6f + Vector3.up * 0.75f;
            Shot(cam, cam + ahead * 0.3f, 6f, feet + ahead * 1.5f + Vector3.up * 0.7f, bucketAt + Vector3.up * 0.3f, fov: 44f);
            yield return FarmerTo(1.0f, "Walk", stand);
            yield return Turn(farmer.transform, bucketAt, 0.3f);
            yield return SetBucketDown(bucketAt, facing);
            // it gets up and drinks: low on the lamb, while he steps back to the far side, out of its way
            Vector3 aside = Ground(stand + ahead * 0.5f - side * 1.1f);
            StartCoroutine(StepAside(aside, feet));
            yield return Wait(1.1f);   // clear of the lamb's shot before it cuts in (else his legs cross the lens)
            Vector3 cam2 = bucketAt + side * 1.5f + ahead * 0.5f + Vector3.up * 0.6f;
            Shot(cam2, cam2 - side * 0.2f, 5f, Vector3.Lerp(feet, bucketAt, 0.4f) + Vector3.up * 0.35f, Vector3.Lerp(feet, bucketAt, 0.7f) + Vector3.up * 0.25f, fov: 42f);
            if (raidSounds.lambCall) PlayAt(raidSounds.lambCall, feet, 0.7f);
            yield return GetUp(storyKid, storyKidAnim, 2.2f);
            LambAtWater(feet, facing, bucketAt);
            PlayAt(rescueSounds.lambDrink, bucketAt, 1f);
            yield return Wait(1.4f);
            // the two of them: him watching it drink
            Vector3 mid = Vector3.Lerp(bucketAt, aside, 0.45f);
            Vector3 cam3 = mid + side * 2.9f + ahead * 0.6f + Vector3.up * 1.3f;
            Shot(cam3, cam3 - ahead * 0.25f, 5f, mid + Vector3.up * 0.75f, mid + Vector3.up * 0.7f, fov: 44f);
            Say(lineLambDrink, 2.8f, farmerVoice.lambDrink);
            yield return Wait(farmerVoice.lambDrink ? farmerVoice.lambDrink.length + 0.6f : 3f);
        }

        IEnumerator StepAside(Vector3 to, Vector3 watch)
        {
            yield return FarmerTo(0.7f, "Walk", to);
            yield return Turn(farmer.transform, watch, 0.4f);
        }

        // ---------- the calf, led home (hunt 5) ----------

        const float CalfWalkClip = 0.35f;   // the cow's walk (0.7 m/s) at the calf's size

        void LeadSkipped()
        {
            var setup = Setup;
            if (!storyKid || !setup || !setup.homeSpot) return;
            following = false;
            Vector3 spot = Ground(setup.homeSpot.position);
            if (CanLie)
            {
                storyKid.SetPositionAndRotation(spot, OnGround(spot, setup.homeSpot.eulerAngles.y));
                storyLying.LieNow();
                kidLie = 1f;
            }
            else
            {
                storyKid.SetPositionAndRotation(spot + Vector3.up * storyLift, LyingRotation(setup.homeSpot.eulerAngles.y));
                if (storyKidAnim) { Anim(storyKidAnim, 0f, "IdleBreathe"); storyKidAnim.speed = 0.35f; }
            }
            var rope = Rope;
            if (rope) { rope.hand = null; rope.looseEnd = Ground(spot + setup.homeSpot.forward * 1.4f); }
        }

        IEnumerator LeadStory()
        {
            var setup = Setup;
            var rope = Rope;
            Vector3 lyingAt = storyKid.position;
            storyLift = lyingAt.y - Ground(lyingAt).y;
            float yaw = storyKid.rotation.eulerAngles.y;
            Vector3 head = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 feet = Ground(lyingAt);
            Vector3 ropeEnd = rope ? rope.looseEnd : feet + head * 1.4f;
            Vector3 toEnd = Flat(ropeEnd - feet).normalized;
            // he walks up to the rope's end, the calf beyond it
            Vector3 from = Ground(ropeEnd + toEnd * 2.6f + Vector3.Cross(Vector3.up, toEnd) * 0.6f);
            Place(farmer.transform, from, ropeEnd);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            Vector3 side = Vector3.Cross(Vector3.up, toEnd);
            Vector3 cam = Vector3.Lerp(feet, ropeEnd, 0.5f) + side * 2.8f + Vector3.up * 1.1f;
            Shot(cam, cam - toEnd * 0.3f, 6f, from + Vector3.up * 1f, Vector3.Lerp(feet, ropeEnd, 0.6f) + Vector3.up * 0.4f, fov: 44f);
            yield return FarmerTo(1.0f, "Walk", Ground(ropeEnd + toEnd * 0.35f));
            yield return Turn(farmer.transform, ropeEnd, 0.25f);
            // he stoops for the rope and stands up with it
            farmer.CrossFadeInFixedTime("PickUp", 0.25f);
            farmer.speed = 1.8f;
            yield return null;
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            for (float guard = 0f; guard < 8f; guard += Time.deltaTime)
            {
                float n = StateTime("PickUp");
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PickReachFrom, PickReachTo, n));
                if (handsIK) { handsIK.weight = w; handsIK.leftScale = 0f; handsIK.rightScale = 1f; handsIK.rotationWeight = 0f; handsIK.rightPosition = ropeEnd + Vector3.up * 0.04f; }
                if (n >= PickReachTo) break;
                yield return null;
            }
            if (rope) rope.hand = farmerGrip;
            farmer.speed = 1f;
            farmer.CrossFadeInFixedTime("Idle", 0.8f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { if (handsIK) handsIK.weight = 1f - t / 0.8f; yield return null; }
            if (handsIK) handsIK.Clear();
            yield return Turn(farmer.transform, feet, 0.5f);
            Say(lineCalfRope, 3f, farmerVoice.calfRope);
            yield return Wait(1.2f);
            // the calf gets to its feet
            Vector3 cam2 = feet + side * 2.4f + toEnd * 0.4f + Vector3.up * 0.8f;
            Shot(cam2, cam2 + toEnd * 0.3f, 3f, feet + Vector3.up * 0.4f, feet + Vector3.up * 0.55f, fov: 42f);
            PlayAt(rescueSounds.calfMoo, feet, 0.8f);
            yield return GetUp(storyKid, storyKidAnim, 2.4f);
            yield return Wait(0.5f);

            // they set off for home, the calf on the rope behind him
            Vector3 gate = setup.storySpot ? setup.storySpot.position : feet;
            Vector3 home = Flat(setup.homeSpot.position - feet).normalized;
            yield return Turn(farmer.transform, farmer.transform.position + home, 0.5f);
            var follow = StartCoroutine(Follow(storyKid, storyKidAnim, farmer.transform, 1.5f, CalfWalkClip));
            Vector3 hs = Vector3.Cross(Vector3.up, home);
            Vector3 track = farmer.transform.position + home * 3.5f + hs * 3.2f + Vector3.up * 1.1f;
            Shot(track, track + home * 2.5f, 6f, Vector3.zero, Vector3.zero, farmer.transform, 0.9f, 46f);
            yield return FarmerTo(0.8f, "Walk", Ground(farmer.transform.position + home * 5f));
            Fade?.Invoke(1f, 0.4f);
            yield return Wait(0.45f);
            following = false;
            if (follow != null) StopCoroutine(follow);

            // nearer home: walking on toward the paddock gate, the calf stumbles and goes down
            Vector3 down = Ground(setup.homeSpot.position);
            Vector3 way = Flat(gate - down).normalized;
            if (way.sqrMagnitude < 0.5f) way = Flat(setup.homeSpot.forward).normalized;
            Place(farmer.transform, Ground(down - way * 2.2f + way * 1.5f), down + way * 3f);
            Place(storyKid, Ground(down - way * 2.2f), down);
            farmer.CrossFadeInFixedTime("Walk", 0f);
            Anim(storyKidAnim, 0f, "Walk");
            Vector3 ws = Vector3.Cross(Vector3.up, way);
            // well off to the side and ahead, so he walks across it and not into the lens
            Vector3 cam3 = down + way * 3.4f + ws * 4.2f + Vector3.up * 1.2f;
            Shot(cam3, cam3 - way * 0.4f, 4f, Vector3.zero, Vector3.zero, storyKid, 0.6f, 44f);
            Fade?.Invoke(0f, 0.4f);
            follow = StartCoroutine(Follow(storyKid, storyKidAnim, farmer.transform, 1.5f, CalfWalkClip));
            yield return FarmerTo(0.8f, "Walk", Ground(down + way * 1.5f));
            following = false;
            if (follow != null) StopCoroutine(follow);
            // it goes down
            PlayAt(openingSounds.calfBawl, storyKid.position, 0.9f, 1.1f);
            yield return Collapse(storyKid, storyKidAnim, 1.7f);
            if (rope) { rope.hand = null; rope.looseEnd = Ground(RightPalm()); }
            yield return Turn(farmer.transform, storyKid.position, 0.45f);
            Say(lineCalfDown, 3f, farmerVoice.calfDown);
            // he hurries back to it and kneels at its back, close, his hands on it (owner, 2026-12-14: he knelt
            // short of it, his hands working at the air): seen across the calf, his face to us
            Vector3 calfAt = Ground(KidCentre());
            Vector3 toHim = CanLie ? KidBack() : Flat(farmer.transform.position - calfAt).normalized;
            if (toHim.sqrMagnitude < 0.5f) toHim = way;
            Vector3 kneelAt = KneelAtBack(toHim, 0.5f);
            // (along its length, not sideways: it lies across the way they walked, so sideways was toward him and
            // the camera ended up a metre from his face)
            Vector3 calfHead = Flat(storyKid.forward).normalized;
            Vector3 kc = calfAt - toHim * 1.9f + calfHead * 1.0f + Vector3.up * 0.95f;
            Vector3 kl = Vector3.Lerp(calfAt, kneelAt, 0.6f) + Vector3.up * 0.55f;
            Shot(kc, kc - calfHead * 0.25f, 5f, kl, kl, fov: 44f);
            yield return FarmerTo(1.0f, "Walk", kneelAt);
            yield return Turn(farmer.transform, kneelAt - toHim, 0.3f);   // square to its back
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            StartCoroutine(After(1.3f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            float stay = farmerVoice.calfDown ? farmerVoice.calfDown.length + 0.8f : 3.2f;
            StartCoroutine(HandsOnKid(0.9f, stay + 0.5f));
            yield return Wait(stay);
        }

        // Kneeling, from the ridge of its back to where he kneels (his feet; his knees are ahead of them): close enough
        // for his hands on its flank, his knees not in it (owner, 2026-12-14: his knees were in the calf).
        // the first camera place with nothing between it and what it looks at (beyond the actors close to it), and
        // nothing around the lens; none clear: the first, moved in front of what is in the way
        Vector3 ClearShot(Vector3 look, params Vector3[] places)
        {
            // back faces count too (from inside the camp's tent its canvas faced away from the ray, which went through)
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                Vector3 best = places[0];
                float bestRoom = -1f;
                foreach (var place in places)
                {
                    Vector3 to = place - look;
                    float nearest = to.magnitude + 0.3f;
                    foreach (var h in Physics.RaycastAll(look, to.normalized, to.magnitude + 0.3f, ~0, QueryTriggerInteraction.Ignore))
                        if (h.distance >= 0.9f && !IsActorOrGround(h.collider)) nearest = Mathf.Min(nearest, h.distance);   // close: the actors
                    bool lensClear = true;
                    foreach (var c in Physics.OverlapSphere(place, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                        if (!IsActorOrGround(c)) { lensClear = false; break; }
                    if (nearest > to.magnitude && lensClear) return place;
                    // none clear: the one with the most room, moved in front of what is in the way
                    float room = lensClear ? nearest : nearest * 0.5f;
                    if (room > bestRoom) { bestRoom = room; best = look + to.normalized * Mathf.Max(1.2f, Mathf.Min(to.magnitude, nearest - 0.4f)); }
                }
                return best;
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
        }

        bool IsActorOrGround(Collider c)
        {
            if (c is TerrainCollider || c.name == "Ground") return true;
            if (c is CharacterController) return true;   // the hunter, standing by
            Transform t = c.transform;
            return (farmer && t.IsChildOf(farmer.transform)) || (storyKid && t.IsChildOf(storyKid));
        }

        const float KneelGap = 0.55f;   // his front knee is 0.39 m ahead of his feet, kneeling

        // where he kneels at its back, `along` its length (0 its rump, 1 its chest): beyond the ridge of its back
        Vector3 KneelAtBack(Vector3 back, float along)
        {
            Vector3 c = KidCentre();
            Vector3 r = Flat(KidBodyPoint(along, 0f, back) - c);
            if (r.sqrMagnitude < 1e-4f) return Ground(c + back * (KneelGap + 0.2f));
            // that far along it (owner's review, 2026-12-15: only the depth was used, so he always knelt at its middle
            // and his hand could not reach its neck), out across its back from the ridge
            float depth = Vector3.Dot(r, back);
            return Ground(c + (r - back * depth) + back * (depth + KneelGap));
        }

        // where the needle goes: the side of its neck in front of the shoulder (where cattle are vaccinated), the point
        // of it his right hand reaches most easily (the hand is held back from it by the syringe's length)
        Vector3 NeckSite(Vector3 back, Vector3 fingers)
        {
            var sh = farmer.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Vector3 best = KidBodyPoint(0.88f, 1f, back * 0.4f);
            if (!sh) return best;
            float bestD = float.MaxValue;
            for (float a = 0.8f; a <= 0.96f; a += 0.02f)
            {
                Vector3 p = KidBodyPoint(a, 1f, back * 0.4f);
                float d = Vector3.Distance(sh.position, p - fingers * SyringeTip);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        // the nearest point of the animal's skin as it lies now (its measured shape is only near the skin)
        Vector3 SnapToSkin(Vector3 p)
        {
            if (!storyKid) return p;
            var baked = new Mesh();
            Vector3 best = p; float bestD = float.MaxValue;
            foreach (var smr in storyKid.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.BakeMesh(baked, true);
                var m = smr.transform.localToWorldMatrix;
                foreach (var v in baked.vertices)
                {
                    Vector3 w = m.MultiplyPoint3x4(v);
                    float d = (w - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = w; }
                }
            }
            Destroy(baked);
            return best;
        }

        // how much further his right hand must reach to hold the syringe's tip on this site (0: it reaches)
        float ReachShort(Vector3 site, Vector3 fingers)
        {
            var sh = farmer.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var el = farmer.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hd = farmer.GetBoneTransform(HumanBodyBones.RightHand);
            if (!sh || !el || !hd) return 0f;
            float arm = (Vector3.Distance(sh.position, el.position) + Vector3.Distance(el.position, hd.position)) * 0.92f;
            return Mathf.Max(0f, Vector3.Distance(sh.position, site - fingers * SyringeTip) - arm);
        }

        // kneeling at its back: a hand on its shoulder and one on its ribs, palms on its upper flank, stroking slowly
        IEnumerator HandsOnKid(float after, float seconds)
        {
            yield return Wait(after);
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            if (!handsIK || !storyKid) yield break;
            float reach = PalmReach();
            for (float t = 0f; t < seconds && storyKid; t += Time.deltaTime)
            {
                float w = Mathf.SmoothStep(0f, 1f, t / 0.8f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(seconds - 0.6f, seconds, t)));
                Vector3 centre = KidCentre();
                Vector3 toward = Flat(farmer.transform.position - centre).normalized;
                Vector3 fingers = (-toward * 0.6f - Vector3.up * 0.8f).normalized;
                float stroke = 0.1f * Mathf.Sin(t * 1.4f);
                Vector3 shoulder = KidBodyPoint(0.74f + stroke, 1f, toward * 0.8f);
                Vector3 ribs = KidBodyPoint(0.4f, 1f, toward * 0.8f);
                bool headLeft = Vector3.Dot(Flat(storyKid.forward), -farmer.transform.right) >= 0f;
                Vector3 l = headLeft ? shoulder : ribs, r = headLeft ? ribs : shoulder;
                handsIK.weight = w; handsIK.leftScale = 1f; handsIK.rightScale = 1f;
                handsIK.rotationWeight = handsIK.CanAim ? 0.8f : 0f;
                handsIK.leftPosition = l - fingers * reach + Vector3.up * PalmThick;
                handsIK.rightPosition = r - fingers * reach + Vector3.up * PalmThick;
                handsIK.leftRotation = handsIK.HandAim(true, fingers, Vector3.down);
                handsIK.rightRotation = handsIK.HandAim(false, fingers, Vector3.down);
                handsIK.lookWeight = w; handsIK.lookBody = 0.3f; handsIK.lookHead = 0.9f;
                handsIK.lookPosition = KidBodyPoint(0.95f, 1f, Vector3.zero);
                yield return null;
            }
            if (handsIK) handsIK.Clear();
        }

        // ---------- the calf's vaccine (hunt 5) ----------

        // the calf by its mother in the paddock, as the story leaves them (also when skipped)
        void CalfWithMother(HuntSetup setup, Vector3 calfAt, Vector3 cowAt)
        {
            var mother = setup.mother;
            if (mother)
            {
                var herd = mother.GetComponent<Game.Animals.Livestock>();
                if (herd) herd.enabled = false;   // she stays with it
                mother.SetPositionAndRotation(cowAt, Quaternion.LookRotation(Flat(calfAt - cowAt)));
            }
            storyKid.SetPositionAndRotation(calfAt, Quaternion.LookRotation(Flat(cowAt - calfAt)));
            if (storyKidAnim) { storyKidAnim.speed = 1f; Anim(storyKidAnim, 0.3f, "IdleGraze", "IdleBreathe"); }
            var rope = Rope;
            if (rope) rope.gameObject.SetActive(false);   // he takes it off at the gate
        }

        void CalfSpots(HuntSetup setup, out Vector3 calfAt, out Vector3 cowAt)
        {
            Vector3 inside = Ground(setup.storySpot.position);
            Vector3 fwd = Flat(setup.storySpot.forward).normalized;
            cowAt = Ground(inside + fwd * 3.0f);
            calfAt = Ground(inside + fwd * 2.0f);
        }

        void VaccinateSkipped()
        {
            var setup = Setup;
            if (!storyKid || !setup || !setup.storySpot) return;
            following = false;
            if (syringe) syringe.gameObject.SetActive(false);
            CalfSpots(setup, out var calfAt, out var cowAt);
            CalfWithMother(setup, calfAt, cowAt);
            ReleaseHerd();
        }

        IEnumerator VaccinateStory()
        {
            var setup = Setup;
            var rope = Rope;
            Vector3 lyingAt = storyKid.position;
            if (storyLift <= 0f) storyLift = lyingAt.y - Ground(lyingAt).y;
            Vector3 centre = KidCentre();
            // its back (the side the spine faces, lying on its side): he kneels there, facing it, at its shoulder
            Vector3 back = CanLie ? KidBack() : Flat(storyKid.rotation * Vector3.up).normalized;
            Vector3 headDir = Flat(storyKid.forward).normalized;
            Vector3 kneel = KneelAtBack(back, 0.86f);   // at its neck, where the needle goes
            Place(farmer.transform, kneel, kneel - back);   // square to its back
            farmer.CrossFadeInFixedTime("KneelDown", 0f, 0, 0.6f * ClipLength("KneelDown"));
            StartCoroutine(After(0.5f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.6f)));
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            // across the calf, low, facing him: his face and hands over its neck
            Vector3 cam = centre - back * 1.3f + headDir * 0.9f + Vector3.up * 0.75f;
            Vector3 look = centre + back * 0.2f + headDir * 0.2f + Vector3.up * 0.35f;
            Shot(cam, cam - headDir * 0.25f, 7f, look, look, fov: 44f);
            yield return Wait(1.1f);
            // the needle into the muscle of its neck, his other hand steadying its shoulder
            if (syringe) syringe.gameObject.SetActive(true);
            Say(lineCalfInject, 2.6f, farmerVoice.calfInject);
            Vector3 fingers = (-back * 0.5f - Vector3.up * 0.85f).normalized;
            Vector3 neckSite = SnapToSkin(NeckSite(back, fingers));
            Vector3 shoulder = KidBodyPoint(0.68f, 1f, back * 0.6f);
            float reach = PalmReach();
            // owner's review, 2026-12-15: his hand stopped 15 to 24 cm short and the needle hung in the air. Still out
            // of reach from where he knelt: he shuffles in on his knees as he reaches (never closer than its back)
            float shuffle = Mathf.Min(ReachShort(neckSite, fingers), 0.25f);
            Vector3 shuffleDir = Flat(neckSite - farmer.transform.position).normalized;
            Vector3 kneelFrom = farmer.transform.position;
            syringeSite = neckSite;
            for (float t = 0f; t < 2.6f; t += Time.deltaTime)
            {
                float w = Mathf.SmoothStep(0f, 1f, t / 0.7f);
                float push = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.0f, 1.3f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.0f, 2.3f, t)));
                if (shuffle > 0f) farmer.transform.position = Ground(kneelFrom + shuffleDir * shuffle * w);
                // as the needle goes in, closer, from its head end and low: the needle at its neck is in view (from
                // across the calf, his head and hands hid it)
                if (t < 0.8f && t + Time.deltaTime >= 0.8f)
                {
                    // from its belly side, a step off and low, under his head (closer in, over its head, the lens sat
                    // in his hat and his arm)
                    Vector3 close = neckSite + headDir * 0.7f - back * 1.5f + Vector3.up * 0.45f;
                    Vector3 at = neckSite + back * 0.1f + Vector3.up * 0.12f;
                    Vector3 c = ClearShot(at, close, neckSite + headDir * 1.1f - back * 1.3f + Vector3.up * 0.5f,
                                          neckSite - headDir * 0.3f - back * 1.6f + Vector3.up * 0.55f);
                    Shot(c, c + (at - c) * 0.1f, 1.8f, at, at, fov: 34f);   // a slow push in
                }
                syringeAim = fingers;
                syringePush = push;
                if (handsIK)
                {
                    handsIK.weight = w; handsIK.leftScale = 1f; handsIK.rightScale = 1f;
                    handsIK.rotationWeight = handsIK.CanAim ? 0.8f : 0f;
                    handsIK.rightPosition = neckSite - fingers * SyringeHold(push);
                    handsIK.rightRotation = handsIK.HandAim(false, fingers, -farmer.transform.right);
                    handsIK.leftPosition = shoulder - (-back * 0.6f - Vector3.up * 0.7f).normalized * reach + Vector3.up * PalmThick;
                    handsIK.leftRotation = handsIK.HandAim(true, (-back * 0.6f - Vector3.up * 0.7f).normalized, Vector3.down);
                    handsIK.lookWeight = w; handsIK.lookBody = 0.3f; handsIK.lookHead = 0.9f; handsIK.lookPosition = neckSite;
                }
                if (t > 1.3f && t - Time.deltaTime <= 1.3f) PlayAt(rescueSounds.calfMoo, centre, 0.6f, 1.15f);
                yield return null;
            }
            if (syringe) syringe.gameObject.SetActive(false);
            syringeSite = Vector3.zero;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { if (handsIK) handsIK.weight = 1f - t / 0.5f; yield return null; }
            if (handsIK) handsIK.Clear();
            // he gets up, takes the rope; the calf gets to its feet
            farmer.CrossFadeInFixedTime("Idle", 0.9f);
            yield return Wait(0.9f);
            if (rope) rope.hand = farmerGrip;
            Vector3 feet = Ground(lyingAt);
            // from its belly side, away from him (from his side his back filled the frame), him beyond it; off its head
            // or its tail instead if something stands there (the camp's tent filled the frame)
            Vector3 look2 = feet + Vector3.up * 0.5f;
            Vector3 cam2 = ClearShot(look2,
                feet - back * 2.6f + headDir * 1.2f + Vector3.up * 0.9f,
                feet - back * 1.6f + headDir * 2.3f + Vector3.up * 0.9f,
                feet - back * 1.6f - headDir * 2.3f + Vector3.up * 0.9f,
                feet + headDir * 2.8f + Vector3.up * 1.0f,
                feet - headDir * 2.8f + Vector3.up * 1.0f,
                feet + back * 1.4f + headDir * 2.4f + Vector3.up * 1.1f,
                feet + back * 1.4f - headDir * 2.4f + Vector3.up * 1.1f);
            Vector3 side = Flat(cam2 - feet).normalized;
            Shot(cam2, cam2 + Vector3.Cross(Vector3.up, side) * 0.3f, 4f, feet + Vector3.up * 0.45f, feet + Vector3.up * 0.6f, fov: 42f);
            PlayAt(rescueSounds.calfMoo, feet, 0.8f);
            yield return GetUp(storyKid, storyKidAnim, 2.4f);
            Say(lineRecovered, 2.4f, farmerVoice.recovered);
            yield return Wait(1.8f);

            // home: through the paddock's open gate, to its mother
            Fade?.Invoke(1f, 0.4f);
            yield return Wait(0.45f);
            CalfSpots(setup, out var calfAt, out var cowAt);
            Vector3 inside = Ground(setup.storySpot.position);
            Vector3 inDir = Flat(setup.storySpot.forward).normalized;
            Vector3 inSide = Vector3.Cross(Vector3.up, inDir);
            var mother = setup.mother;
            var cowAnim = mother ? mother.GetComponentInChildren<Animator>() : null;
            if (mother)
            {
                var herd = mother.GetComponent<Game.Animals.Livestock>();
                if (herd) herd.enabled = false;
                Place(mother, cowAt, cowAt - inSide);
                if (cowAnim) Anim(cowAnim, 0f, "IdleGraze");
                HoldHerdAway(inside, inDir, mother);
            }
            Vector3 start = Ground(inside - inDir * 4.5f);
            Place(farmer.transform, start + inDir * 1.5f, inside + inDir * 3f);
            Place(storyKid, start, inside);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            // well to the side: the gate, the two of them coming in and the cow whole (nearer, she filled half the frame)
            Vector3 cam3 = inside + inDir * 1.6f + inSide * 4.6f + Vector3.up * 1.4f;
            Shot(cam3, cam3 - inSide * 0.4f, 6f, start + Vector3.up * 0.9f, calfAt + Vector3.up * 0.5f, fov: 44f);
            Fade?.Invoke(0f, 0.4f);
            var follow = StartCoroutine(Follow(storyKid, storyKidAnim, farmer.transform, 1.5f, CalfWalkClip));
            yield return FarmerTo(0.8f, "Walk", inside);
            following = false;
            if (follow != null) StopCoroutine(follow);
            // he slips the rope off; it goes on to her, she turns to it
            if (rope) { rope.hand = null; rope.gameObject.SetActive(false); }
            if (cowAnim) Anim(cowAnim, 0.3f, "IdleLookAround");
            PlayAt(openingSounds.cowMoo, cowAt, 0.8f);
            Say(lineCalfHome, 2.4f, farmerVoice.calfHome);
            if (storyKidAnim) { storyKidAnim.speed = 1.6f; Anim(storyKidAnim, 0.2f, "Walk"); }
            StartCoroutine(Turn(mother ? mother : farmer.transform, calfAt, 0.9f));
            yield return Move(storyKid, 0.6f, calfAt);
            CalfWithMother(setup, calfAt, cowAt);
            PlayAt(rescueSounds.calfMoo, calfAt, 0.7f, 1.1f);
            yield return Wait(2.2f);
            ReleaseHerd();
        }
    }
}
