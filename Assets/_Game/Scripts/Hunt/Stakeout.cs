using Game.Animals;
using Game.Core.Wind;
using Game.Economy;
using Game.Player;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 8, "The jackal's cache" (game plan section 16; the Stakeout mode, section 7): the trail from the hen run
    /// ends where the jackal buries its kills. Three hides are marked round the cache; the wind is held steady, and
    /// only the hide downwind of the cache keeps the hunter's scent off it (the wind checker, lent for the hunt, shows
    /// which). In a hide the hunter is down low and held still; at dusk the jackal comes back, stops once short of
    /// the cache to listen, then eats. From a wrong hide the wind carries the hunter's scent to it and it is gone.
    /// </summary>
    public sealed class Stakeout : HuntMode
    {
        [Header("The cache")]
        [Tooltip("Where the jackal eats (the feeding spot), facing its buried kill.")]
        [SerializeField] Transform cache;
        [Tooltip("The hides round the cache, each facing it. Which one is right is the wind's business, not this list's.")]
        [SerializeField] Transform[] hides;
        [SerializeField] float hideReach = 1.6f;

        [Header("The wind")]
        [Tooltip("The way the wind blows for this hunt (degrees clockwise from north, toward).")]
        [SerializeField] float windToward = 200f;
        [Tooltip("How much of the usual wander it keeps (0: dead steady).")]
        [SerializeField, Range(0f, 1f)] float windWander = 0.2f;
        [SerializeField] int puffsLent = 3;

        [Header("The jackal's return")]
        [Tooltip("Where it comes from, out of sight.")]
        [SerializeField] Transform comesFrom;
        [Tooltip("Seconds in the hide before it shows.")]
        [SerializeField] float waitSeconds = 8f;
        [Tooltip("It stops this far short of the cache to listen, for this long.")]
        [SerializeField] float listenAt = 10f, listenFor = 4f;

        int chosen = -1;
        float releaseAt = -1f;
        bool released, saidListening, saidFeeding;
        FirstPersonController hunter;
        AnimalBrain jackal;

        public override bool Owns(HuntStage stage) => stage == HuntStage.Hide || stage == HuntStage.Wait;
        public override string Title => Session.Stage == HuntStage.Hide ? Hunt.hideTitle : Hunt.waitTitle;
        public override string Detail => Session.Stage == HuntStage.Hide ? Hunt.hideDetail : Hunt.waitDetail;
        public override string TaskLabel => Session.Stage == HuntStage.Hide ? Hunt.hideLabel : "";

        /// <summary>The hide the hunter chose (-1: none yet).</summary>
        public int Chosen => chosen;

        public override Transform TaskTarget
        {
            get
            {
                if (Session.Stage != HuntStage.Hide || hides == null) return null;
                // the nearest hide: the marker only says where they are, never which is right
                Transform best = null; float d = float.MaxValue;
                Vector3 me = Session.HunterPosition;
                foreach (var h in hides)
                {
                    if (!h) continue;
                    float e = (h.position - me).sqrMagnitude;
                    if (e < d) { d = e; best = h; }
                }
                return best;
            }
        }

        public override void Bind(HuntSession session, HuntSetup setup)
        {
            base.Bind(session, setup);
            jackal = setup.target;
            if (jackal) jackal.gameObject.SetActive(false);   // away until dusk
            WindSystem.BaseDirectionOverride = windToward;
            WindSystem.WanderScale = windWander;
            Workshop.Lend(WorkshopConfig.WindChecker, puffsLent);
        }

        public override bool OnClue(Clue clue)
        {
            if (clue != Setup.killSite) return false;
            if (Session.Stage != HuntStage.Investigate && Session.Stage != HuntStage.Track) return false;
            Session.ModeEnter(HuntStage.Hide);
            return true;
        }

        public override void OnStage(HuntStage stage)
        {
            if (stage == HuntStage.Wait)
            {
                releaseAt = Time.time + waitSeconds;
                return;
            }
            if (stage == HuntStage.Hide) return;
            // out of the hide: after the shot (following blood), or the end
            if (hunter) hunter.MoveLocked = false;
        }

        public override void Tick()
        {
            if (Session.Stage == HuntStage.Hide)
            {
                for (int i = 0; i < hides.Length; i++)
                {
                    if (!hides[i]) continue;
                    Vector3 d = hides[i].position - Session.HunterPosition; d.y = 0f;
                    if (d.magnitude > hideReach) continue;
                    EnterHide(i);
                    return;
                }
                return;
            }
            // the wait: it comes once the hunter has settled
            if (!released && releaseAt >= 0f && Time.time >= releaseAt) Release();
            if (!jackal || !released) return;
            if (jackal.Health && jackal.Health.IsWounded) { Session.ModeEnter(HuntStage.FollowBlood); return; }
            if (!saidListening && jackal.Listening) { saidListening = true; Say("listening"); }
            if (!saidFeeding && jackal.State == AnimalState.Feed) { saidFeeding = true; Say("feeding"); }
        }

        void EnterHide(int i)
        {
            chosen = i;
            hunter = FindFirstObjectByType<FirstPersonController>();
            Session.MoveHunter(hides[i]);
            if (hunter)
            {
                hunter.SetCrouched(true);
                hunter.MoveLocked = true;
            }
            Session.ModeEnter(HuntStage.Wait);
        }

        void Release()
        {
            released = true;
            if (!jackal || !cache) return;
            if (comesFrom) jackal.transform.SetPositionAndRotation(comesFrom.position, comesFrom.rotation);
            jackal.gameObject.SetActive(true);
            jackal.StateChanged += OnJackalState;
            // (a frame on: its own start sets its first state)
            StartCoroutine(SendBack());
            Say("coming");
        }

        System.Collections.IEnumerator SendBack()
        {
            yield return null;
            if (jackal) jackal.ComeBackTo(cache.position, cache.rotation, listenAt, listenFor);
        }

        void OnJackalState(AnimalState s)
        {
            if (s != AnimalState.Alert && s != AnimalState.Flee) return;
            if (Session.Stage != HuntStage.Wait) return;
            var senses = jackal ? jackal.GetComponent<AnimalSenses>() : null;
            if (s == AnimalState.Flee && senses && senses.LastStimulus == Stimulus.Scent) Say("scented");
            else if (s == AnimalState.Alert) Say("alert");
        }

        void OnDestroy()
        {
            if (jackal) jackal.StateChanged -= OnJackalState;
        }
    }
}
