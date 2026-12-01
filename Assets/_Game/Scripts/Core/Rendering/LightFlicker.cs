using UnityEngine;

namespace Game.Core.Rendering
{
    /// <summary>A fire's light: its brightness wavers with smooth noise (the camp fire in the night intro).</summary>
    [RequireComponent(typeof(Light))]
    public sealed class LightFlicker : MonoBehaviour
    {
        [SerializeField] float baseIntensity = 1.5f;
        [Range(0f, 1f)] [SerializeField] float amount = 0.3f;
        [SerializeField] float speed = 7f;

        Light target;
        float seed;

        void Awake()
        {
            target = GetComponent<Light>();
            seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) * 2f - 1f;
            float flick = Mathf.PerlinNoise(seed + 7f, Time.time * speed * 3f) * 2f - 1f;
            target.intensity = baseIntensity * (1f + amount * (0.75f * n + 0.25f * flick));
        }
    }
}
