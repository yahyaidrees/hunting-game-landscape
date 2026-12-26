using Game.Player;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Small developer readout (frame rate, surface, speed, noise): in the editor and development builds only, and
    /// there only when it is switched on (menu Game/UI/Hunt Readout For Developers; a performance build always shows it).</summary>
    public sealed class DevOverlay : MonoBehaviour
    {
        public const string ShowKey = "dev.hunt_readout";

        [SerializeField] TMP_Text text;
        [SerializeField] float refreshSeconds = 0.25f;

        FirstPersonController controller;
        PlayerNoise noise;
        Game.Animals.AnimalBrain animal;
        float timer, frames;

        void Awake()
        {
#if GAME_PERFLAB
            bool show = true;
#elif UNITY_EDITOR || DEVELOPMENT_BUILD
            bool show = PlayerPrefs.GetInt(ShowKey, 0) == 1;
#else
            bool show = false;
#endif
            gameObject.SetActive(show);
        }

        void Update()
        {
            frames++;
            timer += Time.unscaledDeltaTime;
            if (timer < refreshSeconds) return;
            if (!controller) controller = FindFirstObjectByType<FirstPersonController>();
            if (!noise) noise = FindFirstObjectByType<PlayerNoise>();

            float fps = frames / timer;
            frames = 0;
            timer = 0;
            string surface = controller && controller.CurrentSurface ? controller.CurrentSurface.displayName : "-";
            string speed = controller ? (controller.SpeedFraction * 100f).ToString("0") + "%" : "-";
            string posture = controller && controller.IsCrouched ? "crouched" : "standing";
            string level = noise ? noise.Level.ToString("0.00") + " (" + noise.HearingRadius.ToString("0") + " m)" : "-";
            if (!animal) animal = FindFirstObjectByType<Game.Animals.AnimalBrain>();
            string wolf = animal && animal.isActiveAndEnabled
                ? $"\nwolf: {animal.State}, {animal.Senses.DistanceToHunter:0} m, suspicion {animal.Senses.Suspicion:0.00}" +
                  $"\n  hears {animal.Senses.Hearing:0.0} smells {animal.Senses.Smell:0.0} sees {animal.Senses.Sight:0.0}"
                : "\nwolf: gone";
            text.text = $"{fps:0} fps\nground: {surface}\nspeed: {speed} {posture}\nnoise: {level}{wolf}";
        }
    }
}
