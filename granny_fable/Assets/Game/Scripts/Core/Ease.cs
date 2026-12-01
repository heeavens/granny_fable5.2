using System;
using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float InCubic(float t) => t * t * t;
        public static float OutCubic(float t) { t = 1f - t; return 1f - t * t * t; }
        public static float InOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) / 2f;

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        public static float OutElastic(float t)
        {
            const float c4 = 2f * Mathf.PI / 3f;
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        // Unscaled by default so shell and UI motion survives timeScale 0.
        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease = null, bool unscaled = true)
        {
            ease ??= OutCubic;
            if (duration <= 0f) { apply(1f); yield break; }
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / duration)
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }

        public static IEnumerator Wait(float seconds, bool unscaled = true)
        {
            for (float t = 0f; t < seconds; t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime) yield return null;
        }

        // Frame-rate independent exponential damping.
        public static float Damp(float current, float target, float sharpness, float dt) =>
            Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * dt));

        public static Vector3 Damp(Vector3 current, Vector3 target, float sharpness, float dt) =>
            Vector3.Lerp(current, target, 1f - Mathf.Exp(-sharpness * dt));

        public static Quaternion Damp(Quaternion current, Quaternion target, float sharpness, float dt) =>
            Quaternion.Slerp(current, target, 1f - Mathf.Exp(-sharpness * dt));
    }
}
