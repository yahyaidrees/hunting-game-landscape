using System;
using System.Collections;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 6's cutscenes (owner, 2026-12-21: "short cutscenes for level 6, like opening scene, cage trap and trail
    /// camera"). Before part one, at dusk: the vixen comes up the lane at a trot, sinks, and slips into the hen run through
    /// the old hole; the farmer bangs out of the house with his rifle and she is past him and gone before he can aim,
    /// leaving red fur on the wire (staged anew 2026-12-23 with hunt 3's opening, whose fox she is). In part one: he sets
    /// the cage trap at her gap (door propped, bait in, the catch clicks), and kneels at the oak and straps the camera
    /// on; that night she trots past it, the flash goes, and the frame becomes the photo part two's briefing shows.
    /// Before part two, at first light: he finds the trap sprung and empty, red fur in its door.
    /// Same spawn-relative layout as the vixen's builder: the hole in the run at (20.35, 15.9), the oak at (43, 8.4).
    /// </summary>
    public sealed partial class IntroCutscene
    {
        [Header("Hunt 6, the vixen")]
        [SerializeField] string placeVixen = "Dusk, by the hen house";
        [SerializeField] string placeVixenMorning = "First light, at the hen run";
        [SerializeField] string placeVixenNight = "That night";
        [SerializeField] string lineVixenBack = "She's back. A vixen this time... and she's too clever to follow in the dark.";
        [SerializeField] string lineVixenTrap = "The trap's sprung... and empty. She's a clever one.";
        [Tooltip("The vixen is the fox puppet, a little smaller.")]
        [SerializeField] float vixenScale = 0.9f;
        [Tooltip("The cage trap he carries and sets: a copy of the hunt's, under a carry point at the foot of its handle " +
                 "(on the ground at its middle), its door toward +Z. Its children: CageTrap (DoorShut, DoorOpen, Bait).")]
        [SerializeField] Transform storyTrap;
        [Tooltip("The top of the trap's handle above its base (m): where his hand holds it.")]
        [SerializeField] float trapGrip = 0.40f;
        [SerializeField] float trapLength = 0.95f;
        [SerializeField] float trapHeight = 0.33f;
        [Tooltip("The top of the trail camera above its pivot (m): where his hand holds it.")]
        [SerializeField] float cameraGrip = 0.14f;

        /// <summary>A photo over the whole picture (the trail camera's), and how long it stays.</summary>
        public event Action<Texture, float> Photo;
        /// <summary>A white flash over the picture, fading over the seconds given.</summary>
        public event Action<float> Flash;

        // the bucket's carry lent to the cage trap or the trail camera; given back when the story ends
        Transform lentBucket;
        float lentGrip;
        bool lent;
        // the camera's place on the trunk, put back if its story is skipped while he carries it
        Vector3 cameraHomePos;
        Quaternion cameraHomeRot;
        bool vixenScaled, vixenNight;

        void LendBucket(Transform item, float grip, float side)
        {
            if (!lent) { lentBucket = storyBucket; lentGrip = bucketGrip; lent = true; }
            storyBucket = item; bucketGrip = grip; carrySide = side;
        }

        void ReturnBucket()
        {
            if (!lent) return;
            storyBucket = lentBucket; bucketGrip = lentGrip; carrySide = 0.05f;
            lent = false;
        }

        // a story without an animal to save (StartStory needs one): the setting of the trap and of the camera
        void StartScene(IEnumerator body, Action done, Action skipped)
        {
            storyDone = done;
            storySkipped = skipped;
            storyKid = null; storyKidAnim = null; storyLying = null;
            StartCoroutine(StoryRoutine(body));
        }

        // the vixen: the fox's puppet, a little smaller, and her steps shorter with her (right after UseCast, which gives
        // the fox's own)
        void UseVixen()
        {
            UseCast(foxCast);
            VixenSize();
        }

        void VixenSize()
        {
            if (!vixenScaled && wolf) { wolf.transform.localScale *= vixenScale; vixenScaled = true; }
            predatorRunClip *= vixenScale; predatorWalkClip *= vixenScale;
            predatorSneakClip *= vixenScale; predatorTrotClip *= vixenScale;
        }

        Transform PropNamed(string name)
        {
            var setup = Setup;
            if (!setup || setup.parts == null) return null;
            foreach (var part in setup.parts)
                if (part)
                    foreach (var t in part.GetComponentsInChildren<Transform>(true))
                        if (t.name == name) return t;
            return null;
        }

        // the point to look at on a sign: its fur if it has one
        static Vector3 SignPoint(HuntSetup setup, string nameHas, Vector3 fallback)
        {
            if (setup && setup.attackScene != null)
                foreach (var c in setup.attackScene)
                    if (c && c.name.Contains(nameHas))
                    {
                        var fur = c.transform.Find("Fur");
                        return fur ? fur.position : c.transform.position + Vector3.up * 0.25f;
                    }
            return fallback;
        }

        // ---------- before part one: she comes and escapes ----------

        IEnumerator VixenOpening()
        {
            var setup = Setup;
            ShowSigns(false);   // no red fur on the wire yet
            Caption?.Invoke(placeVixen, 3.4f);
            VixenSize();
            var hens = Herd("Chicken");
            Vector3 flock = W(18.2f, 14.5f);
            FoxInTheLane();
            var vixen = Bend(wolf);
            Vector3 door = houseDoor ? houseDoor.position : W(23.6f, 18.8f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : (W(18f, 14f) - door).normalized;
            farmer.gameObject.SetActive(false);   // in the house

            // A: the yard in the low evening light, the hens pecking in their run
            Shot(G(18.4f, 2.9f, 8.0f), G(18.0f, 2.5f, 9.0f), 4f, W(17.5f, 14.4f) + Vector3.up * 0.5f, W(18f, 14.8f) + Vector3.up * 0.4f, fov: 44f);
            PlayAt(openingSounds.henCluck, W(17.5f, 14.5f), 0.8f);
            yield return At(3.4f);

            // B: low at the corner of the run: red in the lane, coming on at a trot. She sees them, and sinks
            Vector3 laneCam = G(20.2f, 0.42f, 17.7f);
            Shot(laneCam, laneCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.22f, 30f);
            yield return FoxUpTheLane(vixen, flock);

            // C: from the side, inside the run: she slides in under the torn wire, a paw at a time, and stops
            HoldHens(hens, (W(18.3f, 14.7f), 300f), (W(17.9f, 15.35f), 200f), (W(17.2f, 13.9f), 340f), (W(16.8f, 13.1f), 120f));
            Vector3 runCam = G(18.9f, 0.35f, 12.55f);
            Shot(runCam, runCam + (W(18.6f, 12.6f) - W(18.9f, 12.55f)), 4.5f, W(19.55f, 15.85f) + Vector3.up * 0.2f, W(19.2f, 15.75f) + Vector3.up * 0.2f, fov: 26f);
            yield return FoxThroughTheHole();
            // the hens see her: up they go, and she is after them
            ReleaseHerd();
            foreach (var h in hens) if (h) h.Startle(wolf.transform.position);
            PlayAt(openingSounds.henPanic, flock, 1f);
            yield return Wait(0.2f);
            WolfGait("Locomotion", 0f, 0.14f);
            PredatorTo(FoxRushing, W(18.6f, 15.3f), W(18.1f, 14.4f));
            yield return Wait(0.45f);

            // D: the door bangs: the farmer out with his rifle. At the first sound she is round and making for her hole
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            TrailRifle();
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 side = Vector3.Cross(Vector3.up, doorOut);
            Vector3 yard = door + doorOut * 3.2f + side * 1.6f + Vector3.up * 1.45f;
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            StartCoroutine(Turn(farmer.transform, W(19.8f, 16.4f), 0.45f));
            if (vixen) vixen.LookAhead();
            CutTo("Locomotion", 1.8f, W(18.3f, 14.2f), W(18.9f, 13.9f));
            PredatorTo(3f, W(18.73f, 14.19f), W(19.07f, 14.55f), W(19.31f, 15.57f), W(19.8f, 15.9f), W(20.4f, 16.15f), W(20.95f, 17.2f));
            yield return Wait(1.7f);

            // E: from the far end of the lane: round the house she comes, flat out, between him and the field wall, and
            // past; he swings round after her, the rifle up too late
            Vector3 endCam = G(29.4f, 0.55f, 20.1f);
            Shot(endCam, endCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 34f);
            CutTo("Locomotion", 4f, W(20.75f, 16.9f), W(21.1f, 17.8f));
            PredatorTo(4.6f, FoxAway());
            HoldRifle(0f);
            var after = StartCoroutine(RunAfter(wolf.transform, 2.4f));
            yield return Wait(1.85f);

            // F: the old hole in the wire, a tuft of red fur caught on it
            ShowSigns(true);
            Vector3 fur = SignPoint(setup, "Hair", W(20.1f, 16.45f) + Vector3.up * 0.25f);
            Vector3 furCam = fur + Flat(W(23.4f, 17.2f) - fur).normalized * 0.9f + Vector3.up * 0.12f;
            Shot(furCam, furCam + (fur - furCam) * 0.25f, 2.4f, fur, fur, fov: 34f);
            yield return Wait(2.2f);

            // G: the farmer at the end of the lane, the rifle lowered, looking after her
            StopCoroutine(after);
            StopPredator();
            wolf.gameObject.SetActive(false);
            Place(farmer.transform, W(31.3f, 20.4f), W(37.8f, 16.8f));
            HoldRifle(0f);
            yield return LookingAfter(farmer, lineVixenBack, farmerVoice.vixenBack, clear: true);   // (End() takes the rifle, in the dark)
        }

        // ---------- before part two: the trap sprung and empty ----------

        IEnumerator VixenMorning()
        {
            var setup = Setup;
            Caption?.Invoke(placeVixenMorning, 3.2f);
            var trap = PropNamed("CageTrap_Sprung");
            Vector3 fwd = trap ? Flat(trap.forward).normalized : -Vector3.right;
            Vector3 mid = trap ? trap.TransformPoint(new Vector3(0f, 0f, trapLength * 0.5f)) : W(19.9f, 15.9f);
            Vector3 side = AwayFromRun(mid, fwd);
            Vector3 kneel = Ground(mid - fwd * 0.15f + side * 0.72f);
            // from the field, round the house's corner and clear of it
            Vector3 from = Ground(kneel + side * 2.5f - fwd * 1.5f), by = Ground(kneel + side * 1.75f - fwd * 0.45f);
            Place(farmer.transform, from, by);
            farmer.CrossFadeInFixedTime("Idle", 0f);

            // A: the trap by the hen run in the grey first light, the farmer walking up to it (the run is west and
            // south of it: the cameras stay out on its open sides)
            Vector3 cam = mid + side * 2.6f + fwd * 1.3f + Vector3.up * 1.2f;   // north-west of it (see the trap's story)
            Shot(cam, cam + fwd * 0.4f, 5f, kneel + Vector3.up * 1.0f, mid + Vector3.up * 0.35f, fov: 42f);
            yield return Wait(0.4f);
            yield return FarmerTo(1.1f, "Walk", by, kneel);
            yield return Turn(farmer.transform, mid, 0.3f);
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            StartCoroutine(After(1.3f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            if (trap) StartCoroutine(HandsOnTrap(trap, 1.0f, 9f));
            yield return Wait(0.9f);

            // B: close on the door: shut, the trap empty, red fur caught in the wire
            Vector3 doorEnd = trap ? trap.TransformPoint(new Vector3(0f, trapHeight * 0.5f, trapLength)) : mid + fwd * 0.48f;
            Vector3 fur = SignPoint(setup, "Trap", doorEnd);
            Vector3 close = fur + side * 0.85f - fwd * 0.35f + Vector3.up * 0.15f;   // (the run's corner post is north-west of it)
            Shot(close, close - side * 0.12f, 2.6f, fur, Vector3.Lerp(fur, mid, 0.3f), fov: 36f);
            yield return Wait(2.2f);

            // C: him at the trap, from across it, low
            Vector3 look = Vector3.Lerp(mid, kneel, 0.5f) + Vector3.up * 0.5f;
            // from across the trap, in the gap between the run and the house: his face over it, the trap in frame
            Vector3 across = mid - side * 1.45f - fwd * 0.4f + Vector3.up * 0.95f;
            Shot(across, across + fwd * 0.25f, 4f, look, look, fov: 40f);
            yield return Wait(0.3f);
            Say(lineVixenTrap, 3f, farmerVoice.vixenTrap);
            yield return Wait(farmerVoice.vixenTrap ? farmerVoice.vixenTrap.length + 0.5f : 3.2f);
            if (handsIK) handsIK.Clear();
        }

        // kneeling at the sprung trap, his hands on it: the right on the shut door where the fur is, the left on its top
        // (KneelWork alone waved his hands in front of his face)
        IEnumerator HandsOnTrap(Transform trap, float from, float until)
        {
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            if (!handsIK) yield break;
            for (float t = 0f; t < until && playing; t += Time.deltaTime)
            {
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, from + 0.6f, t));
                handsIK.weight = w; handsIK.leftScale = 1f; handsIK.rightScale = 1f;
                handsIK.rotationWeight = 0f; handsIK.hintWeight = 0f;
                handsIK.rightPosition = trap.TransformPoint(new Vector3(0.04f, trapHeight + 0.02f, trapLength - 0.06f));
                handsIK.leftPosition = trap.TransformPoint(new Vector3(-0.02f, trapHeight + 0.02f, trapLength * 0.45f));
                handsIK.lookWeight = w * 0.8f; handsIK.lookBody = 0.3f; handsIK.lookHead = 0.8f;
                handsIK.lookPosition = trap.TransformPoint(new Vector3(0f, trapHeight * 0.5f, trapLength));
                yield return null;
            }
        }

        // the side of the trap away from the hen run (the run's middle is at (17.4, 14.2))
        Vector3 AwayFromRun(Vector3 mid, Vector3 fwd)
        {
            Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
            return Vector3.Dot(side, Flat(mid - W(17.4f, 14.2f))) >= 0f ? side : -side;
        }

        // ---------- part one: the cage trap ----------

        /// <summary>The farmer carries the cage trap to her gap, kneels and sets it: the door propped up, the bait in,
        /// the catch clicks. The hunt shows its own set trap after.</summary>
        public void PlaySetTrap(Action done) => StartScene(SetTrapStory(), done, null);

        IEnumerator SetTrapStory()
        {
            var setup = Setup;
            if (!storyTrap || !setup || !setup.trapSet) yield break;
            var real = setup.trapSet.transform;
            Vector3 fwd = Flat(real.forward).normalized;   // toward the door, the hole
            Vector3 mid = real.TransformPoint(new Vector3(0f, 0f, trapLength * 0.5f));
            Vector3 side = AwayFromRun(mid, fwd);
            Vector3 kneel = Ground(mid + fwd * 0.05f + side * 0.64f);   // at its middle: his hands reach the door and the back
            Vector3 from = Ground(kneel + side * 2.0f - fwd * 2.0f);   // round the house's corner, from the field
            var copy = storyTrap.Find("CageTrap");
            var shut = copy ? copy.Find("DoorShut") : null;
            var open = copy ? copy.Find("DoorOpen") : null;
            var bait = copy ? copy.Find("Bait") : null;
            if (shut) { shut.gameObject.SetActive(true); shut.localPosition = new Vector3(shut.localPosition.x, 0f, shut.localPosition.z); }
            if (open) open.gameObject.SetActive(false);
            if (bait) bait.gameObject.SetActive(false);

            // A: up from the house with the trap swinging from his hand
            LendBucket(storyTrap, trapGrip, 0.13f);
            Place(farmer.transform, from, kneel);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            storyTrap.gameObject.SetActive(true);
            bucketHold = BucketHold.InHand; bucketBlend = 0f; handsWeight = 0f;
            // from out in the open north of it (the run is west and south)
            // the hen run is west of it, the house close east, the field walls north: the open ground is the strip
            // between it and the walls, so the cameras are north-west of it, looking back at the house
            Vector3 cam = mid + side * 2.6f + fwd * 1.3f + Vector3.up * 1.3f;
            Shot(cam, cam + Flat(kneel - cam).normalized * 0.25f, 4.5f, from + Vector3.up * 0.9f, kneel + Vector3.up * 0.6f, fov: 44f);
            yield return FarmerTo(1.15f, "Walk", kneel);
            yield return Turn(farmer.transform, mid, 0.3f);

            // B: down on one knee, the trap lowered into place, facing the hole
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            Vector3 heldAt = storyTrap.position;
            Quaternion heldRot = storyTrap.rotation;
            bucketHold = BucketHold.Placed; bucketBlend = 1f;
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 1.1f);
                bucketPlacePos = Vector3.Lerp(heldAt, mid, e); bucketPlaceRot = Quaternion.Slerp(heldRot, real.rotation, e);
                handsWeight = 1f;
                yield return null;
            }
            bucketPlacePos = mid; bucketPlaceRot = real.rotation;
            PlayAt(rescueSounds.bucketDown, mid, 0.6f, 1.3f);
            farmer.CrossFadeInFixedTime("KneelWork", 0.5f);

            // C: close, low at the door: he lifts it up in its guides, drops the bait in, and the catch clicks
            Vector3 doorAt = mid + fwd * (trapLength * 0.5f);
            // from across it, low, in the gap between the run and the house: the door, the bait, his hands and face
            Vector3 close = mid - side * 1.25f + fwd * 0.15f + Vector3.up * 0.65f;
            Shot(close, close - fwd * 0.1f, 4f, mid + fwd * 0.25f + side * 0.2f + Vector3.up * 0.35f, mid + fwd * 0.1f + side * 0.25f + Vector3.up * 0.4f, fov: 46f);
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            Vector3 baitDrop = mid - fwd * (trapLength * 0.5f - 0.16f);
            float lift = trapHeight * 0.93f;
            bool clicked = false, dropped = false;
            for (float t = 0f; t < 3.2f; t += Time.deltaTime)
            {
                // the handle let go; his right hand to the door's top bar, up with it
                float off = 1f - Mathf.SmoothStep(0f, 1f, t / 0.35f);
                handsWeight = off;
                float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.3f, t));
                if (shut) shut.localPosition = new Vector3(shut.localPosition.x, up * lift, shut.localPosition.z);
                Vector3 doorTop = (shut ? shut.position : doorAt) + Vector3.up * trapHeight;
                // his left hand over the back of the trap: the bait drops in through the top
                float leftIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 1.8f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.3f, 2.8f, t)));
                float rightOn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.5f, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2.6f, 3.1f, t)));
                if (!dropped && t >= 1.9f)
                {
                    dropped = true;
                    if (bait) StartCoroutine(DropBait(bait, trapHeight - 0.03f, 0.02f, 0.3f));
                }
                if (!clicked && t >= 2.4f)
                {
                    clicked = true;
                    if (setup.trapSound) Game.Core.Audio.AudioService.Play(setup.trapSound, doorAt);
                }
                if (handsIK && t > 0.35f)
                {
                    handsIK.weight = Mathf.Max(rightOn, leftIn);
                    handsIK.rightScale = handsIK.weight > 0f ? rightOn / handsIK.weight : 0f;
                    handsIK.leftScale = handsIK.weight > 0f ? leftIn / handsIK.weight : 0f;
                    handsIK.rotationWeight = 0f; handsIK.hintWeight = 0f;
                    handsIK.rightPosition = doorTop + Vector3.up * 0.03f;
                    handsIK.leftPosition = baitDrop + Vector3.up * (trapHeight + 0.06f);
                    handsIK.lookWeight = 0.7f; handsIK.lookBody = 0.3f; handsIK.lookHead = 0.8f;
                    handsIK.lookPosition = Vector3.Lerp(doorAt, mid, 0.5f) + Vector3.up * 0.15f;
                }
                yield return null;
            }
            if (handsIK) handsIK.Clear();
            yield return Wait(0.4f);
        }

        // the bait falls from his fingers to the floor of the trap behind the treadle
        static IEnumerator DropBait(Transform bait, float fromY, float toY, float seconds)
        {
            bait.gameObject.SetActive(true);
            Vector3 p = bait.localPosition;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                bait.localPosition = new Vector3(p.x, Mathf.Lerp(fromY, toY, u * u), p.z);
                yield return null;
            }
            bait.localPosition = new Vector3(p.x, toY, p.z);
        }

        // ---------- part one: the trail camera, and that night ----------

        /// <summary>The farmer kneels at the oak and straps the camera on, its red light blinking; that night the
        /// vixen trots past, the flash goes, and the frame becomes <paramref name="photo"/> (the photo part two's
        /// briefing shows), with its caption.</summary>
        public void PlaySetCamera(Texture photo, string caption, Action done)
        {
            var setup = Setup;
            if (setup && setup.cameraSet) { cameraHomePos = setup.cameraSet.transform.position; cameraHomeRot = setup.cameraSet.transform.rotation; }
            StartScene(SetCameraStory(photo, caption), done, SetCameraSkipped);
        }

        void SetCameraSkipped()
        {
            var setup = Setup;
            if (setup && setup.cameraSet) setup.cameraSet.transform.SetPositionAndRotation(cameraHomePos, cameraHomeRot);
            EndVixenNight();
        }

        IEnumerator SetCameraStory(Texture photo, string caption)
        {
            var setup = Setup;
            if (!setup || !setup.cameraSet || !setup.cameraLook) yield break;
            var camera = setup.cameraSet.transform;
            var led = camera.Find("Led");
            if (led) led.gameObject.SetActive(false);
            Vector3 lens = Flat(camera.forward).normalized;
            Vector3 kneel = Ground(cameraHomePos + lens * 0.5f);   // his knees under it, his hands at it
            Vector3 side = Vector3.Cross(Vector3.up, lens);
            Vector3 from = Ground(kneel + lens * 2.4f - side * 1.2f);

            // A: up to the oak with the camera in his hand
            LendBucket(camera, cameraGrip, 0.04f);
            Place(farmer.transform, from, kneel);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            setup.cameraSet.SetActive(true);
            bucketHold = BucketHold.InHand; bucketBlend = 0f; handsWeight = 0f;
            Vector3 trunk = cameraHomePos - lens * 0.3f;
            Vector3 wide = kneel + side * 2.6f + lens * 1.4f + Vector3.up * 1.3f;
            Shot(wide, wide + lens * 0.3f, 4.5f, Vector3.Lerp(from, trunk, 0.4f) + Vector3.up * 1.1f, trunk + Vector3.up * 0.7f, fov: 46f);
            yield return FarmerTo(1.15f, "Walk", kneel);
            yield return Turn(farmer.transform, trunk, 0.3f);

            // B: on one knee, the camera up against the bark, both hands strapping it round the trunk
            farmer.CrossFadeInFixedTime("KneelDown", 0.3f);
            StartCoroutine(After(1.2f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            Vector3 heldAt = camera.position;
            Quaternion heldRot = camera.rotation;
            bucketHold = BucketHold.Placed; bucketBlend = 1f;
            for (float t = 0f; t < 1.0f; t += Time.deltaTime)
            {
                float e = Mathf.SmoothStep(0f, 1f, t / 1.0f);
                bucketPlacePos = Vector3.Lerp(heldAt, cameraHomePos, e); bucketPlaceRot = Quaternion.Slerp(heldRot, cameraHomeRot, e);
                handsWeight = 1f;
                yield return null;
            }
            bucketPlacePos = cameraHomePos; bucketPlaceRot = cameraHomeRot;
            // from beside the trunk, clear of his arms: his hands on the camera
            Vector3 close = cameraHomePos + side * 1.0f + lens * 0.6f + Vector3.up * 0.2f;   // out of the fluted trunk
            Shot(close, close - side * 0.12f, 3f, cameraHomePos + lens * 0.15f + Vector3.up * 0.05f, cameraHomePos + Vector3.up * 0.03f, fov: 40f);
            if (!handsIK) handsIK = farmer.GetComponent<FarmerHandsIK>();
            Vector3 right = Vector3.Cross(Vector3.up, Flat(cameraHomeRot * Vector3.forward)).normalized;
            Vector3 centre = cameraHomePos + Vector3.up * (cameraGrip * 0.5f);
            bool strapped = false;
            for (float t = 0f; t < 2.0f; t += Time.deltaTime)
            {
                handsWeight = 0f;   // the bucket's own hand off: both hands here
                float w = Mathf.SmoothStep(0f, 1f, t / 0.3f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 2.0f, t)));
                // the strap pulled round the trunk: the hands go out to its sides and back
                float pull = Mathf.Sin(Mathf.Clamp01(Mathf.InverseLerp(0.4f, 1.4f, t)) * Mathf.PI);
                if (handsIK)
                {
                    handsIK.weight = w; handsIK.leftScale = 1f; handsIK.rightScale = 1f;
                    handsIK.rotationWeight = 0f; handsIK.hintWeight = 0f;
                    handsIK.rightPosition = centre - right * (0.1f + 0.12f * pull) - lens * 0.12f * pull;
                    handsIK.leftPosition = centre + right * (0.1f + 0.12f * pull) - lens * 0.12f * pull;
                    handsIK.lookWeight = w * 0.8f; handsIK.lookBody = 0.2f; handsIK.lookHead = 0.8f;
                    handsIK.lookPosition = centre;
                }
                if (!strapped && t >= 1.1f)
                {
                    strapped = true;
                    if (setup.cameraSound) Game.Core.Audio.AudioService.Play(setup.cameraSound, cameraHomePos);
                }
                yield return null;
            }
            if (handsIK) handsIK.Clear();

            // C: its little red light blinks: it is watching (he is up and walking off behind the lens: on his knees
            // in front of it, his hands and hat covered it)
            Place(farmer.transform, Ground(cameraHomePos + lens * 2.6f + side * 1.4f), cameraHomePos + lens * 7f + side * 3f);
            farmer.CrossFadeInFixedTime("Walk", 0f);
            var walkOff = StartCoroutine(FarmerTo(1.2f, "Walk", Ground(cameraHomePos + lens * 7f + side * 3f)));
            // (from the other side of the trunk, close to its face: he kneels in front of it)
            // in front, from out of the trunk's flared roots, a long lens: the bark behind it
            Vector3 ledCam = cameraHomePos - side * 0.35f + lens * 1.8f + Vector3.up * 0.1f;
            Shot(ledCam, ledCam + (cameraHomePos - ledCam) * 0.12f, 2.2f, cameraHomePos + Vector3.up * 0.05f, cameraHomePos + Vector3.up * 0.05f, fov: 14f);
            for (int i = 0; i < 3; i++)
            {
                if (led) led.gameObject.SetActive(true);
                yield return Wait(0.18f);
                if (led) led.gameObject.SetActive(false);
                yield return Wait(0.5f);
            }

            // D: that night: she trots along her line past the oak
            Fade?.Invoke(1f, 0.5f);
            yield return Wait(0.55f);
            StopCoroutine(walkOff);
            speeds.Remove(farmer.transform);
            farmer.speed = 1f;
            farmer.gameObject.SetActive(false);
            bucketHold = BucketHold.None;   // the camera stays on the trunk
            camera.SetPositionAndRotation(cameraHomePos, cameraHomeRot);
            BeginVixenNight();
            UseVixen();
            Vector3 look = setup.cameraLook.position;
            Vector3 way = Flat(setup.cameraLook.forward).normalized;
            Vector3 start = Ground(look - way * 4.3f);
            Place(wolf.transform, start, look);
            wolf.gameObject.SetActive(true);
            WolfGait("Trot", 0f, 0f);
            speeds[wolf.transform] = wolfSpeed = FoxTrotting;
            Caption?.Invoke(placeVixenNight, 2.4f);
            // just beside the trunk, behind the camera's face: it on the bark at the edge of the frame, her coming
            // along her line in front of it
            Vector3 night = cameraHomePos - lens * 0.05f + right * 0.6f + Vector3.up * 0.2f;
            Shot(night, night, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 26f);
            Fade?.Invoke(0f, 0.6f);
            predatorMove = StartCoroutine(Move(wolf.transform, FoxTrotting, new[] { Ground(look - way * 0.4f), Ground(look + way * 4f) },
                                               stop: false, onSpeed: v => wolfSpeedTarget = v));
            // as she crosses its frame: the flash
            for (float guard = 0f; guard < 6f; guard += Time.deltaTime)
            {
                if (Vector3.Dot(wolf.transform.position - look, way) > -0.3f) break;
                yield return null;
            }
            CameraFlash(cameraHomePos + lens * 0.1f, cameraHomeRot);
            Flash?.Invoke(0.5f);
            yield return Wait(0.06f);

            // E: the frame stops, and is the photo
            if (photo)
            {
                Photo?.Invoke(photo, 3.6f);
                Caption?.Invoke(caption, 3.2f);
                StopPredator();
                EndVixenNight();
                yield return Wait(3.4f);
            }
            else
            {
                yield return Wait(1.5f);
                EndVixenNight();
            }
        }

        void BeginVixenNight()
        {
            vixenNight = true;
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(EnvTimeOfDay.Mode.Night);
            foreach (var b in pausedBehaviours) if (b is Game.Core.Audio.AmbienceLoop) b.enabled = false;
            if (nightAmbience) nightAmbience.Play();
        }

        // back to the hunt's own light (under the photo or the black)
        void EndVixenNight()
        {
            StopPredator();
            if (wolf && wolf == foxCast.predator) wolf.gameObject.SetActive(false);
            if (!vixenNight) return;
            vixenNight = false;
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(HuntSession.Active ? HuntSession.Active.TimeOfDay : EnvTimeOfDay.Mode.Day);
            if (nightAmbience) nightAmbience.Stop();
        }

        // the camera's infrared flash: a brief white light from the lens into the night
        void CameraFlash(Vector3 at, Quaternion facing)
        {
            var go = new GameObject("CameraFlash");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, facing);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 75f;
            l.range = 18f;
            l.intensity = 6f;
            l.color = new Color(0.92f, 0.95f, 1f);
            l.shadows = LightShadows.None;
            Destroy(go, 0.12f);
        }
    }
}
