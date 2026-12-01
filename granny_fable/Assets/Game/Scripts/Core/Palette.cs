using UnityEngine;

namespace GlukhoyMys
{
    // Art bible, single source of colour.
    // Style: grounded northern-coast horror: tarred wood, damp plaster and rust under kerosene light.
    // Mood: a cold storm outside, rare warm pools of lamp light inside; shadows stay deep blue, never dead black.
    public static class Palette
    {
        public static readonly Color Floor = Hex("#4A3B2C");          // tarred oak
        public static readonly Color Walls = Hex("#77715E");          // damp plaster
        public static readonly Color Trim = Hex("#3A2C20");           // stained pine
        public static readonly Color HunterPrimary = Hex("#6B6A4F");  // faded oilskin
        public static readonly Color HunterSkin = Hex("#A89F8C");     // drowned skin
        public static readonly Color Rust = Hex("#6A4630");           // props and metal
        public static readonly Color Shadow = Hex("#0E1620");         // storm blue
        public static readonly Color Amber = Hex("#FFB45A");          // kerosene accent
        public static readonly Color Danger = Hex("#C2322B");         // signal red
        public static readonly Color Cold = Hex("#9FB8D6");           // moon and lightning
        public static readonly Color Bone = Hex("#E6DFCF");           // text
        public static readonly Color Ink = Hex("#07090C");            // darkest value, scrims

        public static readonly Color LampLight = Hex("#FFB066");
        public static readonly Color BulbLight = Hex("#FFD9A0");
        public static readonly Color MoonLight = Hex("#7F9CC4");
        public static readonly Color FlareLight = Hex("#FF3A22");
        public static readonly Color GhostLight = Hex("#8FD0C8");
        public static readonly Color Fog = Hex("#0B1118");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static Color WithAlpha(this Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
