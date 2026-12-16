using Game.Hunt;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Left-edge dog button, under Hunter Sense (M4; decision 3): shown while the dog is on the hunt, labelled with its
    /// name. A tap sends it to the nearest sign; a dark fill drains while it cools down, and the button dims in the
    /// stalk, when the dog keeps quiet (a tap then says why).
    /// </summary>
    public sealed class DogButtonView : MonoBehaviour
    {
        [SerializeField] GameObject visual;
        [SerializeField] Button button;
        [Tooltip("Filled image over the button (Filled, Vertical, from the top).")]
        [SerializeField] Image cooldownFill;
        [SerializeField] Text label;
        [SerializeField] CanvasGroup group;

        void Awake() => button.onClick.AddListener(OnClick);

        static void OnClick()
        {
            var dog = HuntDog.Active;
            if (dog) dog.Seek();
        }

        void Update()
        {
            var dog = HuntDog.Active;
            bool show = dog && dog.Present;
            if (visual.activeSelf != show) visual.SetActive(show);
            if (!show) return;
            float f = dog.Busy ? 1f : dog.CooldownFraction;
            cooldownFill.fillAmount = f;
            if (group) group.alpha = dog.Quiet ? 0.45f : 1f;
            if (label) label.text = dog.Busy || f <= 0f ? dog.Name : Mathf.CeilToInt(dog.CooldownRemaining).ToString();
        }
    }
}
