using UnityEngine;
using UnityEngine.InputSystem;

namespace GlukhoyMys
{
    public class PlayerInteraction : MonoBehaviour
    {
        public PlayerController Controller;
        public Camera cam;
        public Transform hand;          // child of the camera, items are parented here
        public FlareShot flareTemplate; // inactive scene object, cloned per shot
        public int maxFlares = 3;

        Interactable target;
        Vector3 handRest;
        Vector2 sway;
        float handKick;

        public ItemPickup Held { get; private set; }
        public int Flares { get; private set; }

        void Awake()
        {
            if (hand != null) handRest = hand.localPosition;
        }

        public bool Holding(ItemId id) => Held != null && Held.id == id;

        void Update()
        {
            var gm = GameManager.I;
            var ui = UIManager.I;
            if (gm == null || ui == null) return;
            if (gm.State != GameState.Playing || Controller.Frozen)
            {
                target = null;
                ui.SetPrompt("", false);
                return;
            }

            FindTarget();
            ui.SetPrompt(target != null ? target.Prompt(this) : "", target != null);

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame && target != null) target.Interact(this);
                if (kb.gKey.wasPressedThisFrame && !Controller.IsHidden) Drop();
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Holding(ItemId.FlareGun) && !Controller.IsHidden) Fire();

            AnimateHand();
        }

        void FindTarget()
        {
            if (Controller.IsHidden)
            {
                target = Controller.CurrentHiding;
                return;
            }
            target = null;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            const float reach = 2.6f;
            if (Physics.Raycast(ray, out var hit, reach, Layers.InteractMask, QueryTriggerInteraction.Ignore))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.CanTarget && hit.distance <= it.range) { target = it; return; }
            }
            // Small things are hard to hit with a thin ray: widen the search.
            if (Physics.SphereCast(ray, 0.11f, out hit, reach, LayerMask.GetMask(Layers.InteractName), QueryTriggerInteraction.Ignore))
            {
                var it = hit.collider.GetComponentInParent<Interactable>();
                if (it != null && it.CanTarget && hit.distance <= it.range &&
                    !Physics.Linecast(cam.transform.position, hit.point, Layers.SightMask, QueryTriggerInteraction.Ignore))
                    target = it;
            }
        }

        public void PickUp(ItemPickup item)
        {
            if (item == null || item == Held) return;
            if (Held != null)
            {
                // Swap: the old item takes the new one's place.
                var old = Held;
                Held = null;
                old.OnDropped(item.transform.position + Vector3.up * 0.03f, item.transform.rotation, Vector3.zero);
            }
            Held = item;
            item.OnPicked(hand);
            handKick = 1f;
            Sfx.Play("pickup", 0.7f);
            UIManager.I.SetHeld(item.id, Flares);
            UIManager.I.Toast(Texts.ItemName(item.id), Texts.ItemHint(item.id));
        }

        public void ConsumeHeld()
        {
            if (Held == null) return;
            Destroy(Held.gameObject);
            Held = null;
            UIManager.I.SetHeld(ItemId.None, Flares);
        }

        public void Drop()
        {
            if (Held == null) return;
            Vector3 origin = cam.transform.position;
            Vector3 dir = cam.transform.forward;
            float dist = 0.65f;
            if (Physics.SphereCast(origin, 0.12f, dir, out var hit, dist + 0.15f, Layers.SightMask, QueryTriggerInteraction.Ignore))
                dist = Mathf.Max(0.1f, hit.distance - 0.15f);
            Vector3 pos = origin + dir * dist - Vector3.up * 0.2f;
            // Crouching sets the item down quietly, standing tosses it.
            Vector3 vel = Controller.IsCrouching ? dir * 0.3f : dir * 1.8f + Vector3.up * 0.6f;
            if (Controller.IsCrouching) pos.y = Mathf.Min(pos.y, transform.position.y + 0.3f);
            var item = Held;
            Held = null;
            item.OnDropped(pos, item.transform.rotation, vel);
            UIManager.I.SetHeld(ItemId.None, Flares);
        }

        // Used when the player is caught: whatever was in hand stays where it fell.
        public void DropSilently()
        {
            if (Held == null) return;
            var item = Held;
            Held = null;
            item.OnDropped(transform.position + Vector3.up * 0.25f + transform.forward * 0.3f, item.transform.rotation, Vector3.zero);
            UIManager.I.SetHeld(ItemId.None, Flares);
        }

        public void AddFlare()
        {
            Flares = Mathf.Min(maxFlares, Flares + 1);
            UIManager.I.SetHeld(Held != null ? Held.id : ItemId.None, Flares);
            UIManager.I.Toast("Сигнальный патрон", Holding(ItemId.FlareGun) ? $"Патронов: {Flares}" : Texts.FlareNeedGun);
        }

        void Fire()
        {
            if (Flares <= 0)
            {
                Sfx.Play("ui_click", 0.7f);
                UIManager.I.Toast(Texts.FlareEmpty, "");
                return;
            }
            Flares--;
            UIManager.I.SetHeld(ItemId.FlareGun, Flares);
            handKick = 1.6f;
            Controller.AddTrauma(0.45f);
            Sfx.Play("flare_shot", 1f);
            NoiseSystem.Emit(transform.position, 35f);

            Vector3 origin = cam.transform.position + cam.transform.forward * 0.4f;
            Vector3 dir = cam.transform.forward;
            Vector3 end = origin + dir * 40f;
            HunterAI struck = null;
            int mask = Layers.SightMask | LayerMask.GetMask(Layers.HunterName);
            if (Physics.SphereCast(origin, 0.25f, dir, out var hit, 40f, mask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point - dir * 0.12f;
                struck = hit.collider.GetComponentInParent<HunterAI>();
            }
            if (flareTemplate != null)
            {
                var shot = Instantiate(flareTemplate, origin, Quaternion.identity);
                shot.gameObject.SetActive(true);
                shot.Launch(origin, end, struck);
            }
            else if (struck != null) struck.Stun();
        }

        void AnimateHand()
        {
            if (hand == null) return;
            var mouse = Mouse.current;
            Vector2 delta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(delta * 0.0009f, 0.035f), 1f - Mathf.Exp(-10f * Time.deltaTime));
            handKick = Mathf.MoveTowards(handKick, 0f, Time.deltaTime * 4f);
            float breathe = Mathf.Sin(Time.time * 1.7f) * 0.004f;
            float walk = Controller.IsMoving ? Mathf.Sin(Time.time * 9f) * 0.006f : 0f;
            hand.localPosition = handRest + new Vector3(-sway.x, -sway.y + breathe + walk - handKick * 0.05f, -handKick * 0.04f);
            hand.localRotation = Quaternion.Euler(sway.y * 60f - handKick * 9f, -sway.x * 60f, 0f);
        }
    }
}
