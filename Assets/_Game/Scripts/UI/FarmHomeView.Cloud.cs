using Game.Cloud;
using Game.Core.Consent;
using Game.Core.Flow;
using Game.Economy;
using Game.Farm;
using Game.Save;
using Game.Store;
using Game.UI.Farm;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// The farm's part in the cloud save (Phase 2 plan, M6). It says when another phone's progress may take this farm's
    /// place (nothing is open, nothing is being paid for), and loads itself again when that has happened. It asks players
    /// who are not connected, and tells the others once that their farm is saved in their account too.
    /// </summary>
    public sealed partial class FarmHomeView
    {
        /// <summary>The shop waits at most so long for the cloud's first word, and the picture for the farm to settle (s).</summary>
        const float ShopWaits = 10f, PictureAfter = 1.5f;

        bool shopBegun, pictureTaken, connecting;

        void CloudOn()
        {
            CloudSave.Joined += OnJoined;
            CloudSave.Changed += OnCloudChanged;
            CloudSave.MayReplace = MayBeReplaced;
            // these two stay when the farm is left: the app can go to the background in the middle of a hunt
            CloudSave.CountOn = CountOn;
            CloudSave.Describe = Describe;
        }

        void CloudOff()
        {
            CloudSave.Joined -= OnJoined;
            CloudSave.Changed -= OnCloudChanged;
            if (CloudSave.MayReplace == (System.Func<bool>)MayBeReplaced) CloudSave.MayReplace = null;
        }

        void CloudOpened()
        {
            CloudSave.Cover = FarmPicture.Last;
            CloudSave.FarmOpened();
        }

        void CloudTick()
        {
            if (SceneFlow.Loading) return;
            CloudSave.Tick();
            if (CloudSave.ToTell)
            {
                CloudSave.Told();
                news.Enqueue(() => UiStrings.CloudTold.Text);
            }
            if (pictureTaken || CloudSave.State != CloudState.On || Time.timeSinceLevelLoad < PictureAfter || SceneFlow.Loading || !farmCamera) return;
            pictureTaken = true;
            FarmPicture.Take(farmCamera.GetComponent<Camera>(), file => CloudSave.Cover = file);
        }

        /// <summary>The shop asks Google what was bought once the cloud has said what the farm already holds, so that a new
        /// phone does not get it twice. It does not wait long, and not at all for a player who opens the store.</summary>
        void BeginShop(bool now = false)
        {
            if (shopBegun || (!now && !CloudSave.Settled && Time.timeSinceLevelLoad < ShopWaits)) return;
            shopBegun = true;
            Shop.Begin();
        }

        // ---------- another phone's progress ----------

        bool MayBeReplaced() => Time.timeSinceLevelLoad >= 0.5f && !SceneFlow.Loading && !Ads.Ads.Showing && !Privacy.Asking && Shop.Buying == null
                                && (!AnyPanelOpen || (settings && settings.OnAccount));

        void OnJoined(bool restored)
        {
            TellJoined(restored);
            SceneFlow.ToFarm();
        }

        /// <summary>To be told on the farm, once it has loaded with what the cloud had. <paramref name="restored"/>: this
        /// phone had no farm of its own.</summary>
        public static void TellJoined(bool restored) => news.Enqueue(() => (restored ? UiStrings.CloudRestored : UiStrings.CloudJoined).Text);

        static void CountOn(FarmData farm)
        {
            if (Game.Farm.Farm.Catalog) FarmRules.Advance(farm, Game.Farm.Farm.Catalog, Game.Farm.Farm.Tuning, Game.Farm.Farm.Now);
        }

        static string Describe(SaveData save) => UiStrings.CloudPage.Format(Game.Farm.Farm.FarmLevel, Progression.HunterLevel);

        // ---------- the question ----------

        void AskCloud()
        {
            if (!ask || asked || !Calm || !CloudSave.ShouldAsk) return;
            CloudSave.Asked();
            Ask(cloudIcon, UiStrings.CloudAskTitle, UiStrings.CloudAskBody, UiStrings.CloudAskYes, UiStrings.CloudAskNo, AnswerCloud);
        }

        void AnswerCloud(bool yes)
        {
            if (!yes) { toast.Show(UiStrings.CloudLaterToast.Text); return; }
            connecting = true;   // the answer comes when the service's window has closed
            CloudSave.Connect();
        }

        void OnCloudChanged()
        {
            if (!connecting || CloudSave.State == CloudState.Connecting) return;
            connecting = false;
            toast.Show((CloudSave.State switch
            {
                CloudState.On => UiStrings.CloudOnToast,
                CloudState.OtherAccount => UiStrings.CloudOtherToast,
                CloudState.NewerGame => UiStrings.CloudNewer,
                _ => CloudSave.Problem != "" ? UiStrings.CloudFailedToast : UiStrings.CloudLaterToast,
            }).Text);
        }
    }
}
