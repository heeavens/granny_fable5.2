using System.Collections.Generic;
using UnityEngine;

namespace GlukhoyMys
{
    // How lit the player is, 0 (pitch dark) to 1 (standing under a lamp or holding a lit flashlight).
    // Агата sees much further when the player is lit, so the shadows are a real hiding place.
    public static class Visibility
    {
        static readonly List<Light> lights = new List<Light>();
        static float nextRefresh, cachedAt = -1f, cached;
        static Vector3 cachedPos;

        const float OutdoorMoonlight = 0.3f;

        public static float OfPlayer(PlayerController player)
        {
            if (player.FlashlightOn) return 1f;
            Vector3 p = player.ChestPosition;
            if (Time.time - cachedAt < 0.15f && (p - cachedPos).sqrMagnitude < 0.04f) return cached;
            cachedAt = Time.time;
            cachedPos = p;
            cached = At(p, player.flashlight);
            return cached;
        }

        public static float At(Vector3 point, Light ignore)
        {
            if (Time.time >= nextRefresh) Refresh();
            float sum = 0f;
            foreach (var l in lights)
            {
                if (l == null || l == ignore || !l.isActiveAndEnabled || l.intensity <= 0f) continue;
                Vector3 lp = l.transform.position;
                Vector3 to = point - lp;
                float d = to.magnitude;
                if (d >= l.range) continue;
                if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.spotAngle * 0.5f) continue;
                float a = 1f - d / l.range;
                float c = l.intensity * a * a;
                if (c < 0.05f) continue;
                if (d > 0.3f && Physics.Linecast(lp, point, Layers.SightMask, QueryTriggerInteraction.Ignore)) continue;
                sum += c;
            }
            float baseLevel = 0f;
            var gm = GameManager.I;
            if (gm != null && gm.ambience != null && gm.ambience.ZoneAt(point) == Zone.Outdoor) baseLevel = OutdoorMoonlight;
            return 1f - (1f - baseLevel) * Mathf.Exp(-sum / 4f);
        }

        static void Refresh()
        {
            nextRefresh = Time.time + 2f;
            lights.Clear();
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional) continue;
                // Room fills stand in for ambient moonlight, glints only mark items, and Агата's own lantern
                // would make the dark useless against her: none of them count as lighting the player.
                if (l.name.StartsWith("Fill") || l.name == "Glint" || l.name == "GhostGlow" || l.name == "WifeLantern") continue;
                lights.Add(l);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            lights.Clear();
            nextRefresh = 0f;
            cachedAt = -1f;
        }
    }
}
