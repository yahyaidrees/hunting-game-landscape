using System;
using System.Globalization;
using Game.Ads;
using Game.Core.Audio;
using Game.Economy;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The workshop on the farm (M4): the bench along the top (what is on it, its progress and time left, Finish now
    /// for gems, Collect when done) and the recipes under it, each with Make. One thing on the bench at a time.
    /// </summary>
    public sealed class WorkshopPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;
        [SerializeField] Image benchIcon;
        [SerializeField] TMP_Text benchText;
        [SerializeField] GameObject benchProgress;
        [SerializeField] RectTransform benchFill;
        [SerializeField] TMP_Text benchTime;
        [SerializeField] Button finishButton;
        [SerializeField] TMP_Text finishLabel;
        [Tooltip("Time off the craft, for an ad (M5).")]
        [SerializeField] AdOfferButton cutOffer;
        [SerializeField] Button collectButton;
        [SerializeField] TMP_Text collectLabel;
        [SerializeField] WorkshopRow[] rows = Array.Empty<WorkshopRow>();
        [Tooltip("A picture per recipe id, in the same order as recipeIcons.")]
        [SerializeField] string[] recipeIds = Array.Empty<string>();
        [SerializeField] Sprite[] recipeIcons = Array.Empty<Sprite>();
        [SerializeField] Sprite benchEmpty;
        [SerializeField] FarmToast toast;
        [SerializeField] SoundCue craftCue;

        float nextRefresh;

        public bool IsOpen => panel && panel.IsOpen;
        /// <summary>Something was collected from the bench (the farm shows where the cage trap went).</summary>
        public event Action<Recipe> Collected;

        void Awake()
        {
            finishButton.onClick.AddListener(FinishNow);
            collectButton.onClick.AddListener(Collect);
            foreach (var r in rows) r.Make += Make;
            cutOffer.ShownChanged += MakeRoom;
            cutOffer.Bind(AdPlacement.CutTimer, () => Workshop.Crafting && Ads.Ads.WorthCutting(Workshop.SecondsLeft),
                          () => UiStrings.CutTimer(Workshop.SecondsLeft, Ads.Ads.CutSeconds), CutTimer, toast.Show);
        }

        public void Open()
        {
            panel.Open();
            title.text = UiStrings.WorkshopTitle.Text;
            collectLabel.text = UiStrings.WorkshopCollect.Text;
            var recipes = Workshop.Recipes;
            for (int i = 0; i < rows.Length; i++)
            {
                bool has = i < recipes.Length;
                rows[i].gameObject.SetActive(has);
                if (has) rows[i].Bind(recipes[i], Icon(recipes[i].id));
            }
            Refresh();
        }

        public void Close() => panel.Close();

        Sprite Icon(string id)
        {
            int i = Array.IndexOf(recipeIds, id);
            return i >= 0 && i < recipeIcons.Length ? recipeIcons[i] : null;
        }

        void Update()
        {
            if (!IsOpen || Time.unscaledTime < nextRefresh) return;
            Refresh();
        }

        void Refresh()
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            bool crafting = Workshop.Crafting, ready = Workshop.Ready;
            Workshop.TryRecipe(Workshop.CraftingId, out var onBench);
            benchIcon.sprite = crafting ? Icon(onBench.id) ?? benchEmpty : benchEmpty;
            benchText.text = !crafting ? UiStrings.WorkshopBody.Text
                           : ready ? UiStrings.WorkshopReady.Format(onBench.title)
                           : UiStrings.WorkshopOnBench.Format(onBench.title);
            benchProgress.SetActive(crafting && !ready);
            if (crafting && !ready)
            {
                benchFill.anchorMax = new Vector2(Mathf.Max(0.04f, Workshop.Progress), 1f);
                benchTime.text = UiStrings.Duration(Workshop.SecondsLeft);
                finishLabel.text = $"{UiStrings.WorkshopFinishNow.Text}  {Workshop.FinishNowGems.ToString("N0", CultureInfo.CurrentCulture)}";
            }
            finishButton.gameObject.SetActive(crafting && !ready);
            collectButton.gameObject.SetActive(ready);
            cutOffer.Look();
            foreach (var r in rows) if (r.gameObject.activeSelf) r.Refresh();
        }

        void Make(WorkshopRow row)
        {
            if (Workshop.TryCraft(row.Id))
            {
                if (craftCue) AudioService.Play(craftCue, Vector3.zero);
            }
            else if (row.ShortOf(out var c)) toast.Show(UiStrings.FarmNotEnough.Format(UiStrings.Currency(c).Text));
            Refresh();
        }

        void FinishNow()
        {
            if (!Workshop.TryFinishNow()) toast.Show(UiStrings.FarmNotEnoughGems.Text);
            Refresh();
        }

        // an ad was watched for it
        void CutTimer()
        {
            if (Workshop.CutTimer(Ads.Ads.CutSeconds) && !Workshop.Ready)
                toast.Show(UiStrings.AdTimerCut.Format(UiStrings.Duration(Ads.Ads.CutSeconds)));
            Refresh();
        }

        // what the bench says stands to the left of the offer
        void MakeRoom()
        {
            bool offer = cutOffer.Shown;
            Wide(benchText.rectTransform, offer ? 500f : 900f);
            Wide((RectTransform)benchFill.parent, offer ? 300f : 640f);
            Wide(benchTime.rectTransform, offer ? 180f : 240f);
            benchTime.rectTransform.anchoredPosition = new Vector2(offer ? 316f : 660f, benchTime.rectTransform.anchoredPosition.y);
        }

        static void Wide(RectTransform r, float width) => r.sizeDelta = new Vector2(width, r.sizeDelta.y);

        void Collect()
        {
            var r = Workshop.Collect();
            Refresh();
            if (string.IsNullOrEmpty(r.id)) return;
            if (craftCue) AudioService.Play(craftCue, Vector3.zero);
            toast.Show(r.id == WorkshopConfig.Scope6x ? UiStrings.WorkshopScopeFitted.Text
                     : r.id == WorkshopConfig.CageTrap ? UiStrings.WorkshopTrapMade.Text
                     : UiStrings.WorkshopCollected.Format(r.gives > 1 ? $"{r.title} ×{r.gives}" : r.title));
            Collected?.Invoke(r);
        }
    }
}
