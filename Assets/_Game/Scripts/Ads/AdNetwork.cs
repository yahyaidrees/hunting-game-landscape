using System;

namespace Game.Ads
{
    /// <summary>How an ad ended.</summary>
    public enum AdResult
    {
        /// <summary>Watched to the end (for a reward), or shown and closed (between hunts).</summary>
        Finished,
        /// <summary>Closed before the reward was earned.</summary>
        ClosedEarly,
        /// <summary>It could not be shown.</summary>
        Failed,
    }

    /// <summary>
    /// The way to real ads. <see cref="Ads"/> speaks only to this, so the game does not depend on an ad library:
    /// AppLovin MAX on phones, the test ad in the editor, a fake in the tests. Everything is raised on the main thread.
    /// </summary>
    public interface IAdNetwork
    {
        /// <summary>For analytics: "max", "test".</summary>
        string Name { get; }

        /// <summary>Starts it and loads the first ad of each kind; it keeps one of each ready from then on. Called once,
        /// and only when the player may be shown ads at all (<see cref="Game.Core.Consent.Privacy.AdsAllowed"/>).</summary>
        void Start();

        /// <summary>Whether ads may be picked for this player. Said before <see cref="Start"/> and whenever it changes.</summary>
        void SetPersonal(bool allowed);

        /// <summary>An ad for a reward is loaded.</summary>
        bool RewardedReady { get; }
        /// <summary>An ad for between hunts is loaded.</summary>
        bool BetweenReady { get; }
        /// <summary>One of the two changed.</summary>
        event Action ReadyChanged;

        /// <summary>Shows a loaded ad over the whole screen. <paramref name="ended"/> comes once, after it has closed.</summary>
        void ShowRewarded(string placement, Action<AdResult> ended);
        void ShowBetween(string placement, Action<AdResult> ended);
    }
}
