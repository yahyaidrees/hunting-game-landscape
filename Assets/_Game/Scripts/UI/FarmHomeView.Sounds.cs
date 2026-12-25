using Game.Core.Audio;
using Game.Farm;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// The farm's own sounds (M2's last): coins into the pouch when the income is collected, a hammer when an upgrade
    /// begins, the farm's bell when one is done, and a howl from beyond the fences while predators raid the farm.
    /// </summary>
    public sealed partial class FarmHomeView
    {
        [Header("The farm's own sounds")]
        [SerializeField] SoundCue collectCue;
        [SerializeField] SoundCue buildCue, builtCue, raidCue;

        /// <summary>A visit's first sounds wait until the picture is there (s after the scene loaded).</summary>
        const float BellFrom = 1f, HowlFrom = 2f;
        /// <summary>The howl comes from this far in front of the view, a little to the right (m, degrees).</summary>
        const float HowlDistance = 110f, HowlSide = 25f;

        bool howled;
        float bellFree;

        static float Until(float secondsAfterLoad) => Mathf.Max(0f, secondsAfterLoad - Time.timeSinceLevelLoad);

        static void Sound(SoundCue cue, float delay = 0f)
        {
            if (cue) AudioService.Play(cue, Vector3.zero, delay);   // flat: the same from anywhere
        }

        void OnUpgradeStarted(BuildingDefinition def) => Sound(buildCue);

        /// <summary>One ring, also when several buildings were done while the player was away.</summary>
        void RingBell()
        {
            if (Time.unscaledTime < bellFree) return;
            bellFree = Time.unscaledTime + 2f;
            Sound(builtCue, Until(BellFrom));
        }

        /// <summary>Heard once in a visit with a raid on, and when one begins while the farm is open.</summary>
        void HearRaid(bool raid)
        {
            if (!raid) { howled = false; return; }
            if (howled || !raidCue) return;
            howled = true;
            var view = farmCamera ? farmCamera.transform : Camera.main.transform;
            var ahead = Quaternion.Euler(0f, HowlSide, 0f) * Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            AudioService.Play(raidCue, view.position + ahead * HowlDistance, Until(HowlFrom));
        }
    }
}
