using System.Collections.Generic;
using UnityEngine;

namespace Game.Hunt
{
    /// <summary>
    /// The last point a hunt can be taken up from again when it is lost (Phase 2 plan, M5: "retry after a failed hunt",
    /// with the trail kept): the last sign read while the animal knew nothing, or the wave a watch post was in. Kept as
    /// the hunt goes on, and handed to the same hunt loaded again.
    /// </summary>
    public sealed class HuntCheckpoint
    {
        public string huntId;
        /// <summary>The daily hunt's day (0: a story hunt): another day's is another hunt.</summary>
        public int day;
        public HuntStage stage;
        public Vector3 position;
        public float yaw;
        /// <summary>The signs found (<see cref="Game.Tracking.TrackingSystem.FoundSigns"/>).</summary>
        public List<string> signs = new List<string>();

        // what the report had counted by then
        public float seconds;
        public int cluesFound, shots, hits, senseUses, breaches, calls, goatsHurt, raidersDown;
        public bool wrongTrail, leaderHit, fled;

        /// <summary>An ad was watched for Sense in the lost play: it stays without its long wait.</summary>
        public bool senseRefilled;

        // the mission types' own
        /// <summary>The watch post: the wave to hold again, counted from 0, and the first of the pack's dogs that comes in it.</summary>
        public int wave, nextDog;
        /// <summary>The stakeout: the hides the jackal has already found the hunter in.</summary>
        public bool[] tried;

        /// <summary>This report's counts as they are now.</summary>
        public void Read(HuntReport r)
        {
            cluesFound = r.cluesFound; shots = r.shots; hits = r.hits; senseUses = r.senseUses;
            breaches = r.breaches; calls = r.calls; goatsHurt = r.goatsHurt; raidersDown = r.raidersDown;
            wrongTrail = r.wrongTrail; leaderHit = r.leaderHit; fled = r.fled;
        }

        /// <summary>A new report goes on from these counts.</summary>
        public void Write(HuntReport r)
        {
            r.cluesFound = cluesFound; r.shots = shots; r.hits = hits; r.senseUses = senseUses;
            r.breaches = breaches; r.calls = calls; r.goatsHurt = goatsHurt; r.raidersDown = raidersDown;
            r.wrongTrail = wrongTrail; r.leaderHit = leaderHit; r.fled = fled;
        }
    }
}
