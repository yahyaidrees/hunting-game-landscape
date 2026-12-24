using System;

namespace Game.Core.Consent
{
    /// <summary>What the consent form says about one purpose. The numbers are the ones Google's form stores.</summary>
    public enum ConsentAnswer
    {
        /// <summary>No answer yet.</summary>
        None = 0,
        Granted = 1,
        Denied = 2,
        /// <summary>Players here are not asked.</summary>
        DoesNotApply = 3,
        /// <summary>The form does not ask about this purpose.</summary>
        NotAsked = 4,
    }

    /// <summary>
    /// The four purposes of Google's consent form, written the way its library keeps them on the phone: four digits
    /// ("UMP_consentModeValues"), one <see cref="ConsentAnswer"/> each.
    /// </summary>
    public struct ConsentValues : IEquatable<ConsentValues>
    {
        /// <summary>The library's key in Android's shared preferences.</summary>
        public const string GoogleKey = "UMP_consentModeValues";

        /// <summary>Keeping and reading an advertising id on the phone.</summary>
        public ConsentAnswer adStorage;
        /// <summary>Sending the player's data to ad networks.</summary>
        public ConsentAnswer adUserData;
        /// <summary>Ads picked for this player.</summary>
        public ConsentAnswer personalAds;
        /// <summary>Statistics and crash reports.</summary>
        public ConsentAnswer statistics;

        public ConsentValues(ConsentAnswer adStorage, ConsentAnswer adUserData, ConsentAnswer personalAds, ConsentAnswer statistics)
        {
            this.adStorage = adStorage; this.adUserData = adUserData; this.personalAds = personalAds; this.statistics = statistics;
        }

        /// <summary>Reads the four digits. Anything else counts as no answer, never as a yes.</summary>
        public static ConsentValues Parse(string digits)
        {
            if (digits == null || digits.Length != 4) return default;
            ConsentAnswer At(int i) => digits[i] >= '0' && digits[i] <= '4' ? (ConsentAnswer)(digits[i] - '0') : ConsentAnswer.None;
            return new ConsentValues(At(0), At(1), At(2), At(3));
        }

        public override string ToString() => $"{(int)adStorage}{(int)adUserData}{(int)personalAds}{(int)statistics}";

        public bool Equals(ConsentValues o) =>
            adStorage == o.adStorage && adUserData == o.adUserData && personalAds == o.personalAds && statistics == o.statistics;
        public override bool Equals(object o) => o is ConsentValues v && Equals(v);
        public override int GetHashCode() => ((int)adStorage * 125) + ((int)adUserData * 25) + ((int)personalAds * 5) + (int)statistics;
    }

    /// <summary>What the form's service knows about this player.</summary>
    public struct ConsentState
    {
        /// <summary>It has answered. False when it could not be reached (no connection).</summary>
        public bool known;
        /// <summary>The law where the player is asks for the form (the EEA, the United Kingdom, Switzerland).</summary>
        public bool applies;
        /// <summary>The form has to be shown before ads may load: never answered here, or too long ago.</summary>
        public bool due;
        public ConsentValues values;
    }

    /// <summary>
    /// The way to the consent form. <see cref="Privacy"/> speaks only to this, so the game does not depend on an ad
    /// library: Google's certified form on phones (it comes with AppLovin MAX), a stand-in in the editor, a fake in the
    /// tests. A form of our own would not do: ad networks serve personal ads in Europe only on a certified one.
    /// Everything is answered on the main thread.
    /// </summary>
    public interface IConsentForm
    {
        /// <summary>Asks the service whether this player has to be asked. Shows nothing.</summary>
        void Check(Action<ConsentState> done);

        /// <summary>Shows the form over the whole screen. <paramref name="done"/> comes once, after it has closed.</summary>
        void Show(Action<ConsentState> done);

        /// <summary>Shows it once more, from Settings, to a player who has answered and may think otherwise now.</summary>
        void ShowAgain(Action<ConsentState> done);
    }
}
