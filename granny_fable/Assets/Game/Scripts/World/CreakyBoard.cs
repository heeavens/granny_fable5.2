using UnityEngine;

namespace GlukhoyMys
{
    // A loose floorboard: stepping on it upright is heard across the house.
    public class CreakyBoard : MonoBehaviour
    {
        public float noise = 12f;
        float nextTime;

        void OnTriggerEnter(Collider other)
        {
            if (Time.time < nextTime) return;
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.IsCrouching || !player.IsMoving) return;
            nextTime = Time.time + 2.5f;
            Sfx.PlayAt("step_creak", transform.position, 1f, 2f, 24f);
            NoiseSystem.Emit(transform.position, noise);
        }
    }
}
