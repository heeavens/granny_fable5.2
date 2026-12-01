using UnityEngine;

namespace GlukhoyMys
{
    public class Drawer : Interactable
    {
        public Vector3 slideAxis = Vector3.forward; // local to the parent
        public float distance = 0.32f;
        public float speed = 7f;
        public float noise = 3f;

        Vector3 closedPosition;
        float t, target;

        public bool IsOpen => target > 0.5f;

        void Awake() => closedPosition = transform.localPosition;

        public override string Prompt(PlayerInteraction player) => IsOpen ? Texts.Close : Texts.Open;

        public override void Interact(PlayerInteraction player)
        {
            target = IsOpen ? 0f : 1f;
            Sfx.PlayAt(IsOpen ? "drawer_open" : "drawer_close", transform.position, 0.7f, 1.5f, 14f);
            NoiseSystem.Emit(transform.position, noise);
        }

        void Update()
        {
            if (Mathf.Approximately(t, target)) return;
            t = Ease.Damp(t, target, speed, Time.deltaTime);
            if (Mathf.Abs(t - target) < 0.004f) t = target;
            transform.localPosition = closedPosition + slideAxis.normalized * (distance * t);
        }
    }
}
