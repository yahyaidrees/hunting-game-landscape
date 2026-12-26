using System.Collections.Generic;
using Game.Animals;
using Game.Core.Audio;
using Game.Player;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 7, "The pack at the paddock" (game plan section 16; the Watch post mode, section 7): the farmer holds the
    /// paddock from the watchtower through three waves of wild dogs by lamplight. Each dog comes out of the dark to a
    /// point some way off, circles there, then rushes the fence where the flock has crowded; one that gets there is
    /// a breach (it snaps through the rails, the sheep scatter, it runs off). Too many breaches and the pack has broken
    /// in. The second wave flanks: its dogs come from opposite sides at once. The scarred leader comes with the third:
    /// it cannot be killed tonight (only grazed, it runs, and the pack goes with it), so it is back for hunt 10.
    /// The hunter is held on the platform (look and shoot only); a lamp on the rifle lights where they aim.
    /// </summary>
    public sealed class WatchPost : HuntMode
    {
        [System.Serializable]
        public sealed class Lane
        {
            [Tooltip("Where its dogs come from: out of sight, in the dark beyond the light.")]
            public Transform start;
            [Tooltip("Where they stop and look, some way off the flock; they circle from there.")]
            public Transform hold;
        }

        [System.Serializable]
        public sealed class Wave
        {
            [Tooltip("The lanes its dogs come down (one dog each, in order).")]
            public int[] lanes = { 0 };
            [Tooltip("Seconds between one dog setting off and the next (0: together, a flank).")]
            public float stagger = 3f;
            [Tooltip("The leader comes with this wave (down lane leaderLane), and holds back until its dogs have gone in.")]
            public bool leader;
            public int leaderLane;
        }

        [Header("The post")]
        [Tooltip("Where the hunter stands on the platform, facing the paddock.")]
        [SerializeField] Transform stand;
        [Tooltip("Where the flock crowds (the paddock's corner), and how big that huddle is.")]
        [SerializeField] Transform flockCorner;
        [SerializeField] Vector2 flockHalf = new Vector2(2.6f, 2.2f);
        [Tooltip("The fence beside the flock, outside: a dog reaching one of these is through.")]
        [SerializeField] Transform[] breachPoints;
        [SerializeField] Livestock[] flock;

        [Header("The pack")]
        [SerializeField] Lane[] lanes;
        [SerializeField] Wave[] waves;
        [Tooltip("The pack's dogs, used in order (switched on as they come). Each needs an AnimalBrain.")]
        [SerializeField] AnimalBrain[] dogs;
        [SerializeField] AnimalBrain leader;
        [SerializeField] float trotSpeed = 3.4f, circleSpeed = 1.7f, rushSpeed = 8f;
        [Tooltip("Seconds a dog circles before it rushes (random between).")]
        [SerializeField] Vector2 circleSeconds = new Vector2(3f, 7f);
        [Tooltip("Seconds between the end of one wave and the next.")]
        [SerializeField] float waveGap = 7f;
        [Tooltip("This many breaches and the pack is in: the hunt is lost.")]
        [SerializeField] int maxBreaches = 3;
        [SerializeField] float breachReach = 1.6f;

        [Header("Light and sound")]
        [Tooltip("The lamp on the rifle (a spot light on the hunter's view), switched on for the defence.")]
        [SerializeField] Light lamp;
        [SerializeField] SoundCue packCall, snarl, sheepPanic;
        [Tooltip("How much of the night's light is left while the post is held (moon and sky): a dark night, so the " +
                 "lamp and the dogs' eyes are what the hunter sees by.")]
        [SerializeField, Range(0.05f, 1f)] float nightLight = 0.3f;

        enum Phase { Waiting, Approach, Circle, Rush, Done }

        sealed class Raider
        {
            public AnimalBrain brain;
            public Lane lane;
            public Phase phase;
            public float until, startAt;
            public Vector3 circleTo;
            public bool isLeader, counted;
        }

        readonly List<Raider> active = new List<Raider>();
        int wave = -1, nextDog;
        float nextWaveAt = -1f, leaderGoAt = -1f;
        bool ended;
        Raider leaderRaider;
        FirstPersonController hunter;
        Light moon;
        float moonWas;
        Color skyWas, equatorWas, groundWas, fogWas;
        bool darkened;

        public int WaveNumber => Mathf.Clamp(wave + 1, 1, waves.Length);
        public int Waves => waves.Length;

        public override HuntStage FirstStage(HuntStage usual) => HuntStage.Defend;
        public override bool Owns(HuntStage stage) => stage == HuntStage.Defend;
        public override bool IgnoresTargetEscape => true;
        public override string Title => Hunt.defendTitle;
        public override string Detail => Hunt.defendDetail.Replace("{wave}", WaveNumber.ToString()).Replace("{waves}", Waves.ToString())
                                         .Replace("{found}", Session.Report.breaches.ToString()).Replace("{total}", maxBreaches.ToString());

        public override (string label, string value)[] ResultStats(HuntReport r) =>
            new[] { ("Dogs driven off", r.raidersDown.ToString()), ("Got through", r.breaches.ToString()), ("Shots", r.shots.ToString()) };

        public override void Bind(HuntSession session, HuntSetup setup)
        {
            base.Bind(session, setup);
            foreach (var d in dogs) if (d) d.gameObject.SetActive(false);
            if (leader) leader.gameObject.SetActive(false);
            if (lamp) lamp.enabled = false;
        }

        public override void OnStage(HuntStage stage)
        {
            if (stage == HuntStage.Defend) Begin();
            if (stage == HuntStage.Result)
            {
                if (hunter) hunter.MoveLocked = false;
                if (lamp) lamp.enabled = false;
                if (EyeShine.Lamp == lamp) EyeShine.Lamp = null;
                Darken(false);
            }
        }

        void OnDisable() => Darken(false);

        // the moon behind cloud: the sky and the moonlight turned down for the defence, back as they were after
        void Darken(bool on)
        {
            if (on == darkened) return;
            darkened = on;
            Color K(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
            if (on)
            {
                moon = RenderSettings.sun;
                if (moon) { moonWas = moon.intensity; moon.intensity *= nightLight; }
                skyWas = RenderSettings.ambientSkyColor; equatorWas = RenderSettings.ambientEquatorColor;
                groundWas = RenderSettings.ambientGroundColor; fogWas = RenderSettings.fogColor;
                RenderSettings.ambientSkyColor = K(skyWas, nightLight);
                RenderSettings.ambientEquatorColor = K(equatorWas, nightLight);
                RenderSettings.ambientGroundColor = K(groundWas, nightLight);
                RenderSettings.fogColor = K(fogWas, Mathf.Lerp(nightLight, 1f, 0.35f));
            }
            else
            {
                if (moon) moon.intensity = moonWas;
                RenderSettings.ambientSkyColor = skyWas; RenderSettings.ambientEquatorColor = equatorWas;
                RenderSettings.ambientGroundColor = groundWas; RenderSettings.fogColor = fogWas;
            }
        }

        void Begin()
        {
            hunter = FindFirstObjectByType<FirstPersonController>();
            if (hunter && stand)
            {
                Session.MoveHunter(stand);
                hunter.MoveLocked = true;
            }
            if (lamp) lamp.enabled = true;
            Darken(true);
            EyeShine.Lamp = lamp;   // the dogs' eyes catch it
            // the sheep have crowded into the corner by the house
            if (flockCorner)
                foreach (var s in flock) if (s) s.MoveInto(flockCorner.position, flockHalf, flockCorner.eulerAngles.y);
            nextWaveAt = Time.time + 4f;
        }

        public override void Tick()
        {
            if (ended) return;
            if (nextWaveAt >= 0f && Time.time >= nextWaveAt) StartWave();
            if (leaderRaider != null && leaderGoAt >= 0f && Time.time >= leaderGoAt) { leaderGoAt = -1f; Send(leaderRaider); }

            for (int i = active.Count - 1; i >= 0; i--) Step(active[i]);
            if (leaderRaider != null) Step(leaderRaider);
            if (ended) return;

            if (Session.Report.breaches >= maxBreaches)
            {
                End(HuntOutcome.Overrun);
                return;
            }
            // the wave is over when every dog in it has been dealt with; the leader goes when its pack has
            bool dogsLeft = active.Exists(r => !r.isLeader && r.phase != Phase.Done);
            if (leaderRaider != null && !dogsLeft && leaderRaider.phase != Phase.Done)
            {
                LeaderLeaves(false);
                return;
            }
            if (wave >= 0 && nextWaveAt < 0f && active.TrueForAll(r => r.phase == Phase.Done))
            {
                if (wave + 1 >= waves.Length) End(HuntOutcome.Held);
                else
                {
                    nextWaveAt = Time.time + waveGap;
                    Say("wave_cleared");
                }
            }
        }

        // a post that is overrun can be taken again from the wave it was in, with no more than one breach on it (M5; the
        // first wave has nothing to keep: that is the hunt from its start)
        public override void Keep(HuntCheckpoint cp) { cp.wave = wave + 1; cp.nextDog = nextDog; cp.breaches = Mathf.Min(cp.breaches, 1); }
        public override void Resume(HuntCheckpoint cp) { wave = cp.wave - 1; nextDog = cp.nextDog; }

        void StartWave()
        {
            if (wave >= 0) Session.Keep();
            nextWaveAt = -1f;
            wave++;
            active.Clear();
            var w = waves[wave];
            // a moment after they are switched on: a brain's own start (its first state) runs on the next frame
            float t = Time.time + 0.3f;
            foreach (int laneIndex in w.lanes)
            {
                if (nextDog >= dogs.Length) break;
                var r = Spawn(dogs[nextDog++], lanes[Mathf.Clamp(laneIndex, 0, lanes.Length - 1)], false);
                if (r == null) continue;
                r.startAt = t;
                t += w.stagger;
            }
            if (w.leader && leader)
            {
                leaderRaider = Spawn(leader, lanes[Mathf.Clamp(w.leaderLane, 0, lanes.Length - 1)], true);
                if (leaderRaider != null)
                {
                    leaderRaider.startAt = float.MaxValue;   // sent once its pack is on the way
                    leaderGoAt = Time.time + 2f;
                    if (leader.Health) leader.Health.CannotDie = true;
                }
            }
            // their whistles carry from where they come
            var first = w.lanes.Length > 0 ? lanes[Mathf.Clamp(w.lanes[0], 0, lanes.Length - 1)] : null;
            if (packCall && first != null && first.start) AudioService.Play(packCall, first.start.position);
            Say(wave == 0 ? "wave_1" : wave == waves.Length - 1 ? "wave_last" : "wave_" + (wave + 1));
        }

        Raider Spawn(AnimalBrain brain, Lane lane, bool isLeader)
        {
            if (!brain || lane == null || !lane.start) return null;
            brain.transform.position = lane.start.position;
            Vector3 toward = (lane.hold ? lane.hold.position : flockCorner.position) - lane.start.position; toward.y = 0f;
            if (toward.sqrMagnitude > 0.01f) brain.transform.rotation = Quaternion.LookRotation(toward);
            brain.gameObject.SetActive(true);
            var r = new Raider { brain = brain, lane = lane, phase = Phase.Waiting, isLeader = isLeader };
            if (brain.Health) brain.Health.Hit += outcome => OnRaiderHit(r);
            brain.StateChanged += s => { if (s == AnimalState.Gone || s == AnimalState.Dead) Resolve(r, s == AnimalState.Dead); };
            if (!isLeader) active.Add(r);   // the leader is tracked on its own: the wave can end without it
            return r;
        }

        void Send(Raider r)
        {
            if (r.phase != Phase.Waiting) return;
            r.phase = Phase.Approach;
            Vector3 hold = r.lane.hold ? r.lane.hold.position : flockCorner.position;
            if (r.isLeader)
            {
                // it stays back, at the edge of the light, watching its pack go in
                hold = Vector3.Lerp(hold, r.lane.start.position, 0.45f);
            }
            if (!r.brain.Command(hold, trotSpeed)) Resolve(r, false);
        }

        void Step(Raider r)
        {
            if (r.phase == Phase.Done || !r.brain) return;
            switch (r.phase)
            {
                case Phase.Waiting:
                    if (Time.time >= r.startAt) Send(r);
                    break;
                case Phase.Approach:
                    if (!r.brain.CommandDone(1.2f)) break;
                    // it circles: sideways round the flock, at the same distance, a few seconds
                    r.phase = Phase.Circle;
                    r.until = Time.time + Random.Range(circleSeconds.x, circleSeconds.y);
                    Vector3 c = flockCorner.position, p = r.brain.transform.position;
                    Vector3 radial = p - c; radial.y = 0f;
                    float side = Random.value < 0.5f ? -1f : 1f;
                    r.circleTo = c + Quaternion.Euler(0f, side * Random.Range(18f, 30f), 0f) * radial;
                    r.brain.Command(r.circleTo, circleSpeed);
                    break;
                case Phase.Circle:
                    if (Time.time < r.until && !r.brain.CommandDone(1f)) break;
                    if (r.isLeader) { r.brain.Hold(flockCorner.position); break; }   // the leader watches
                    r.phase = Phase.Rush;
                    r.brain.Command(NearestBreach(r.brain.transform.position), rushSpeed);
                    if (snarl) AudioService.Play(snarl, r.brain.transform.position);
                    break;
                case Phase.Rush:
                    Vector3 to = NearestBreach(r.brain.transform.position) - r.brain.transform.position; to.y = 0f;
                    if (to.magnitude > breachReach && !r.brain.CommandDone(0.5f)) break;
                    Breach(r);
                    break;
            }
        }

        Vector3 NearestBreach(Vector3 from)
        {
            Vector3 best = flockCorner.position; float d = float.MaxValue;
            foreach (var b in breachPoints)
            {
                if (!b) continue;
                float e = (b.position - from).sqrMagnitude;
                if (e < d) { d = e; best = b.position; }
            }
            return best;
        }

        // it reached the fence by the flock: a snap through the rails, the sheep scatter, and it is off with the pack's
        // share (no sheep is shown taken: the farm never loses animals, plan section 8)
        void Breach(Raider r)
        {
            r.brain.Lunge();
            if (sheepPanic) AudioService.Play(sheepPanic, flockCorner.position);
            foreach (var s in flock) if (s) s.Startle(r.brain.transform.position);
            Session.Report.breaches++;
            Say(Session.Report.breaches >= maxBreaches - 1 ? "breach_last" : "breach");
            r.phase = Phase.Done;
            r.counted = true;
            r.brain.Scatter(flockCorner.position, 70f);
        }

        void OnRaiderHit(Raider r)
        {
            if (r.isLeader)
            {
                if (Session.Report.leaderHit) return;
                Session.Report.leaderHit = true;
                Say("leader_hit");
                LeaderLeaves(true);
                return;
            }
            if (r.counted) return;
            // down or driven off: a wounded pack dog runs and does not come back tonight
            r.counted = true;
            r.phase = Phase.Done;
            Session.Report.raidersDown++;
        }

        void Resolve(Raider r, bool dead)
        {
            if (r.phase == Phase.Done && r.counted) return;
            r.phase = Phase.Done;
            if (!r.counted && !r.isLeader) { r.counted = true; Session.Report.raidersDown++; }
        }

        // the leader turns and goes (hit: grazed, it yelps and runs, and its pack breaks off with it)
        void LeaderLeaves(bool hit)
        {
            if (leaderRaider == null || leaderRaider.phase == Phase.Done) return;
            leaderRaider.phase = Phase.Done;
            leaderGoAt = -1f;
            var b = leaderRaider.brain;
            if (b && b.State != AnimalState.Gone) b.Scatter(flockCorner.position, 90f);
            if (!hit) Say("leader_leaves");
            foreach (var r in active)
                if (r.phase != Phase.Done && r.brain)
                {
                    r.phase = Phase.Done;
                    r.counted = true;
                    r.brain.Scatter(flockCorner.position, 80f);
                }
        }

        void End(HuntOutcome outcome)
        {
            ended = true;
            foreach (var r in active)
                if (r.phase != Phase.Done && r.brain) { r.phase = Phase.Done; r.brain.Scatter(flockCorner.position, 80f); }
            if (leaderRaider != null && leaderRaider.phase != Phase.Done) LeaderLeaves(false);
            Say(outcome == HuntOutcome.Held ? "held" : "overrun");
            Session.ModeFinish(outcome);
        }
    }
}
