using System;
using Game.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Animals
{
    public enum AnimalState
    {
        Feed,
        Roam,
        Alert,
        Flee,
        /// <summary>Wounded: running from the shot, bleeding.</summary>
        WoundedFlee,
        /// <summary>Wounded and lying down, slowly recovering.</summary>
        Rest,
        /// <summary>Wounded and cornered: running at the hunter.</summary>
        Charge,
        Dead,
        /// <summary>Escaped (left the area).</summary>
        Gone,
        /// <summary>Unhurt, lying down where it settled after running away: watchful (added last: serialized as a number).</summary>
        LieUp,
        /// <summary>Coming out to look at a predator call (M4; added last: serialized as a number).</summary>
        Answer,
        /// <summary>Driven by a pack or a story (hunts 7 and 10: wild dogs circling and rushing the livestock): goes
        /// where it is sent and ignores its senses until released (added last: serialized as a number).</summary>
        Raid
    }

    /// <summary>
    /// The animal's state machine on a navigation mesh (plan section 17, "Animal AI"). Healthy: feeds at its home,
    /// roams around it, freezes and listens when unsure, flees when sure or when it hears a shot. Wounded: runs,
    /// bleeds, lies down to recover; a hunter who comes close is charged (plan: wolves and bears charge when wounded
    /// or cornered); fully recovered, it gets up and escapes. A kill drops it.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class AnimalBrain : MonoBehaviour
    {
        [SerializeField] AnimalBehaviourSettings settings;
        [SerializeField] AnimalSenses senses;
        [SerializeField] AnimalHealth health;
        [Tooltip("Placeholder only: visual root tipped over when it dies. Leave empty when an AnimalAnimator plays a death.")]
        [SerializeField] Transform visual;
        [SerializeField] AnimalState startState = AnimalState.Feed;

        NavMeshAgent agent;
        FirstPersonController hunter;
        Vector3 home, feedSpot;
        Quaternion feedRotation;
        float stateUntil, waitUntil, nextRepath;
        bool moving;
        bool settling;   // walking on after a flight, about to lie up
        bool bedded;
        Vector3 callPoint;
        bool callFromBed;
        int callsHeard;
        float lastCallTime = -999f;     // lay up after a flight: when an alarm passes it lies down again instead of roaming
        Vector3 holdLook;
        bool holding, leaving;            // commanded: stopped and facing; scattered and on its way out
        float listenDistance, listenSeconds;
        bool listened = true;             // coming back to a cache: the one stop to listen is still to come
        bool listening;
        /// <summary>Stopped on its way back to a cache to listen (hunt 8).</summary>
        public bool Listening => listening && State == AnimalState.Roam;

        public AnimalBehaviourSettings Settings => settings;
        public AnimalSenses Senses => senses;
        public AnimalHealth Health => health ? health : health = GetComponent<AnimalHealth>();   // (asked before its Awake: hunt 8 keeps it away)
        public AnimalState State { get; private set; }
        /// <summary>True once it has healed from a wound while resting (the hunter was too slow).</summary>
        public bool Recovered { get; private set; }
        public event Action<AnimalState> StateChanged;
        /// <summary>Raised when its charge reaches the hunter.</summary>
        public event Action Attacked;
        public static event Action<AnimalBrain, AnimalState> AnyStateChanged;
        /// <summary>Every animal in the loaded scenes (alarm birds look through it).</summary>
        public static readonly System.Collections.Generic.List<AnimalBrain> All = new System.Collections.Generic.List<AnimalBrain>();
        /// <summary>Ground speed in metres per second.</summary>
        public float Speed => agent ? agent.velocity.magnitude : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { AnyStateChanged = null; All.Clear(); }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (!senses) senses = GetComponent<AnimalSenses>();
            if (!health) health = GetComponent<AnimalHealth>();
            home = feedSpot = transform.position;
            feedRotation = transform.rotation;   // the builder faces it to its kill
            if (health) health.Hit += OnHit;
            senses.HeardLoudNoise += OnLoudNoise;
        }

        void OnDestroy()
        {
            if (health) health.Hit -= OnHit;
            if (senses) senses.HeardLoudNoise -= OnLoudNoise;
        }

        void Start() => Enter(startState);

        /// <summary>Starts lying up where it stands, and lies down again after an alarm (the daily hunt's resting
        /// prowler). Call before it wakes.</summary>
        /// <summary>
        /// The hunter blew the predator call here. A fox or jackal that is calm and within range gets up, comes toward
        /// it, stops short in the open and looks, then goes back (to its bed when it was lying up). Called too often,
        /// it stops answering. True when it answers.
        /// </summary>
        public bool HearCall(Vector3 from)
        {
            if (!settings.answersCalls || health && (health.IsDead || health.IsWounded)) return false;
            if (State != AnimalState.Roam && State != AnimalState.LieUp && State != AnimalState.Answer
                && !(State == AnimalState.Feed && !settings.guardsKill)) return false;
            if ((from - transform.position).sqrMagnitude > settings.callRange * settings.callRange) return false;
            if (Time.time - lastCallTime > settings.callMemorySeconds) callsHeard = 0;
            callsHeard++;
            lastCallTime = Time.time;
            if (callsHeard > settings.callsBeforeWary) return false;   // it has heard that cry too often

            bool fromBed = State == AnimalState.LieUp || bedded || (State == AnimalState.Answer && callFromBed);
            callPoint = from;
            Enter(AnimalState.Answer);
            callFromBed = fromBed;
            bedded = fromBed;   // an alarm on the way: once calm, it lies down where it is
            Vector3 toMe = transform.position - from; toMe.y = 0f;
            float d = toMe.magnitude;
            if (d > settings.callStopDistance + 4f)
            {
                Vector3 stop = from + toMe / d * settings.callStopDistance;
                if (NavMesh.SamplePosition(stop, out var hit, 8f, NavMesh.AllAreas))
                {
                    Go(settings.callSpeed);
                    agent.SetDestination(hit.position);
                    moving = true;
                    stateUntil = Time.time + d / Mathf.Max(0.5f, settings.callSpeed) * 1.6f + 5f;
                }
            }
            if (!moving) waitUntil = Time.time + settings.callLookSeconds;
            return true;
        }

        // ---------- commanded (a pack, a stakeout; hunts 7 to 10) ----------

        /// <summary>Sends it somewhere at a speed, ignoring its senses (the Raid state) until it is released, hit or
        /// killed. False when it can no longer be sent (dead, wounded, gone).</summary>
        public bool Command(Vector3 to, float speed)
        {
            if (!isActiveAndEnabled || health && (health.IsDead || health.IsWounded) || State == AnimalState.Gone) return false;
            if (State != AnimalState.Raid) Enter(AnimalState.Raid);
            holding = false;
            Go(speed);
            if (agent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(to, out var hit, 6f, NavMesh.AllAreas)) to = hit.position;
                agent.SetDestination(to);
            }
            moving = true;
            return true;
        }

        /// <summary>Stops where it is (still commanded), turned toward a point.</summary>
        public void Hold(Vector3 lookAt)
        {
            if (State != AnimalState.Raid) return;
            Stop();
            holdLook = lookAt;
            holding = true;
        }

        /// <summary>Its commanded walk has reached its end.</summary>
        public bool CommandDone(float within = 0.8f) => State == AnimalState.Raid && (!moving || Arrived(within));

        /// <summary>A snap or lunge at what it reached (the attack clip).</summary>
        public void Lunge() => Attacked?.Invoke();

        /// <summary>Lets it go: runs from a point and leaves (the pack breaking off).</summary>
        public void Scatter(Vector3 from, float distance)
        {
            if (health && health.IsDead || State == AnimalState.Gone) return;
            senses.Calm();
            Enter(AnimalState.Raid);
            Go(settings.fleeSpeed);
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();
            Vector3 p = transform.position + away * distance;
            if (NavMesh.SamplePosition(p, out var hit, 15f, NavMesh.AllAreas)) p = hit.position;
            agent.SetDestination(p);
            moving = true;
            leaving = true;
        }

        /// <summary>
        /// A predator coming back to its cache or kill (hunt 8's stakeout): walks there from where it is, stops once
        /// on the way (within <paramref name="listenAt"/> metres) to stand and listen for <paramref name="listenFor"/>
        /// seconds, then feeds facing <paramref name="facing"/>. Its senses work all the way: scent on the wind, a
        /// noise or a moving hunter send it off.
        /// </summary>
        public void ComeBackTo(Vector3 spot, Quaternion facing, float listenAt, float listenFor)
        {
            feedSpot = spot;
            feedRotation = facing;
            home = spot;
            listenDistance = listenAt;
            listenSeconds = listenFor;
            listened = listenFor <= 0f;
            Enter(AnimalState.Roam);
            waitUntil = 0f;
        }

        public void StartBedded()
        {
            startState = AnimalState.LieUp;
            bedded = true;
        }

        void Update()
        {
            float s = senses.Suspicion;
            switch (State)
            {
                case AnimalState.Feed:
                    if (s >= settings.alertThreshold) Enter(AnimalState.Alert);
                    else if (settings.guardsKill && (transform.position - feedSpot).sqrMagnitude < 1f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, feedRotation, 120f * Time.deltaTime);   // turns back to its prey
                    else if (!settings.guardsKill && Time.time > stateUntil) Enter(AnimalState.Roam);
                    break;

                case AnimalState.Roam:
                    if (s >= settings.alertThreshold) { Enter(AnimalState.Alert); break; }
                    if (settling)
                    {
                        // walks on a few seconds, stops and looks back along its trail, then lies down
                        if (moving && (Arrived(0.5f) || Time.time > stateUntil))
                        {
                            Stop();
                            waitUntil = Time.time + UnityEngine.Random.Range(1.5f, 2.5f);
                        }
                        if (!moving)
                        {
                            Face(senses.LastStimulusPosition);
                            if (Time.time > waitUntil) Enter(AnimalState.LieUp);
                        }
                        break;
                    }
                    if (settings.guardsKill)
                    {
                        // back to the kill: walk to the feeding spot, turn to the prey, eat
                        if (Time.time < waitUntil) { if (!moving) Face(feedSpot); break; }
                        if (!listened && (transform.position - feedSpot).sqrMagnitude < listenDistance * listenDistance)
                        {
                            // it stops short of the cache, head up, and listens before it goes in to eat
                            listened = true;
                            Stop();
                            listening = true;
                            waitUntil = Time.time + listenSeconds;
                            break;
                        }
                        listening = false;
                        if (!moving) { agent.SetDestination(feedSpot); moving = true; }
                        if (Arrived(0.4f))
                        {
                            Stop();
                            Enter(AnimalState.Feed);
                        }
                        break;
                    }
                    if (moving && Arrived(0.5f))
                    {
                        moving = false;
                        waitUntil = Time.time + UnityEngine.Random.Range(settings.roamPause.x, settings.roamPause.y);
                    }
                    if (!moving && Time.time > waitUntil) MoveToRoamPoint();
                    break;

                case AnimalState.Alert:
                    Face(senses.LastStimulusPosition);
                    if (s >= 1f) Enter(AnimalState.Flee);
                    else if (s < settings.alertThreshold * 0.5f && Time.time > stateUntil) Enter(bedded ? AnimalState.LieUp : AnimalState.Roam);
                    break;

                case AnimalState.LieUp:
                    if (s >= settings.alertThreshold) Enter(AnimalState.Alert);   // up on its feet, listening
                    break;

                case AnimalState.Answer:
                    if (s >= settings.alertThreshold) { Enter(AnimalState.Alert); break; }
                    if (moving && (Arrived(1f) || Time.time > stateUntil))
                    {
                        Stop();
                        waitUntil = Time.time + settings.callLookSeconds;
                    }
                    if (!moving)
                    {
                        Face(callPoint);   // stands in the open, looking for the hurt rabbit
                        if (Time.time > waitUntil) LeaveCall();
                    }
                    break;

                case AnimalState.Flee:
                    if (!Arrived(1.5f)) break;
                    if (settings.fleeSettles && !health.IsWounded && settings.guardsKill)
                    {
                        // the tutorial wolf waits where it ran to, then goes back to its kill
                        senses.Calm();
                        Enter(AnimalState.Roam);
                        waitUntil = Time.time + 6f;
                    }
                    else if (settings.fleeSettles && !health.IsWounded)
                    {
                        // it slows to a walk, goes on a little, stops and lies up there: the hunter follows and tries
                        // again (owner, 2026-12-10: it used to stop and eat, with nothing there to eat)
                        home = transform.position;
                        senses.Calm();
                        Enter(AnimalState.Roam);
                        settling = true;
                        bedded = true;   // an alarm on the way: once calm, it lies down where it is
                        float walk = UnityEngine.Random.Range(settings.settleWalkSeconds.x, settings.settleWalkSeconds.y);
                        stateUntil = Time.time + walk;
                        agent.SetDestination(PointAway(settings.walkSpeed * walk + 2f));
                        moving = true;
                    }
                    else Enter(AnimalState.Gone);
                    break;

                case AnimalState.WoundedFlee:
                    // a pack dog hit in a raid runs off for good (it does not lie up near the hunter)
                    if (Arrived(1.5f)) Enter(settings.woundedLeaves ? AnimalState.Gone : AnimalState.Rest);
                    break;

                case AnimalState.Raid:
                    if (leaving) { if (Arrived(2f)) Enter(AnimalState.Gone); break; }
                    if (holding) Face(holdLook);
                    else if (moving && Arrived(0.6f)) moving = false;
                    break;

                case AnimalState.Rest:
                    if (health.Recover(Time.deltaTime)) { Recovered = true; Enter(AnimalState.Flee); break; }   // recovered: gets up and escapes
                    if (HunterDistance() < settings.chargeDistance) Enter(AnimalState.Charge);
                    else if (s >= 1f) Enter(AnimalState.WoundedFlee);                          // disturbed again: runs on
                    break;

                case AnimalState.Charge:
                    if (!hunter) { Enter(AnimalState.WoundedFlee); break; }
                    if (Time.time > nextRepath) { agent.SetDestination(hunter.transform.position); nextRepath = Time.time + 0.2f; }
                    if (HunterDistance() < 1.6f)
                    {
                        hunter.TakeHit(transform.position, settings.chargeKnockback);
                        Attacked?.Invoke();
                        Enter(AnimalState.WoundedFlee);
                    }
                    else if (Time.time > stateUntil) Enter(AnimalState.WoundedFlee);
                    break;
            }
        }

        // nothing there: back to its bed to lie up again, or back to roaming
        void LeaveCall()
        {
            bool toBed = callFromBed;
            Enter(AnimalState.Roam);
            if (!toBed) return;
            settling = true;
            bedded = true;
            stateUntil = Time.time + 60f;
            agent.SetDestination(home);
            moving = true;
        }

        void OnHit(HitOutcome outcome)
        {
            if (health.IsDead) Enter(AnimalState.Dead);
            else Enter(AnimalState.WoundedFlee);
        }

        void OnLoudNoise(Vector3 from)
        {
            if (State == AnimalState.Feed || State == AnimalState.Roam || State == AnimalState.Alert || State == AnimalState.LieUp
                || State == AnimalState.Answer)
                Enter(AnimalState.Flee);
        }

        void Enter(AnimalState next)
        {
            State = next;
            settling = false;
            holding = false;
            leaving = false;
            listening = false;
            if (next == AnimalState.LieUp) bedded = true;
            else if (next != AnimalState.Alert) bedded = false;
            float speedScale = health && health.LegWound ? settings.legWoundSpeed : 1f;
            switch (next)
            {
                case AnimalState.Feed:
                    Stop();
                    stateUntil = Time.time + settings.feedSeconds;
                    break;
                case AnimalState.Roam:
                    Go(settings.walkSpeed);
                    moving = false;
                    waitUntil = Time.time + 1f;
                    break;
                case AnimalState.Alert:
                    Stop();
                    stateUntil = Time.time + settings.alertListenSeconds;
                    break;
                case AnimalState.Flee:
                    Go(settings.fleeSpeed * speedScale);
                    agent.SetDestination(PointAway(settings.fleeDistance));
                    break;
                case AnimalState.WoundedFlee:
                    Go(settings.fleeSpeed * 0.8f * speedScale);
                    agent.SetDestination(PointAway(settings.woundedFleeDistance));
                    break;
                case AnimalState.Rest:
                    Stop();
                    senses.Calm();
                    break;
                case AnimalState.LieUp:
                    Stop();
                    break;
                case AnimalState.Answer:
                    Stop();
                    break;
                case AnimalState.Raid:
                    senses.Calm();
                    break;
                case AnimalState.Charge:
                    if (!hunter) hunter = FindFirstObjectByType<FirstPersonController>();
                    Go(settings.chargeSpeed * speedScale);
                    nextRepath = 0f;
                    stateUntil = Time.time + settings.chargeGiveUpSeconds;
                    break;
                case AnimalState.Dead:
                    Stop();
                    agent.enabled = false;
                    senses.enabled = false;
                    if (visual) visual.localRotation = Quaternion.Euler(0f, 0f, 90f) * visual.localRotation;   // placeholder fall
                    break;
                case AnimalState.Gone:
                    gameObject.SetActive(false);
                    break;
            }
            StateChanged?.Invoke(next);
            AnyStateChanged?.Invoke(this, next);
        }

        void Go(float speed)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = speed;
            agent.acceleration = Mathf.Max(8f, speed * 3f);
        }

        void Stop()
        {
            if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
            moving = false;
        }

        bool Arrived(float within) => agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance < within;

        float HunterDistance()
        {
            if (!hunter) hunter = FindFirstObjectByType<FirstPersonController>();
            return hunter ? Vector3.Distance(hunter.transform.position, transform.position) : float.MaxValue;
        }

        void MoveToRoamPoint()
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * settings.roamRadius;
                if (NavMesh.SamplePosition(home + new Vector3(r.x, 0f, r.y), out var hit, 4f, NavMesh.AllAreas))
                {
                    agent.SetDestination(hit.position);
                    moving = true;
                    return;
                }
            }
            waitUntil = Time.time + 2f;
        }

        Vector3 PointAway(float distance)
        {
            Vector3 away = transform.position - senses.LastStimulusPosition;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            away.Normalize();
            foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f })
            {
                Vector3 p = transform.position + Quaternion.Euler(0f, turn, 0f) * away * distance;
                if (NavMesh.SamplePosition(p, out var hit, 15f, NavMesh.AllAreas)) return hit.position;
            }
            return transform.position + away * 10f;
        }

        void Face(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 180f * Time.deltaTime);
        }
    }
}
