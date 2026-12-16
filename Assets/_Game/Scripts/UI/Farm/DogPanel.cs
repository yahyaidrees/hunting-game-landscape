using System;
using System.Globalization;
using Game.Economy;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The hunting dog's panel on the farm (M4; decision 3). The day it comes: who it is, a name to keep or type
    /// (a suggestion, "Another name"), and "Welcome Sheru". Afterwards a tap on the dog opens what it does on hunts,
    /// the signs it has found, and Rename.
    /// </summary>
    public sealed class DogPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] TMP_Text body;
        [SerializeField] TMP_Text signs;
        [SerializeField] TMP_InputField nameField;
        [SerializeField] TMP_Text namePlaceholder;
        [SerializeField] Button anotherButton;
        [SerializeField] TMP_Text anotherLabel;
        [SerializeField] Button mainButton;
        [SerializeField] TMP_Text mainLabel;
        [SerializeField] Button renameButton;
        [SerializeField] TMP_Text renameLabel;

        enum Mode { Arrival, Info, Rename }
        Mode mode;

        /// <summary>The dog was named and came (the farm brings it in).</summary>
        public event Action Adopted;

        public bool IsOpen => panel && panel.IsOpen;

        void Awake()
        {
            mainButton.onClick.AddListener(Main);
            anotherButton.onClick.AddListener(Another);
            renameButton.onClick.AddListener(() => Show(Mode.Rename));
            nameField.characterLimit = DogRules.MaxNameLength;
            nameField.onValueChanged.AddListener(_ => Labels());
            nameField.onSubmit.AddListener(_ => Main());
        }

        /// <summary>The day the dog comes: meet it and name it.</summary>
        public void OpenArrival()
        {
            nameField.text = DogRules.Suggest("", UnityEngine.Random.value);
            panel.Open();
            Show(Mode.Arrival);
        }

        /// <summary>A tap on the dog: what it does, and Rename.</summary>
        public void OpenInfo()
        {
            panel.Open();
            Show(Mode.Info);
        }

        public void Close() => panel.Close();

        void Show(Mode m)
        {
            mode = m;
            bool naming = m != Mode.Info;
            nameField.gameObject.SetActive(naming);
            anotherButton.gameObject.SetActive(naming);
            renameButton.gameObject.SetActive(m == Mode.Info);
            signs.gameObject.SetActive(m != Mode.Arrival);
            namePlaceholder.text = UiStrings.DogNameHint.Text;
            anotherLabel.text = UiStrings.DogAnotherName.Text;
            renameLabel.text = UiStrings.DogRename.Text;
            if (m == Mode.Arrival)
            {
                title.text = UiStrings.DogArrivalTitle.Text;
                body.text = UiStrings.DogArrivalBody.Text;
            }
            else
            {
                title.text = Dog.Name;
                body.text = UiStrings.DogInfo.Format(Dog.Name);
                signs.text = UiStrings.DogSignsFound.Format(Dog.SignsFound.ToString("N0", CultureInfo.CurrentCulture));
                if (m == Mode.Rename) nameField.text = Dog.Name;
            }
            Labels();
        }

        // the main button names the dog as it would be kept
        void Labels()
        {
            mainLabel.text = mode switch
            {
                Mode.Arrival => UiStrings.DogWelcome.Format(DogRules.CleanName(nameField.text)),
                Mode.Rename => UiStrings.DogSave.Text,
                _ => UiStrings.DogClose.Text,
            };
        }

        void Another() => nameField.text = DogRules.Suggest(DogRules.CleanName(nameField.text), UnityEngine.Random.value);

        void Main()
        {
            switch (mode)
            {
                case Mode.Arrival:
                    if (!Dog.Adopt(nameField.text)) { panel.Close(); return; }
                    panel.Close();
                    Adopted?.Invoke();
                    break;
                case Mode.Rename:
                    Dog.Rename(nameField.text);
                    Show(Mode.Info);
                    break;
                default:
                    panel.Close();
                    break;
            }
        }
    }
}
