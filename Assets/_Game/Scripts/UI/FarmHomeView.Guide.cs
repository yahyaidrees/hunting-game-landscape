using Game.Core.Analytics;
using Game.Core.Flow;
using Game.Economy;
using Game.Farm;
using Game.Save;
using Game.UI.Farm;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// The ranger on a new player's first visit to the farm (plan: first-session script; Gate C, day 0): they point at the
    /// goat pen, whose first upgrade costs nothing, and once it is under way they tell of the dog that comes tomorrow. The
    /// arrow at the pen stays until the first upgrade was started, on any building. The farm's questions wait for them.
    /// </summary>
    public sealed partial class FarmHomeView
    {
        [Header("The ranger's words on the first visit")]
        [SerializeField] FarmGuide guide;

        const string GoatPen = "goat_pen";
        // said once, kept with the hunts' tips
        const string UpgradeTip = "farm_upgrade", DogTip = "farm_dog";
        /// <summary>How long no question is asked after the ranger's words, and after those that ask for something (s).</summary>
        const float AfterWords = 1.5f, TimeToAct = 6f;

        BuildingMarker penTag;
        bool upgradeSaidEarlier;
        FarmGuide.Words saying;
        float quietUntil;

        /// <summary>The ranger speaks, or has only just finished.</summary>
        bool Guiding => guide && (guide.Speaking || Time.unscaledTime < quietUntil);

        void GuideOpened()
        {
            upgradeSaidEarlier = SaveGame.Data.story.TipDone(UpgradeTip);
            penTag = markers.Find(m => m.Building.Definition.id == GoatPen);
        }

        /// <summary>The farm's first upgrade, a free one, has not been started yet.</summary>
        bool FirstUpgradeOpen => penTag && Game.Farm.Farm.Data.upgradesStarted == 0 && Game.Farm.Farm.NextIsFree
                                 && Game.Farm.Farm.Block(penTag.Building.Definition) == UpgradeBlock.None;

        static bool DogTomorrow => !Dog.Arrived && SaveGame.Data.dog.firstDay == Daily.Today;

        void Guide()
        {
            if (!guide) return;
            guide.Covered = AnyPanelOpen || SceneFlow.Loading || Ads.Ads.Showing;
            bool upgrade = FirstUpgradeOpen;
            if (penTag) penTag.Pinned = upgrade;
            guide.Target = upgrade && Time.timeSinceLevelLoad >= SettleSeconds ? (RectTransform)penTag.transform : null;
            if (saying == FarmGuide.Words.Upgrade && !upgrade) { guide.Quiet(); quietUntil = 0f; saying = FarmGuide.Words.None; }   // they have done it
            if (guide.Speaking)
            {
                quietUntil = Time.unscaledTime + (saying == FarmGuide.Words.Upgrade ? TimeToAct : AfterWords);
                return;
            }
            if (!Settled) return;
            var story = SaveGame.Data.story;
            var words = FarmGuide.Next(upgrade, story.TipDone(UpgradeTip), upgradeSaidEarlier, DogTomorrow, story.TipDone(DogTip));
            if (words == FarmGuide.Words.None) return;
            saying = words;
            bool pen = words == FarmGuide.Words.Upgrade;
            guide.Say(UiStrings.GuideRanger.Text, (pen ? UiStrings.GuideUpgrade : UiStrings.GuideDog).Text);
            if (pen && farmCamera) farmCamera.FocusOn(penTag.Building.FocusPoint);
            story.MarkTipDone(pen ? UpgradeTip : DogTip);
            SaveGame.MarkDirty();
            AnalyticsEvents.Log("farm_guide", ("words", pen ? "upgrade" : "dog"));
        }
    }
}
