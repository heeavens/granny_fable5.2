using UnityEngine;

namespace GlukhoyMys
{
    // Kerosene-style flicker: slow breathing plus occasional dips.
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        public float amount = 0.18f;
        public float speed = 6f;
        public float dipChance = 0.05f;   // per second
        public Renderer emissive;
        public Color emissiveColor = new Color(1f, 0.85f, 0.63f);
        public float emissiveIntensity = 4f;

        Light lamp;
        float baseIntensity, seed, dip;
        MaterialPropertyBlock block;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public float BaseIntensity { get => baseIntensity; set => baseIntensity = value; }

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
            block = new MaterialPropertyBlock();
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed) - 0.5f;
            float n2 = Mathf.PerlinNoise(seed + 31f, Time.time * speed * 0.23f) - 0.5f;
            if (Random.value < dipChance * Time.deltaTime) dip = 1f;
            dip = Mathf.MoveTowards(dip, 0f, Time.deltaTime * 5f);
            float k = 1f + (n * 0.7f + n2 * 1.3f) * amount - dip * 0.55f;
            lamp.intensity = baseIntensity * Mathf.Max(0.05f, k);
            if (emissive != null)
            {
                emissive.GetPropertyBlock(block);
                block.SetColor(EmissionId, emissiveColor * (emissiveIntensity * Mathf.Max(0.05f, k)));
                emissive.SetPropertyBlock(block);
            }
        }
    }
}
