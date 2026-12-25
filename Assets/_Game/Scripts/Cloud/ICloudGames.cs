using System;

namespace Game.Cloud
{
    /// <summary>The player's account at the service.</summary>
    public struct CloudAccount
    {
        public bool signedIn;
        /// <summary>The service's own number for the player. The game keeps only a short code made of it.</summary>
        public string id;
        /// <summary>The name the player chose there.</summary>
        public string name;
        /// <summary>What went wrong, as a short code (empty: nothing, the player is just not signed in).</summary>
        public string error;
    }

    /// <summary>What is stored, as it was found.</summary>
    public struct CloudFound
    {
        public string error;
        /// <summary>The stored game's text (empty: none yet).</summary>
        public string stored;
        /// <summary>Another phone stored one before this phone's own could take its place: this phone's text. Both are joined
        /// and the answer is stored. Null: there is just the one.</summary>
        public string mine;
        /// <summary>It came from the server just now, and nothing of this phone's is still on its way there.</summary>
        public bool fresh;
    }

    /// <summary>How storing a game ended.</summary>
    public struct CloudStored
    {
        public string error;
        /// <summary>It is on the server. False: it goes there as soon as there is a connection.</summary>
        public bool arrived;
        /// <summary>It was not stored, because another phone stored one in between: this is there now.</summary>
        public CloudFound? found;
    }

    /// <summary>A game to store, with what the player sees of it in the service's own list of saved games.</summary>
    public struct CloudPage
    {
        public string text, description;
        public long playedMs, progress;
        /// <summary>A picture file (empty: none).</summary>
        public string cover;
    }

    /// <summary>
    /// A service that keeps one saved game for each player (Google Play Games on a phone, <see cref="StandInCloud"/> in the
    /// editor and the tests). One thing at a time: <see cref="Open"/>, then <see cref="Store"/> or <see cref="Close"/>.
    /// Answers come on Unity's thread. The service never decides between two games: it gives both.
    /// </summary>
    public interface ICloudGames
    {
        /// <summary>For analytics: "play_games", "test".</summary>
        string Name { get; }

        /// <summary>There is a connection. The service signs a player in by itself only once for each start of the app, so
        /// that try should wait for one.</summary>
        bool Online { get; }

        /// <summary>Who is signed in, without asking the player anything.</summary>
        void Check(Action<CloudAccount> answer);

        /// <summary>The player wants to sign in: the service may show its own window.</summary>
        void SignIn(Action<CloudAccount> answer);

        void Open(Action<CloudFound> answer);

        /// <summary>Puts this game in the place that was opened.</summary>
        void Store(CloudPage page, Action<CloudStored> answer);

        /// <summary>The app is being left: stores the game if the stored one still begins with <paramref name="start"/>, and
        /// otherwise answers with the error <see cref="Changed"/>.</summary>
        void StoreIfUnchanged(string start, CloudPage page, Action<CloudStored> answer);

        /// <summary>Leaves what was opened as it is.</summary>
        void Close();
    }

    public static class CloudErrors
    {
        /// <summary>Another phone has stored a game that this one has not seen.</summary>
        public const string Changed = "changed";
        public const string Offline = "offline", TimedOut = "timeout", NotWritten = "not_written", TooMany = "too_many";
    }
}
