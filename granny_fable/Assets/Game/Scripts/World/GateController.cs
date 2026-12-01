using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // The yard gate: every lock has to come off before it swings.
    public class GateController : Interactable
    {
        public UseSlot boards, chain, padlock;
        public CodeLock code;
        public UseSlot[] extra;
        public Transform leafL, leafR;
        float complainUntil;

        public int Remaining()
        {
            int n = 0;
            if (boards != null && !boards.Used) n++;
            if (chain != null && !chain.Used) n++;
            if (padlock != null && !padlock.Used) n++;
            if (code != null && !code.Solved) n++;
            if (extra != null)
                foreach (var e in extra)
                    if (e != null && e.gameObject.activeInHierarchy && !e.Used) n++;
            return n;
        }

        public override string Prompt(PlayerInteraction player)
        {
            int left = Remaining();
            return left == 0 ? Texts.GateOpen : $"{Texts.GateStillLocked}: {left}";
        }

        public override void Interact(PlayerInteraction player)
        {
            if (Remaining() > 0)
            {
                if (Time.time < complainUntil) return;
                complainUntil = Time.time + 1f;
                Sfx.PlayAt("door_locked", transform.position, 1f, 2f, 20f);
                Sfx.PlayAt("chain_rattle", transform.position, 0.8f, 2f, 20f);
                NoiseSystem.Emit(transform.position, 7f);
                return;
            }
            GameManager.I.Escape(EscapeRoute.Gate);
        }

        public IEnumerator Swing(float seconds)
        {
            Sfx.PlayAt("gate_creak", transform.position, 1f, 4f, 40f);
            Quaternion l0 = leafL.localRotation, r0 = leafR.localRotation;
            yield return Ease.Tween(seconds, t =>
            {
                leafL.localRotation = l0 * Quaternion.Euler(0f, -105f * t, 0f);
                leafR.localRotation = r0 * Quaternion.Euler(0f, 105f * t, 0f);
            }, Ease.InOutCubic);
        }
    }
}
