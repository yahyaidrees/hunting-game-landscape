using System;
using System.Collections.Generic;
using Mathf = UnityEngine.Mathf;

namespace Game.Hunt
{
    /// <summary>What an optional goal asks for (plan section 7: every hunt has three optional goals; each met goal is a star).</summary>
    /// <remarks>Serialized as numbers: add new kinds at the end.</remarks>
    public enum GoalKind
    {
        /// <summary>The killing shot was a clean kill (heart and lungs).</summary>
        CleanKill,
        /// <summary>Only one shot fired.</summary>
        OneShot,
        /// <summary>Finished within <see cref="HuntGoal.value"/> seconds.</summary>
        UnderTime,
        /// <summary>Hunter Sense never used.</summary>
        NoSense,
        /// <summary>Every sign on the trail read.</summary>
        AllSigns,
        /// <summary>The killing shot from at least <see cref="HuntGoal.value"/> metres.</summary>
        LongShot,
        /// <summary>The animal never ran from the hunter before the kill.</summary>
        Unseen,
        /// <summary>No shot missed.</summary>
        NoMiss,
        /// <summary>Took the fresh trail first time: no sign on the old trail beside it read (hunt 6).</summary>
        FreshTrail,
        /// <summary>No raider reached the flock (hunt 7's watch post).</summary>
        NoBreach,
        /// <summary>The pack leader was hit (hunt 7: grazed, it runs off).</summary>
        LeaderHit,
        /// <summary>At most <see cref="HuntGoal.value"/> shots missed.</summary>
        FewMisses,
        /// <summary>The predator call blown at most <see cref="HuntGoal.value"/> times (hunt 9).</summary>
        FewCalls,
        /// <summary>No goat reached by the pack on the way home (hunt 10's escort).</summary>
        GoatsSafe,
    }

    /// <summary>One optional goal of a hunt.</summary>
    [Serializable]
    public struct HuntGoal
    {
        public GoalKind kind;
        [UnityEngine.Tooltip("UnderTime: seconds. LongShot: metres. FewMisses: misses allowed. FewCalls: calls allowed. Unused by the other kinds.")]
        public float value;

        public HuntGoal(GoalKind kind, float value = 0f) { this.kind = kind; this.value = value; }
    }

    /// <summary>What happened in a hunt, as far as the goals need it.</summary>
    public struct HuntFacts
    {
        public bool killed, cleanKill, fled, wrongTrail, leaderHit;
        public int shots, hits, senseUses, signsRead, signsTotal, breaches, calls, goatsHurt;
        public float seconds, shotDistance;
    }

    /// <summary>
    /// Scores a hunt's optional goals. Goals count only when the predator was killed: an escape earns no stars.
    /// A result is a bit mask (bit i: goal i met), so the board can show which goals are done, and replays add
    /// the goals still missing (a star once earned stays).
    /// </summary>
    public static class HuntGoals
    {
        public const int Max = 3;

        public static bool Met(HuntGoal g, in HuntFacts f)
        {
            if (!f.killed) return false;
            return g.kind switch
            {
                GoalKind.CleanKill => f.cleanKill,
                GoalKind.OneShot => f.shots <= 1,
                GoalKind.UnderTime => g.value <= 0f || f.seconds <= g.value,
                GoalKind.NoSense => f.senseUses == 0,
                GoalKind.AllSigns => f.signsRead >= f.signsTotal,
                GoalKind.LongShot => f.shotDistance >= g.value,
                GoalKind.Unseen => !f.fled,
                GoalKind.NoMiss => f.hits >= f.shots,
                GoalKind.FreshTrail => !f.wrongTrail,
                GoalKind.NoBreach => f.breaches == 0,
                GoalKind.LeaderHit => f.leaderHit,
                GoalKind.FewMisses => f.shots - f.hits <= Mathf.RoundToInt(g.value),
                GoalKind.FewCalls => f.calls <= Mathf.RoundToInt(g.value),
                GoalKind.GoatsSafe => f.goatsHurt == 0,
                _ => false,
            };
        }

        /// <summary>Bit i set: goal i met (at most <see cref="Max"/> goals count).</summary>
        public static int Evaluate(IReadOnlyList<HuntGoal> goals, in HuntFacts f)
        {
            int mask = 0;
            if (goals == null) return 0;
            for (int i = 0; i < goals.Count && i < Max; i++)
                if (Met(goals[i], f)) mask |= 1 << i;
            return mask;
        }

        public static int Count(int mask)
        {
            int n = 0;
            for (int i = 0; i < Max; i++) if ((mask & (1 << i)) != 0) n++;
            return n;
        }

        public static bool Has(int mask, int goal) => (mask & (1 << goal)) != 0;
    }
}
