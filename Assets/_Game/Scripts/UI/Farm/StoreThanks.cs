using System;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The thank-you after a purchase with money: its picture and what it gave, a line each. A panel of its own, so it
    /// also opens for a payment that came through while the store was closed.
    /// </summary>
    public sealed class StoreThanks : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title, body;
        [SerializeField] Image picture;
        [SerializeField] GameObject[] rows = Array.Empty<GameObject>();
        [SerializeField] Image[] icons = Array.Empty<Image>();
        [SerializeField] TMP_Text[] lines = Array.Empty<TMP_Text>();
        [SerializeField] Button ok;
        [SerializeField] TMP_Text okLabel;

        public bool IsOpen => panel && panel.IsOpen;

        void Awake() => ok.onClick.AddListener(() => panel.Close());

        public void Open(string heading, string text, Sprite big, string[] what, Sprite[] whatIcons)
        {
            title.text = heading;
            body.text = text;
            okLabel.text = UiStrings.StoreThanksOk.Text;
            picture.sprite = big;
            picture.enabled = big;
            for (int i = 0; i < rows.Length; i++)
            {
                bool has = i < what.Length;
                rows[i].SetActive(has);
                if (!has) continue;
                lines[i].text = what[i];
                icons[i].sprite = whatIcons[i];
                icons[i].enabled = whatIcons[i];
            }
            panel.Open();
        }
    }
}
