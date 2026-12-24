using System;
using System.Collections.Generic;

namespace Game.Core.Consent
{
    /// <summary>A player's own word on one point, given with a switch in Settings or in the consent form.</summary>
    public enum OwnChoice { None = 0, On = 1, Off = 2 }

    /// <summary>What a phone gives away about where it is, without any permission.</summary>
    public struct RegionHints
    {
        /// <summary>The country of the phone network it is in ("de"); empty without one (a tablet, flight mode).</summary>
        public string network;
        /// <summary>The country of its SIM card.</summary>
        public string sim;
        /// <summary>Its clock's zone ("Europe/Berlin").</summary>
        public string timeZone;
    }

    /// <summary>
    /// The rules behind <see cref="Privacy"/> (Phase 2 plan, M5): where players have to be asked first, and what a
    /// given set of answers allows. Where they must be asked, nothing is allowed until they have said yes; everywhere
    /// else it is allowed until they switch it off.
    /// </summary>
    public static class PrivacyRules
    {
        /// <summary>The European Economic Area with the regions of its countries overseas, the United Kingdom with its
        /// islands, and Switzerland: Google's consent policy covers these.</summary>
        static readonly HashSet<string> asking = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU", "MT", "NL",
            "PL", "PT", "RO", "SK", "SI", "ES", "SE", "IS", "LI", "NO", "GB", "UK", "CH",
            "AX", "GF", "GP", "MF", "MQ", "RE", "YT", "GG", "GI", "IM", "JE",
        };

        /// <summary>Clocks outside "Europe/" that such a phone can have.</summary>
        static readonly HashSet<string> askingZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Atlantic/Azores", "Atlantic/Canary", "Atlantic/Madeira", "Atlantic/Faroe", "Atlantic/Faeroe", "Atlantic/Reykjavik", "Arctic/Longyearbyen",
            "Africa/Ceuta", "Asia/Nicosia", "Asia/Famagusta", "Indian/Reunion", "Indian/Mayotte",
            "America/Cayenne", "America/Guadeloupe", "America/Marigot", "America/Martinique",
            "GB", "GB-Eire", "Eire", "Iceland", "Poland", "Portugal", "CET", "MET", "EET", "WET",
        };

        public static bool Asks(string country) => !string.IsNullOrEmpty(country) && asking.Contains(country);

        /// <summary>
        /// A guess for the time before the form's service has answered, on the careful side: the phone network's country
        /// and the SIM card's, then the clock. A phone that tells nothing counts as one whose player must be asked.
        /// </summary>
        public static bool MayNeedConsent(RegionHints at)
        {
            if (Asks(at.network) || Asks(at.sim)) return true;
            if (!string.IsNullOrEmpty(at.network)) return false;   // the network knows where it stands
            string zone = at.timeZone ?? "";
            if (zone.StartsWith("Europe/", StringComparison.OrdinalIgnoreCase) || askingZones.Contains(zone)) return true;
            int slash = zone.IndexOf('/');
            return slash <= 0 || zone.StartsWith("Etc/", StringComparison.OrdinalIgnoreCase);   // "UTC", "GMT", nothing: no place
        }

        /// <summary>Statistics and crash reports: the player's last word, else the form's, else the law of the place.</summary>
        public static bool Statistics(OwnChoice own, ConsentAnswer form, bool mustAsk) =>
            own != OwnChoice.None ? own == OwnChoice.On : ByForm(form, mustAsk);

        /// <summary>Ads picked for this player: where there is a form it alone decides; elsewhere the switch in Settings.</summary>
        public static bool PersonalAds(OwnChoice own, ConsentAnswer form, bool mustAsk) =>
            ByForm(form, mustAsk) && (form == ConsentAnswer.Granted || own != OwnChoice.Off);

        static bool ByForm(ConsentAnswer form, bool mustAsk) => form switch
        {
            ConsentAnswer.Granted => true,
            ConsentAnswer.Denied => false,
            ConsentAnswer.DoesNotApply => true,
            _ => !mustAsk,
        };

        /// <summary>
        /// All four purposes as a plain yes or no, for the libraries that ask. The advertising id is only read, and the
        /// player's data only sent to ad networks, when ads may be picked for the player.
        /// </summary>
        public static ConsentValues Effective(OwnChoice statistics, OwnChoice personalAds, ConsentValues form, bool mustAsk)
        {
            bool personal = PersonalAds(personalAds, form.personalAds, mustAsk);
            ConsentAnswer Say(bool yes) => yes ? ConsentAnswer.Granted : ConsentAnswer.Denied;
            // the form may allow one of the two without the other
            ConsentAnswer Ad(ConsentAnswer answer) => answer is ConsentAnswer.Granted or ConsentAnswer.Denied ? answer : Say(personal);
            return new ConsentValues(Ad(form.adStorage), Ad(form.adUserData), Say(personal), Say(Statistics(statistics, form.statistics, mustAsk)));
        }
    }
}
