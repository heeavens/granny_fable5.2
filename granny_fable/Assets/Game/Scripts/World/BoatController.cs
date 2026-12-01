using System.Collections.Generic;
using UnityEngine;

namespace GlukhoyMys
{
    // The motorboat: plug, fuel and starter cord, then an open sea gate.
    public class BoatController : Interactable
    {
        public UseSlot plug, fuel, cord;
        public SeaGate gate;
        float nextTry;

        bool Ready => plug.Used && fuel.Used && cord.Used;

        public override string Prompt(PlayerInteraction player)
        {
            if (!Ready)
            {
                var missing = new List<string>();
                if (!plug.Used) missing.Add("свечи");
                if (!fuel.Used) missing.Add("бензина");
                if (!cord.Used) missing.Add("шнура");
                return $"{Texts.MotorNeedsParts} {string.Join(", ", missing)}";
            }
            return gate != null && !gate.Open ? Texts.MotorGateClosed : Texts.StartMotor;
        }

        public override void Interact(PlayerInteraction player)
        {
            if (Time.time < nextTry) return;
            nextTry = Time.time + 1.2f;
            if (!Ready)
            {
                Sfx.Play("ui_back", 0.6f);
                return;
            }
            if (gate != null && !gate.Open)
            {
                // The motor would start, but there is nowhere to go: a wasted, loud pull.
                Sfx.PlayAt("starter_pull", transform.position, 1f, 3f, 26f);
                NoiseSystem.Emit(transform.position, 18f);
                UIManager.I.Toast(Texts.MotorGateClosed, "Лебёдка у ворот эллинга.");
                return;
            }
            GameManager.I.Escape(EscapeRoute.Boat);
        }
    }
}
