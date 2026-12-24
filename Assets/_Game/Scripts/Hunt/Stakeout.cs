using Game.Animals;
using Game.Core.Wind;
using Game.Economy;
using Game.Player;
using Game.Save;
using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 8, "The jackal's cache" (game plan section 16; the Stakeout mode, section 7): the trail from the hen run
    /// ends where the jackal buries its kills. Three hides are marked round the cache; the wind is held steady, and
    /// only the hide downwind of the cache keeps the hunter's scent off it (the wind checker, lent for the hunt, shows
    /// which). In a hide the hunter is down low and held still; at dusk the jackal comes back, stops once short of
    /// the cache to listen, then eats. From a wrong hide the wind carries the hunter's scent to it and it bolts: the
    /// first time it circles back once it has calmed down, and the hunter chooses again (not the same hide); the
    /// second time it is gone (owner, 2026-12-22). Until the player has used the wind checker here once, the coach
    /// points at it and then says to pick the hide the smoke drifts toward.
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

        [Header("A second chance")]
        [Tooltip("Seconds after it bolts from a wrong hide (the first time) before the hunter may choose again.")]
        [SerializeField] float regroupSeconds = 4f;

        [Header("The tip (until the wind checker has been used here once)")]
        [SerializeField] string tipPuff = "Tap the wind checker to see where your scent goes";
        [SerializeField] string tipPick = "Pick the hide the smoke drifts toward";

        /// <summary>Its key in the save's done tips.</summary>
        public const string TipKey = "wind_checker";

        int chosen = -1;
        float releaseAt = -1f;
        bool released, saidListening, saidFeeding;
        FirstPersonController hunter;
        AnimalBrain jackal;
        bool[] tried;              // hides it has scented the hunter in (not offered again)
        bool secondChanceUsed, recovering;
        float regroupAt = -1f;
        bool tips, puffed;         // this hunt teaches the wind checker; it has been puffed in this hunt

        public override bool Owns(HuntStage stage) => stage == HuntStage.Hide || stage == HuntStage.Wait;

        /// <summary>While it runs off and circles back after the first scenting, its escape does not end the hunt.</summary>
        public override bool IgnoresTargetEscape => recovering;

        public override string Tip(out HuntTools.Tool? pointAt)
        {
            pointAt = null;
            if (!tips || Session.Stage != HuntStage.Hide) return null;
            if (puffed) return tipPick;
            pointAt = HuntTools.Tool.WindChecker;
            return tipPuff;
        }

        bool Open(int i) => hides[i] && (tried == null || i >= tried.Length || !tried[i]);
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
                for (int i = 0; i < hides.Length; i++)
                {
                    if (!Open(i)) continue;
                    float e = (hides[i].position - me).sqrMagnitude;
                    if (e < d) { d = e; best = hides[i]; }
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
            tried = new bool[hides != null ? hides.Length : 0];
            tips = !SaveGame.Data.story.TipDone(TipKey);
            HuntTools.Used += OnToolUsed;
        }

        void OnToolUsed(HuntTools.Tool tool, bool _)
        {
            if (tool != HuntTools.Tool.WindChecker) return;
            puffed = true;
            if (SaveGame.Data.story.MarkTipDone(TipKey)) SaveGame.MarkDirty();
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
            // out of the hide: choosing again after a scenting, after the shot (following blood), or the end
            if (hunter) hunter.MoveLocked = false;
        }

        // a retry (M5) goes on beside the cache, and the hides it was scented in stay out of the choice
        public override void Keep(HuntCheckpoint cp) => cp.tried = (bool[])tried.Clone();
        public override void Resume(HuntCheckpoint cp) { if (cp.tried != null && cp.tried.Length == tried.Length) tried = (bool[])cp.tried.Clone(); }

        public override void Tick()
        {
            if (Session.Stage == HuntStage.Hide)
            {
                for (int i = 0; i < hides.Length; i++)
                {
                    if (!Open(i)) continue;
                    Vector3 d = hides[i].position - Session.HunterPosition; d.y = 0f;
                    if (d.magnitude > hideReach) continue;
                    EnterHide(i);
                    return;
                }
                return;
            }
            // scented the first time: once it is away, choose again (unless it was shot as it ran: then it is followed)
            if (recovering && jackal && jackal.Health && (jackal.Health.IsWounded || jackal.Health.IsDead)) { recovering = false; regroupAt = -1f; }
            if (recovering && regroupAt >= 0f && Time.time >= regroupAt) { Regroup(); return; }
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
            if (secondChanceUsed) SendBackNow();   // back again: its start has run; it must not take a step still fleeing
            else StartCoroutine(SendBack());       // (a frame on: its own start sets its first state)
            Say("coming");
        }

        // calm, and walking back to the cache
        void SendBackNow()
        {
            var senses = jackal.GetComponent<AnimalSenses>();
            if (senses) senses.Calm();
            jackal.ComeBackTo(cache.position, cache.rotation, listenAt, listenFor);
            recovering = false;
        }

        System.Collections.IEnumerator SendBack()
        {
            yield return null;
            if (jackal) SendBackNow();
        }

        // the first scenting: it is out of sight; the hunter leaves that hide and chooses again, and it comes back
        void Regroup()
        {
            regroupAt = -1f;
            if (chosen >= 0 && chosen < tried.Length) tried[chosen] = true;
            chosen = -1;
            released = false;
            releaseAt = -1f;
            saidListening = saidFeeding = false;
            if (jackal)
            {
                jackal.StateChanged -= OnJackalState;
                jackal.gameObject.SetActive(false);
            }
            Session.ModeEnter(HuntStage.Hide);
            Session.Keep();
        }

        void OnJackalState(AnimalState s)
        {
            if (s != AnimalState.Alert && s != AnimalState.Flee) return;
            if (Session.Stage != HuntStage.Wait) return;
            var senses = jackal ? jackal.GetComponent<AnimalSenses>() : null;
            if (s == AnimalState.Flee && senses && senses.LastStimulus == Stimulus.Scent)
            {
                if (secondChanceUsed) { Say("scented"); return; }
                secondChanceUsed = recovering = true;
                regroupAt = Time.time + regroupSeconds;
                Say("second_chance");
                Game.Core.Analytics.AnalyticsEvents.Log("stakeout_scented", ("hunt", Hunt ? Hunt.huntId : ""), ("hide", chosen), ("again", true));
            }
            else if (s == AnimalState.Alert) Say("alert");
        }

        void OnDestroy()
        {
            if (jackal) jackal.StateChanged -= OnJackalState;
            HuntTools.Used -= OnToolUsed;
        }
    }
}
