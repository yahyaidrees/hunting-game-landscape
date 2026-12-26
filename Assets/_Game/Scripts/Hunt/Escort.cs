using System.Collections.Generic;
using Game.Animals;
using Game.Core.Audio;
using Game.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 10, "The pack leader" (game plan section 16, Region 1's finale; the Herd escort mode, section 7): the
    /// scarred leader from hunt 7 has run the three goats into the south-east woods. The hunter finds each (the dog,
    /// sent, runs to the nearest lost goat and points at it; each bleats now and then), walks up to it, and it follows
    /// them home in a line, round fences and trees, and near the pen each goes in by itself through the gap in its torn
    /// side (owner, 2026-12-23: they went through the rails). While a goat is following, the pack's dogs come out of the trees one at a time, shadow the
    /// walk off to one side, and rush the last goat; a shot drives one off (or drops it). A dog that reaches a goat
    /// bites it (the goat bolts a few metres, then comes on) and runs. With all three back in the pen, the leader is
    /// at its den in the woods: the hunt becomes a usual track and stalk, and it charges when wounded and cornered.
    /// </summary>
    public sealed class Escort : HuntMode
    {
        [Header("The goats")]
        [SerializeField] Livestock[] goats;
        [Tooltip("Where each goat is lost, in the woods (one per goat).")]
        [SerializeField] Transform[] lostAt;
        [Tooltip("The pen: its centre, and how far from it their middles stay (half sizes); a goat led within homeDistance of " +
                 "it goes in, and so does one in the line behind a hunter who has come up to its fence.")]
        [SerializeField] Transform pen;
        [SerializeField] Vector2 penHalf = new Vector2(1f, 1f);
        [Tooltip("The ways in through the pen's torn side, one for each side they may come from: a parent, its children the " +
                 "points in order, from the ground before the gap to inside the pen.")]
        [SerializeField] Transform[] penWays = new Transform[0];
        [SerializeField] float homeDistance = 6f;
        [Tooltip("Closer than this, a lost goat comes to the hunter and follows.")]
        [SerializeField] float findDistance = 3.5f;
        [Tooltip("The first follower keeps this far behind the hunter; each next one this far behind the one before.")]
        [SerializeField] float followGap = 2.4f, chainGap = 1.7f;
        [SerializeField] SoundCue bleat;
        [SerializeField] Vector2 bleatEvery = new Vector2(7f, 13f);

        [Header("The pack")]
        [Tooltip("The dogs that shadow the walk home, one at a time.")]
        [SerializeField] AnimalBrain[] shadows;
        [Tooltip("A dog comes out this long after a goat starts following, then this long after the last one was dealt with.")]
        [SerializeField] float firstShadowAfter = 8f, shadowGap = 16f;
        [Tooltip("Not within this distance of the pen: the farm is too close for them.")]
        [SerializeField] float noShadowNearPen = 28f;
        [Tooltip("How far off to the side it shadows the line, and how long before it rushes (random between).")]
        [SerializeField] float shadowSide = 24f;
        [SerializeField] Vector2 shadowSeconds = new Vector2(9f, 15f);
        [SerializeField] float shadowSpeed = 3.8f, rushSpeed = 8.5f;
        [Tooltip("A rushing dog this close to a goat bites it.")]
        [SerializeField] float biteReach = 1.5f;
        [Tooltip("A shot while a dog is out and this close to the hunter drives it off.")]
        [SerializeField] float driveOffRange = 80f;
        [SerializeField] SoundCue snarl, packCall;

        [Header("The leader")]
        [Tooltip("Where the leader lies up, once the goats are home (it is the hunt's target).")]
        [SerializeField] Transform den;

        enum Goat { Lost, Following, GoingIn, Home }
        enum Dog { Waiting, Shadow, Rush, Done }

        sealed class Shadow
        {
            public AnimalBrain brain;
            public Dog phase;
            public float until, next;
            public float side;
            public bool counted;
        }

        Goat[] state;
        float[] nextBleat, wentIn;
        readonly List<Shadow> pack = new List<Shadow>();
        Shadow current;
        int nextShadow, home;
        float shadowAt = -1f;
        bool begun, herded;
        AnimalBrain leader;
        WeaponController weapon;
        Transform hunter;

        public int Home => home;
        public int Total => goats != null ? goats.Length : 0;

        public override HuntStage FirstStage(HuntStage usual) => HuntStage.Herd;
        public override bool Owns(HuntStage stage) => stage == HuntStage.Herd;
        public override string Title => Hunt.herdTitle;
        public override string Detail => Hunt.herdDetail.Replace("{found}", home.ToString()).Replace("{total}", Total.ToString());

        public override string TaskLabel => ToThePen ? Hunt.penLabel : Hunt.herdLabel;
        /// <summary>The pen while a goat follows (and as the last go in). Otherwise the dog finds them; with no dog, the nearest lost goat.</summary>
        public override Transform TaskTarget
        {
            get
            {
                if (Session.Stage != HuntStage.Herd) return null;
                if (ToThePen) return pen;
                var dog = HuntDog.Active;
                if (dog && dog.Present) return null;
                int i = NearestLost(Session.HunterPosition);
                return i >= 0 ? goats[i].transform : null;
            }
        }

        public override (string label, string value)[] ResultStats(HuntReport r) =>
            new[] { ("Goats home", $"{home} of {Total}"), ("Bitten", r.goatsHurt.ToString()), ("Shots", r.shots.ToString()) };

        bool Any(Goat which)
        {
            if (state == null) return false;
            foreach (var s in state) if (s == which) return true;
            return false;
        }

        bool ToThePen => Any(Goat.Following) || (Any(Goat.GoingIn) && !Any(Goat.Lost));

        public override void Bind(HuntSession session, HuntSetup setup)
        {
            base.Bind(session, setup);
            leader = setup.target;
            if (leader) leader.gameObject.SetActive(false);   // at its den once the goats are home
            foreach (var d in shadows) if (d) d.gameObject.SetActive(false);
            state = new Goat[goats.Length];
            nextBleat = new float[goats.Length];
            wentIn = new float[goats.Length];
            weapon = FindFirstObjectByType<WeaponController>();
            if (weapon) weapon.Fired += OnFired;
        }

        void OnDestroy()
        {
            if (weapon) weapon.Fired -= OnFired;
        }

        public override void OnStage(HuntStage stage)
        {
            if (stage == HuntStage.Herd && !begun) Begin();
            if (stage == HuntStage.Result) Tidy();
        }

        // the goats are out in the woods, each where it stopped running
        void Begin()
        {
            begun = true;
            var tracking = Game.Tracking.TrackingSystem.Active;
            hunter = tracking ? tracking.Player : null;
            for (int i = 0; i < goats.Length; i++)
            {
                if (!goats[i] || i >= lostAt.Length || !lostAt[i]) continue;
                goats[i].enabled = true;
                goats[i].gameObject.SetActive(true);
                goats[i].PlaceAt(lostAt[i].position, lostAt[i].eulerAngles.y, new Vector2(1.2f, 1.2f));
                state[i] = Goat.Lost;
                nextBleat[i] = Time.time + Random.Range(2f, bleatEvery.y);
            }
            foreach (var d in shadows)
                if (d) pack.Add(new Shadow { brain = d, phase = Dog.Waiting });
        }

        public override void Tick()
        {
            if (!begun || herded) return;
            Vector3 h = Session.HunterPosition;

            for (int i = 0; i < goats.Length; i++)
            {
                var g = goats[i];
                if (!g) continue;
                switch (state[i])
                {
                    case Goat.Lost:
                        if (Flat(g.transform.position - h) < findDistance) Found(i);
                        else if (bleat && Time.time >= nextBleat[i])
                        {
                            AudioService.Play(bleat, g.transform.position + Vector3.up * 0.6f);
                            nextBleat[i] = Time.time + Random.Range(bleatEvery.x, bleatEvery.y);
                        }
                        break;
                    case Goat.Following:
                        if (AtThePen(g, h)) GoIn(i);
                        break;
                    case Goat.GoingIn:
                        if (!g.Homing || Time.time > wentIn[i] + 30f) In(i);   // (or held up for long: near enough)
                        break;
                }
            }
            if (herded) return;
            StepPack(h);
        }

        // it comes to the hunter and joins the end of the line
        void Found(int i)
        {
            state[i] = Goat.Following;
            Relink();
            if (bleat) AudioService.Play(bleat, goats[i].transform.position + Vector3.up * 0.6f);
            int following = 0;
            foreach (var s in state) if (s != Goat.Lost) following++;
            Say(following == 1 ? "goat_1" : following == Total ? "goat_last" : "goat_2");
            if (shadowAt < 0f) shadowAt = Time.time + firstShadowAfter;
        }

        // brought home: it is near the pen itself, or the hunter stands at the fence and it is in the line behind him
        bool AtThePen(Livestock g, Vector3 h) =>
            pen && (Flat(g.transform.position - pen.position) < homeDistance ||
                    (Flat(h - pen.position) < homeDistance - 1.5f && Flat(g.transform.position - h) < homeDistance));

        // near its pen: it leaves the line and goes in by itself; the others in there make room for it
        void GoIn(int i)
        {
            state[i] = Goat.GoingIn;
            wentIn[i] = Time.time;
            var way = WayIn(goats[i].transform.position);
            for (int k = 0; k < goats.Length; k++)
                if (state[k] == Goat.Home && goats[k] && way.Length > 0) goats[k].MakeRoom(way[way.Length - 1]);
            goats[i].WalkInto(pen.position, penHalf, pen.eulerAngles.y, way, hunter);
            Relink();
        }

        // in its pen
        void In(int i)
        {
            state[i] = Goat.Home;
            home++;
            if (home >= Total) { Herded(); return; }
            if (Any(Goat.Following)) Say("home_some");
            else if (!Any(Goat.GoingIn)) Say("home_" + home);
        }

        // the way in that is nearest over the ground it has to cover
        Vector3[] WayIn(Vector3 from)
        {
            Vector3[] best = new Vector3[0];
            float least = float.MaxValue;
            var path = new NavMeshPath();
            foreach (var way in penWays)
            {
                if (!way || way.childCount == 0) continue;
                var points = new Vector3[way.childCount];
                for (int i = 0; i < points.Length; i++) points[i] = way.GetChild(i).position;
                float far = 1000f + Flat(points[0] - from);   // (no way over the mesh: the last choice)
                if (NavMesh.SamplePosition(from, out var a, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(points[0], out var b, 1f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    var c = path.corners;
                    far = 0f;
                    for (int i = 1; i < c.Length; i++) far += Flat(c[i] - c[i - 1]);
                }
                if (far < least) { least = far; best = points; }
            }
            return best;
        }

        // the line: the first follower after the hunter, each next one after the one before
        void Relink()
        {
            Transform ahead = hunter;
            float gap = followGap;
            for (int i = 0; i < goats.Length; i++)
            {
                if (state[i] != Goat.Following || !goats[i]) continue;
                if (!ahead) break;
                goats[i].Follow(ahead, gap);
                ahead = goats[i].transform;
                gap = chainGap;
            }
        }

        int NearestLost(Vector3 from)
        {
            int best = -1; float d = float.MaxValue;
            for (int i = 0; i < goats.Length; i++)
            {
                if (state == null || state[i] != Goat.Lost || !goats[i]) continue;
                float e = (goats[i].transform.position - from).sqrMagnitude;
                if (e < d) { d = e; best = i; }
            }
            return best;
        }

        // the last goat in the line, the one a dog goes for
        Livestock Hindmost()
        {
            Livestock last = null;
            for (int i = 0; i < goats.Length; i++)
                if (state[i] == Goat.Following && goats[i]) last = goats[i];
            return last;
        }

        // ---------- the dog's errand ----------

        public override Transform DogFind(Vector3 from, out Vector3 spot)
        {
            spot = default;
            int i = NearestLost(from);
            if (i < 0) return null;
            Vector3 g = goats[i].transform.position, back = from - g; back.y = 0f;
            spot = g + (back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward) * 1.8f;
            if (NavMesh.SamplePosition(spot, out var hit, 3f, NavMesh.AllAreas)) spot = hit.position;
            return goats[i].transform;
        }

        public override bool DogFound(Transform shown)
        {
            for (int i = 0; i < goats.Length; i++)
                if (goats[i] && goats[i].transform == shown) return state[i] != Goat.Lost;
            return true;
        }

        // ---------- the pack on the walk home ----------

        void StepPack(Vector3 h)
        {
            var goat = Hindmost();
            if (current != null) { StepShadow(current, goat, h); return; }
            if (!goat || shadowAt < 0f || Time.time < shadowAt || nextShadow >= pack.Count) return;
            if (pen && Flat(h - pen.position) < noShadowNearPen) return;
            Launch(pack[nextShadow++], goat, h);
        }

        // out of the trees behind the line, off to one side
        void Launch(Shadow s, Livestock goat, Vector3 h)
        {
            Vector3 ahead = pen ? pen.position - h : Vector3.forward; ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.forward;
            Vector3 right = new Vector3(ahead.z, 0f, -ahead.x);
            s.side = Random.value < 0.5f ? -1f : 1f;
            Vector3 start = goat.transform.position - ahead * 30f + right * s.side * (shadowSide + 6f);
            if (!NavMesh.SamplePosition(start, out var hit, 12f, NavMesh.AllAreas))
            {
                s.side = -s.side;
                start = goat.transform.position - ahead * 30f + right * s.side * (shadowSide + 6f);
                if (!NavMesh.SamplePosition(start, out hit, 12f, NavMesh.AllAreas)) { s.phase = Dog.Done; shadowAt = Time.time + 4f; return; }
            }
            var b = s.brain;
            b.transform.SetPositionAndRotation(hit.position, Quaternion.LookRotation(ahead));
            b.gameObject.SetActive(true);
            if (b.Health) b.Health.Hit += _ => OnShadowHit(s);
            b.StateChanged += st => { if (st == AnimalState.Dead) OnShadowHit(s); };
            s.phase = Dog.Shadow;
            s.until = Time.time + Random.Range(shadowSeconds.x, shadowSeconds.y);
            s.next = Time.time + 0.4f;   // its own start runs on the next frame
            current = s;
            if (packCall) AudioService.Play(packCall, hit.position);
            Say(nextShadow == 1 ? "shadow_1" : "shadow");
        }

        void StepShadow(Shadow s, Livestock goat, Vector3 h)
        {
            if (s.phase == Dog.Done || !s.brain) { Release(s); return; }
            if (!goat) { DriveOff(s, false); return; }   // nothing following now (all home, or none found yet)
            if (Time.time < s.next) return;
            Vector3 g = goat.transform.position;
            switch (s.phase)
            {
                case Dog.Shadow:
                {
                    s.next = Time.time + 0.8f;
                    Vector3 ahead = pen ? pen.position - g : Vector3.forward; ahead.y = 0f;
                    ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.forward;
                    Vector3 right = new Vector3(ahead.z, 0f, -ahead.x);
                    Vector3 to = g - ahead * 5f + right * s.side * shadowSide;
                    float far = Flat(s.brain.transform.position - to);
                    if (!s.brain.Command(to, far > 12f ? shadowSpeed * 1.6f : shadowSpeed)) { Release(s); return; }
                    if (Time.time < s.until) return;
                    s.phase = Dog.Rush;
                    if (snarl) AudioService.Play(snarl, s.brain.transform.position);
                    Say("rush");
                    break;
                }
                case Dog.Rush:
                {
                    s.next = Time.time + 0.2f;
                    if (Flat(s.brain.transform.position - g) < biteReach) { Bite(s, goat); return; }
                    if (!s.brain.Command(g, rushSpeed)) Release(s);
                    break;
                }
            }
        }

        // it got to the goat: a snap, the goat bolts and comes on, and the dog is gone
        void Bite(Shadow s, Livestock goat)
        {
            s.brain.Lunge();
            goat.Startle(s.brain.transform.position);
            if (bleat) AudioService.Play(bleat, goat.transform.position + Vector3.up * 0.6f);
            Session.Report.goatsHurt++;
            Say("bitten");
            s.counted = true;
            s.phase = Dog.Done;
            s.brain.Scatter(goat.transform.position, 90f);
            Release(s);
        }

        // a shot while it is out: it breaks off (hit or not)
        void OnFired(ShotResult shot)
        {
            if (current == null || current.phase == Dog.Done || !current.brain) return;
            if (Flat(current.brain.transform.position - Session.HunterPosition) > driveOffRange) return;
            DriveOff(current, true);
        }

        void OnShadowHit(Shadow s)
        {
            if (s.counted) return;
            s.counted = true;
            Session.Report.raidersDown++;
            if (s.phase != Dog.Done) { s.phase = Dog.Done; Say("dog_down"); }
            if (current == s) Release(s);
        }

        void DriveOff(Shadow s, bool shot)
        {
            if (s.phase == Dog.Done) { Release(s); return; }
            s.phase = Dog.Done;
            var b = s.brain;
            if (b && b.State != AnimalState.Gone && b.State != AnimalState.Dead && !(b.Health && b.Health.IsDead))
                b.Scatter(Session.HunterPosition, 100f);
            if (shot && !s.counted) { s.counted = true; Session.Report.raidersDown++; Say("driven_off"); }
            Release(s);
        }

        void Release(Shadow s)
        {
            if (current == s) current = null;
            shadowAt = Time.time + shadowGap;
        }

        // ---------- the goats are home: the leader ----------

        void Herded()
        {
            herded = true;
            if (current != null) DriveOff(current, false);
            Say("all_home");
            LeaderToDen();
            Session.ModeEnter(HuntStage.Track);
            Session.Keep();
        }

        void LeaderToDen()
        {
            if (!leader || !den) return;
            leader.transform.SetPositionAndRotation(den.position, den.rotation);
            leader.StartBedded();
            leader.gameObject.SetActive(true);
        }

        // a retry (M5): only the leader can be lost, so the goats are home and it is at its den again
        public override void Resume(HuntCheckpoint cp)
        {
            begun = herded = true;
            home = Total;
            foreach (var g in goats) if (g) { g.enabled = true; g.gameObject.SetActive(true); }
            PutInPen();
            LeaderToDen();
        }

        // the end: any goat still out is put back in its pen (the farm never loses animals, plan section 8)
        void Tidy()
        {
            if (current != null && current.brain && current.phase != Dog.Done) DriveOff(current, false);
            PutInPen();
        }

        void PutInPen()
        {
            if (state == null || !pen) return;
            for (int i = 0; i < goats.Length; i++)
            {
                if (!goats[i] || state[i] == Goat.Home) continue;
                state[i] = Goat.Home;
                Vector3 inside = pen.position + new Vector3(Random.Range(-penHalf.x, penHalf.x) * 0.7f, 0f, Random.Range(-penHalf.y, penHalf.y) * 0.7f);
                goats[i].PlaceAt(inside, Random.Range(0f, 360f), penHalf);
                goats[i].SetArea(pen.position, penHalf, pen.eulerAngles.y);
            }
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    }
}
