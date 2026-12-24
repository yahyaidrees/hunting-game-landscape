using Game.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI.Farm
{
    /// <summary>
    /// One reward on the hunter pass: its picture and amount, an amber frame when it can be taken (a tap takes it), a
    /// tick once taken, a padlock while it needs premium.
    /// </summary>
    public sealed class PassRewardTile : MonoBehaviour
    {
        public enum State { Later, Ready, Taken, NeedsPremium }

        [SerializeField] Button button;
        [SerializeField] Image back;
        [SerializeField] Image picture;
        [SerializeField] TMP_Text amount;
        [SerializeField] GameObject frame, tick, padlock;
        [Tooltip("The picture and the amount: pale once taken.")]
        [SerializeField] CanvasGroup content;
        [Tooltip("The tile's paper: everyone's rewards and premium's.")]
        [SerializeField] Color plain, ready;

        public Button Button => button;

        float pop;

        public void Show(Sprite sprite, string text, State state)
        {
            picture.sprite = sprite;
            picture.enabled = sprite;
            amount.text = text;
            frame.SetActive(state == State.Ready);
            tick.SetActive(state == State.Taken);
            padlock.SetActive(state == State.NeedsPremium);
            content.alpha = state == State.Taken ? 0.45f : 1f;
            back.color = state == State.Ready ? ready : plain;
        }

        /// <summary>The little jump when it is taken.</summary>
        public void Pop() => pop = 1f;

        void Update()
        {
            if (pop <= 0f) return;
            pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime * 3.5f);
            float s = 1f + 0.12f * Mathf.Sin(pop * Mathf.PI);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
