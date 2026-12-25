using Game.Cloud;
using Game.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// Settings, the Account page (Phase 2 plan, M6): whether the farm is saved in the player's Google Play Games account
    /// too, who is signed in there and when it was saved last, with the one button that fits (connect, save now, move this
    /// farm to the account that is signed in, update the game), and the way out. The page is there only where the game can
    /// save to the cloud (<see cref="CloudSave.Present"/>).
    /// </summary>
    public sealed class AccountPage : MonoBehaviour
    {
        [SerializeField] TMP_Text intro;
        [SerializeField] TMP_Text title, note, label;
        [SerializeField] Button button;
        [Tooltip("The way out, while the farm is saved there.")]
        [SerializeField] GameObject off;
        [SerializeField] TMP_Text offTitle, offNote, offLabel;
        [SerializeField] Button offButton;

        const string StorePage = "https://play.google.com/store/apps/details?id=";

        bool sure;   // a farm moves to another account with the second tap
        float nextLook;

        void Awake()
        {
            button.onClick.AddListener(Tap);
            offButton.onClick.AddListener(CloudSave.TurnOff);
        }

        void OnEnable()
        {
            CloudSave.Changed += Show;
            sure = false;
            Show();
        }

        void OnDisable() => CloudSave.Changed -= Show;

        void Update()
        {
            if (Time.unscaledTime >= nextLook) Show();   // "3 min ago"
        }

        void Tap()
        {
            switch (CloudSave.State)
            {
                case CloudState.Off: CloudSave.Connect(); break;
                case CloudState.On: CloudSave.StoreNow(); break;
                case CloudState.NewerGame: Application.OpenURL(StorePage + Application.identifier); break;
                case CloudState.OtherAccount:
                    if (sure) CloudSave.MoveHere();
                    sure = !sure;
                    break;
            }
            Show();
        }

        void Show()
        {
            nextLook = Time.unscaledTime + 1f;
            var state = CloudSave.State;
            if (state != CloudState.OtherAccount) sure = false;
            intro.text = UiStrings.CloudIntro.Text;
            title.text = UiStrings.CloudTitle.Text;
            note.text = Note(state);
            label.text = (state switch
            {
                CloudState.On => UiStrings.CloudSaveNow,
                CloudState.OtherAccount => sure ? UiStrings.CloudMoveSure : UiStrings.CloudMove,
                CloudState.NewerGame => UiStrings.CloudUpdate,
                _ => UiStrings.CloudConnect,
            }).Text;
            button.interactable = state != CloudState.Connecting && !CloudSave.Busy;
            off.SetActive(state != CloudState.Off && state != CloudState.Connecting);
            offTitle.text = UiStrings.CloudOffTitle.Text;
            offNote.text = UiStrings.CloudOffNote.Text;
            offLabel.text = UiStrings.CloudTurnOff.Text;
        }

        string Note(CloudState state)
        {
            string player = CloudSave.Player;
            switch (state)
            {
                case CloudState.Off: return (CloudSave.Problem != "" ? UiStrings.CloudFailed : UiStrings.CloudOff).Text;
                case CloudState.Connecting: return UiStrings.CloudMoment.Text;
                case CloudState.NewerGame: return UiStrings.CloudNewer.Text;
                case CloudState.OtherAccount:
                    return (sure ? UiStrings.CloudOtherSure : UiStrings.CloudOther).Format(player != "" ? player : UiStrings.CloudTitle.Text);
            }
            string who = player != "" ? UiStrings.CloudAs.Format(player) : UiStrings.CloudAsNobody.Text;
            return who + "\n" + (CloudSave.Busy ? UiStrings.CloudMoment.Text : CloudSave.Problem != "" || CloudSave.Waiting ? UiStrings.CloudWaiting.Text : Saved());
        }

        static string Saved()
        {
            if (CloudSave.StoredUtc <= 0) return UiStrings.CloudSaved.Text;   // it was there already, all of it
            long ago = SaveGame.Now - CloudSave.StoredUtc;
            return ago < 60 ? UiStrings.CloudSavedNow.Text : UiStrings.CloudSavedAgo.Format(UiStrings.LongDuration(ago / 60 * 60));
        }
    }
}
