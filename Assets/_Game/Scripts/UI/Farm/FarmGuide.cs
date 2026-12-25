using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// The ranger's words to a new player on the farm (plan: first-session script, steps 3 and 4): a strip of paper with
    /// their picture at the foot of the screen, and an arrow at what they speak of. Nothing waits for the player to do
    /// anything: the farm can be used all the while, a tap puts the strip away, and it goes by itself once it could be read.
    /// When they speak is decided in FarmHomeView.Guide.cs.
    /// </summary>
    [DefaultExecutionOrder(50)]   // the arrow stands at a tag over the farm: after the tags have moved
    public sealed class FarmGuide : MonoBehaviour
    {
        public enum Words { None, Upgrade, Dog }

        [SerializeField] RectTransform strip;
        [SerializeField] CanvasGroup group;
        [SerializeField] Button button;
        [SerializeField] TMP_Text speaker, line;
        [Tooltip("The arrow, as the hunts' coach has it: it points up by itself.")]
        [SerializeField] RectTransform pointer;

        // where the strip stands (canvas units): between the income card and the Hunt button, or, on a screen too narrow
        // for that, beside the card and over the button
        const float SideCards = 500f, Gap = 24f, Edge = 40f, Widest = 1000f, Narrowest = 800f;
        const float Low = 40f, High = 222f;
        // under this much of the screen's top the arrow does not fit over a tag
        const float TopBar = 160f;
        const float ReadPerLetter = 0.07f, AtLeast = 5f, FadesPerSecond = 5f;

        RectTransform area;
        float left;

        /// <summary>There are words that have not been up long enough to be read.</summary>
        public bool Speaking => left > 0f;

        /// <summary>Something lies over the farm: the words, their time and the arrow wait until it is gone.</summary>
        public bool Covered { get; set; }

        /// <summary>What the arrow points at (a tag over the farm); null for no arrow.</summary>
        public RectTransform Target { get; set; }

        /// <summary>What there is to say next. The free upgrade comes first, and its words are said once; the dog's follow when
        /// the upgrade is under way, or, for a player who left it alone, on their next visit.</summary>
        public static Words Next(bool firstUpgradeOpen, bool upgradeSaid, bool upgradeSaidEarlier, bool dogTomorrow, bool dogSaid)
        {
            if (firstUpgradeOpen && !upgradeSaid) return Words.Upgrade;
            return dogTomorrow && !dogSaid && (!firstUpgradeOpen || upgradeSaidEarlier) ? Words.Dog : Words.None;
        }

        void Awake()
        {
            area = (RectTransform)transform;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            pointer.gameObject.SetActive(false);
            button.onClick.AddListener(Quiet);
        }

        public void Say(string who, string words)
        {
            speaker.text = who;
            line.text = words;
            left = Mathf.Max(AtLeast, words.Length * ReadPerLetter);
        }

        /// <summary>Puts the strip away.</summary>
        public void Quiet() => left = 0f;

        void LateUpdate()
        {
            bool show = Speaking && !Covered;
            if (show)
            {
                Place();
                left -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);   // (the first frame after a pause is a long one)
            }
            float alpha = show ? 1f : 0f;
            if (group.alpha != alpha) group.alpha = Mathf.MoveTowards(group.alpha, alpha, Time.unscaledDeltaTime * FadesPerSecond);
            if (group.blocksRaycasts != show) group.blocksRaycasts = show;

            bool point = Target && Target.gameObject.activeInHierarchy && !Covered;
            if (pointer.gameObject.activeSelf != point) pointer.gameObject.SetActive(point);
            if (point) PointAt(Target);
        }

        void Place()
        {
            float width = area.rect.width, between = width - 2f * (SideCards + Gap);
            bool low = between >= Narrowest;
            float w = Mathf.Min(Widest, low ? between : width - SideCards - Gap - Edge);
            strip.sizeDelta = new Vector2(w, strip.sizeDelta.y);
            strip.anchoredPosition = low ? new Vector2(0f, Low) : new Vector2((width - w) * 0.5f - Edge, High);
        }

        // over the tag and pointing down at it; under it when there is no room over it
        void PointAt(RectTransform tag)
        {
            var r = tag.rect;
            Vector2 middle = area.InverseTransformPoint(tag.TransformPoint(r.center));
            float reach = r.height * 0.5f + 18f + pointer.rect.height * 0.5f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 22f;
            bool over = middle.y + r.height * 0.5f + 40f + pointer.rect.height <= area.rect.yMax - TopBar;
            pointer.anchoredPosition = middle - area.rect.center + new Vector2(0f, over ? reach : -reach);
            pointer.localRotation = Quaternion.Euler(0f, 0f, over ? 180f : 0f);
        }
    }
}
