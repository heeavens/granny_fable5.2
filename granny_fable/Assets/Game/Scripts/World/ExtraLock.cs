using UnityEngine;

namespace GlukhoyMys
{
    // An optional lock that only exists when "Больше замков" is on.
    public class ExtraLock : MonoBehaviour
    {
        public UseSlot slot;
        public Door door;

        public void Activate(bool on)
        {
            if (!on)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);
            if (door == null || slot == null) return;
            door.Blockers++;
            slot.OnUsed += _ => door.Blockers--;
        }
    }
}
