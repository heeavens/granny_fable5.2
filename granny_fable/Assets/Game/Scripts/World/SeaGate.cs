using System.Collections;
using UnityEngine;

namespace GlukhoyMys
{
    // Winch button in the boathouse grotto. Needs power; raising the grille is heard everywhere.
    public class SeaGate : Interactable
    {
        public Transform grille;
        public Transform button;
        public float lift = 2.7f;
        public float seconds = 9f;

        bool moving;
        public bool Open { get; private set; }

        public override bool CanTarget => isActiveAndEnabled && !Open && !moving;

        public override string Prompt(PlayerInteraction player) =>
            GameManager.I.PowerOn ? Texts.WinchButton : Texts.WinchNoPower;

        public override void Interact(PlayerInteraction player)
        {
            if (moving || Open) return;
            if (!GameManager.I.PowerOn)
            {
                Sfx.Play("ui_back", 0.6f);
                UIManager.I.Toast(Texts.WinchNoPower, "Щиток в котельной.");
                return;
            }
            StartCoroutine(Raise());
        }

        IEnumerator Raise()
        {
            moving = true;
            Sfx.PlayAt("lever", transform.position, 1f, 2f, 18f);
            if (button != null) button.localPosition += button.InverseTransformDirection(transform.forward) * -0.015f;
            var motor = Sfx.CreateLoop("winch", transform, 0.9f, true, 3f, 30f, SfxBus.Sfx);
            Sfx.PlayAt("gate_grind", grille.position, 1f, 4f, 40f);
            Vector3 from = grille.localPosition, to = from + Vector3.up * lift;
            float noiseTimer = 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                grille.localPosition = Vector3.Lerp(from, to, Ease.InOutSine(t)) + Vector3.right * (Mathf.Sin(t * 90f) * 0.004f);
                noiseTimer -= Time.deltaTime;
                if (noiseTimer <= 0f)
                {
                    noiseTimer = 1f;
                    NoiseSystem.Emit(grille.position, 40f);
                }
                yield return null;
            }
            grille.localPosition = to;
            if (motor != null) Destroy(motor.gameObject);
            Sfx.PlayAt("code_ok", grille.position, 1f, 3f, 30f);
            Open = true;
            moving = false;
            UIManager.I.Toast("Решётка поднята", "Море открыто.");
        }
    }
}
