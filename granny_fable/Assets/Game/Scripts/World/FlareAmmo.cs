using UnityEngine;

namespace GlukhoyMys
{
    public class FlareAmmo : Interactable
    {
        public override string Prompt(PlayerInteraction player) => Texts.LoadFlare;

        public override void Interact(PlayerInteraction player)
        {
            player.AddFlare();
            Sfx.Play("pickup", 0.8f);
            Destroy(gameObject);
        }
    }
}
