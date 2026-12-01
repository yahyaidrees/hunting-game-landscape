using System;
using Game.Hunt;
using UnityEngine;

namespace Game.UI
{
    /// <summary>
    /// In a guided hunt (the tutorial) each HUD control appears at the step that teaches it, instead of all at once:
    /// the first playtest found the full HUD "information bombardment". A control that appears gives a short pulse
    /// so the player notices it. Unguided hunts show everything as before.
    /// </summary>
    public sealed class GuidedHudView : MonoBehaviour
    {
        [Serializable]
        public sealed class Entry
        {
            public GameObject target;
            [Tooltip("The first step it shows in.")]
            public HuntStage from = HuntStage.Investigate;
        }

        [SerializeField] Entry[] entries = Array.Empty<Entry>();
        [SerializeField] float pulseSeconds = 1.6f;
        [SerializeField] float pulseScale = 0.18f;

        HuntSession session;
        HuntStage applied = (HuntStage)(-1);
        bool appliedGuided;
        float[] pulseUntil;
        Vector3[] baseScale;

        void Awake()
        {
            pulseUntil = new float[entries.Length];
            baseScale = new Vector3[entries.Length];
        }

        void Update()
        {
            if (!session) session = HuntSession.Active;
            if (!session || !session.Hunt) return;
            bool guided = session.Hunt.guided;
            var stage = session.Stage;
            if (stage != applied || guided != appliedGuided)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    var e = entries[i];
                    if (!e.target) continue;
                    bool show = !guided || stage >= e.from;
                    bool wasShown = e.target.activeSelf;
                    if (show != wasShown) e.target.SetActive(show);
                    // pulse when a control first appears during the hunt (not at the briefing or the result)
                    // (the size at that moment: HudLayout scales buttons by the player's button-size setting)
                    if (guided && show && !wasShown && stage != HuntStage.Result)
                    {
                        if (pulseUntil[i] <= 0f) baseScale[i] = e.target.transform.localScale;
                        pulseUntil[i] = Time.unscaledTime + pulseSeconds;
                    }
                }
                applied = stage;
                appliedGuided = guided;
            }
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                if (!e.target || pulseUntil[i] <= 0f) continue;
                float left = pulseUntil[i] - Time.unscaledTime;
                if (left <= 0f) { e.target.transform.localScale = baseScale[i]; pulseUntil[i] = 0f; continue; }
                float k = 1f + pulseScale * Mathf.Abs(Mathf.Sin((pulseSeconds - left) * Mathf.PI * 2.5f)) * Mathf.Clamp01(left / 0.4f);
                e.target.transform.localScale = baseScale[i] * k;
            }
        }
    }
}
