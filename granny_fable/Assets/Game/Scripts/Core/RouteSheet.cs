using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace GlukhoyMys
{
    // Writes the exact route for the current run to "Маршрут.html" next to the game. It lives outside the game
    // window, so a player recording a video can keep it on another screen. The page reloads itself every 2 s.
    public class RouteSheet : MonoBehaviour
    {
        const string FileName = "Маршрут.html";

        string path, lastHtml;
        float nextWrite;
        readonly Dictionary<ItemId, ItemSpot> homes = new Dictionary<ItemId, ItemSpot>();

        public string PathOnDisk => path;

        void Start()
        {
            // .app/Contents in a macOS build, Assets in the editor: the page goes one folder above the app or project.
            var appDir = Directory.GetParent(Application.dataPath);
            path = Path.Combine(appDir.Parent != null ? appDir.Parent.FullName : appDir.FullName, FileName);
        }

        void Update()
        {
            if (Time.unscaledTime < nextWrite) return;
            nextWrite = Time.unscaledTime + 1f;
            var gm = GameManager.I;
            if (gm == null || path == null) return;
            bool inRun = gm.State != GameState.Title;
            Write(inRun ? Route(gm) : Page("<p>Начните ночь: здесь появится точный маршрут для этой партии.</p>"));
        }

        void Write(string html)
        {
            if (html == lastHtml) return;
            lastHtml = html;
            try { File.WriteAllText(path, html, Encoding.UTF8); }
            catch (IOException e) { Debug.LogWarning($"[RouteSheet] cannot write {path}: {e.Message}"); }
            catch (System.UnauthorizedAccessException e) { Debug.LogWarning($"[RouteSheet] cannot write {path}: {e.Message}"); }
        }

        string Route(GameManager gm)
        {
            foreach (var item in gm.items)
                if (item != null && item.Home != null) homes[item.id] = item.Home;

            var sb = new StringBuilder();
            var code = gm.DebugCode;
            sb.Append("<p class='code'>Код ворот: ").Append(string.Join(" ", code)).Append("</p>");
            sb.Append("<p class='tip'>В руках только один предмет. Взяли, использовали, вернулись за следующим. " +
                      "Галочки ставятся сами, когда вы берёте предмет.</p>");

            sb.Append("<h2>Через ворота (быстрее)</h2><ol>");
            bool nowShown = false;
            foreach (var id in Plan(ItemId.KeyFrontDoor, ItemId.Crowbar, ItemId.BoltCutters, ItemId.KeyPadlock))
                Step(sb, gm, id, ref nowShown);
            var gate = gm.gate;
            bool boards = gate != null && gate.boards != null && gate.boards.Used;
            bool chain = gate != null && gate.chain != null && gate.chain.Used;
            bool pad = gate != null && gate.padlock != null && gate.padlock.Used;
            bool coded = gate != null && gate.code != null && gate.code.Solved;
            Line(sb, boards && chain && pad && coded, ref nowShown,
                "<b>Ворота</b>: по дорожке от крыльца прямо. " +
                Mark("доски (гвоздодёр)", boards) + ", " + Mark("цепь (болторез)", chain) + ", " +
                Mark("замок (ржавый ключ)", pad) + ", " + Mark($"код {string.Join(" ", code)}", coded) + ".");
            sb.Append("</ol>");

            sb.Append("<h2>На лодке</h2><ol>");
            nowShown = true; // only the first route gets a highlighted current step
            foreach (var id in Plan(ItemId.Fuse, ItemId.KeyBoathouse, ItemId.SparkPlug, ItemId.FuelCan, ItemId.StarterCord))
                Step(sb, gm, id, ref nowShown);
            Line(sb, false, ref nowShown,
                "<b>Грот</b>: поставьте свечу, залейте бензин, накиньте шнур, нажмите кнопку лебёдки, заведите мотор.");
            sb.Append("</ol>");

            sb.Append("<h2>По желанию</h2><ol>");
            Step(sb, gm, ItemId.Locket, ref nowShown);
            sb.Append("</ol>");
            return Page(sb.ToString());
        }

        // Items in pick-up order: whatever opens the way to an item comes before it.
        List<ItemId> Plan(params ItemId[] goals)
        {
            var order = new List<ItemId>();
            var seen = new HashSet<ItemId>();
            foreach (var g in goals) Need(g, order, seen);
            return order;
        }

        void Need(ItemId id, List<ItemId> order, HashSet<ItemId> seen)
        {
            if (id == ItemId.None || !seen.Add(id)) return;
            if (homes.TryGetValue(id, out var spot) && spot != null)
            {
                Need(spot.requires, order, seen);
                if (GameSettings.ExtraLocks) Need(spot.requiresExtra, order, seen);
            }
            order.Add(id);
        }

        void Step(StringBuilder sb, GameManager gm, ItemId id, ref bool nowShown)
        {
            ItemPickup item = null;
            foreach (var it in gm.items)
                if (it != null && it.id == id) { item = it; break; }
            bool taken = item == null || !item.AtHome;
            string where = homes.TryGetValue(id, out var spot) && spot != null && !string.IsNullOrEmpty(spot.where) ? spot.where : "место неизвестно";
            string state = item == null ? " (использован)" : item.IsHeld ? " (в руках)" : taken ? " (вы его где-то оставили)" : "";
            Line(sb, taken, ref nowShown, $"<b>{Texts.ItemName(id)}</b>{state}: {where}. <span class='use'>{Use(id)}</span>");
        }

        static void Line(StringBuilder sb, bool done, ref bool nowShown, string text)
        {
            string cls = done ? "done" : !nowShown ? "now" : "";
            if (!done && !nowShown) nowShown = true;
            sb.Append("<li class='").Append(cls).Append("'>").Append(done ? "✓ " : "").Append(text).Append("</li>");
        }

        static string Mark(string text, bool done) => done ? $"<s>{text}</s> ✓" : text;

        static string Use(ItemId id) => id switch
        {
            ItemId.KeyNursery => "Открывает детскую на 2 этаже.",
            ItemId.Screwdriver => GameSettings.ExtraLocks
                ? "Снимает решётку вентиляции в подвале и накладку на двери детской."
                : "Снимает решётку вентиляции в подвальной прачечной.",
            ItemId.KeySafe => "Открывает сейф в спальне хозяев.",
            ItemId.KeyFrontDoor => "Открывает входную дверь на 1 этаже, выход во двор.",
            ItemId.Crowbar => "Вскрывает ящик в подвале и отрывает доски на воротах.",
            ItemId.BoltCutters => GameSettings.ExtraLocks
                ? "Перекусывает цепи на воротах, сарае и двери в грот."
                : "Перекусывает цепь на воротах.",
            ItemId.KeyPadlock => "Открывает навесной замок на воротах.",
            ItemId.KeyBoathouse => "Открывает дверь в грот в подвале.",
            ItemId.Fuse => "Вставьте в пустое гнездо щитка в подвале: заработает лебёдка в гроте.",
            ItemId.SparkPlug => "Ставится в мотор лодки.",
            ItemId.FuelCan => "Заливается в бак лодки.",
            ItemId.StarterCord => "Накидывается на маховик мотора.",
            ItemId.Locket => "Положите на крест Марьи в подвале: она перестанет появляться.",
            _ => ""
        };

        static string Page(string body) =>
            "<!doctype html><html lang='ru'><head><meta charset='utf-8'><meta http-equiv='refresh' content='2'>" +
            "<title>Маршрут · Глухой мыс</title><style>" +
            "body{background:#15120f;color:#e8dfcf;font:18px/1.5 -apple-system,Helvetica,Arial,sans-serif;margin:24px auto;max-width:780px;padding:0 16px}" +
            "h1{font-size:22px;margin:0 0 8px}h2{font-size:18px;margin:24px 0 6px;color:#e0a650}" +
            ".code{font-size:30px;font-weight:700;color:#e0a650;letter-spacing:3px;margin:8px 0}" +
            ".tip{opacity:.65;font-size:15px}ol{padding-left:24px}li{margin:8px 0}" +
            ".done{opacity:.4}.now{background:#2a2118;border-left:3px solid #e0a650;padding:4px 8px;margin-left:-11px}" +
            ".use{opacity:.75}s{opacity:.6}" +
            "</style></head><body><h1>Маршрут для этой партии</h1>" + body + "</body></html>";
    }
}
