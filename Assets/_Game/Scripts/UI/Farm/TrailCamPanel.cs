using System.Collections.Generic;
using Game.Ads;
using Game.Core.Analytics;
using Game.Economy;
using Game.Save;
using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The trail camera on the farm (M4): where it is out and when its photos come; then the night's photos, each
    /// with its time stamp and who came by, and Collect for their coins and XP; and the album of every photo kept.
    /// Everything it pays goes through <see cref="TrailCam"/>.
    /// </summary>
    public sealed class TrailCamPanel : MonoBehaviour
    {
        [SerializeField] KitPanel panel;
        [SerializeField] TMP_Text title;

        [Header("The camera")]
        [SerializeField] GameObject rollView;
        [SerializeField] TMP_Text status;
        [Tooltip("Shown while there are no photos to show: the camera, big.")]
        [SerializeField] GameObject waitingArt;
        [SerializeField] PhotoSlot[] rollSlots;
        [SerializeField] Button collectButton;
        [SerializeField] TMP_Text collectLabel;
        [Tooltip("In Collect's place while the photos are to come: see them now, for an ad (M5).")]
        [SerializeField] AdOfferButton nowOffer;
        [SerializeField] Button albumButton;
        [SerializeField] TMP_Text albumLabel;

        [Header("The album")]
        [SerializeField] GameObject albumView;
        [SerializeField] PhotoSlot[] albumSlots;
        [SerializeField] TMP_Text albumEmpty;
        [SerializeField] Button prevButton, nextButton, backButton;
        [SerializeField] TMP_Text pageText, backLabel;

        [Tooltip("What collecting paid, on the panel itself (the farm's toast is behind it).")]
        [SerializeField] FarmToast toast;

        [System.Serializable]
        public sealed class PhotoSlot
        {
            public GameObject root;
            public RawImage photo;
            public TMP_Text stamp, caption;
        }

        public bool IsOpen => panel && panel.IsOpen;

        readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        bool album;
        int page;
        float nextTick;

        void Awake()
        {
            collectButton.onClick.AddListener(Collect);
            albumButton.onClick.AddListener(() => ShowAlbum(0));
            backButton.onClick.AddListener(() => { album = false; Show(); });
            prevButton.onClick.AddListener(() => ShowAlbum(page - 1));
            nextButton.onClick.AddListener(() => ShowAlbum(page + 1));
            nowOffer.Bind(AdPlacement.PhotosNow, () => TrailCam.Placed && Ads.Ads.WorthCutting(TrailCam.SecondsLeft),
                          () => UiStrings.AdPhotosNow.Text, () => TrailCam.RevealNow(), toast.Show);
        }

        void OnEnable() => TrailCam.Changed += Show;

        void OnDisable()
        {
            TrailCam.Changed -= Show;
            Unload();
        }

        public void Open()
        {
            album = false;
            panel.Open();
            Show();
            AnalyticsEvents.Log("trailcam_open", ("placed", TrailCam.Placed), ("ready", TrailCam.Ready), ("album", TrailCam.Album.Count));
        }

        public void Close() => panel.Close();

        void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            if (!album) Show();   // the time left, and the photos the moment they are ready
        }

        void Show()
        {
            if (!gameObject.activeInHierarchy) return;
            title.text = UiStrings.CamTitle.Text;
            rollView.SetActive(!album);
            albumView.SetActive(album);
            if (album) { ShowAlbum(page); return; }

            bool ready = TrailCam.Ready;
            status.text = ready ? UiStrings.CamReady.Format(TrailCam.Place)
                        : TrailCam.Placed ? UiStrings.CamWaiting.Format(TrailCam.Place, UiStrings.Duration(TrailCam.SecondsLeft))
                        : UiStrings.CamNone.Text;
            waitingArt.SetActive(!ready);
            var roll = TrailCam.Roll;
            for (int i = 0; i < rollSlots.Length; i++) Fill(rollSlots[i], ready && i < roll.Count ? roll[i] : null);
            collectButton.gameObject.SetActive(ready);
            nowOffer.Look();
            var (coins, xp) = TrailCam.RollReward;
            collectLabel.text = UiStrings.CamCollect.Format(coins, xp);
            albumLabel.text = UiStrings.CamAlbum.Text;
            albumButton.interactable = TrailCam.Album.Count > 0;
        }

        void ShowAlbum(int p)
        {
            album = true;
            rollView.SetActive(false);
            albumView.SetActive(true);
            var photos = TrailCam.Album;
            int per = Mathf.Max(1, albumSlots.Length);
            int pages = Mathf.Max(1, (photos.Count + per - 1) / per);
            page = Mathf.Clamp(p, 0, pages - 1);
            for (int i = 0; i < albumSlots.Length; i++)
            {
                int k = page * per + i;
                Fill(albumSlots[i], k < photos.Count ? photos[k] : null);
            }
            albumEmpty.gameObject.SetActive(photos.Count == 0);
            albumEmpty.text = UiStrings.CamAlbumEmpty.Text;
            pageText.text = UiStrings.CamAlbumPage.Format(page + 1, pages);
            pageText.gameObject.SetActive(pages > 1);
            prevButton.gameObject.SetActive(pages > 1);
            nextButton.gameObject.SetActive(pages > 1);
            prevButton.interactable = page > 0;
            nextButton.interactable = page < pages - 1;
            backLabel.text = UiStrings.CamBack.Text;
        }

        void Fill(PhotoSlot slot, TrailPhoto p)
        {
            var tex = p != null ? Load(p.file) : null;
            slot.root.SetActive(p != null);
            if (p == null) return;
            slot.photo.texture = tex;
            slot.photo.color = tex ? Color.white : new Color(0.1f, 0.1f, 0.1f, 1f);   // a lost file shows as a dark frame
            slot.stamp.text = TrailCamRules.Stamp(p.minute);
            slot.caption.text = tex ? UiStrings.Species(p.species) : UiStrings.CamNotHere.Text;
        }

        Texture2D Load(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (loaded.TryGetValue(file, out var t)) return t;
            t = TrailCam.LoadPhoto(file);
            loaded[file] = t;
            return t;
        }

        void Unload()
        {
            foreach (var t in loaded.Values) if (t) Destroy(t);
            loaded.Clear();
        }

        void Collect()
        {
            if (!TrailCam.Collect(out int coins, out int xp)) return;
            toast.Show(UiStrings.CamCollected.Format(coins, xp));
            ShowAlbum(0);   // the new photos open the album
        }
    }
}
