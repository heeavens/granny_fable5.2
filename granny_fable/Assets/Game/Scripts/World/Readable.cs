using UnityEngine;

namespace GlukhoyMys
{
    public class Readable : Interactable
    {
        public string title;
        [TextArea(4, 12)] public string body;
        public bool handwritten = true;

        public override string Prompt(PlayerInteraction player) => Texts.Read;

        public override void Interact(PlayerInteraction player)
        {
            Sfx.Play("paper", 0.8f);
            UIManager.I.ShowNote(title, body, handwritten);
        }
    }
}
