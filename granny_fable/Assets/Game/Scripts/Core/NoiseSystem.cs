using System;
using UnityEngine;

namespace GlukhoyMys
{
    public struct Noise
    {
        public Vector3 position;
        public float radius;
        public bool fromPlayer;
        public bool alarm;   // a scream or bang that carries through the whole house
    }

    // World noise bus: anything audible to the hunters goes through here.
    public static class NoiseSystem
    {
        public static event Action<Noise> OnNoise;

        // While thunder rolls, noises carry less far.
        public static float MaskUntil;

        const float WallMuffle = 0.5f;
        const float DoorMuffle = 0.6f;
        const float FurnitureMuffle = 0.8f;

        public static void Emit(Vector3 position, float radius, bool fromPlayer = true)
        {
            if (radius <= 0f) return;
            if (Time.time < MaskUntil) radius *= 0.45f;
            OnNoise?.Invoke(new Noise { position = position, radius = radius, fromPlayer = fromPlayer });
        }

        public static void Alarm(Vector3 position, float radius)
        {
            OnNoise?.Invoke(new Noise { position = position, radius = radius, fromPlayer = true, alarm = true });
        }

        // How much of a sound survives between two points: halved by every wall or floor in between.
        public static float Muffle(Vector3 from, Vector3 to, out int occluders)
        {
            occluders = 0;
            float muffle = 1f;
            Vector3 dir = to - from;
            float remaining = dir.magnitude;
            if (remaining < 0.01f) return 1f;
            dir /= remaining;
            Vector3 start = from;
            Vector3 lastHit = from + dir * -10f;
            int mask = Layers.SightMask;
            for (int i = 0; i < 6 && remaining > 0.02f; i++)
            {
                if (!Physics.Raycast(start, dir, out var hit, remaining, mask, QueryTriggerInteraction.Ignore)) break;
                // Faces closer than a wall's thickness belong to the same wall or floor slab.
                if (Vector3.Distance(hit.point, lastHit) > 0.35f)
                {
                    occluders++;
                    float m = hit.collider.gameObject.layer == Layers.Door ? DoorMuffle
                        : hit.collider is MeshCollider ? WallMuffle : FurnitureMuffle;
                    muffle *= m;
                    if (muffle < 0.06f) return muffle;
                }
                lastHit = hit.point;
                float step = hit.distance + 0.02f;
                start += dir * step;
                remaining -= step;
            }
            return muffle;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OnNoise = null;
            MaskUntil = 0f;
        }
    }
}
