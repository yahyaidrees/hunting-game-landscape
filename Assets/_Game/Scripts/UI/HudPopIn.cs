using UnityEngine;

namespace Game.UI
{
    /// <summary>A card on the hunt screen that opens over the running hunt (a sign's card, the map): it grows and fades in
    /// quickly when it is switched on. Nothing waits for it.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class HudPopIn : MonoBehaviour
    {
        [SerializeField] float seconds = 0.16f;
        [SerializeField] float from = 0.94f;

        CanvasGroup group;
        float t = 1f;

        void Awake() => group = GetComponent<CanvasGroup>();
        void OnEnable() { t = 0f; Apply(); }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Clamp01(t + Time.unscaledDeltaTime / Mathf.Max(0.01f, seconds));
            Apply();
        }

        void Apply()
        {
            float e = 1f - (1f - t) * (1f - t);
            group.alpha = e;
            float s = Mathf.Lerp(from, 1f, e);
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
