using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace GlukhoyMys
{
    // Automated checks of hunter behaviour. Started from the editor (AITestHarness.Run) or with
    // "-aitest" on a build's command line; it never runs in normal play.
    public class AITestHarness : MonoBehaviour
    {
        public static string Report = "";
        public static bool Done;
        static readonly StringBuilder log = new StringBuilder();

        GameManager gm;
        PlayerController pc;
        PlayerInteraction pi;

        static readonly Vector3 GuestWardrobe = new Vector3(12.6f, 3.1f, 7.42f);

        public static void Run(string only = null)
        {
            Done = false;
            Report = "";
            log.Clear();
            var go = new GameObject("AITestHarness");
            go.AddComponent<AITestHarness>().only = only;
        }

        string only;

        void Log(string s)
        {
            log.AppendLine(s);
            Report = log.ToString();
            Debug.Log("[AITest] " + s);
        }

        bool Want(string name) => string.IsNullOrEmpty(only) || only.Contains(name);

        IEnumerator Start()
        {
            gm = GameManager.I;
            pc = gm.Player;
            pi = gm.Interaction;
            if (gm.ghost != null) gm.ghost.gameObject.SetActive(false);
            yield return null;

            if (Want("tuning")) Tuning();
            if (Want("grace")) yield return Grace();
            if (Want("hearing")) yield return Hearing();
            if (Want("sight")) yield return Sight();
            if (Want("unseen"))
            {
                yield return HideUnseen(Difficulty.Easy, 2);
                yield return HideUnseen(Difficulty.Normal, 3);
                yield return HideUnseen(Difficulty.Hard, 2);
            }
            if (Want("seen"))
            {
                yield return HideSeen(Difficulty.Nightmare, 1);
                yield return HideSeen(Difficulty.Easy, 3);
            }
            if (Want("escape"))
            {
                yield return Escape(Difficulty.Easy);
                yield return Escape(Difficulty.Normal);
                yield return Escape(Difficulty.Nightmare);
            }
            if (Want("soak")) yield return Soak(Difficulty.Normal, 70f);

            pc.debugMove = Vector2.zero;
            Log("DONE");
            Done = true;
        }

        // ---------------------------------------------------------------- helpers

        void Reset(Difficulty d, bool awake, bool withWife)
        {
            pc.debugMove = Vector2.zero;
            gm.DebugResetNight(d, awake);
            if (!withWife && gm.wife != null) gm.wife.gameObject.SetActive(false);
            foreach (var door in Door.All)
                if (door.name.StartsWith("Door_") && !door.locked) door.Open(door.transform.position + door.transform.forward * 0.5f, false);
        }

        static HidingSpot SpotNear(Vector3 p)
        {
            HidingSpot best = null;
            float bd = 999f;
            foreach (var h in HidingSpot.All)
            {
                float d = Vector3.Distance(h.transform.position, p);
                if (d < bd) { bd = d; best = h; }
            }
            return best;
        }

        static float YawTo(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        static string Short(HunterState s) => s.ToString();

        // Walks (or sprints) the player along the navmesh to a target.
        IEnumerator WalkTo(Vector3 target, bool sprint, float timeout, System.Func<bool> stop)
        {
            var path = new NavMeshPath();
            NavMesh.SamplePosition(pc.transform.position, out var a, 1.5f, NavMesh.AllAreas);
            NavMesh.SamplePosition(target, out var b, 1.5f, NavMesh.AllAreas);
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) yield break;
            float t0 = Time.time;
            for (int i = 1; i < path.corners.Length; i++)
            {
                Vector3 c = path.corners[i];
                float lastProgress = Time.time, best = 999f;
                while (true)
                {
                    if (stop != null && stop()) { pc.debugMove = Vector2.zero; yield break; }
                    Vector3 d = c - pc.transform.position;
                    d.y = 0f;
                    if (d.magnitude < 0.35f) break;
                    if (d.magnitude < best - 0.05f) { best = d.magnitude; lastProgress = Time.time; }
                    if (Time.time - lastProgress > 1.5f || Time.time - t0 > timeout) break;
                    pc.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
                    pc.debugMove = new Vector2(0f, 1f);
                    pc.debugSprint = sprint;
                    yield return null;
                }
                if (Time.time - t0 > timeout) break;
            }
            pc.debugMove = Vector2.zero;
        }

        // ---------------------------------------------------------------- scenarios

        void Tuning()
        {
            foreach (Difficulty d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard, Difficulty.Nightmare })
            {
                GameSettings.Difficulty = d;
                var t = GameSettings.Tune;
                float walkOpen = 4.5f * t.hearing, sprintOpen = 11f * t.hearing;
                float wifeDetect = Mathf.Lerp(0.45f, 2.2f, 4f / t.wifeSightLit) * t.detectTime;
                Log($"tuning {d}: grace {t.grace:0}s | keeper walk/chase {1.3f * t.speed:0.00}/{3.0f * t.speed:0.00} wife {1.4f * t.speed:0.00}/{3.2f * t.speed:0.00} (player 2.5/4.5) | " +
                    $"keeper hears walk {walkOpen:0.0}m (wall {walkOpen * 0.5f:0.0}) sprint {sprintOpen:0.0}m (wall {sprintOpen * 0.5f:0.0}) | " +
                    $"keeper sees {t.keeperSight:0.0}m, wife {t.wifeSightDark:0.0}m dark/{t.wifeSightLit:0.0}m lit, wife notices you at 4m in light in {wifeDetect:0.0}s | " +
                    $"reaction {t.reaction:0.00}s, loses you after {t.loseSight:0}s, seen-hiding catch {t.sawHideCatch:P0}, blind search catch {t.searchCatch:P0} x{t.spotChecks}");
            }
        }

        IEnumerator Grace()
        {
            Reset(Difficulty.Normal, false, true);
            var k = gm.keeper;
            var w = gm.wife;
            // Stand right in front of Агата in the lit kitchen and stamp next to Ефим.
            Vector3 wp = w.transform.position;
            pc.Teleport(wp + w.transform.forward * 2f, YawTo(wp + w.transform.forward * 2f, wp));
            for (float t = 0f; t < 3f; t += Time.deltaTime)
            {
                NoiseSystem.Emit(k.transform.position + Vector3.right, 11f);
                yield return null;
            }
            Log($"grace (Normal): after 3 s of sprint noise by Ефим and standing 2 m from Агата: keeper={k.State} wife={w.State}, hunters wake in {gm.HuntersAwakeIn:0.0}s");
        }

        IEnumerator Hearing()
        {
            Reset(Difficulty.Normal, true, false);
            yield return null;
            var k = gm.keeper;
            var cases = new (string name, Vector3 keeper, Vector3 noise, float radius, bool expect)[]
            {
                ("walk, same room, 2.6 m", new Vector3(7.0f, 0f, 3.8f), new Vector3(7.0f, 0f, 1.2f), 4.5f, true),
                ("walk, same room, 4.6 m", new Vector3(7.0f, 0f, 5.4f), new Vector3(7.0f, 0f, 0.8f), 4.5f, false),
                ("walk, through a wall, 2 m", new Vector3(4.6f, 0f, 3.6f), new Vector3(6.6f, 0f, 3.6f), 4.5f, false),
                ("sprint, through a wall, 2 m", new Vector3(4.6f, 0f, 3.6f), new Vector3(6.6f, 0f, 3.6f), 11f, true),
                ("walk, floor above, 2 m aside", new Vector3(2.4f, 0f, 2.6f), new Vector3(2.4f, 3.1f, 4.6f), 4.5f, false),
                ("sprint, floor above, 3 m aside", new Vector3(2.4f, 0f, 1.6f), new Vector3(2.4f, 3.1f, 4.6f), 11f, true),
                ("door opened, next room, 3 m", new Vector3(4.6f, 0f, 1.0f), new Vector3(7.0f, 0f, 2.6f), 5f, false),
                ("item dropped, floor above, 3 m", new Vector3(2.4f, 0f, 1.6f), new Vector3(2.4f, 3.1f, 4.6f), 9f, true),
            };
            int ok = 0;
            foreach (var c in cases)
            {
                k.DebugHold(c.keeper, 0f);
                yield return null;
                float muffle = NoiseSystem.Muffle(c.noise, k.EyePosition, out int walls);
                NoiseSystem.MaskUntil = 0f; // thunder would halve every radius
                NoiseSystem.Emit(c.noise, c.radius);
                bool heard = k.State == HunterState.Investigate;
                float err = heard ? Vector3.Distance(new Vector3(k.Destination.x, 0f, k.Destination.z), new Vector3(c.noise.x, 0f, c.noise.z)) : 0f;
                if (heard == c.expect) ok++;
                Log($"hearing (Normal, Ефим) {c.name}: heard={heard} expected={c.expect} walls={walls} muffle={muffle:0.00}" + (heard ? $" misplaced by {err:0.0} m" : ""));
            }
            Log($"hearing: {ok}/{cases.Length} as expected");
        }

        IEnumerator Sight()
        {
            Reset(Difficulty.Normal, true, true);
            if (gm.keeper != null) gm.keeper.gameObject.SetActive(false);
            yield return null;
            var spots = new (string name, Vector3 p)[]
            {
                ("kitchen under the lamp", new Vector3(11.6f, 0f, 2.9f)),
                ("hall under the lamp", new Vector3(7.0f, 0f, 2.3f)),
                ("upstairs corridor", new Vector3(7.5f, 3.1f, 4.5f)),
                ("guest room by the lantern", new Vector3(11.6f, 3.1f, 10.0f)),
                ("cellar storage", new Vector3(3.0f, -3.1f, 7.5f)),
                ("yard", new Vector3(5.0f, -0.2f, -8.0f)),
            };
            var t = GameSettings.Tune;
            foreach (var s in spots)
            {
                pc.Teleport(s.p, 0f);
                yield return null;
                float vis = Visibility.At(pc.ChestPosition, pc.flashlight);
                Log($"sight (Normal): {s.name}: lit {vis:0.00} -> Агата sees you from {Mathf.Lerp(t.wifeSightDark, t.wifeSightLit, vis):0.0} m");
            }

            // Live: Агата 6.8 m away across the unlit laundry, then the flashlight goes on.
            var w = gm.wife;
            Vector3 wpos = new Vector3(13.0f, -3.1f, 2.0f), ppos = new Vector3(6.2f, -3.1f, 1.0f);
            pc.Teleport(ppos, 90f);
            w.DebugHold(wpos, 270f);
            Log($"sight live: laundry lit {Visibility.At(pc.ChestPosition, pc.flashlight):0.00}, distance {Vector3.Distance(wpos, ppos):0.0} m");
            for (float x = 0f; x < 3f; x += Time.deltaTime) yield return null;
            string dark = $"{w.State}/{w.Awareness:0.00}";
            pc.flashlight.enabled = true;
            float tChase = -1f;
            for (float x = 0f; x < 4f; x += Time.deltaTime)
            {
                if (w.State == HunterState.Chase && tChase < 0f) tChase = x;
                yield return null;
            }
            pc.flashlight.enabled = false;
            Log($"sight live (Normal): Агата 6.8 m away in the dark for 3 s -> {dark}; flashlight on -> " +
                (tChase >= 0f ? $"chase after {tChase:0.0}s" : $"no chase ({w.State}/{w.Awareness:0.00})"));
        }

        IEnumerator HideUnseen(Difficulty d, int runs)
        {
            int caught = 0;
            for (int r = 0; r < runs; r++)
            {
                Reset(d, true, false);
                var k = gm.keeper;
                var spot = SpotNear(GuestWardrobe);
                pc.Teleport(spot.exitPoint.position, spot.exitPoint.eulerAngles.y + 180f);
                k.DebugHold(new Vector3(7.0f, 3.1f, 10.4f), 90f);
                yield return null;
                // He saw the player run into the guest room, then lost sight of the door.
                k.DebugStartChase(new Vector3(8.9f, 3.1f, 9.0f));
                spot.Interact(pi);
                yield return null;
                bool witnessed = k.CertainOfSpot;
                var states = new List<string> { Short(k.State) };
                bool wasCaught = false;
                for (float t = 0f; t < 28f; t += Time.deltaTime)
                {
                    if (states[states.Count - 1] != Short(k.State)) states.Add(Short(k.State));
                    if (gm.State == GameState.Caught) { wasCaught = true; break; }
                    yield return null;
                }
                if (wasCaught) caught++;
                Log($"hide unseen ({d}) #{r + 1}: witnessed={witnessed} caught={wasCaught} keeper: {string.Join(">", states)}");
            }
            Log($"hide unseen ({d}): caught {caught}/{runs}");
        }

        IEnumerator HideSeen(Difficulty d, int runs)
        {
            int caught = 0;
            for (int r = 0; r < runs; r++)
            {
                Reset(d, true, false);
                var k = gm.keeper;
                var spot = SpotNear(GuestWardrobe);
                Vector3 p = spot.exitPoint.position;
                pc.Teleport(p, spot.exitPoint.eulerAngles.y + 180f);
                Vector3 kp = new Vector3(10.4f, 3.1f, 8.6f);
                k.DebugHold(kp, YawTo(kp, p));
                yield return null;
                k.DebugStartChase(p);
                yield return null;
                spot.Interact(pi);
                yield return null;
                bool witnessed = k.CertainOfSpot;
                bool wasCaught = false, doorsOpen = false;
                float tc = 0f;
                for (float t = 0f; t < 10f; t += Time.deltaTime)
                {
                    if (gm.State == GameState.Caught)
                    {
                        wasCaught = true;
                        tc = t;
                        foreach (var door in spot.doors) if (door != null && door.IsOpen) doorsOpen = true;
                        break;
                    }
                    yield return null;
                }
                if (wasCaught) caught++;
                Log($"hide seen ({d}) #{r + 1}: witnessed={witnessed} caught={wasCaught}" + (wasCaught ? $" after {tc:0.0}s, wardrobe opened first={doorsOpen}" : $", keeper ends in {k.State}"));
            }
            Log($"hide seen ({d}): caught {caught}/{runs}");
        }

        IEnumerator Escape(Difficulty d)
        {
            Reset(d, true, false);
            var k = gm.keeper;
            Vector3 start = new Vector3(6.4f, 0f, 2.4f);
            pc.Teleport(start, 270f);
            Vector3 kp = new Vector3(7.4f, 0f, 4.9f);
            k.DebugHold(kp, YawTo(kp, start));
            yield return null;
            k.DebugStartChase(start, true);
            Vector3[] loop =
            {
                new Vector3(4.0f, 0f, 3.2f), new Vector3(2.0f, 0f, 7.5f), new Vector3(4.5f, 0f, 9.5f), new Vector3(7.4f, 0f, 8.0f),
                new Vector3(10.0f, 0f, 6.6f), new Vector3(12.0f, 0f, 4.2f), new Vector3(10.0f, 0f, 2.0f), new Vector3(7.0f, 0f, 2.0f)
            };
            float t0 = Time.time, lostAt = -1f;
            bool caught = false;
            System.Func<bool> stop = () =>
            {
                if (gm.State == GameState.Caught) { caught = true; return true; }
                if (k.State != HunterState.Chase && k.State != HunterState.Attack && Time.time - t0 > 1.5f) { lostAt = Time.time - t0; return true; }
                return Time.time - t0 > 25f;
            };
            for (int lap = 0; lap < 3 && !stop(); lap++)
                foreach (var w in loop)
                {
                    yield return WalkTo(w, true, 8f, stop);
                    if (stop()) break;
                }
            pc.debugMove = Vector2.zero;
            float gap = Vector3.Distance(k.transform.position, pc.transform.position);
            Log($"escape ({d}): " + (caught ? $"caught after {Time.time - t0:0.0}s" : lostAt >= 0f ? $"broke away after {lostAt:0.0}s, Ефим {gap:0.0} m behind, now {k.State}" : $"still chased after 25s, gap {gap:0.0} m"));
        }

        IEnumerator Soak(Difficulty d, float seconds)
        {
            Reset(d, false, true);
            float t0 = Time.time, firstSusp = -1f, firstChase = -1f;
            string who = "";
            Vector3[] route =
            {
                new Vector3(7.5f, 3.1f, 9.5f), new Vector3(7.5f, 3.1f, 3.0f), new Vector3(2.7f, 3.1f, 8.0f), new Vector3(7.5f, 3.1f, 9.8f),
                new Vector3(7.0f, 0f, 2.3f), new Vector3(11.0f, 0f, 2.6f), new Vector3(11.0f, 0f, 6.4f), new Vector3(7.4f, 0f, 7.6f),
                new Vector3(3.0f, 0f, 4.0f), new Vector3(2.8f, 0f, 8.8f), new Vector3(7.0f, 0f, 2.3f)
            };
            System.Func<bool> stop = () =>
            {
                float t = Time.time - t0;
                foreach (var h in HunterAI.All)
                {
                    if (firstSusp < 0f && (h.State == HunterState.Suspicious || h.Awareness > 0.4f)) { firstSusp = t; who = h.kind.ToString(); }
                    if (firstChase < 0f && h.IsHunting) firstChase = t;
                }
                return gm.State == GameState.Caught || t > seconds;
            };
            int idx = 0;
            while (!stop())
            {
                yield return WalkTo(route[idx % route.Length], false, 15f, stop);
                idx++;
            }
            pc.debugMove = Vector2.zero;
            Log($"soak ({d}, walking upright through both floors, grace {GameSettings.Tune.grace:0}s): " +
                $"first noticed at {(firstSusp < 0f ? "never" : firstSusp.ToString("0.0") + "s by " + who)}, " +
                $"first chase at {(firstChase < 0f ? "never" : firstChase.ToString("0.0") + "s")}, caught={gm.State == GameState.Caught}, route legs={idx}");
        }
    }
}
