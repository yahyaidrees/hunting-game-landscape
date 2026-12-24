using System;
using UnityEngine;

namespace Game.Core.Consent
{
    /// <summary>The Privacy page's values, as one data asset under Resources.</summary>
    [CreateAssetMenu(menuName = "Game/Privacy Config", fileName = "PrivacyConfig")]
    public sealed class PrivacyConfig : ScriptableObject
    {
        public const string ResourceName = "PrivacyConfig";

        [Tooltip("privacy_policy_url: the public web address of the privacy policy (https). The same one as in Play Console. While it is empty, Settings shows no link.")]
        public string policyUrl = "";

        /// <summary>A whole https address. Nothing else is ever opened from the game.</summary>
        public static bool IsWebAddress(string url) =>
            !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Contains(".");
    }
}
