using UnityEngine;

namespace GlukhoyMys
{
    public class CodeLock : Interactable
    {
        public int[] code = { 0, 0, 0, 0 };
        public GameObject[] hideOnSolved;
        public Rigidbody[] dropOnSolved;

        public bool Solved { get; private set; }
        public event System.Action<CodeLock> OnSolved;

        public override bool CanTarget => isActiveAndEnabled && !Solved;

        public override string Prompt(PlayerInteraction player) => Solved ? "" : $"{Texts.GateCode}. {Texts.EnterCode}";

        public override void Interact(PlayerInteraction player)
        {
            if (!Solved) UIManager.I.OpenCodeLock(this);
        }

        public bool Try(int[] digits)
        {
            for (int i = 0; i < code.Length; i++)
                if (digits[i] != code[i]) return false;
            Solved = true;
            Sfx.PlayAt("code_ok", transform.position, 1f, 2f, 18f);
            NoiseSystem.Emit(transform.position, 5f);
            foreach (var go in hideOnSolved) if (go != null) go.SetActive(false);
            foreach (var rb in dropOnSolved)
            {
                if (rb == null) continue;
                rb.transform.SetParent(null, true);
                rb.isKinematic = false;
            }
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            OnSolved?.Invoke(this);
            return true;
        }
    }
}
