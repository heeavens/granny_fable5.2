using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GlukhoyMys
{
    // Small factory for palette-styled uGUI elements, all built in code.
    public static class UIKit
    {
        public static TMP_FontAsset Display, Body, Bold, Hand;
        static Sprite softVignette, softDot, ring, noise;

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        // Anchor to a normalized point with a pixel size and offset.
        public static RectTransform Place(this RectTransform rt, Vector2 anchor, Vector2 size, Vector2 offset, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        public static UnityEngine.UI.Image Image(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = raycast;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TMP_FontAsset font = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font != null ? font : Body;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static CanvasGroup Group(GameObject go)
        {
            var g = go.GetComponent<CanvasGroup>();
            return g != null ? g : go.AddComponent<CanvasGroup>();
        }

        // Text-only menu button: bone text, amber with a marker on hover.
        public static UnityEngine.UI.Button Button(string name, Transform parent, string label, float size, Action onClick,
            TextAlignmentOptions align = TextAlignmentOptions.Left, float width = 520f)
        {
            var rt = Rect(name, parent);
            rt.sizeDelta = new Vector2(width, size * 1.7f);
            var hit = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            hit.color = new Color(0, 0, 0, 0);
            hit.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = UnityEngine.UI.Selectable.Transition.None;
            var text = Text("Label", rt, label, size, Palette.Bone, Body, align);
            text.rectTransform.Stretch();
            var hover = rt.gameObject.AddComponent<UIHover>();
            hover.label = text;
            hover.baseText = label;
            hover.leftMarker = align == TextAlignmentOptions.Left;
            btn.onClick.AddListener(() =>
            {
                Sfx.Play("ui_click", 0.7f);
                onClick?.Invoke();
            });
            return btn;
        }

        public static Sprite Vignette()
        {
            if (softVignette != null) return softVignette;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, d));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels32(px);
            tex.Apply();
            softVignette = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return softVignette;
        }

        public static Sprite Dot()
        {
            if (softDot != null) return softDot;
            softDot = Radial(64, d => 1f - Edge(0.55f, 0.95f, d));
            return softDot;
        }

        public static Sprite Ring()
        {
            if (ring != null) return ring;
            ring = Radial(96, d => Edge(0.62f, 0.72f, d) * (1f - Edge(0.86f, 0.96f, d)));
            return ring;
        }

        static float Edge(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static Sprite Radial(int n, Func<float, float> alpha)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(Mathf.Sqrt(dx * dx + dy * dy))));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        // Blotchy paper/grime texture for panels.
        public static Sprite Grime()
        {
            if (noise != null) return noise;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float a = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) * 0.6f + Mathf.PerlinNoise(x * 0.09f + 7f, y * 0.09f + 3f) * 0.3f +
                          Mathf.PerlinNoise(x * 0.5f, y * 0.5f) * 0.1f;
                float v = Mathf.Lerp(0.72f, 1f, a);
                px[y * n + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels32(px);
            tex.Apply();
            noise = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return noise;
        }
    }
}
