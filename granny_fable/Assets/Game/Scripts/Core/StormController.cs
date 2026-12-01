using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // Moonlight, lightning, thunder and rain. Thunder briefly masks the player's noise.
    public class StormController : MonoBehaviour
    {
        public Light moon;
        public ParticleSystem rain;
        public Transform follow;
        public float moonBase = 0.3f;
        public float flashIntensity = 5f;
        public float minGap = 8f, maxGap = 24f;
        public float skyExposureBase = 0.5f;
        public float skyExposureFlash = 3f;
        public Color ambientSky, ambientEquator, ambientGround;

        float timer, flash, dim = 1f;
        bool dawn;
        Material sky;
        static readonly int ExposureId = Shader.PropertyToID("_Exposure");

        public float ThunderGain { get; set; } = 1f;

        void Start()
        {
            timer = Random.Range(4f, 9f);
            // Instance the skybox so runtime exposure changes never dirty the asset.
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
            }
        }

        public void SetDarker(bool darker) => dim = darker ? 0.55f : 1f;

        void Update()
        {
            if (!dawn)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    timer = Random.Range(minGap, maxGap);
                    StartCoroutine(Strike());
                }
                if (moon != null) moon.intensity = moonBase * dim + flash * flashIntensity;
                if (sky != null) sky.SetFloat(ExposureId, skyExposureBase * dim + flash * skyExposureFlash);
                float k = 1f + flash * 5f;
                RenderSettings.ambientSkyColor = ambientSky * (dim * k);
                RenderSettings.ambientEquatorColor = ambientEquator * (dim * k);
                RenderSettings.ambientGroundColor = ambientGround * dim;
            }
            if (rain != null && follow != null)
            {
                Vector3 p = follow.position;
                rain.transform.position = new Vector3(p.x, rain.transform.position.y, p.z);
            }
        }

        IEnumerator Strike()
        {
            // Aim the bolt light from a new direction each time so window shadows jump.
            if (moon != null && Random.value < 0.6f)
            {
                var e = moon.transform.eulerAngles;
                moon.transform.rotation = Quaternion.Euler(Random.Range(28f, 48f), e.y + Random.Range(-25f, 25f), 0f);
            }
            int flickers = Random.Range(2, 5);
            for (int i = 0; i < flickers; i++)
            {
                flash = Random.Range(0.55f, 1f);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.1f));
                flash = Random.Range(0.05f, 0.25f);
                yield return new WaitForSeconds(Random.Range(0.03f, 0.09f));
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                flash = Mathf.Lerp(0.25f, 0f, t);
                yield return null;
            }
            flash = 0f;
            yield return new WaitForSeconds(Random.Range(0.3f, 2.2f));
            Sfx.Play("thunder", Mathf.Clamp01(0.95f * ThunderGain), 0.06f, SfxBus.Ambient);
            NoiseSystem.MaskUntil = Time.time + 3.5f;
        }

        // After the escape: the storm breaks and the sky greys.
        public void SetDawn(Material dawnSky, Color lightColor, float lightIntensity)
        {
            dawn = true;
            StopAllCoroutines();
            flash = 0f;
            if (dawnSky != null)
            {
                sky = new Material(dawnSky);
                RenderSettings.skybox = sky;
                sky.SetFloat(ExposureId, 0.42f);
            }
            if (moon != null)
            {
                moon.color = lightColor;
                moon.intensity = lightIntensity;
                moon.transform.rotation = Quaternion.Euler(14f, 120f, 0f);
            }
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.40f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.31f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.08f);
            RenderSettings.fogColor = new Color(0.30f, 0.34f, 0.38f);
            RenderSettings.fogDensity = 0.022f;
            if (rain != null)
            {
                var emission = rain.emission;
                emission.rateOverTimeMultiplier *= 0.15f;
            }
        }
    }
}
