using UnityEngine;

namespace Game.Cloud
{
    /// <summary>
    /// The cloud save's values (Phase 2 plan, M6), as one data asset under Resources. Without the Play Games project's
    /// number there is no cloud save in a build: no page for it, no question, and Google's library is never started.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Cloud Config", fileName = "CloudConfig")]
    public sealed class CloudConfig : ScriptableObject
    {
        public const string ResourceName = "CloudConfig";

        [Tooltip("The game's number in Play Console > Grow users > Play Games Services > Setup and management > Configuration (digits only; public).")]
        public string playGamesId = "";
        [Tooltip("cloud_on: the cloud save as a whole. Off: nothing is stored or read, the farm stays on the phone.")]
        public bool on = true;

        [Header("The farm's question to players who are not signed in")]
        [Tooltip("cloud_ask_from_hunts: story hunts won before it is asked (0: never asked).")]
        [Min(0)] public int askFromHunts = 2;
        [Min(1)] public int askAgainDays = 7;
        [Min(0)] public int maxAsks = 2;

        [Header("When (seconds)")]
        [Tooltip("While the farm is open: from one stored game to the next, if something has changed.")]
        [Min(30)] public int storeEvery = 90;
        [Tooltip("While the farm is open: looks for what another phone has stored.")]
        [Min(60)] public int lookEvery = 300;
        [Tooltip("A new phone waits at most this long on the title card for its stored farm.")]
        [Min(1f)] public float newPhoneWait = 7f;

        public bool HasId => IsNumber(playGamesId);

        public static bool IsNumber(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 6) return false;
            foreach (char c in id) if (c < '0' || c > '9') return false;
            return true;
        }
    }
}
