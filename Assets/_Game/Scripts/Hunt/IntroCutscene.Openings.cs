using System;
using System.Collections;
using System.Collections.Generic;
using Game.Animals;
using Game.Core.Analytics;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The openings of hunts 3 to 5 (owner, 2026-12-11: "all three levels should have their opening cutscenes, when
    /// animals attack prey"): the fox in the hen run at first light, the jackal digging under the paddock fence at first light,
    /// the big grey wolf taking a calf through the paddock gate by day. Each is shown the first time its hunt is played,
    /// skippable, before the briefing; the predator leaves along the trail the hunt follows. Same spawn-relative layout
    /// as the farm builder: hen house (15.9, 14.6) with its wire run x 15 to 19.8, z 12 to 16.4 (gate on the south side);
    /// the paddock's south fence near (21, -14.1); its open west gate at (13.5, -7.3).
    /// </summary>
    public sealed partial class IntroCutscene
    {
        /// <summary>One opening's actors: the predator and its prey, as puppets.</summary>
        [Serializable]
        public class OpeningCast
        {
            public Animator predator;
            [Tooltip("Where the teeth close: a point on the head, at the front of the mouth.")]
            public Transform bite;
            [Tooltip("The run clip's ground speed (m/s): the legs keep pace above it.")]
            public float runClipSpeed = 5.625f;
            [Tooltip("The walk clip's ground speed (m/s), for one with only a walk and a run (PureGait); 0: it has a trot, " +
                     "and its gaits blend.")]
            public float walkClipSpeed;
            [Tooltip("The ground speed its stalk and its trot were made for (m/s), for one that has them (the fox).")]
            public float sneakClipSpeed, trotClipSpeed;
            public Animator prey;
            public Transform preyNeck;
            [Tooltip("The prey's leg roots (they hang loose while it is carried).")]
            public Transform[] preyLegs;
        }

        [Serializable]
        public class OpeningSounds
        {
            public AudioClip henPanic, henSquawk, henCluck, doorBang;
            public AudioClip jackalCall, dig;
            public AudioClip calfBawl, herdPanic, cowMoo;
            [Tooltip("The grey wolf's low growl under its breath as it creeps in (owner, 2026-12-14).")]
            public AudioClip wolfGrowl;
            [Tooltip("Hunt 7: the wild dogs' whistling call from the dark, and a snarl at the fence.")]
            public AudioClip packCall, packSnarl;
        }

        [Header("Openings (hunts 3 to 5)")]
        [SerializeField] OpeningCast foxCast = new OpeningCast();
        [SerializeField] OpeningCast jackalCast = new OpeningCast();
        [SerializeField] OpeningCast wolfCast = new OpeningCast();
        [SerializeField] OpeningSounds openingSounds = new OpeningSounds();
        [Tooltip("Earth thrown up where the jackal digs (a particle system, off until then).")]
        [SerializeField] ParticleSystem digDirt;
        [Tooltip("The hollow the jackal digs under the paddock's rail (hidden until it digs).")]
        [SerializeField] Transform digHole;
        [Tooltip("The farmhouse door's threshold, facing out.")]
        [SerializeField] Transform houseDoor;
        [SerializeField] string placeFox = "Early morning, by the hen house";
        [SerializeField] string placeJackal = "First light, at the sheep paddock";
        [SerializeField] string placeWolf = "Midday, at the paddock";
        [SerializeField] string lineFoxShout = "Hey! Drop that hen!";
        [SerializeField] string lineFoxVow = "Every morning, that same fox. Not anymore.";
        [SerializeField] string lineJackalShout = "Jackals! Get away from my sheep!";
        [SerializeField] string lineJackalVow = "It dug right under the fence... It can't have gone far. I'll follow it.";
        [SerializeField] string lineWolfShout = "No! Not the calf! Let him go!";
        [SerializeField] string lineWolfVow = "That's the big grey one. This time, I'm going after him.";

        /// <summary>The opening being played (None: the night intro or the raid).</summary>
        OpeningKind opening;
        string openingAfter;                       // a caption as the hunt begins (none now: each opening is in its hunt's light)
        static readonly HashSet<string> openingsPlayedThisRun = new HashSet<string>();
        float predatorRunClip = WolfRunClipSpeed;
        float boltSpeed = 2.4f;                    // how fast the prey runs from it

        string HuntId => HuntSession.Active && HuntSession.Active.Hunt ? HuntSession.Active.Hunt.huntId : "";

        /// <summary>Plays the first of the states the animator has (the species name their clips differently).</summary>
        static void Anim(Animator a, float fade, params string[] states)
        {
            if (!a) return;
            foreach (var s in states)
                if (a.HasState(0, Animator.StringToHash(s))) { a.CrossFadeInFixedTime(s, fade); return; }
        }

        void HideCasts()
        {
            foreach (var c in new[] { foxCast, jackalCast, wolfCast })
            {
                if (c == null) continue;
                if (c.predator) c.predator.gameObject.SetActive(false);
                if (c.prey) c.prey.gameObject.SetActive(false);
            }
            if (digDirt) digDirt.gameObject.SetActive(false);
            HidePack();
        }

        IEnumerator PlayOpening()
        {
            var kind = opening;
            bool vixen = kind == OpeningKind.Vixen || kind == OpeningKind.VixenMorning;
            bool pack = kind == OpeningKind.PackRaid || kind == OpeningKind.GoatRaid, cache = kind == OpeningKind.JackalCache, grass = kind == OpeningKind.FoxGrass;
            var cast = kind == OpeningKind.Fox || grass || vixen ? foxCast : kind == OpeningKind.Jackal || cache ? jackalCast : pack ? packCast : wolfCast;
            playing = true;
            openingsPlayedThisRun.Add(HuntId);
            startTime = Time.time;
            // the intro's own cast stays away; this opening's predator and prey take their parts
            foreach (var a in new Component[] { wolf, goat, rifle }) if (a) a.gameObject.SetActive(false);
            UseCast(cast);
            farmer.gameObject.SetActive(true);
            // the vixen takes no hen (she is driven off first); in the morning only the farmer is there
            if (kind != OpeningKind.VixenMorning) wolf.gameObject.SetActive(true);
            if (!vixen && !pack && !cache) goat.gameObject.SetActive(true);

            // the jackal's at first light, as its hunt (owner, 2026-12-15: a night opening before a dawn hunt jarred);
            // the vixen's in her hunt's own light
            var mode = vixen || pack || cache || grass ? (HuntSession.Active ? HuntSession.Active.TimeOfDay : EnvTimeOfDay.Mode.Dawn)
                     : kind == OpeningKind.Fox || kind == OpeningKind.Jackal ? EnvTimeOfDay.Mode.Dawn : EnvTimeOfDay.Mode.Day;
            BeginOpening(mode);
            AnalyticsEvents.Log("opening_start", ("hunt", HuntId));
            Started?.Invoke();
            Fade?.Invoke(1f, 0f);
            Fade?.Invoke(0f, 1.4f);
            openingAfter = null;
            yield return kind switch
            {
                OpeningKind.Fox => FoxOpening(),
                OpeningKind.Jackal => JackalOpening(),
                OpeningKind.Vixen => VixenOpening(),
                OpeningKind.VixenMorning => VixenMorning(),
                OpeningKind.PackRaid => PackOpening(),
                OpeningKind.JackalCache => CacheOpening(),
                OpeningKind.FoxGrass => FoxGrassOpening(),
                OpeningKind.GoatRaid => GoatsOpening(),
                _ => WolfOpening(),
            };
            yield return End(skipped: false);
        }

        // an opening's predator and prey become the puppets the actor code drives (the wolf and the goat of the intro)
        void UseCast(OpeningCast cast)
        {
            wolf = cast.predator; wolfJaw = cast.bite; biteOffset = Vector3.zero;
            predatorRunClip = Mathf.Max(0.5f, cast.runClipSpeed);
            predatorWalkClip = cast.walkClipSpeed;
            predatorSneakClip = cast.sneakClipSpeed; predatorTrotClip = cast.trotClipSpeed;
            wolfState = null; wolfSpeed = wolfSpeedTarget = 0f;
            railDip = 0f;
            goat = cast.prey; goatNeck = cast.preyNeck; goatLegs = cast.preyLegs ?? new Transform[0];
            legTips = new Transform[goatLegs.Length];
            for (int i = 0; i < legTips.Length; i++)
            {
                var t = goatLegs[i];
                for (int d = 0; d < 3 && t && t.childCount > 0; d++) t = t.GetChild(0);
                legTips[i] = t;
            }
        }

        // the hunt's screen away, the shot camera on, the opening's light; by day the day's sounds go on
        void BeginOpening(EnvTimeOfDay.Mode mode)
        {
            clues = FindObjectsByType<Clue>(FindObjectsSortMode.None);
            foreach (var c in hiddenCanvases) if (c) c.enabled = false;
            bool night = mode == EnvTimeOfDay.Mode.Night;
            foreach (var b in pausedBehaviours) if (b && !(b is Game.Core.Audio.AmbienceLoop && !night)) b.enabled = false;
            if (playerCamera)
            {
                playerCamera.enabled = false;
                playerListener = playerCamera.GetComponent<AudioListener>();
                if (playerListener) playerListener.enabled = false;
            }
            shotCamera.gameObject.SetActive(true);
            if (EnvTimeOfDay.Active) EnvTimeOfDay.Active.SetMode(mode);
            if (night && nightAmbience) nightAmbience.Play();
        }

        static Livestock[] Herd(string prefix) =>
            Array.FindAll(FindObjectsByType<Livestock>(FindObjectsSortMode.None), l => l.name.StartsWith(prefix));

        // the predator's current walk: one at a time (two at once fought over its position)
        Coroutine predatorMove;
        void StopPredator() { if (predatorMove != null) StopCoroutine(predatorMove); predatorMove = null; }
        void PredatorTo(float speed, params Vector3[] path)
        {
            StopPredator();
            predatorMove = StartCoroutine(Move(wolf.transform, speed, path, onSpeed: v => wolfSpeedTarget = v));
        }

        // the farmer's own line and his voice
        void Shout(string line, AudioClip voice, float seconds = 2.2f)
        {
            Say(line, seconds, voice);
            farmer.CrossFadeInFixedTime("Yell", 0.2f);
        }

        // ---------- the fox and the hen (hunt 3) ----------

        const float FoxSlipping = 0.36f;   // m/s: its crawl under the wire, a little quicker than its stalk in the grass

        // How the foxes of hunts 3 and 6 come (staged anew 2026-12-23: they came all the way in the pack's stiff walk, stood
        // upright at the wire and turned on the spot before the hole). Along the foot of the field wall at a trot; from
        // the house's corner it sees the hens, its head comes round to them, and it sinks into a crawl.
        IEnumerator FoxUpTheLane(BodyBend fox, Vector3 hens)
        {
            WolfGait("Trot", 0f, 0f);
            speeds[wolf.transform] = wolfSpeed = FoxTrotting;
            StartCoroutine(After(1.6f, () => { if (fox) fox.Look(hens); }));
            yield return Move(wolf.transform, FoxTrotting, new[] { W(25.0f, 20.05f), W(22.7f, 19.35f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);
            WolfGait("Sneak", FoxSlipping, 0.45f);
            yield return Move(wolf.transform, FoxSlipping, new[] { W(22.2f, 19.0f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);
        }

        void FoxInTheLane() => Place(wolf.transform, W(26.2f, 20.2f), W(25.0f, 20.05f));

        // Then in through the hole torn low in the wire (the builder's FoxHole), straight at it and low enough for it,
        // until its tail is clear of the fence; there it stops in mid-step.
        IEnumerator FoxThroughTheHole()
        {
            Place(wolf.transform, W(20.75f, 16.33f), W(20.35f, 16.1f));
            yield return Move(wolf.transform, FoxSlipping, new[] { W(20.35f, 16.1f), W(19.8f, 15.9f), W(19.25f, 15.78f) }, onSpeed: v => wolfSpeedTarget = v);
        }

        // Out of the hole and off: up the lane past the farmhouse's door on the field wall's side, past the wall's end
        // (30.6, 20.9), then away east.
        Vector3[] FoxAway() => new[] { W(20.95f, 17.3f), W(21.6f, 18.8f), W(22.9f, 20.0f), W(24.6f, 20.35f), W(28f, 20.35f), W(31f, 20.4f), W(33.8f, 21.8f), W(36f, 30f), W(37f, 39f) };

        IEnumerator FoxOpening()
        {
            boltSpeed = 2.2f;
            ShowSigns(false);   // no feathers and no prints yet
            Caption?.Invoke(placeFox, 3.4f);
            var hens = Herd("Chicken");
            // the hen pecks out in the run, the nearest to the hole; the fox comes along the field wall from the east
            Vector3 henAt = W(17.6f, 14.3f);
            Place(goat.transform, henAt, W(16.9f, 15.2f));
            Anim(goat, 0f, "Idle1");
            FoxInTheLane();
            var fox = Bend(wolf);
            Vector3 door = houseDoor ? houseDoor.position : W(23.6f, 18.8f);
            Vector3 doorOut = houseDoor ? houseDoor.forward : (W(18f, 14f) - door).normalized;
            farmer.gameObject.SetActive(false);   // in the house

            // A: the yard at first light: the hen house and its run, the hens pecking
            Shot(G(18.4f, 2.9f, 8.0f), G(18.0f, 2.5f, 9.0f), 4f, W(17.5f, 14.4f) + Vector3.up * 0.5f, W(18f, 14.8f) + Vector3.up * 0.4f, fov: 44f);
            PlayAt(openingSounds.henCluck, W(17.5f, 14.5f), 0.8f);
            yield return At(3.4f);

            // B: something red comes along the foot of the field wall at a trot. It sees them, and sinks
            Vector3 wallCam = G(23.2f, 0.45f, 17.4f);
            Shot(wallCam, wallCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.25f, 42f);
            yield return FoxUpTheLane(fox, henAt);

            // C: from inside the run, past the hen, who has seen nothing: it slides in under the torn wire behind her
            HoldHens(hens, (W(16.9f, 15.3f), 60f), (W(18.75f, 13.0f), 200f), (W(17.9f, 12.65f), 340f), (W(16.7f, 12.5f), 120f));
            Vector3 runCam = G(17.2f, 0.4f, 12.5f), both = Vector3.Lerp(henAt, W(19.3f, 15.8f), 0.5f) + Vector3.up * 0.16f;
            Shot(runCam, runCam, 0f, both, both, fov: 24f);
            yield return FoxThroughTheHole();
            Anim(goat, 0.2f, "Idle2", "IdleLookAround");   // her head comes up
            yield return Wait(0.5f);

            // D: the rush. She bolts along the run, the others beat about it; it has her in a few bounds
            ReleaseHerd();
            foreach (var h in hens) if (h) h.Startle(wolf.transform.position);
            PlayAt(openingSounds.henPanic, henAt, 1f);
            kidRun = StartCoroutine(Bolt(W(16.9f, 13.5f), W(16.0f, 12.8f)));
            if (fox) fox.Look(goat.transform);
            WolfGait("Locomotion", 0f, 0.14f);
            Vector3 chaseCam = G(19.35f, 1.0f, 12.45f);
            StartCoroutine(After(0.22f, () => Shot(chaseCam, chaseCam, 0f, Vector3.zero, Vector3.zero, goat.transform, 0.16f, 40f)));
            yield return Chase(wolf.transform, goat.transform, FoxRushing, 1.5f, 1.4f);
            yield return Pounce();
            StartGrab();
            PlayOn(openingSounds.henSquawk, goat.transform, 1f);
            yield return Wait(0.5f);   // its head comes up with her

            // E: the farmer bursts out of the house and shouts; beyond him it swings round the run with her, to its hole
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, door, door + doorOut);
            farmer.CrossFadeInFixedTime("Idle", 0f);
            PlayAt(openingSounds.doorBang, door + Vector3.up * 1.2f, 0.9f);
            Vector3 side = Vector3.Cross(Vector3.up, doorOut);
            Vector3 yard = door + doorOut * 3.2f + side * 1.6f + Vector3.up * 1.45f;
            Shot(yard, yard, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            if (fox) fox.LookAhead();
            CutTo("Trot", 2.2f, W(17.4f, 12.75f), W(18.3f, 12.7f));
            PredatorTo(2.4f, W(18.3f, 12.75f), W(18.9f, 13.6f), W(18.6f, 15.05f), W(19.05f, 15.75f), W(19.8f, 15.9f), W(20.4f, 16.15f), W(20.95f, 17.2f));
            yield return Turn(farmer.transform, W(19.5f, 15.6f), 0.35f);
            Shout(lineFoxShout, farmerVoice.foxShout);
            yield return Wait(1.65f);

            // F: out, and away up the lane with her, past him on the wall's side; he turns with it and runs after it
            ShowSigns(true);   // what it has left behind
            Vector3 eastCam = G(18.6f, 0.7f, 19.6f);
            Shot(eastCam, eastCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.25f, 46f);
            CutTo("Locomotion", 3.2f, W(20.55f, 16.35f), W(20.95f, 17.3f));
            PredatorTo(3.9f, FoxAway());
            var after = StartCoroutine(RunAfter(wolf.transform, 1.6f, W(25.2f, 19.95f), W(27.6f, 20.38f), W(31.3f, 20.4f)));
            yield return Wait(2.9f);

            // G: he comes to the end of the lane and stops, looking after it
            StopCoroutine(after);
            StopPredator();
            carrying = false;
            wolf.gameObject.SetActive(false);
            goat.gameObject.SetActive(false);
            yield return AtLaneEnd(W(36f, 30f));
            yield return LookingAfter(farmer, lineFoxVow, farmerVoice.foxVow, clear: true);
        }

        // The predator somewhere else after a cut, already going at that pace (what hangs from its jaws does not swing
        // from the jump).
        void CutTo(string gait, float speed, Vector3 at, Vector3 toward)
        {
            StopPredator();
            RunOn(wolf.transform, at, toward, speed);
            WolfGait(gait, speed, 0f);
            wolfSpeed = speed;
            if (carrying) { lastBite = BitePoint(); lastBiteVel = Vector3.zero; }
        }

        // The run's own hens where a shot wants them, pecking, until something frightens them (ReleaseHerd). Inside
        // their area (x 16.6 to 19.4, z 12.4 to 15.4), or they jump into it when let go.
        void HoldHens(Livestock[] hens, params (Vector3 spot, float yaw)[] at) => Hold(hens, new[] { "Idle1", "Idle2" }, at);

        // farm animals standing where a shot wants them, each at one of these idles, until ReleaseHerd
        void Hold(Livestock[] herd, string[] idles, params (Vector3 spot, float yaw)[] at)
        {
            for (int i = 0; i < herd.Length && i < at.Length; i++)
            {
                if (!herd[i]) continue;
                herd[i].enabled = false;
                heldStill.Add(herd[i]);
                herd[i].transform.SetPositionAndRotation(at[i].spot, Quaternion.Euler(0f, at[i].yaw, 0f));
                var a = herd[i].GetComponentInChildren<Animator>();
                if (!a) continue;
                a.speed = 1f;
                Anim(a, 0f, idles[i % idles.Length]);
            }
        }

        // The farmer in the lane: turned with it as it goes by, as fast as he can, then after it at a run.
        IEnumerator RunAfter(Transform what, float turning, params Vector3[] path)
        {
            if (!holding) farmer.CrossFadeInFixedTime("Idle", 0.35f);
            for (float t = 0f; t < turning; t += Time.deltaTime)
            {
                var to = Quaternion.LookRotation(Flat(what.position - farmer.transform.position));
                farmer.transform.rotation = Quaternion.RotateTowards(farmer.transform.rotation, to, 240f * Time.deltaTime);
                yield return null;
            }
            if (path.Length == 0) yield break;
            PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", path);
        }

        // He comes out of the lane past the house, at a run, and stops, looking where it went.
        IEnumerator AtLaneEnd(Vector3 where)
        {
            Place(farmer.transform, W(29.4f, 20.38f), W(31.3f, 20.4f));
            speeds[farmer.transform] = FarmerRunClipSpeed;
            Shot(G(34.2f, 1.6f, 22.6f), G(34.0f, 1.6f, 22.5f), 4f, Vector3.zero, Vector3.zero, farmer.transform, 1.4f, 34f);
            yield return FarmerTo(FarmerRunClipSpeed, "Run", W(31.3f, 20.4f));
            yield return Turn(farmer.transform, where, 0.45f);
        }

        // the last shot of an opening: from his side, his face turned to where it went, a slow move in (the raid's)
        // (clear: from whichever side has nothing in front of the lens; hunt 6's corner of the run has its posts)
        IEnumerator LookingAfter(Animator who, string line, AudioClip voice, bool clear = false)
        {
            Vector3 dir = who.transform.forward, side = Vector3.Cross(Vector3.up, dir);
            Vector3 head = who.transform.position + Vector3.up * 1.5f;
            Vector3 camAt = who.transform.position + side * 2.3f + dir * 0.35f + Vector3.up * 1.55f;
            Vector3 lookAt = head + dir * 0.5f;
            if (clear)
            {
                // in front of him, three-quarters on, his face and where he looks behind him: the side with nothing
                // in the way
                Vector3 p = who.transform.position;
                lookAt = head + dir * 0.15f;
                camAt = ClearShot(lookAt, p + dir * 2.2f + side * 1.3f + Vector3.up * 1.6f, p + dir * 2.2f - side * 1.3f + Vector3.up * 1.6f,
                                  p + dir * 1.6f + side * 2.0f + Vector3.up * 1.6f, p + dir * 1.6f - side * 2.0f + Vector3.up * 1.6f);
                side = Vector3.Dot(camAt - p, side) >= 0f ? side : -side;
                side *= 0.6f;   // a smaller drift across
            }
            Shot(camAt, camAt - side * 0.45f, 4f, lookAt, lookAt, fov: 40f);
            yield return Wait(0.5f);
            Say(line, 2.8f, voice);
            yield return Wait(voice ? voice.length + 0.4f : 3f);
        }

        // ---------- the jackal and the lamb (hunt 4) ----------

        IEnumerator JackalOpening()
        {
            boltSpeed = 2.6f;
            Caption?.Invoke(placeJackal, 3.4f);
            var flock = Herd("Sheep");
            Place(goat.transform, W(21.7f, -12.2f), W(23.5f, -12.8f));
            Anim(goat, 0f, "IdleGraze");
            Place(wolf.transform, W(18.4f, -18.9f), W(21.6f, -15.8f));   // near: it walks up (between walk and run it looked stretched)
            farmer.gameObject.SetActive(false);
            if (digDirt) DigDirtAt(W(22f, -14.6f), W(22f, -15f) - W(22f, -13f));
            // the cows sleep in the paddock's north-east corner, out of the chase (one walked into the lens)
            int c = 0;
            foreach (var cow in Herd("Cow"))
            {
                if (!cow) continue;
                cow.enabled = false;
                heldStill.Add(cow);
                Place(cow.transform, W(28.5f - c * 1.8f, -3.5f - (c % 2) * 1.2f), W(28.5f - c * 1.8f + 1f, -2.5f));
                Anim(cow.GetComponentInChildren<Animator>(), 0f, "IdleBreathe", "Idle1", "Idle");
                c++;
            }

            // A: the paddock in the first grey light, the flock still dozing; far off, jackals call
            Shot(G(26f, 3.2f, -22f), G(25.2f, 2.9f, -20.8f), 4f, W(21.5f, -12.5f) + Vector3.up * 0.4f, W(21.2f, -13.2f) + Vector3.up * 0.4f, fov: 44f);
            PlayAt(openingSounds.jackalCall, W(-6f, -40f) + Vector3.up * 3f, 0.9f);
            yield return At(3.3f);

            // B: one walks up out of the long grass to the south fence
            WolfGait("Locomotion", 0f);
            Vector3 low = G(15.2f, 0.5f, -17.5f);
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 44f);
            yield return Move(wolf.transform, JackalWalk, new[] { W(21.6f, -15.8f), W(22f, -15.0f) }, onSpeed: v => wolfSpeedTarget = v);

            // C: it digs under the bottom rail, earth flying
            Vector3 digCam = G(24.0f, 0.55f, -16.6f);
            Shot(digCam, digCam + new Vector3(-0.3f, 0f, 0.4f), 4f, W(22f, -14.5f) + Vector3.up * 0.25f, W(22f, -14.3f) + Vector3.up * 0.25f, fov: 40f);
            yield return Turn(wolf.transform, W(22f, -13f), 0.3f);
            WolfGait("Sniff", 0f);
            yield return Wait(0.6f);
            WolfGait("Dig", 0f, 0.25f);   // the front paws going in turn (was the sniff played fast)
            yield return Wait(0.2f);
            if (digDirt) { digDirt.gameObject.SetActive(true); digDirt.Play(); }
            if (digHole) StartCoroutine(Grow(digHole, 2.4f));
            PlayAt(openingSounds.dig, W(22f, -14.6f), 1f);
            yield return Wait(2.6f);
            if (digDirt) digDirt.Stop();

            // D: under the fence and in, low through the hollow it dug; the lamb bolts, the flock panics; the jackal
            // runs it down and grabs it
            railAt = W(22f, -14.2f);   // the bottom rail, halfway between two posts
            railAcross = Flat(W(22f, -13f) - railAt).normalized;
            railDip = 0.2f;
            WolfGait("Locomotion", 0f);
            yield return Move(wolf.transform, JackalWalk, new[] { W(22.05f, -13.3f) }, onSpeed: v => wolfSpeedTarget = v);
            foreach (var s in flock) if (s) s.Startle(wolf.transform.position);
            PlayAt(raidSounds.flockPanic, W(22f, -10f), 0.9f);
            kidRun = StartCoroutine(Bolt(W(23.4f, -11.2f), W(25.2f, -10.6f)));
            Vector3 inCam = G(26.8f, 1.0f, -13.4f);
            Shot(inCam, inCam, 0f, Vector3.zero, Vector3.zero, goat.transform, 0.3f, 44f);
            yield return Wait(0.15f);
            yield return Chase(wolf.transform, goat.transform, 4.8f, 0.9f, 1.8f);
            // a low lunge at its neck, at a run (owner, 2026-12-14: its attack clip reared up, the body lifted into the
            // air before the bite)
            Vector3 toLamb = Flat(goat.transform.position - wolf.transform.position).normalized;
            wolfSpeedTarget = predatorRunClip;
            StartCoroutine(Leap(wolf.transform, Ground(goat.transform.position - toLamb * 0.45f), 0.3f, 0f));
            yield return Wait(0.24f);
            StartGrab();
            PlayOn(raidSounds.lambCry, goat.transform, 1f);
            yield return Wait(0.8f);

            // E: the farmer runs up to the north fence with a shout, too far away
            farmer.gameObject.SetActive(true);
            Place(farmer.transform, W(21.5f, 4f), W(21.5f, -2f));
            Vector3 f0 = farmer.transform.position;
            Vector3 farm = f0 + new Vector3(2.6f, 1.5f, -4.2f);
            Shot(farm, farm, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            farmer.CrossFadeInFixedTime("Run", 0f);
            StartCoroutine(FarmerTo(FarmerRunClipSpeed, "Run", W(21.6f, -0.6f)));
            PlayOn(raidSounds.farmerRun, farmer.transform, 0.7f);
            // the jackal drags the lamb back through its hole meanwhile
            WolfGait("Locomotion", 0f);
            PredatorTo(JackalWalk * 1.3f, W(22.2f, -13.0f), W(22f, -14.2f), W(21.8f, -15.6f));   // low under the rail again
            yield return Wait(1.1f);
            Shout(lineJackalShout, farmerVoice.jackalShout);
            yield return Wait(1.6f);

            // F: out under the fence and away south-west with it
            Vector3 outCam = G(12.5f, 0.8f, -19.0f);   // off its line (at -21.5 it brushed the lens)
            Shot(outCam, outCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.3f, 46f);
            StopPredator();
            predatorMove = StartCoroutine(JackalAway());
            yield return Wait(2.8f);

            // G: the farmer kneels at the hole under the fence
            Place(farmer.transform, W(22.3f, -15.4f), W(21.9f, -14.4f));
            farmer.CrossFadeInFixedTime("KneelDown", 0f);
            StartCoroutine(After(1.4f, () => farmer.CrossFadeInFixedTime("KneelWork", 0.5f)));
            Vector3 kd = farmer.transform.forward, ks = Vector3.Cross(Vector3.up, kd);
            // from outside the fence, beside him (further in, it looked at him through the rails)
            Vector3 kc = farmer.transform.position + ks * 2.2f + kd * 0.15f + Vector3.up * 0.85f;   // level with him: his profile
            Vector3 kl = farmer.transform.position + kd * 0.6f + Vector3.up * 0.4f;
            Shot(kc, kc - ks * 0.35f, 5f, kl, kl, fov: 42f);
            yield return Wait(1.2f);
            Say(lineJackalVow, 3.2f, farmerVoice.jackalVow);
            yield return Wait(farmerVoice.jackalVow ? farmerVoice.jackalVow.length + 0.3f : 3.4f);
        }

        const float JackalWalk = 0.85f;   // m/s: its walk clip a little quickened (the clip's own pace is 0.75)

        /// <summary>Puts the (hidden) dig dirt at the jackal's front paws, throwing the earth up and back toward `back`
        /// (behind it, past its hind legs: a digging dog's spoil lands behind it).</summary>
        void DigDirtAt(Vector3 at, Vector3 back)
        {
            back.y = 0f;
            digDirt.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.up * 1.3f + back.normalized));
            digDirt.gameObject.SetActive(false);
        }

        // the hollow it digs, opening up under the rail as it digs
        IEnumerator Grow(Transform t, float seconds)
        {
            Vector3 full = t.localScale;
            t.gameObject.SetActive(true);
            for (float e = 0f; e < seconds; e += Time.deltaTime) { t.localScale = full * Mathf.Lerp(0.2f, 1f, e / seconds); yield return null; }
            t.localScale = full;
        }

        IEnumerator JackalAway()
        {
            WolfGait("Locomotion", 0f);
            railDip = 0f;
            yield return Move(wolf.transform, 4.6f, new[] { W(17f, -19.5f), W(11f, -24f), W(5.5f, -26.5f), W(-3f, -28.5f) },
                              stop: false, onSpeed: v => wolfSpeedTarget = v);
            wolf.gameObject.SetActive(false);
        }

        // ---------- the grey wolf and the calf (hunt 5) ----------

        IEnumerator WolfOpening()
        {
            boltSpeed = 2.8f;
            Caption?.Invoke(placeWolf, 3.4f);
            var herd = Herd("Cow");
            Place(goat.transform, W(16.4f, -8.2f), W(18f, -7.4f));
            Anim(goat, 0f, "IdleGraze");
            Place(wolf.transform, W(-7f, -16f), W(3f, -12f));
            Place(farmer.transform, W(3.5f, 3.2f), W(6f, -1f));
            farmer.CrossFadeInFixedTime("Idle", 0f);

            // A: the paddock by day; the calf grazes inside the open gate, its mother close by
            Shot(G(8.5f, 2.6f, -1.8f), G(9.2f, 2.4f, -2.6f), 4f, W(15.8f, -7.6f) + Vector3.up * 0.5f, W(16.2f, -8f) + Vector3.up * 0.45f, fov: 42f);
            PlayAt(openingSounds.cowMoo, W(20f, -6f), 0.6f);
            yield return At(3.3f);

            // B: a big grey wolf creeps up from the west, low
            WolfGait("Sneak", 0f, 0.3f);
            Vector3 low = G(4.5f, 0.6f, -13.2f);
            Shot(low, low, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.4f, 42f);
            // a low growl under its breath as it closes in, quiet (owner, 2026-12-14), and again nearer
            StartCoroutine(After(1.4f, () => PlayOn(openingSounds.wolfGrowl, wolf.transform, 0.5f)));
            StartCoroutine(After(5.2f, () => PlayOn(openingSounds.wolfGrowl, wolf.transform, 0.42f, 0.94f)));
            yield return Move(wolf.transform, 1.1f, new[] { W(-1f, -13.2f), W(5f, -11f), W(9.8f, -8.8f) },
                              onSpeed: v => wolf.speed = Mathf.Clamp(v / 0.47f, 1f, 2.4f));
            wolf.speed = 1f;
            WolfGait("Alert", 0f, 0.3f);
            yield return Turn(wolf.transform, goat.transform.position, 0.4f);
            yield return Wait(0.5f);

            // C: the charge through the open gate; the calf bolts, the cows scatter; the wolf seizes it by the neck
            Vector3 gateCam = G(18.6f, 1.2f, -11.6f);
            Shot(gateCam, gateCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 46f);
            WolfGait("Locomotion", 0f);
            PlayOn(raidSounds.wolfRun, wolf.transform, 0.8f);
            StartCoroutine(After(0.35f, () =>
            {
                foreach (var c in herd) if (c) c.Startle(W(13.5f, -7.3f));
                PlayAt(openingSounds.herdPanic, W(20f, -7f), 0.9f);
                kidRun = StartCoroutine(Bolt(W(19.5f, -7.0f), W(22.5f, -5.8f)));
            }));
            yield return Move(wolf.transform, 6f, new[] { W(13.5f, -7.4f) }, stop: false, onSpeed: v => wolfSpeedTarget = v);
            yield return Chase(wolf.transform, goat.transform, 6.4f, 1.3f, 2.4f);
            Vector3 toCalf = Flat(goat.transform.position - wolf.transform.position).normalized;
            Vector3 lunge = goat.transform.position + Vector3.Cross(Vector3.up, toCalf) * 3.4f - toCalf * 0.8f;
            lunge = Ground(lunge) + Vector3.up * 0.9f;
            Shot(lunge, lunge + toCalf * 0.4f, 1.6f, Vector3.zero, Vector3.zero, wolf.transform, 0.45f, 42f);
            WolfGait("Attack", 0f);
            StartCoroutine(Leap(wolf.transform, Ground(goat.transform.position - toCalf * 0.6f), 0.45f, 0.2f));
            yield return Wait(0.28f);
            StartGrab();
            PlayOn(raidSounds.wolfSnarl, wolf.transform, 1f);
            PlayOn(openingSounds.calfBawl, goat.transform, 1f);
            yield return Wait(0.9f);

            // D: the farmer runs down from the camp, shouting
            Vector3 f0 = farmer.transform.position, runDir = Flat(W(8.5f, -3.2f) - f0).normalized;
            Vector3 camp = f0 + runDir * 3.4f + Vector3.Cross(Vector3.up, runDir) * 2.6f + Vector3.up * 1.5f;
            Shot(camp, camp, 0f, Vector3.zero, Vector3.zero, farmer.transform, 1.45f, 42f);
            Shout(lineWolfShout, farmerVoice.wolfShout);
            StartCoroutine(YellThenRun(0.9f, W(8.5f, -3.2f)));
            StartCoroutine(After(0.9f, () => PlayOn(raidSounds.farmerRun, farmer.transform, 0.8f)));
            // it drags the calf back out of the gate
            WolfGait("Locomotion", 0f);
            PredatorTo(RaidDragSpeed * 0.75f, W(15f, -7.6f), W(13.5f, -7.4f));
            yield return Wait(2.6f);

            // E: away west with it, dragging it through the grass
            Vector3 westCam = G(4.5f, 1.0f, -6.5f);
            Shot(westCam, westCam, 0f, Vector3.zero, Vector3.zero, wolf.transform, 0.5f, 46f);
            PlayOn(raidSounds.wolfPant, wolf.transform, 0.8f);
            StopPredator();
            predatorMove = StartCoroutine(WolfDragAway());
            yield return Wait(3f);

            // F: the farmer by the gate, looking west after it
            Place(farmer.transform, W(10.2f, -5.6f), W(-6f, -13f));
            farmer.CrossFadeInFixedTime("Idle", 0f);
            yield return LookingAfter(farmer, lineWolfVow, farmerVoice.wolfVow);
        }

        IEnumerator WolfDragAway()
        {
            yield return Move(wolf.transform, RaidDragSpeed * 0.8f, new[] { W(10f, -8.6f), W(6f, -11f), W(-2f, -12.5f), W(-12f, -14f), W(-22f, -12.5f) },
                              stop: false, onSpeed: v => wolfSpeedTarget = v);
            wolf.gameObject.SetActive(false);
        }
    }
}
