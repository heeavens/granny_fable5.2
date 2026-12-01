using UnityEngine;

namespace GlukhoyMys
{
    [RequireComponent(typeof(Rigidbody))]
    public class ItemPickup : Interactable
    {
        public ItemId id;
        public string spotGroup;
        public Vector3 holdPosition = new Vector3(0.26f, -0.24f, 0.48f);
        public Vector3 holdEuler;
        public bool metallic;
        public float dropNoise = 10f;
        public Light glint;   // faint halo so the item can be found in the dark

        Rigidbody body;
        Collider[] colliders;
        Vector3 baseScale;
        float lastImpact;
        int restLayer;

        public bool IsHeld { get; private set; }
        public ItemSpot Home { get; private set; }  // where this run placed it
        public bool AtHome => Home != null && transform.parent == Home.transform;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
            baseScale = transform.localScale;
            restLayer = gameObject.layer;
        }

        public override string Prompt(PlayerInteraction player) => Texts.Take(Texts.ItemName(id));

        public override void Interact(PlayerInteraction player) => player.PickUp(this);

        public void PlaceAt(Transform spot)
        {
            IsHeld = false;
            Home = spot.GetComponent<ItemSpot>();
            transform.SetParent(spot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            body.isKinematic = true;
            foreach (var c in colliders) c.enabled = true;
        }

        public void OnPicked(Transform hand)
        {
            IsHeld = true;
            body.isKinematic = true;
            foreach (var c in colliders) c.enabled = false;
            transform.SetParent(hand, false);
            transform.localPosition = holdPosition;
            transform.localRotation = Quaternion.Euler(holdEuler);
            Layers.SetLayerRecursive(gameObject, Layers.Held);
            if (glint != null) glint.enabled = false;
        }

        public void OnDropped(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            IsHeld = false;
            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = baseScale;
            Layers.SetLayerRecursive(gameObject, restLayer);
            foreach (var c in colliders) c.enabled = true;
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 2f;
            lastImpact = Time.time;
            if (glint != null) glint.enabled = true;
        }

        void Update()
        {
            // Anything that slips out of the world comes back to the player's feet.
            if (IsHeld || body.isKinematic || transform.position.y > -40f) return;
            var gm = GameManager.I;
            if (gm == null || gm.Player == null) return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            transform.position = gm.Player.transform.position + gm.Player.transform.forward * 0.6f + Vector3.up * 0.4f;
        }

        void OnCollisionEnter(Collision collision)
        {
            if (IsHeld || body.isKinematic) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < 1.1f || Time.time - lastImpact < 0.2f) return;
            lastImpact = Time.time;
            float strength = Mathf.InverseLerp(1.1f, 5f, speed);
            Sfx.PlayAt(metallic ? "drop_metal" : "drop_wood", transform.position, Mathf.Lerp(0.35f, 1f, strength), 2f, 22f);
            NoiseSystem.Emit(transform.position, Mathf.Lerp(3.5f, dropNoise, strength));
        }
    }
}
