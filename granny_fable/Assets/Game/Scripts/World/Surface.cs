using UnityEngine;

namespace GlukhoyMys
{
    public enum SurfaceKind { Wood, Stone, Gravel }

    public class Surface : MonoBehaviour
    {
        public SurfaceKind kind = SurfaceKind.Wood;
    }
}
