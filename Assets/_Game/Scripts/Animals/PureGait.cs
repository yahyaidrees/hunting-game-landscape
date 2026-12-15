using UnityEngine;

namespace Game.Animals
{
    /// <summary>
    /// For an animal with only a walk and a run (the fox and the jackal: no trot), a speed between them played one
    /// whole gait, not a mix of the two: walk and run blended at, say, 1.9 m/s put a walk's slow steps and a gallop's
    /// quick bounds on top of each other, and the legs looked stretched and mushy (owner, 2026-12-14: "the fox walk is
    /// not good"). Below the middle of the two it walks, its steps quickened to its speed; above, it runs, its strides
    /// slowed or quickened to its speed. The caller eases the blend value toward the one given here, so a change of
    /// gait is a short cross-fade.
    /// </summary>
    public static class PureGait
    {
        /// <param name="speed">Ground speed (m/s).</param>
        /// <param name="walk">The walk clip's ground speed (m/s); 0: blend as the tree does (an animal with a trot).</param>
        /// <param name="run">The run clip's ground speed (m/s).</param>
        /// <param name="blend">The blend tree's Speed value: one clip's threshold (or the speed itself, slower than a walk).</param>
        /// <param name="playback">The locomotion state's playback rate (MoveScale).</param>
        public static void For(float speed, float walk, float run, float maxScale, out float blend, out float playback)
        {
            if (walk <= 0f || run <= walk)
            {
                blend = speed;
                playback = Mathf.Clamp(speed / Mathf.Max(0.1f, run), 1f, maxScale);
                return;
            }
            if (speed <= walk) { blend = speed; playback = 1f; return; }   // idle into walk: one gait, slowing
            float middle = Mathf.Sqrt(walk * run);
            if (speed < middle) { blend = walk; playback = Mathf.Min(speed / walk, maxScale); }
            else { blend = run; playback = Mathf.Clamp(speed / run, 0.7f, maxScale); }
        }
    }
}
