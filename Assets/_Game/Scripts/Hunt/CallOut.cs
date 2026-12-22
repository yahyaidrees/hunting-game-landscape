using Game.Animals;
using Game.Core.Wind;
using Game.Economy;
using Game.Tracking;
using Game.Weapons;
using Game.Save;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// Hunt 9, "The fox in the long grass" (game plan section 16; the Call mode, section 7): the fox's trail runs into
    /// long grass and is lost there; it lies in it with the hen. The hunter climbs to the high ground above the valley
    /// and blows the predator call (lent for the hunt). The first call brings the fox to the edge of the grass, far off,
    /// to stand and look; then it goes back. A second brings it nearer; a third finds it wary, and it slinks away. A
    /// steady crosswind pushes the bullet at that range. Walking onto it in the grass, or a miss, sends it running.
    /// </summary>
    public sealed class CallOut : HuntMode
    {
        [Header("The call")]
        [Tooltip("The high ground the hunter calls from (the marker's target).")]
        [SerializeField] Transform callSpot;
        [SerializeField] int callsLent = 3;

        [Header("The fox")]
        [Tooltip("Where it lies with the hen, in the long grass.")]
        [SerializeField] Transform bed;
        [Tooltip("Where each answer brings it: [0] the grass's edge, [1] out in the open, nearer.")]
        [SerializeField] Transform[] stops;
        [Tooltip("How long it stands and looks at each, seconds.")]
        [SerializeField] float[] lookSeconds = { 9f, 12f };
        [Tooltip("The third time it comes, wary: it looks this long, then leaves for good.")]
        [SerializeField] float waryLook = 4f;
        [SerializeField] float comeSpeed = 2.6f, backSpeed = 6f;
        [Tooltip("Closer than this on foot, it bolts from its bed.")]
        [SerializeField] float flushDistance = 30f;

        [Header("The wind")]
        [Tooltip("The way the wind blows for this hunt (degrees clockwise from north, toward): across the shot.")]
        [SerializeField] float windToward = 190f;
        [SerializeField, Range(0f, 1f)] float windWander = 0.5f;

        [Header("The tip (until the call has been blown here once)")]
        [SerializeField] string tipCall = "Tap the call to bring the fox out";

        /// <summary>Its key in the save's done tips.</summary>
        public const string TipKey = "predator_call";

        enum Fox { Bed, Coming, Looking, Back, Gone }
        Fox fox = Fox.Bed;
        int answers;
        bool wary;
        float lookUntil;
        Vector3 calledFrom;
        AnimalBrain target;
        WeaponController weapon;
        bool tips;   // this hunt teaches the call

        public override bool Owns(HuntStage stage) => stage == HuntStage.Call;
        public override string Title => Hunt.callTitle;
        public override string Detail => Hunt.callDetail;
        public override string TaskLabel => Hunt.callLabel;
        /// <summary>The high ground, until the hunter is up there.</summary>
        public override Transform TaskTarget =>
            Session.Stage == HuntStage.Call && callSpot && Flat(callSpot.position - Session.HunterPosition) > 6f ? callSpot : null;

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>Up on the high ground with the call in hand and nothing called yet: the coach points at the call.</summary>
        public override string Tip(out HuntTools.Tool? pointAt)
        {
            pointAt = null;
            if (!tips || answers > 0 || Session.Stage != HuntStage.Call || TaskTarget) return null;
            if (!HuntTools.Active || !HuntTools.Active.CallShown) return null;
            pointAt = HuntTools.Tool.Call;
            return tipCall;
        }

        public override void Bind(HuntSession session, HuntSetup setup)
        {
            base.Bind(session, setup);
            target = setup.target;
            WindSystem.BaseDirectionOverride = windToward;
            WindSystem.WanderScale = windWander;
            Workshop.Lend(WorkshopConfig.PredatorCall, callsLent);
            weapon = FindFirstObjectByType<WeaponController>();
            if (weapon) weapon.Fired += OnFired;
            tips = !SaveGame.Data.story.TipDone(TipKey);
        }

        void OnDestroy()
        {
            if (weapon) weapon.Fired -= OnFired;
        }

        public override bool OnClue(Clue clue)
        {
            if (clue != Setup.killSite) return false;
            if (Session.Stage != HuntStage.Investigate && Session.Stage != HuntStage.Track) return false;
            Session.ModeEnter(HuntStage.Call);
            return true;
        }

        /// <summary>The call was blown from here. True when the fox answers.</summary>
        public override bool OnCall(Vector3 from)
        {
            if (Session.Stage != HuntStage.Call || !Usable) return false;
            if (fox != Fox.Bed) return true;   // it is already out and looking: the call only tells it where you are
            calledFrom = from;
            answers++;
            if (SaveGame.Data.story.MarkTipDone(TipKey)) SaveGame.MarkDirty();
            wary = answers > stops.Length;
            var stop = stops[Mathf.Min(answers, stops.Length) - 1];
            if (!target.Command(stop.position, comeSpeed)) return false;
            fox = Fox.Coming;
            Say(wary ? "answer_wary" : answers == 1 ? "answer_1" : "answer_2");
            return true;
        }

        bool Usable => target && target.gameObject.activeInHierarchy && target.Health && !target.Health.IsDead
                        && !target.Health.IsWounded && target.State != AnimalState.Gone && fox != Fox.Gone;

        public override void Tick()
        {
            if (!target || !target.Health) return;
            if (target.Health.IsDead) return;   // the session takes the kill
            if (target.Health.IsWounded) { Session.ModeEnter(HuntStage.FollowBlood); return; }
            if (!Usable) return;

            // walked onto it: it is up and away
            if (Flat(target.transform.position - Session.HunterPosition) < flushDistance)
            {
                Leave("flushed");
                return;
            }
            switch (fox)
            {
                case Fox.Coming:
                    if (!target.CommandDone(1f)) break;
                    target.Hold(calledFrom);
                    lookUntil = Time.time + (wary ? waryLook : lookSeconds[Mathf.Clamp(answers - 1, 0, lookSeconds.Length - 1)]);
                    fox = Fox.Looking;
                    Say("looking");
                    break;
                case Fox.Looking:
                    if (Time.time < lookUntil) break;
                    if (wary) { Leave("wary"); break; }
                    target.Command(bed.position, comeSpeed);
                    fox = Fox.Back;
                    Say("back");
                    break;
                case Fox.Back:
                    if (!target.CommandDone(1f)) break;
                    target.Hold(calledFrom);
                    fox = Fox.Bed;
                    break;
            }
        }

        // a shot that misses it while it is out: it bolts back into the grass
        void OnFired(ShotResult shot)
        {
            if (Session.Stage != HuntStage.Call || shot.hitAnimal || !Usable) return;
            if (fox != Fox.Coming && fox != Fox.Looking) return;
            target.Command(bed.position, backSpeed);
            fox = Fox.Back;
            Say("missed");
        }

        void Leave(string line)
        {
            fox = Fox.Gone;
            target.Scatter(Session.HunterPosition, 120f);
            Say(line);
        }
    }
}
