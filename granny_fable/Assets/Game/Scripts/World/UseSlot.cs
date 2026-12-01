using UnityEngine;

namespace GlukhoyMys
{
    // "Use item X here": a lock, a socket, a nailed board. Reports once when satisfied.
    public class UseSlot : Interactable
    {
        public ItemId required = ItemId.None;
        public bool consume = true;
        public string label;        // what the player is looking at, e.g. "Цепь"
        public string usePrompt = Texts.Use;
        public string sfx;
        public float noise = 6f;
        public GameObject[] hideOnUse;
        public GameObject[] showOnUse;
        public Rigidbody[] dropOnUse;   // parts that fall away
        public Vector3 dropImpulse = new Vector3(0f, 0.6f, -1.2f);
        public bool disableColliderOnUse = true;

        public bool Used { get; private set; }
        public event System.Action<UseSlot> OnUsed;

        public override bool CanTarget => isActiveAndEnabled && !Used;

        public override string Prompt(PlayerInteraction player)
        {
            if (Used) return "";
            if (required == ItemId.None || player.Holding(required)) return usePrompt;
            return string.IsNullOrEmpty(label) ? Texts.ItemNeed(required) : $"{label}. {Texts.ItemNeed(required)}";
        }

        public override void Interact(PlayerInteraction player)
        {
            if (Used) return;
            if (required != ItemId.None && !player.Holding(required))
            {
                Sfx.Play("ui_back", 0.5f);
                return;
            }
            if (required != ItemId.None && consume) player.ConsumeHeld();
            Complete();
        }

        public void Complete()
        {
            if (Used) return;
            Used = true;
            if (!string.IsNullOrEmpty(sfx)) Sfx.PlayAt(sfx, transform.position, 1f, 2f, 22f);
            NoiseSystem.Emit(transform.position, noise);
            foreach (var go in hideOnUse) if (go != null) go.SetActive(false);
            foreach (var go in showOnUse) if (go != null) go.SetActive(true);
            foreach (var rb in dropOnUse)
            {
                if (rb == null) continue;
                rb.transform.SetParent(null, true);
                rb.isKinematic = false;
                rb.AddForce(transform.TransformDirection(dropImpulse) + Random.insideUnitSphere * 0.3f, ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.VelocityChange);
            }
            if (disableColliderOnUse)
                foreach (var c in GetComponents<Collider>()) c.enabled = false;
            OnUsed?.Invoke(this);
        }
    }
}
