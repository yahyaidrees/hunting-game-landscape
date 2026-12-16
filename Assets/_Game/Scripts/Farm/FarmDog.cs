using Game.Animals;
using Game.Core.Audio;
using Game.Economy;
using UnityEngine;

namespace Game.Farm
{
    /// <summary>
    /// The hunting dog at home (Phase 2 plan, M4; decision 3: it lives on the farm, with a kennel, a name, and walking
    /// and resting animations). Before it comes the kennel stands empty. Once named it rests in the kennel's doorway,
    /// gets up to wander the yard, sniffs, sits and looks about, and goes back to lie down. During a raid it stands
    /// guard by the paddock and barks. A tap (on the dog or the kennel) makes it wag and bark, and opens its panel.
    /// </summary>
    public sealed class FarmDog : MonoBehaviour
    {
        [SerializeField] DogMotor motor;
        [Tooltip("Where it lies, in the kennel's doorway, facing out.")]
        [SerializeField] Transform restSpot;
        [Tooltip("Where it comes onto the farm from the first time.")]
        [SerializeField] Transform arrivalSpot;
        [Tooltip("Where it barks from during a raid, facing the way the raiders come.")]
        [SerializeField] Transform guardSpot;

        [Header("The yard it wanders (world space, kept clear of buildings)")]
        [SerializeField] Vector3 areaCentre;
        [SerializeField] Vector2 areaHalf = new Vector2(5f, 4f);
        [SerializeField] float areaYaw;

        [Header("Timing (seconds)")]
        [SerializeField] Vector2 restSeconds = new Vector2(25f, 50f);
        [SerializeField] Vector2 idleSeconds = new Vector2(4f, 9f);
        [SerializeField] Vector2 barkInterval = new Vector2(6f, 12f);

        [Header("Sounds")]
        [SerializeField] SoundCue happy;
        [SerializeField] SoundCue alert;

        enum Mode { Away, Rest, Idle, Wander, GoRest, Guard, Greet, Arriving }
        Mode mode = Mode.Away;
        float until, nextBark;
        int idleCount;

        public bool Here => mode != Mode.Away;
        public Transform Body => motor ? motor.transform : transform;

        void Start()
        {
            if (!motor) motor = GetComponentInChildren<DogMotor>(true);
            if (Dog.Arrived) Settle();
            else motor.gameObject.SetActive(false);
        }

        // at the kennel, lying in its doorway (a farm visit with the dog already here)
        void Settle()
        {
            motor.gameObject.SetActive(true);
            motor.Warp(restSpot.position, restSpot.eulerAngles.y);
            motor.SetPose(DogMotor.Pose.Lie, instant: true);
            mode = Mode.Rest;
            until = Time.time + Random.Range(4f, restSeconds.x);
        }

        /// <summary>The dog was just named: it comes in from the farm's edge to the yard and greets.</summary>
        public void Arrive()
        {
            motor.gameObject.SetActive(true);
            var from = arrivalSpot ? arrivalSpot : restSpot;
            motor.Warp(from.position, from.eulerAngles.y);
            motor.MoveTo(areaCentre, 3f);
            mode = Mode.Arriving;
        }

        /// <summary>Tapped: it stops, turns to the viewer, wags and barks.</summary>
        public void Greet(Vector3 viewer)
        {
            if (mode == Mode.Away) return;
            if (motor.CurrentPose != DogMotor.Pose.Stand) motor.SetPose(DogMotor.Pose.Stand);
            else motor.Stop();
            motor.Face(viewer);
            motor.Act("Wag");
            if (happy) AudioService.Play(happy, motor.transform.position + Vector3.up * 0.5f);
            mode = Mode.Greet;
            until = Time.time + motor.BusyLeft + 3.5f;   // standing up first, if it was lying or sitting
        }

        void Update()
        {
            if (mode == Mode.Away || !motor.gameObject.activeInHierarchy) return;

            bool raid = Farm.RaidActive;
            if (raid && mode != Mode.Guard && mode != Mode.Greet && guardSpot) { motor.MoveTo(guardSpot.position, 3.2f); mode = Mode.Guard; nextBark = Time.time + 2f; }
            if (!raid && mode == Mode.Guard) StartIdle();

            switch (mode)
            {
                case Mode.Arriving:
                    if (motor.Moving) break;
                    Greet(Camera.main ? Camera.main.transform.position : motor.transform.position + motor.transform.forward);
                    break;
                case Mode.Greet:
                    if (Time.time >= until) StartIdle();
                    break;
                case Mode.Rest:
                    if (Time.time >= until) { motor.SetPose(DogMotor.Pose.Stand); StartIdle(); }
                    break;
                case Mode.Idle:
                    if (motor.Busy || Time.time < until) break;
                    // after a few stops in the yard it goes back to the kennel to lie down
                    if (idleCount >= 3 || Random.value < 0.2f) { motor.MoveTo(restSpot.position, 0.9f); mode = Mode.GoRest; break; }
                    motor.MoveTo(RandomPointInArea(), Random.value < 0.25f ? 2.4f : 0.9f);
                    mode = Mode.Wander;
                    break;
                case Mode.Wander:
                    if (!motor.Moving) StartIdle();
                    break;
                case Mode.GoRest:
                    if (motor.Moving) break;
                    motor.Warp(restSpot.position, restSpot.eulerAngles.y);   // squared up in the doorway (it is a step away)
                    motor.SetPose(DogMotor.Pose.Lie);
                    mode = Mode.Rest;
                    idleCount = 0;
                    until = Time.time + Random.Range(restSeconds.x, restSeconds.y);
                    break;
                case Mode.Guard:
                    if (motor.Moving || motor.Busy) break;
                    motor.Face(guardSpot.position + guardSpot.forward * 10f);
                    if (Time.time >= nextBark)
                    {
                        motor.Act("Bark");
                        if (alert) AudioService.Play(alert, motor.transform.position + Vector3.up * 0.5f);
                        nextBark = Time.time + Random.Range(barkInterval.x, barkInterval.y);
                    }
                    else if (Time.time > nextBark - barkInterval.x + 3.3f) motor.Act("Idle");
                    break;
            }
        }

        void StartIdle()
        {
            mode = Mode.Idle;
            idleCount++;
            until = Time.time + Random.Range(idleSeconds.x, idleSeconds.y);
            float r = Random.value;
            if (r < 0.2f) motor.SetPose(DogMotor.Pose.Sit);
            else if (r < 0.4f) motor.Act("Sniff");
            else if (r < 0.55f) motor.Act(Random.value < 0.5f ? "LookLeft" : "LookRight");
            else if (r < 0.65f) motor.Act("Scratch");
            else if (r < 0.72f) motor.Act("Shake");
            else motor.Act("Idle");
        }

        Vector3 RandomPointInArea()
        {
            var local = new Vector3(Random.Range(-areaHalf.x, areaHalf.x), 0f, Random.Range(-areaHalf.y, areaHalf.y));
            return areaCentre + Quaternion.Euler(0f, areaYaw, 0f) * local;
        }
    }
}
