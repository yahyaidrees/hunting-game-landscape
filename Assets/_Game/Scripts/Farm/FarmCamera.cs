using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Game.Farm
{
    /// <summary>
    /// The farm screen's camera (plan section 8: the camera glides over the farm). One finger drags the farm
    /// (it keeps gliding a little after the finger lifts), two fingers pinch to zoom, a tap on a building opens it.
    /// The camera looks down more as it zooms out. With a mouse: drag, scroll wheel, click. Touches that start on
    /// the interface are left to the interface.
    /// </summary>
    public sealed class FarmCamera : MonoBehaviour
    {
        [SerializeField] Camera cam;

        [Header("View")]
        [SerializeField] Vector3 home;
        [SerializeField] float yaw = 30f;
        [SerializeField] Vector2 pitchNearFar = new Vector2(30f, 46f);
        [SerializeField] float distance = 34f;
        [SerializeField] Vector2 distanceRange = new Vector2(16f, 50f);
        [Tooltip("The area the camera's focus stays in (world x and z).")]
        [SerializeField] Rect bounds = new Rect(-10f, -25f, 50f, 60f);

        [Header("Feel")]
        [SerializeField] float follow = 10f;
        [SerializeField] float glideDamping = 4f;
        [SerializeField] float introSeconds = 2.4f;
        [Tooltip("Taps move less than this (in 1080p pixels) and last less than tapSeconds.")]
        [SerializeField] float tapSlop = 18f;
        [SerializeField] float tapSeconds = 0.35f;

        /// <summary>A building was tapped.</summary>
        public event Action<FarmBuilding> BuildingTapped;
        /// <summary>The dog or its kennel was tapped (M4); it wins over a building behind it.</summary>
        public event Action<FarmDog> DogTapped;
        /// <summary>The workshop (its frame or the built one) was tapped.</summary>
        public event Action<FarmWorkshop> WorkshopTapped;
        /// <summary>The cage trap was tapped.</summary>
        public event Action<FarmTrap> TrapTapped;
        /// <summary>The woodpile by the house was tapped.</summary>
        public event Action<FarmWoodpile> WoodpileTapped;

        /// <summary>Off while a panel covers the farm.</summary>
        public bool InputEnabled { get; set; } = true;
        /// <summary>A finger (or the mouse button) is on the farm.</summary>
        public bool Held => pressed;

        Vector3 focus, focusTarget, glide;
        float dist, distTarget;
        float introStart = -1f;

        // the pointer
        bool pressed, dragging, overUi;
        Vector2 pressPos, lastPos;
        float pressTime;
        float lastPinch;
        int lastTouchCount;
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        readonly RaycastHit[] hits = new RaycastHit[16];

        float GroundY => home.y;

        void Awake()
        {
            if (!cam) cam = GetComponent<Camera>();
            focus = focusTarget = home;
            dist = distTarget = distance;
        }

        void OnEnable() => EnhancedTouchSupport.Enable();
        void OnDisable() => EnhancedTouchSupport.Disable();

        void Start()
        {
            introStart = Time.unscaledTime;
            Place(1f);
        }

        /// <summary>Moves the view to a point (a building being opened), closer in.</summary>
        public void FocusOn(Vector3 point, float zoom = 0.45f)
        {
            focusTarget = Clamp(point);
            distTarget = Mathf.Lerp(distanceRange.x, distanceRange.y, zoom);
            glide = Vector3.zero;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (InputEnabled) ReadInput(dt);
            else { pressed = dragging = false; }

            if (!dragging)
            {
                focusTarget = Clamp(focusTarget + glide * dt);
                glide *= Mathf.Exp(-glideDamping * dt);
            }
            float k = 1f - Mathf.Exp(-follow * dt);
            focus = Vector3.Lerp(focus, focusTarget, dragging ? 1f : k);
            dist = Mathf.Lerp(dist, distTarget, k);

            float intro = introStart < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - introStart) / Mathf.Max(0.01f, introSeconds));
            Place(intro);
        }

        void Place(float intro)
        {
            float s = Mathf.SmoothStep(0f, 1f, intro);
            float t = Mathf.InverseLerp(distanceRange.x, distanceRange.y, dist);
            float pitch = Mathf.Lerp(pitchNearFar.x, pitchNearFar.y, t) + (1f - s) * 10f;
            float y = yaw - (1f - s) * 28f;
            float d = dist * (1f + (1f - s) * 0.55f);
            var rot = Quaternion.Euler(pitch, y, 0f);
            transform.SetPositionAndRotation(focus + rot * new Vector3(0f, 0f, -d), rot);
        }

        Vector3 Clamp(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, bounds.xMin, bounds.xMax), GroundY, Mathf.Clamp(p.z, bounds.yMin, bounds.yMax));

        // ---------- input ----------

        void ReadInput(float dt)
        {
            var touches = Touch.activeTouches;
            if (touches.Count >= 2)
            {
                float pinch = (touches[0].screenPosition - touches[1].screenPosition).magnitude;
                if (lastTouchCount < 2 || lastPinch <= 0f) lastPinch = pinch;
                if (!overUi && pinch > 1f) distTarget = Mathf.Clamp(distTarget * lastPinch / pinch, distanceRange.x, distanceRange.y);
                lastPinch = pinch;
                // the drag stops while pinching and restarts cleanly from the finger that stays
                dragging = false; pressed = false;
                lastTouchCount = touches.Count;
                return;
            }
            lastTouchCount = touches.Count;

            bool down; Vector2 pos;
            if (touches.Count == 1) { down = touches[0].isInProgress; pos = touches[0].screenPosition; }
            else if (Mouse.current != null)
            {
                down = Mouse.current.leftButton.isPressed; pos = Mouse.current.position.ReadValue();
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f && !PointerOverUi(pos))
                    distTarget = Mathf.Clamp(distTarget * (1f - Mathf.Sign(scroll) * 0.1f), distanceRange.x, distanceRange.y);
            }
            else { down = false; pos = default; }

            float px = Screen.height / 1080f;
            if (down && !pressed)
            {
                pressed = true; dragging = false;
                pressPos = lastPos = pos; pressTime = Time.unscaledTime;
                overUi = PointerOverUi(pos);
                glide = Vector3.zero;
            }
            else if (down && pressed && !overUi)
            {
                if (!dragging && (pos - pressPos).magnitude > tapSlop * px) dragging = true;
                if (dragging && pos != lastPos)
                {
                    Vector3 delta = Ground(lastPos) - Ground(pos);
                    focusTarget = Clamp(focusTarget + delta);
                    focus = focusTarget;
                    if (dt > 0f) glide = Vector3.Lerp(glide, delta / dt, 0.5f);
                }
                lastPos = pos;
            }
            else if (!down && pressed)
            {
                pressed = false;
                bool tap = !overUi && !dragging && Time.unscaledTime - pressTime < tapSeconds;
                if (!dragging) glide = Vector3.zero;
                dragging = false;
                if (tap) Tap(pos);
            }
        }

        Vector3 Ground(Vector2 screen)
        {
            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0f, GroundY, 0f));
            return plane.Raycast(ray, out float d) ? ray.GetPoint(d) : focus;
        }

        bool PointerOverUi(Vector2 pos)
        {
            var es = EventSystem.current;
            if (!es) return false;
            uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = pos }, uiHits);
            return uiHits.Count > 0;
        }

        void Tap(Vector2 pos)
        {
            var ray = cam.ScreenPointToRay(pos);
            int n = Physics.RaycastNonAlloc(ray, hits, 600f, ~0, QueryTriggerInteraction.Collide);
            FarmBuilding best = null;
            FarmDog dog = null;
            FarmWorkshop workshop = null;
            FarmTrap trap = null;
            FarmWoodpile wood = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (!dog) dog = hits[i].collider.GetComponentInParent<FarmDog>();
                if (hits[i].distance >= bestDist) continue;
                // the nearest of a building, the workshop, the trap or the woodpile (hits come unsorted)
                var b = hits[i].collider.GetComponentInParent<FarmBuilding>();
                var w = b ? null : hits[i].collider.GetComponentInParent<FarmWorkshop>();
                var t = b || w ? null : hits[i].collider.GetComponentInParent<FarmTrap>();
                var p = b || w || t ? null : hits[i].collider.GetComponentInParent<FarmWoodpile>();
                if (w && !w.Shown) w = null;
                if (t && !t.Shown) t = null;
                if (!b && !w && !t && !p) continue;
                best = b; workshop = w; trap = t; wood = p; bestDist = hits[i].distance;
            }
            if (dog) DogTapped?.Invoke(dog);
            else if (trap) TrapTapped?.Invoke(trap);
            else if (workshop) WorkshopTapped?.Invoke(workshop);
            else if (wood) WoodpileTapped?.Invoke(wood);
            else if (best) BuildingTapped?.Invoke(best);
        }
    }
}
