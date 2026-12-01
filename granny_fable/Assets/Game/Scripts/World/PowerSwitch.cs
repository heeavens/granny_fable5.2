using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // Knife switch on the boiler-room fuse box. Dead until the missing fuse is back.
    public class PowerSwitch : Interactable
    {
        public UseSlot fuseSlot;
        public Transform lever;
        public Vector3 onEuler = new Vector3(-115f, 0f, 0f);

        public override bool CanTarget => isActiveAndEnabled && !GameManager.I.PowerOn;

        public override string Prompt(PlayerInteraction player) => fuseSlot != null && fuseSlot.Used ? Texts.PullLever : Texts.LeverDead;

        public override void Interact(PlayerInteraction player)
        {
            if (GameManager.I.PowerOn) return;
            if (fuseSlot != null && !fuseSlot.Used)
            {
                Sfx.PlayAt("lever", transform.position, 0.6f, 2f, 14f);
                return;
            }
            StartCoroutine(Throw());
        }

        IEnumerator Throw()
        {
            GameManager.I.SetPower(true);
            Sfx.PlayAt("lever", transform.position, 1f, 2f, 20f);
            Sfx.PlayAt("power_on", transform.position, 1f, 3f, 26f);
            NoiseSystem.Emit(transform.position, 12f);
            if (lever == null) yield break;
            Quaternion from = lever.localRotation, to = from * Quaternion.Euler(onEuler);
            yield return Ease.Tween(0.25f, t => lever.localRotation = Quaternion.Slerp(from, to, t), Ease.OutBack, false);
        }
    }
}
