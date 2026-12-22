using Game.Core.Analytics;
using Game.Hunt;
using Game.Player;
using Game.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The tutorial's coach (owner, 2026-12-03, after the first playtest): one short instruction at a time across the
    /// top of the screen, an arrow bobbing at the control it is about, and each step done as soon as the player does
    /// it. Walk with the stick, swipe to look, walk into a glowing ring to read a sign, follow the marker, open the
    /// map, crouch, get close, scope in, fire. The ranger's lines tell the story; the coach says what to press.
    /// Only in a guided hunt; "Skip tips" turns it off for the rest of the hunt. In other hunts it shows a hunt mode's
    /// one-time tip for a tool that hunt needs (2026-12-22: the wind checker in hunt 8, the call in hunt 9).
    /// </summary>
    public sealed class TutorialCoachView : MonoBehaviour
    {
        [Header("Banner")]
        [SerializeField] CanvasGroup banner;
        [SerializeField] Text bannerText;
        [SerializeField] Button skipButton;
        [Header("Pointers")]
        [Tooltip("The space the pointers move in (the safe area).")]
        [SerializeField] RectTransform area;
        [Tooltip("An arrow that bobs toward the control.")]
        [SerializeField] RectTransform pointer;
        [Tooltip("An arrow that slides from side to side: swipe to look.")]
        [SerializeField] RectTransform swipe;
        [Header("Controls")]
        [SerializeField] RectTransform moveStick;
        [SerializeField] RectTransform lookArea;
        [SerializeField] RectTransform mapButton;
        [SerializeField] RectTransform crouchButton;
        [SerializeField] RectTransform scopeButton;
        [SerializeField] RectTransform fireButton;
        [Tooltip("The workshop tools' buttons, for a hunt mode's tip.")]
        [SerializeField] RectTransform windCheckerButton;
        [SerializeField] RectTransform callButton;
        [SerializeField] MapPanelView map;
        [Header("Lesson sizes")]
        [SerializeField] float walkMetres = 2.5f;
        [SerializeField] float lookDegrees = 75f;
        [Tooltip("Closer than this to the wolf, the coach says to scope in.")]
        [SerializeField] float shootDistance = 32f;

        enum Step { Off, Move, Look, Read, Follow, Map, Crouch, Approach, Again, Scope, Fire, Blood, Finish, Rescue, Medicine, Treat, Tip }

        Step step = Step.Off;
        float stepStarted, walked, turned, lastYaw, lookFrom = -1f;
        bool skipped, moveDone, lookDone, mapDone, crouchDone, missed, primed;
        Vector3 lastPos;
        FirstPersonController hunter;
        WeaponController weapon;
        HuntSession session;
        int signsRead;
        string tipText;            // a hunt mode's tip (Step.Tip)
        RectTransform tipTarget;
        HuntMessageView messages;  // a tip waits while a message is up (the same place on screen)

        void Awake()
        {
            banner.alpha = 0f;
            pointer.gameObject.SetActive(false);
            swipe.gameObject.SetActive(false);
            skipButton.onClick.AddListener(() =>
            {
                skipped = true;
                AnalyticsEvents.Log("tutorial_skip", ("step", step));
            });
        }

        void OnDestroy()
        {
            if (weapon) weapon.Fired -= OnFired;
            if (Game.Tracking.TrackingSystem.Active) Game.Tracking.TrackingSystem.Active.ClueDiscovered -= OnClue;
        }

        void OnFired(ShotResult shot) { if (!shot.hitAnimal) missed = true; }

        // signs on the trail itself (not the pen's): after the first one the map has something to show
        void OnClue(Game.Tracking.Clue clue)
        {
            bool atPen = false;
            if (session && session.AttackScene != null) foreach (var c in session.AttackScene) if (c == clue) atPen = true;
            if (!atPen) signsRead++;
        }

        void Update()
        {
            if (!session) session = HuntSession.Active;
            if (!messages) messages = FindFirstObjectByType<HuntMessageView>();
            if (!hunter) hunter = FindFirstObjectByType<FirstPersonController>();
            if (!weapon && (weapon = FindFirstObjectByType<WeaponController>())) weapon.Fired += OnFired;
            if (!primed && Game.Tracking.TrackingSystem.Active) { Game.Tracking.TrackingSystem.Active.ClueDiscovered += OnClue; primed = true; }

            bool on = !skipped && session && session.Hunt && hunter && hunter.enabled
                      && session.Stage != HuntStage.Briefing && session.Stage != HuntStage.Result;
            Measure();
            string shownTip = tipText;
            var next = !on ? Step.Off : session.Hunt.guided ? Decide() : ModeTip();
            if (next != step || (next == Step.Tip && tipText != shownTip))
            {
                step = next;
                stepStarted = Time.unscaledTime;
                if (step == Step.Tip) AnalyticsEvents.Log("hunt_tip", ("hunt", session.Hunt.huntId), ("tip", tipText), ("stage", session.Stage));
                else if (step != Step.Off) AnalyticsEvents.Log("tutorial_step", ("step", step), ("stage", session ? session.Stage : HuntStage.Briefing));
            }
            Present();
        }

        // how far the hunter has walked and turned (the first two lessons)
        void Measure()
        {
            if (!hunter) return;
            Vector3 p = hunter.transform.position;
            float yaw = hunter.transform.eulerAngles.y;
            if (lastPos != Vector3.zero)
            {
                float d = new Vector2(p.x - lastPos.x, p.z - lastPos.z).magnitude;
                if (d < 2f) walked += d;   // not a teleport or a respawn
                turned += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
            }
            lastPos = p;
            lastYaw = yaw;
        }

        Step Decide()
        {
            switch (session.Stage)
            {
                case HuntStage.Investigate:
                    if (!moveDone) { if (walked >= walkMetres) moveDone = true; else return Step.Move; }
                    if (!lookDone)
                    {
                        if (lookFrom < 0f) lookFrom = turned;
                        if (turned - lookFrom >= lookDegrees) lookDone = true; else return Step.Look;
                    }
                    return Step.Read;

                case HuntStage.Track:
                    // once a sign on the trail is read the map has something to show
                    if (!mapDone && signsRead >= 1)
                    {
                        if (map && map.IsOpen) mapDone = true; else return Step.Map;
                    }
                    return Step.Follow;

                case HuntStage.Stalk:
                    if (!crouchDone) { if (hunter.IsCrouched) crouchDone = true; else return Step.Crouch; }
                    if (weapon && weapon.IsScoped) return Step.Fire;
                    if (WolfDistance() <= shootDistance) return Step.Scope;
                    return missed ? Step.Again : Step.Approach;

                case HuntStage.FollowBlood:
                    if (weapon && weapon.IsScoped) return Step.Fire;
                    return WolfDistance() <= shootDistance * 0.8f ? Step.Finish : Step.Blood;

                case HuntStage.Rescue: return Step.Rescue;
                case HuntStage.Medicine: return Step.Medicine;
                case HuntStage.Treat: return Step.Treat;
            }
            return Step.Off;
        }

        // outside the tutorial: the hunt mode's tip for a tool, if it has one now
        Step ModeTip()
        {
            var mode = session.Mode;
            HuntTools.Tool? tool = null;
            tipText = mode ? mode.Tip(out tool) : null;
            if (string.IsNullOrEmpty(tipText)) { tipText = null; tipTarget = null; return Step.Off; }
            tipTarget = tool == HuntTools.Tool.WindChecker ? windCheckerButton : tool == HuntTools.Tool.Call ? callButton : null;
            return Step.Tip;
        }

        float WolfDistance()
        {
            var wolf = session.Target;
            if (!wolf || !hunter) return float.MaxValue;
            Vector3 d = wolf.transform.position - hunter.transform.position;
            return new Vector2(d.x, d.z).magnitude;
        }

        void Present()
        {
            string text = step switch
            {
                Step.Move => "Use the stick to walk",
                Step.Look => "Swipe the right side of the screen to look around",
                Step.Read => "Walk into a glowing ring to read the sign",
                Step.Follow => "Follow the marker to the next sign",
                Step.Map => "Tap Map to see the trail you have read",
                Step.Crouch => "Tap Crouch to move quietly",
                Step.Approach => "Move slowly toward the wolf. Keep the wind in your face",
                Step.Again => "It ran, but not far. Follow the marker and get close again",
                Step.Scope => "Tap Scope to aim",
                Step.Fire => "Hold Breath to steady your aim, then tap Fire",
                Step.Blood => "Follow the blood drops to the wolf",
                Step.Finish => "It is hurt. Tap Scope and finish it",
                Step.Rescue => "The goat is alive. Walk to it to carry it home",
                Step.Medicine => "Fetch the medicine from the farmhouse porch",
                Step.Treat => "Take the medicine to the goat in the shelter",
                Step.Tip => tipText,
                _ => null,
            };
            RectTransform target = step switch
            {
                Step.Move => moveStick,
                Step.Map => mapButton,
                Step.Crouch => crouchButton,
                Step.Scope or Step.Finish => scopeButton,
                Step.Fire => fireButton,
                Step.Tip => tipTarget,
                _ => null,
            };
            if (step == Step.Tip && messages && messages.IsShowing) { text = null; target = null; }
            if (text != null) bannerText.text = text;
            banner.alpha = Mathf.MoveTowards(banner.alpha, text != null ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            banner.blocksRaycasts = banner.interactable = text != null;

            bool showPointer = target && target.gameObject.activeInHierarchy;
            if (pointer.gameObject.activeSelf != showPointer) pointer.gameObject.SetActive(showPointer);
            if (showPointer) PointAt(target);

            bool showSwipe = step == Step.Look && lookArea;
            if (swipe.gameObject.activeSelf != showSwipe) swipe.gameObject.SetActive(showSwipe);
            if (showSwipe)
            {
                Vector2 c = Local(lookArea);
                float t = (Time.unscaledTime - stepStarted) * 2.2f;
                swipe.anchoredPosition = c + new Vector2(Mathf.Sin(t) * 170f, 0f);
                swipe.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(t) >= 0f ? -90f : 90f);   // points the way it slides
            }
        }

        // the arrow sits on the side of the control nearest the screen centre and bobs toward it
        void PointAt(RectTransform target)
        {
            Vector2 at = Local(target);
            Vector2 toCentre = area.rect.center - at;
            Vector2 dir = toCentre.sqrMagnitude > 1f ? toCentre.normalized : Vector2.up;
            float reach = Mathf.Max(target.rect.width, target.rect.height) * 0.5f * target.lossyScale.x / Mathf.Max(0.0001f, area.lossyScale.x);
            float bob = Mathf.Abs(Mathf.Sin((Time.unscaledTime - stepStarted) * 5f)) * 22f;
            pointer.anchoredPosition = at + dir * (reach * 0.8f + 50f + bob);
            pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - 90f);   // the arrow points up by default
        }

        // a control's centre in the area's space (the pointers are anchored at the area's centre, its pivot)
        Vector2 Local(RectTransform r) => area.InverseTransformPoint(r.TransformPoint(r.rect.center));
    }
}
