using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// A region's background sound bed (birds, insects, wind), looping for as long as the scene runs. Switched off
    /// and on again (the night intro has its own), it picks up again.
    /// </summary>
    public sealed class AmbienceLoop : MonoBehaviour
    {
        [SerializeField] SoundCue cue;
        AudioSource playing;
        bool started;

        void Start() { started = true; Play(); }

        void OnEnable() { if (started) Play(); }

        void Play() { if (!playing) playing = AudioService.PlayAttached(cue, transform); }

        void OnDisable()
        {
            AudioService.Stop(playing);
            playing = null;
        }
    }
}
