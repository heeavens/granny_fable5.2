using UnityEngine;

namespace GlukhoyMys
{
    // Slides a material's base map: slow swell on the sea, drifting fog cards.
    public class UvScroll : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0.01f, 0.006f);
        Material mat;
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

        void Start()
        {
            var r = GetComponent<Renderer>();
            if (r != null) mat = r.material;
        }

        void Update()
        {
            if (mat != null) mat.SetTextureOffset(BaseMap, speed * Time.time);
        }
    }
}
