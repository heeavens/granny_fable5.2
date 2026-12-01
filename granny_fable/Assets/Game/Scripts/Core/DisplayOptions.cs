using System.Collections.Generic;
using UnityEngine;

namespace GlukhoyMys
{
    // Screen resolution choices. Only the height is stored, so the width always follows the aspect of the
    // display the game is on and a choice made on an external monitor still fits the laptop screen.
    public static class DisplayOptions
    {
        static readonly int[] Heights = { 720, 900, 1080, 1440, 1800, 2160 };

        // Largest size any API reports: on Retina screens some of them give points, not pixels.
        public static Vector2Int Native
        {
            get
            {
                var best = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
                var cur = Screen.currentResolution;
                if (cur.width * cur.height > best.x * best.y) best = new Vector2Int(cur.width, cur.height);
                foreach (var r in Screen.resolutions)
                    if (r.width * r.height > best.x * best.y) best = new Vector2Int(r.width, r.height);
                if (best.x <= 0 || best.y <= 0) best = new Vector2Int(1920, 1080);
                return best;
            }
        }

        // Heights below native, smallest first, then 0 for native.
        public static List<int> Choices()
        {
            int nativeH = Native.y;
            var list = new List<int>();
            foreach (int h in Heights)
                if (h < nativeH - 40) list.Add(h);
            list.Add(0);
            return list;
        }

        public static Vector2Int SizeFor(int height)
        {
            var n = Native;
            if (height <= 0 || height >= n.y) return n;
            int w = Mathf.RoundToInt(height * (float)n.x / n.y / 2f) * 2;
            return new Vector2Int(w, height);
        }

        public static string Name(int height)
        {
            var s = SizeFor(height);
            return s == Native ? "Родное" : $"{s.x} × {s.y}";
        }

        public static int Step(int current, int dir)
        {
            var list = Choices();
            int i = list.IndexOf(current);
            if (i < 0) i = list.Count - 1;
            i = ((i + dir) % list.Count + list.Count) % list.Count;
            return list[i];
        }

        public static void Apply()
        {
            var size = SizeFor(GameSettings.ResolutionHeight);
            if (GameSettings.Fullscreen)
            {
                Screen.SetResolution(size.x, size.y, FullScreenMode.FullScreenWindow);
            }
            else
            {
                // A window as tall as the display would slide under the menu bar and the dock.
                float fit = Mathf.Min(1f, 0.85f * Native.y / size.y);
                size = new Vector2Int(Mathf.RoundToInt(size.x * fit), Mathf.RoundToInt(size.y * fit));
                Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
            }
            Debug.Log($"[Display] native {Native.x}x{Native.y}, set {size.x}x{size.y}, fullscreen {GameSettings.Fullscreen}");
        }
    }
}
