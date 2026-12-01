using UnityEngine;

namespace GlukhoyMys
{
    public abstract class Interactable : MonoBehaviour
    {
        public float range = 2.3f;

        public virtual bool CanTarget => isActiveAndEnabled;

        // Text under the crosshair. Empty hides the prompt.
        public abstract string Prompt(PlayerInteraction player);

        public abstract void Interact(PlayerInteraction player);
    }
}
