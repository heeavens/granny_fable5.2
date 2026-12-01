using UnityEngine;

namespace GlukhoyMys
{
    // Slow orbit of the house for the title backdrop.
    public class TitleCamera : MonoBehaviour
    {
        public Transform pivot;
        public float radius = 26f;
        public float height = 7f;
        public float degreesPerSecond = 4f;
        public float startAngle = 200f;
        public float sweep = 70f;     // swings back and forth so the house never leaves frame
        public Vector3 lookOffset = new Vector3(0f, 3.5f, 0f);

        float t;

        void LateUpdate()
        {
            if (pivot == null) return;
            t += Time.unscaledDeltaTime;
            float angle = startAngle + Mathf.Sin(t * degreesPerSecond * Mathf.Deg2Rad * 360f / Mathf.Max(1f, sweep * 4f)) * sweep * 0.5f;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 pos = pivot.position + new Vector3(Mathf.Sin(rad) * radius, height + Mathf.Sin(t * 0.21f) * 0.4f, Mathf.Cos(rad) * radius);
            transform.position = pos;
            Vector3 target = pivot.position + lookOffset;
            // Frame the house on the right third so the menu has room on the left.
            Quaternion look = Quaternion.LookRotation(target - pos);
            transform.rotation = look * Quaternion.Euler(0f, -9f, 0f);
        }
    }
}
