using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>One button of a SettingChoiceRow.</summary>
    [RequireComponent(typeof(Button), typeof(Image))]
    public sealed class SettingChoiceOption : MonoBehaviour
    {
        [SerializeField] int value;
        [SerializeField] TMP_Text label;
        public TMP_Text Label => label;
        public int Value => value;
        public Button Button => GetComponent<Button>();
        public Image Background => GetComponent<Image>();
    }
}
