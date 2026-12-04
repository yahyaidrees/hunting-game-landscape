using UnityEngine;
using UnityEngine.AI;

namespace Game.Animals
{
    /// <summary>
    /// Drives an animal's Animator from its brain (plan section 15: blend trees for speed changes hide the joins).
    /// Speed feeds the locomotion blend (idle, walk, trot, run); each brain state cross-fades to its animation;
    /// a hit plays a short flinch first; a leg wound switches to the limping set.
    /// </summary>
    public sealed class AnimalAnimator : MonoBehaviour
    {
        public const string Locomotion = "Locomotion", InjuredLocomotion = "InjuredLocomotion", Eat = "Eat",
            Alert = "Alert", Rest = "Rest", Death = "Death", Attack = "Attack", Hit = "Hit";
        public const string MoveScaleParam = "MoveScale";
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MoveScaleId = Animator.StringToHash(MoveScaleParam);

        [SerializeField] Animator animator;
        [SerializeField] AnimalBrain brain;
        [Tooltip("Ground speed (m/s) of the fastest locomotion clip. Faster than this, the legs cycle faster instead of sliding.")]
        [SerializeField] float runClipSpeed = 5.6f;
        [Tooltip("Upper limit of that speed-up; past it the feet slide a little rather than look frantic.")]
        [SerializeField] float maxPlaybackScale = 1.7f;
        [Tooltip("Turning on the spot plays a slow walk (this speed, m/s) so the legs step instead of the body spinning.")]
        [SerializeField] float turnStepSpeed = 0.9f;
        [Tooltip("Turn rate (degrees per second) that counts as a full turning step.")]
        [SerializeField] float turnStepRate = 150f;
        [SerializeField] float crossFadeSeconds = 0.25f;
        [Tooltip("Seconds the hit flinch plays before the next animation.")]
        [SerializeField] float hitSeconds = 0.45f;

        NavMeshAgent agent;
        AnimalHealth health;
        AnimalGrounding grounding;
        float speed;
        string pending;
        float pendingAt;

        void Awake()
        {
            if (!brain) brain = GetComponent<AnimalBrain>();
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<AnimalHealth>();
            grounding = GetComponent<AnimalGrounding>();
            brain.StateChanged += OnState;
            brain.Attacked += OnAttack;
            if (health) health.Hit += OnHit;
            animator.applyRootMotion = false;   // in-place clips: the navigation agent moves the animal
        }

        void OnDestroy()
        {
            if (brain) { brain.StateChanged -= OnState; brain.Attacked -= OnAttack; }
            if (health) health.Hit -= OnHit;
        }

        void Update()
        {
            float target = agent && agent.enabled ? agent.velocity.magnitude : 0f;
            if (grounding && !(health && health.IsDead))
                target = Mathf.Max(target, Mathf.Min(1f, Mathf.Abs(grounding.TurnRate) / turnStepRate) * turnStepSpeed);
            speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
            animator.SetFloat(SpeedId, speed);
            animator.SetFloat(MoveScaleId, Mathf.Clamp(speed / Mathf.Max(0.1f, runClipSpeed), 1f, maxPlaybackScale));
            if (pending != null && Time.time >= pendingAt)
            {
                animator.CrossFadeInFixedTime(pending, crossFadeSeconds);
                pending = null;
            }
            // A cross-fade asked for while the animal is off screen can be lost (the animator does not update when
            // culled): the tutorial wolf stood upright beside the goat instead of eating it (owner, 2026-12-04). Put
            // the state's clip back whenever the animator is somewhere else and not already blending.
            if (pending == null && Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.25f;
                string wanted = brain ? StateFor(brain.State) : null;
                if (wanted != null && !animator.IsInTransition(0) && !animator.GetCurrentAnimatorStateInfo(0).IsName(wanted))
                    animator.CrossFadeInFixedTime(wanted, crossFadeSeconds);
            }
        }

        float nextCheck;

        void OnState(AnimalState state)
        {
            string target = StateFor(state);
            if (target == null) return;
            if (pending != null && state != AnimalState.Dead) { pending = target; return; }   // let the flinch finish
            pending = null;
            animator.CrossFadeInFixedTime(target, state == AnimalState.Dead ? 0.1f : crossFadeSeconds);
        }

        string StateFor(AnimalState state)
        {
            switch (state)
            {
                case AnimalState.Feed: return Eat;
                case AnimalState.Alert: return Alert;
                case AnimalState.Rest: return Rest;
                case AnimalState.Dead: return Death;
                case AnimalState.WoundedFlee: return health && health.LegWound ? InjuredLocomotion : Locomotion;
                case AnimalState.Gone: return null;
                default: return health && health.LegWound ? InjuredLocomotion : Locomotion;
            }
        }

        void OnHit(HitOutcome outcome)
        {
            if (health.IsDead) return;   // the Dead state plays the death instead
            animator.CrossFadeInFixedTime(Hit, 0.08f);
            pending = StateFor(brain.State) ?? Locomotion;
            pendingAt = Time.time + hitSeconds;
        }

        void OnAttack()
        {
            animator.CrossFadeInFixedTime(Attack, 0.05f);
            pending = StateFor(brain.State) ?? Locomotion;
            pendingAt = Time.time + 0.6f;
        }
    }
}
