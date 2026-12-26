using Game.Tracking;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// A mission type besides track and hunt (plan section 7; Region 1's hunts 7 to 10): put on a hunt's
    /// <see cref="HuntSetup"/>, it takes over the stages it owns (the watch post's waves, the stakeout's hides and
    /// wait, the calling point, the herd escort) while the session keeps the briefing, the shot, the kill, the
    /// rescue and the result. The session asks it for its first stage, passes it the signs read, and ticks it in
    /// its own stages; it moves the session on with <see cref="HuntSession.ModeEnter"/> and
    /// <see cref="HuntSession.ModeFinish"/>.
    /// </summary>
    public abstract class HuntMode : MonoBehaviour
    {
        protected HuntSession Session { get; private set; }
        protected HuntSetup Setup { get; private set; }
        protected HuntDefinition Hunt => Session ? Session.Hunt : Setup ? Setup.hunt : null;

        /// <summary>Called by the session when this hunt is chosen (its parts are on), before anything starts.</summary>
        public virtual void Bind(HuntSession session, HuntSetup setup) { Session = session; Setup = setup; }

        /// <summary>The first stage after the briefing; <paramref name="usual"/> is Investigate or Track.</summary>
        public virtual HuntStage FirstStage(HuntStage usual) => usual;

        /// <summary>A sign was read. True: handled (the session does not move on by itself).</summary>
        public virtual bool OnClue(Clue clue) => false;

        /// <summary>The stages this mode runs (ticked by the session instead of its own rules).</summary>
        public abstract bool Owns(HuntStage stage);

        /// <summary>Called every frame in a stage it owns.</summary>
        public virtual void Tick() { }

        /// <summary>A stage was entered (any stage).</summary>
        public virtual void OnStage(HuntStage stage) { }

        /// <summary>The target's escape does not end the hunt (the watch post: its leader only runs off).</summary>
        public virtual bool IgnoresTargetEscape => false;

        /// <summary>The session keeps this moment for a retry (M5): adds what this mode needs to go on from it.</summary>
        public virtual void Keep(HuntCheckpoint cp) { }

        /// <summary>The hunt goes on from a kept moment: put back what <see cref="Keep"/> added. Its stage is entered next.</summary>
        public virtual void Resume(HuntCheckpoint cp) { }

        /// <summary>The predator call was blown from here (hunt 9). True when this hunt's animal answers it.</summary>
        public virtual bool OnCall(Vector3 from) => false;

        /// <summary>The hunting dog was sent (its button) in a stage this mode owns: what it should find instead of the
        /// nearest sign (hunt 10: a lost goat), or null for the usual sign. <paramref name="spot"/>: where it stops.</summary>
        public virtual Transform DogFind(Vector3 hunter, out Vector3 spot) { spot = default; return null; }

        /// <summary>What the dog showed has been dealt with (the goat it found is following): it comes back.</summary>
        public virtual bool DogFound(Transform shown) => false;

        /// <summary>A one-time tip for a tool this hunt needs (the coach's banner and arrow, in any hunt, not only the
        /// tutorial): what to do now, and the tool button the arrow points at (null: no arrow). Null: no tip now.</summary>
        public virtual string Tip(out HuntTools.Tool? pointAt) { pointAt = null; return null; }

        /// <summary>Where the HUD marker points in an owned stage, and what it says.</summary>
        public virtual Transform TaskTarget => null;
        public virtual string TaskLabel => "";
        /// <summary>The marker's target is the animal (its colour, and held at its chest).</summary>
        public virtual bool TaskIsAnimal => false;

        /// <summary>The objective line in an owned stage.</summary>
        public virtual string Title => Hunt ? Hunt.title : "";
        public virtual string Detail => "";

        /// <summary>The result card's figures after the time (a few words and a value each, at most three), or null for the usual
        /// ones (clues, shots, the distance of the last).</summary>
        public virtual (string label, string value)[] ResultStats(HuntReport r) => null;

        /// <summary>Tells the mentor to say one of this hunt's own lines (its key in the mentor script), if it has it.</summary>
        protected void Say(string key)
        {
            var mentor = MentorDirector.Active;
            if (mentor) mentor.SayEvent(key);
        }
    }
}
