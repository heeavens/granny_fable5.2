using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // A signal flare: flies to its target, blinds a hunter it strikes, then burns out.
    public class FlareShot : MonoBehaviour
    {
        public Light glow;
        public Renderer core;
        public float flightSpeed = 55f;
        public float burnSeconds = 8f;
        public float peakIntensity = 60f;

        public void Launch(Vector3 from, Vector3 to, HunterAI struck)
        {
            StartCoroutine(Run(from, to, struck));
        }

        IEnumerator Run(Vector3 from, Vector3 to, HunterAI struck)
        {
            float flight = Mathf.Max(0.03f, Vector3.Distance(from, to) / flightSpeed);
            if (glow != null) glow.intensity = peakIntensity;
            for (float t = 0f; t < 1f; t += Time.deltaTime / flight)
            {
                transform.position = Vector3.Lerp(from, to, t);
                yield return null;
            }
            transform.position = to;
            if (struck != null) struck.Stun();
            // Anyone close enough to stare into it is blinded too.
            foreach (var h in HunterAI.All)
                if (h != struck && Vector3.Distance(h.EyePosition, to) < 3.5f &&
                    !Physics.Linecast(h.EyePosition, to, Layers.SightMask, QueryTriggerInteraction.Ignore))
                    h.Stun();

            var hiss = Sfx.CreateLoop("flare_burn", transform, 0.8f, true, 2f, 22f, SfxBus.Sfx);
            Vector3 baseScale = transform.localScale;
            for (float t = 0f; t < burnSeconds; t += Time.deltaTime)
            {
                float k = 1f - t / burnSeconds;
                float flick = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 25f, 3f);
                if (glow != null) glow.intensity = peakIntensity * k * flick;
                transform.localScale = baseScale * (0.4f + 0.6f * k);
                if (hiss != null) hiss.volume = 0.8f * k;
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
