using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // Crank the well roller to bring the bucket (and whatever lies in it) up to the rim.
    public class WellController : Interactable
    {
        public Transform roller;
        public Transform bucket;
        public float raise = 1.7f;
        public float seconds = 4f;

        bool raised, moving;

        public override bool CanTarget => isActiveAndEnabled && !raised && !moving;

        public override string Prompt(PlayerInteraction player) => Texts.WellCrank;

        public override void Interact(PlayerInteraction player)
        {
            if (!raised && !moving) StartCoroutine(Raise());
        }

        IEnumerator Raise()
        {
            moving = true;
            Sfx.PlayAt("well_crank", transform.position, 1f, 2f, 22f);
            NoiseSystem.Emit(transform.position, 8f);
            Vector3 from = bucket.localPosition, to = from + Vector3.up * raise;
            Quaternion r0 = roller != null ? roller.localRotation : Quaternion.identity;
            yield return Ease.Tween(seconds, t =>
            {
                bucket.localPosition = Vector3.Lerp(from, to, t);
                if (roller != null) roller.localRotation = r0 * Quaternion.Euler(t * 1080f, 0f, 0f);
            }, Ease.InOutSine, false);
            Sfx.PlayAt("water_splash", bucket.position, 0.6f, 2f, 14f);
            raised = true;
            moving = false;
        }
    }
}
