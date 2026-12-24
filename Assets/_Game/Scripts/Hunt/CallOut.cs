using Game.Animals;
using Game.Core.Cover;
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
    /// steady crosswind pushes the bullet at that range. Walking into the grass after it sends it running; a miss sends
    /// it back into the grass.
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
        [SerializeField] float[] lookSeconds = { 12f, 14f };
        [Tooltip("The third time it comes, wary: it looks this long, then leaves for good.")]
        [SerializeField] float waryLook = 4f;
        [SerializeField] float comeSpeed = 4f, backSpeed = 6f;
        [Tooltip("The answers on which the HUD marker sits on the fox while it comes and looks (not the wary third).")]
        [SerializeField] int markedAnswers = 2;
        [Tooltip("The long grass (its cover box): walking into it, it bolts from its bed.")]
        [SerializeField] BoxCollider grass;
        [Tooltip("How far inside the cover box's edge walking in counts (m): reading the last sign at the edge does not.")]
        [SerializeField] float grassInset = 0.75f;
        [Tooltip("Closer than this on foot, anywhere (in the grass or out at a stop), it bolts (m).")]
        [SerializeField] float flushDistance = 8f;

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
        AnimalSenses targetSenses;
        WeaponController weapon;
        bool tips;   // this hunt teaches the call

        public override bool Owns(HuntStage stage) => stage == HuntStage.Call;
        public override string Title => Hunt.callTitle;
        public override string Detail => Hunt.callDetail;
        public override string TaskLabel => MarkingFox ? FoxName : Hunt.callLabel;
        public override bool TaskIsAnimal => MarkingFox;
        /// <summary>The high ground, until the hunter is up there; then the fox while it is out on its first answers.</summary>
        public override Transform TaskTarget =>
            MarkingFox ? target.transform
            : Session.Stage == HuntStage.Call && callSpot && Flat(callSpot.position - Session.HunterPosition) > 6f ? callSpot : null;

        // (owner, 2026-12-22: "when i came up the hill and blew the sound, i didnt see the fox": it stood a few pixels
        // tall at the grass's edge for 9 s; the marker shows where to look, and hides when scoped, as every marker)
        bool MarkingFox => Session && Session.Stage == HuntStage.Call && (fox == Fox.Coming || fox == Fox.Looking)
                           && !wary && answers <= markedAnswers && Usable;
        string FoxName => target && target.Settings && !string.IsNullOrWhiteSpace(target.Settings.displayName) ? target.Settings.displayName : "Fox";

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
            targetSenses = target ? target.GetComponent<AnimalSenses>() : null;
            WindSystem.BaseDirectionOverride = windToward;
            WindSystem.WanderScale = windWander;
            Workshop.Lend(WorkshopConfig.PredatorCall, callsLent);
            weapon = FindFirstObjectByType<WeaponController>();
            if (weapon) weapon.Fired += OnFired;
            tips = !SaveGame.Data.story.TipDone(TipKey);
        }

        // lying in its bed, low in the long grass, it sees out of it as little as it can be seen in it (the cover's own
        // visibility); out at the grass's edge or in the open it sees as usual. Runs from the start of the hunt: the
        // trail walks the hunter up to the grass's edge, 11 m from the bed, before the call stage begins
        void Update()
        {
            if (!targetSenses) return;
            Concealment cover = grass ? grass.GetComponent<Concealment>() : null;
            targetSenses.SightScale = fox == Fox.Bed && cover ? cover.visibility : 1f;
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
            if (answers == 1) Session.Keep();   // a retry (M5) goes on from up here, the fox back in its bed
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

            // walked in after it, or up to it: it is up and away. (Until 2026-12-22 anywhere within 30 m of its bed
            // flushed it, and the last sign, at the grass's edge, is 11 m from the bed: reading it ended the hunt.)
            Vector3 hunter = Session.HunterPosition;
            if (InGrass(hunter) || Flat(target.transform.position - hunter) < flushDistance)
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

        /// <summary>The hunter is in the long grass, past the inset from its edge.</summary>
        bool InGrass(Vector3 p)
        {
            if (!grass) return false;
            Vector3 local = grass.transform.InverseTransformPoint(p) - grass.center;
            Vector3 half = grass.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x - grassInset && Mathf.Abs(local.z) <= half.z - grassInset;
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
