using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GlukhoyMys
{
    public enum GameState { Title, Intro, Playing, Paused, Caught, Ending, GameOver }
    public enum EscapeRoute { Gate, Boat }

    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        // Survives the scene reload so "restart" skips the title.
        static bool autoStart;
        public static bool SkipIntro;

        [Header("Actors")]
        public PlayerController Player;
        public PlayerInteraction Interaction;
        public HunterAI keeper, wife;
        public Apparition ghost;
        public Transform playerStart;
        public Transform wifeEndGate, keeperEndGate, wifeEndBoat, keeperEndBoat;

        [Header("Systems")]
        public StormController storm;
        public AmbienceController ambience;
        public Volume postVolume;
        public Material skyDawn;

        [Header("Cameras")]
        public Camera titleCamera;
        public Camera cutCamera;
        public Transform gateShotStart, gateShotEnd, boatShotStart, boatShotEnd;

        [Header("World")]
        public ItemPickup[] items;
        public ItemSpot[] spots;
        public Readable noteCodeA, noteCodeB;
        public CodeLock gateCode;
        public GateController gate;
        public Transform boat;
        public Transform boatExit;
        public UseSlot locketSlot;
        public ExtraLock[] extraLocks;
        public Light[] poweredLights;
        public LoopEmitter[] poweredLoops;
        public Light towerBeacon;
        public Renderer towerLamp;
        public Material towerLampLit;

        public GameState State { get; private set; } = GameState.Title;
        public int Night { get; private set; } = 1;
        public float PlayTime { get; private set; }
        public bool PowerOn { get; private set; }
        public bool LocketPlaced { get; private set; }

        // The hunters sleep for a while at the start of each night (length depends on difficulty).
        public bool HuntersAwake => Time.time >= huntersAwakeAt;
        float huntersAwakeAt = float.MaxValue;
        bool wakeCueDone;

        AudioSource heartbeat, breath;
        bool wasHunting;
        float danger;
        ColorAdjustments colorAdjust;
        float baseExposure;
        readonly int[] code = new int[4];

        public Vector3 ListenerPosition
        {
            get
            {
                if (cutCamera != null && cutCamera.gameObject.activeInHierarchy) return cutCamera.transform.position;
                if (titleCamera != null && titleCamera.gameObject.activeInHierarchy) return titleCamera.transform.position;
                return Player != null ? Player.EyePosition : Vector3.zero;
            }
        }

        void Awake()
        {
            I = this;
            GameSettings.Load();
            Time.timeScale = 1f;
            Application.runInBackground = true;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start()
        {
            if (postVolume != null && postVolume.profile != null && postVolume.profile.TryGet(out colorAdjust))
                baseExposure = colorAdjust.postExposure.value;
            heartbeat = Sfx.CreateLoop("heartbeat", transform, 0f, false, 1f, 1f, SfxBus.Sfx);
            breath = Sfx.CreateLoop("breath_scared", transform, 0f, false, 1f, 1f, SfxBus.Sfx);
            if (locketSlot != null) locketSlot.OnUsed += _ => PlaceLocket();
            foreach (var l in poweredLights) if (l != null) l.enabled = false;
            ApplyQuality();
            if (!Application.isEditor) DisplayOptions.Apply();
            gameObject.AddComponent<RouteSheet>();
            Sfx.Duck(0f);

            if (cutCamera != null) cutCamera.gameObject.SetActive(false);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-aitest") >= 0)
            {
                // Headless check of hunter behaviour on a build: runs the scenarios, logs them, quits.
                EnterTitle();
                StartCoroutine(AITestThenQuit());
                return;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-smoketest") >= 0)
            {
                EnterTitle();
                StartCoroutine(SmokeTest());
                return;
            }
            if (autoStart)
            {
                autoStart = false;
                BeginRun();
            }
            else EnterTitle();
        }

        // ------------------------------------------------------------------ title

        void EnterTitle()
        {
            State = GameState.Title;
            SetPlayerCamera(false);
            if (titleCamera != null) titleCamera.gameObject.SetActive(true);
            UIManager.I.SetFade(1f);
            UIManager.I.ShowTitle();
            StartCoroutine(UIManager.I.Fade(0f, 2.5f));
            Sfx.Music("menu_theme", 0.8f, 2f);
            SetCursor(true);
        }

        void SetPlayerCamera(bool on)
        {
            if (Player == null) return;
            Player.cam.enabled = on;
            var listener = Player.cam.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = on;
        }

        static void SetCursor(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        public void ApplyQuality()
        {
            int q = GameSettings.Quality;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = q == 0 ? 0.7f : q == 1 ? 0.85f : 1f;
                urp.shadowDistance = q == 0 ? 16f : q == 1 ? 26f : 38f;
            }
        }

        // ------------------------------------------------------------------ run

        public void BeginRun()
        {
            if (State != GameState.Title && State != GameState.Intro) return;
            GameSettings.Save();
            SetupRun();
            StartCoroutine(IntroRoutine());
        }

        void SetupRun()
        {
            Night = 1;
            PlayTime = 0f;
            PowerOn = false;

            for (int i = 0; i < 4; i++) code[i] = Random.Range(1, 10);
            if (gateCode != null) gateCode.code = (int[])code.Clone();
            if (noteCodeA != null) noteCodeA.body = string.Format(Texts.Note1Body, code[0], code[1]);
            if (noteCodeB != null) noteCodeB.body = string.Format(Texts.Note2Body, code[2], code[3]);

            ShuffleItems();

            bool hunters = GameSettings.HuntersEnabled;
            if (keeper != null) keeper.gameObject.SetActive(hunters && GameSettings.Hunters != HunterMode.WifeOnly);
            if (wife != null) wife.gameObject.SetActive(hunters && GameSettings.Hunters != HunterMode.KeeperOnly);
            if (ghost != null) ghost.gameObject.SetActive(hunters);

            foreach (var e in extraLocks) if (e != null) e.Activate(GameSettings.ExtraLocks);

            if (colorAdjust != null) colorAdjust.postExposure.value = baseExposure - (GameSettings.Darker ? 0.6f : 0f);
            if (storm != null) storm.SetDarker(GameSettings.Darker);
        }

        void ShuffleItems()
        {
            var byGroup = new Dictionary<string, List<ItemSpot>>();
            foreach (var s in spots)
            {
                if (s == null) continue;
                if (!byGroup.TryGetValue(s.group, out var list)) byGroup[s.group] = list = new List<ItemSpot>();
                list.Add(s);
            }
            foreach (var list in byGroup.Values)
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (list[i], list[j]) = (list[j], list[i]);
                }
            foreach (var item in items)
            {
                if (item == null) continue;
                if (!byGroup.TryGetValue(item.spotGroup, out var list) || list.Count == 0)
                {
                    Debug.LogWarning($"[GameManager] no free spot in group '{item.spotGroup}' for {item.id}");
                    continue;
                }
                var spot = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                item.PlaceAt(spot.transform);
            }
        }

        IEnumerator IntroRoutine()
        {
            State = GameState.Intro;
            var ui = UIManager.I;
            SetCursor(false);
            yield return ui.Fade(1f, 0.8f);
            ui.HideMenus();
            Sfx.Music(null, 0f, 2f);
            if (titleCamera != null) titleCamera.gameObject.SetActive(false);
            SetPlayerCamera(true);
            ResetNight();
            if (!SkipIntro)
            {
                yield return Ease.Wait(0.6f);
                foreach (var line in Texts.IntroCards) yield return ui.Card(null, line, 2.6f);
            }
            yield return ui.Card(Texts.Night(Night), Texts.NightSub(Night, GameSettings.TotalNights), SkipIntro ? 0.4f : 2.2f);
            yield return WakeUp();
            ui.Toast("Найдите выход с мыса", "Ефим слышит. Агата видит.", 5f);
        }

        void ResetNight()
        {
            Player.Teleport(playerStart.position, playerStart.eulerAngles.y);
            if (keeper != null && keeper.gameObject.activeSelf) keeper.ResetToHome();
            if (wife != null && wife.gameObject.activeSelf) wife.ResetToHome();
            if (ghost != null && ghost.gameObject.activeSelf && !LocketPlaced) ghost.ResetNight();
            UIManager.I.SetNight(Night, GameSettings.TotalNights);
            UIManager.I.SetDanger(0f);
            UIManager.I.SetDread(0f);
            wasHunting = false;
            huntersAwakeAt = float.MaxValue;
        }

        IEnumerator WakeUp()
        {
            var ui = UIManager.I;
            Player.Frozen = true;
            State = GameState.Playing;
            Sfx.Play("wake_gasp", 0.8f);
            Sfx.Music("amb_drone", 0.45f, 4f);
            ui.ShowHud(true);
            // Rise from the floorboards: rolled on one side, low, then up.
            Vector3 lowOffset = new Vector3(0.25f, -1.15f, 0f);
            Vector3 lowEuler = new Vector3(-18f, 0f, 68f);
            StartCoroutine(ui.Fade(0f, 2.4f));
            yield return Ease.Tween(3.2f, t =>
            {
                Player.extraOffset = Vector3.Lerp(lowOffset, Vector3.zero, t);
                Player.extraEuler = Vector3.Lerp(lowEuler, Vector3.zero, t);
            }, Ease.InOutCubic, false);
            Player.extraOffset = Player.extraEuler = Vector3.zero;
            Player.Frozen = false;
            huntersAwakeAt = Time.time + GameSettings.Tune.grace;
            wakeCueDone = !GameSettings.HuntersEnabled;
        }

        // ------------------------------------------------------------------ caught

        public void OnChaseStarted(HunterAI by)
        {
            Sfx.Play("sting_spotted", 0.9f);
            Player.AddTrauma(0.35f);
        }

        public void OnChaseEnded(HunterAI by) { }

        public void PlayerCaught(HunterAI by)
        {
            if (State != GameState.Playing) return;
            StartCoroutine(CaughtRoutine(by));
        }

        IEnumerator CaughtRoutine(HunterAI by)
        {
            State = GameState.Caught;
            var ui = UIManager.I;
            ui.CloseModal();
            Player.Frozen = true;
            Sfx.Play("sting_caught", 1f);
            Sfx.Music(null, 0f, 0.3f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                Player.LookToward(by.EyePosition, 16f);
                yield return null;
            }
            Sfx.Play("hit", 1f);
            Sfx.Play("player_hurt", 0.9f);
            Player.AddTrauma(1f);
            ui.Flash(Palette.Danger, 0.8f, 0.5f);
            yield return ui.Fade(1f, 0.2f);
            Sfx.Play("player_fall", 0.9f);
            ui.ShowHud(false);
            ui.SetDanger(0f);
            if (heartbeat != null) heartbeat.volume = 0f;
            if (breath != null) breath.volume = 0f;
            Interaction.DropSilently();
            yield return Ease.Wait(1.1f);

            Night++;
            if (Night > GameSettings.TotalNights)
            {
                yield return GameOverRoutine();
                yield break;
            }
            yield return ui.Card(null, Texts.CaughtLines[Random.Range(0, Texts.CaughtLines.Length)], 2.4f);
            ResetNight();
            yield return ui.Card(Texts.Night(Night), Texts.NightSub(Night, GameSettings.TotalNights), 2.2f);
            yield return WakeUp();
        }

        IEnumerator GameOverRoutine()
        {
            State = GameState.GameOver;
            var ui = UIManager.I;
            Sfx.Music("amb_drone", 0.7f, 2f);
            foreach (var line in Texts.GameOverCards) yield return ui.Card(null, line, 2.8f);
            SetCursor(true);
            ui.ShowEnd(Texts.GameOverTitle, StatsText(null), "", Palette.Danger);
        }

        // ------------------------------------------------------------------ escape

        public void Escape(EscapeRoute route)
        {
            if (State != GameState.Playing) return;
            StartCoroutine(EscapeRoutine(route));
        }

        IEnumerator EscapeRoutine(EscapeRoute route)
        {
            State = GameState.Ending;
            var ui = UIManager.I;
            ui.CloseModal();
            Player.Frozen = true;
            ui.ShowHud(false);
            ui.SetDanger(0f);
            if (heartbeat != null) heartbeat.volume = 0f;
            if (breath != null) breath.volume = 0f;

            if (route == EscapeRoute.Boat)
            {
                Sfx.Play("starter_pull", 1f);
                yield return Ease.Wait(1.1f);
                Sfx.Play("starter_pull", 1f);
                yield return Ease.Wait(0.9f);
                Sfx.Play("motor_start", 1f);
            }
            else if (gate != null) StartCoroutine(gate.Swing(4f));

            Sfx.Music("ending_theme", 0.9f, 3f);
            yield return ui.Fade(1f, 1.2f);

            // Dawn.
            if (storm != null) storm.SetDawn(skyDawn, new Color(0.80f, 0.84f, 0.95f), 0.9f);
            if (colorAdjust != null) colorAdjust.postExposure.value = baseExposure + 0.1f;
            Pose(wife, route == EscapeRoute.Gate ? wifeEndGate : wifeEndBoat);
            Pose(keeper, route == EscapeRoute.Gate ? keeperEndGate : keeperEndBoat);

            SetPlayerCamera(false);
            Transform a = route == EscapeRoute.Gate ? gateShotStart : boatShotStart;
            Transform b = route == EscapeRoute.Gate ? gateShotEnd : boatShotEnd;
            cutCamera.transform.SetPositionAndRotation(a.position, a.rotation);
            cutCamera.gameObject.SetActive(true);

            AudioSource motor = null;
            if (route == EscapeRoute.Boat && boat != null)
            {
                motor = Sfx.CreateLoop("motor_loop", boat, 0.8f, true, 4f, 60f, SfxBus.Sfx);
                StartCoroutine(MoveBoat(14f));
            }

            const float shot = 13f;
            StartCoroutine(Ease.Tween(shot, t =>
            {
                cutCamera.transform.position = Vector3.Lerp(a.position, b.position, t);
                cutCamera.transform.rotation = Quaternion.Slerp(a.rotation, b.rotation, t);
            }, Ease.InOutSine));
            yield return ui.Fade(0f, 1.6f);

            string[] cards = route == EscapeRoute.Gate ? Texts.EscapeGateCards : Texts.EscapeBoatCards;
            for (int i = 0; i < cards.Length; i++)
            {
                if (i == cards.Length - 1 && route == EscapeRoute.Gate)
                {
                    if (towerBeacon != null) towerBeacon.enabled = true;
                    if (towerLamp != null && towerLampLit != null) towerLamp.sharedMaterial = towerLampLit;
                }
                yield return ui.Card(null, cards[i], 2.3f, 0.7f);
            }
            yield return ui.Fade(1f, 1.8f);
            if (motor != null) motor.volume = 0.2f;
            SetCursor(true);
            ui.ShowEnd(route == EscapeRoute.Gate ? Texts.EndingGateTitle : Texts.EndingBoatTitle,
                StatsText(route), LocketPlaced ? Texts.LocketEpilogue : "", Palette.Bone);
            // Let the dawn show through behind the results.
            yield return ui.Fade(0f, 2.5f);
        }

        // Stand a hunter somewhere for the final shot.
        static void Pose(HunterAI hunter, Transform point)
        {
            if (hunter == null || point == null || !GameSettings.HuntersEnabled) return;
            hunter.gameObject.SetActive(true);
            var agent = hunter.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            hunter.transform.SetPositionAndRotation(point.position, point.rotation);
        }

        IEnumerator MoveBoat(float seconds)
        {
            if (boatExit == null) yield break;
            Vector3 from = boat.position;
            Quaternion r0 = boat.rotation;
            Vector3 heading = boatExit.position - from;
            heading.y = 0f;
            Quaternion r1 = Quaternion.LookRotation(heading);
            yield return Ease.Tween(seconds, t =>
            {
                Vector3 p = Vector3.Lerp(from, boatExit.position, t);
                p.y = from.y + Mathf.Sin(Time.time * 1.6f) * 0.04f;
                boat.position = p;
                Quaternion face = Quaternion.Slerp(r0, r1, Mathf.Clamp01(t * 12f));
                boat.rotation = face * Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 1.5f, 0f, Mathf.Sin(Time.time * 1.9f) * 2f);
            }, Ease.InCubic);
        }

        string StatsText(EscapeRoute? route)
        {
            int minutes = Mathf.FloorToInt(PlayTime / 60f), seconds = Mathf.FloorToInt(PlayTime % 60f);
            string s = $"{Texts.StatNights}:  {Mathf.Min(Night, GameSettings.TotalNights)} из {GameSettings.TotalNights}\n" +
                       $"{Texts.StatTime}:  {minutes:00}:{seconds:00}\n" +
                       $"{Texts.OptDifficulty}:  {GameSettings.DifficultyName(GameSettings.Difficulty)}";
            if (route.HasValue) s += $"\n{Texts.StatRoute}:  {(route == EscapeRoute.Gate ? "ворота и отмель" : "грот и моторная лодка")}";
            return s;
        }

        // ------------------------------------------------------------------ world hooks

        public void SetPower(bool on)
        {
            PowerOn = on;
            foreach (var l in poweredLights) if (l != null) l.enabled = on;
            foreach (var e in poweredLoops) if (e != null) e.SetPlaying(on);
            if (on) UIManager.I.Toast("Рубильник включён", Texts.PowerOn, 4f);
        }

        void PlaceLocket()
        {
            LocketPlaced = true;
            if (ghost != null) ghost.Banish();
            UIManager.I.Toast("Медальон вернулся к Марье", Texts.LocketPlaced, 4.5f);
            UIManager.I.Flash(Palette.GhostLight, 0.3f, 1.2f);
            Sfx.Play("ghost_whisper", 0.7f, 0f, SfxBus.Voice);
        }

        // ------------------------------------------------------------------ pause / modal

        public void SetPaused(bool paused)
        {
            if (paused && State != GameState.Playing) return;
            if (!paused && State != GameState.Paused) return;
            State = paused ? GameState.Paused : GameState.Playing;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = false;
            Sfx.Duck(paused ? -10f : 0f);
            UIManager.I.ShowPause(paused);
            SetCursor(paused);
        }

        // Notes and the code lock: the world keeps moving while you read.
        public void SetModal(bool open)
        {
            if (State != GameState.Playing) return;
            Player.Frozen = open;
            SetCursor(open);
        }

        public void Restart()
        {
            autoStart = true;
            Reload();
        }

        public void ToTitle()
        {
            autoStart = false;
            Reload();
        }

        void Reload()
        {
            Time.timeScale = 1f;
            Sfx.Duck(0f);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing && !UIManager.I.ModalOpen) SetPaused(true);
                else if (State == GameState.Paused) SetPaused(false);
            }

            if (State != GameState.Playing) return;
            PlayTime += Time.deltaTime;

            if (!wakeCueDone && HuntersAwake)
            {
                wakeCueDone = true;
                UIManager.I.Toast("Хозяева проснулись", "Где-то внизу скрипнула дверь.", 4f);
                if (keeper != null && keeper.gameObject.activeSelf)
                    Sfx.PlayAt("keeper_cough", keeper.EyePosition, 0.9f, 3f, 30f, 0.05f, SfxBus.Voice);
            }

            bool hunting = false, searching = false;
            float nearest = 999f, aware = 0f;
            foreach (var h in HunterAI.All)
            {
                if (h.State == HunterState.Stunned || h.State == HunterState.Dormant) continue;
                if (h.IsHunting) hunting = true;
                else if (h.IsSearching) searching = true;
                aware = Mathf.Max(aware, h.Awareness * (h.CanSeePlayer ? 1f : 0.5f));
                nearest = Mathf.Min(nearest, Vector3.Distance(h.transform.position, Player.transform.position));
            }
            UIManager.I.SetAlert(hunting ? 1f : aware, hunting, searching);
            if (hunting != wasHunting)
            {
                wasHunting = hunting;
                Sfx.Music(hunting ? "chase_loop" : "amb_drone", hunting ? 0.95f : 0.45f, hunting ? 0.5f : 3.5f);
            }
            float want = hunting ? Mathf.InverseLerp(16f, 2.5f, nearest) * 0.55f + 0.45f : Mathf.Max(aware * 0.55f, Mathf.InverseLerp(5f, 1.5f, nearest) * 0.3f);
            danger = Ease.Damp(danger, want, 3f, Time.deltaTime);
            UIManager.I.SetDanger(danger);
            if (heartbeat != null)
            {
                heartbeat.volume = danger * 0.9f;
                heartbeat.pitch = Mathf.Lerp(0.9f, 1.35f, danger);
            }
            if (breath != null) breath.volume = Mathf.Max(0f, danger - 0.45f) * 1.1f * (Player.IsHidden ? 1f : 0.5f);
        }

        // ------------------------------------------------------------------ test hooks

        IEnumerator AITestThenQuit()
        {
            yield return new WaitForSecondsRealtime(1f);
            AITestHarness.Run();
            while (!AITestHarness.Done) yield return null;
            Application.Quit();
        }

        // "-smoketest" on the command line: start a night unattended, report to the log, quit.
        // Lets a build be checked headless (-batchmode) without anyone at the keyboard.
        IEnumerator SmokeTest()
        {
            SkipIntro = true;
            yield return new WaitForSecondsRealtime(1f);
            BeginRun();
            for (float t = 0f; State != GameState.Playing && t < 40f; t += Time.unscaledDeltaTime) yield return null;
            Vector3 k0 = keeper.transform.position, w0 = wife.transform.position;
            var ka = keeper.GetComponent<UnityEngine.AI.NavMeshAgent>();
            var wa = wife.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Debug.Log($"[SmokeTest] start keeper={k0} active={keeper.gameObject.activeInHierarchy} agent={ka.enabled} onNav={ka.isOnNavMesh} " +
                      $"nearMesh={UnityEngine.AI.NavMesh.SamplePosition(k0, out var kh, 1f, UnityEngine.AI.NavMesh.AllAreas)} wife={w0} onNav={wa.isOnNavMesh}");
            yield return new WaitForSeconds(14f);
            Debug.Log($"[SmokeTest] end keeper={keeper.transform.position} active={keeper.gameObject.activeInHierarchy} agent={ka.enabled} " +
                      $"state={keeper.State} awake={HuntersAwake}");
            Debug.Log($"[SmokeTest] state={State} night={Night} audioKeys={Sfx.KeyCount} items={items.Length} " +
                      $"keeperOnNav={ka.isOnNavMesh} keeperMoved={Vector3.Distance(k0, keeper.transform.position):0.0} " +
                      $"wifeOnNav={wa.isOnNavMesh} wifeMoved={Vector3.Distance(w0, wife.transform.position):0.0} " +
                      $"doors={Door.All.Count} hides={HidingSpot.All.Count}");
            Application.Quit();
        }

        // Hands an item straight to the player. Used by automated playthrough checks.
        public bool DebugGive(ItemId id)
        {
            foreach (var item in items)
                if (item != null && item.id == id && !item.IsHeld)
                {
                    Interaction.PickUp(item);
                    return true;
                }
            return false;
        }

        public void DebugTeleport(Vector3 position, float yaw) => Player.Teleport(position, yaw);

        public float HuntersAwakeIn => huntersAwakeAt - Time.time;

        // A clean night straight away (no cards, no fades), for automated checks.
        public void DebugResetNight(Difficulty difficulty, bool awakeNow)
        {
            StopAllCoroutines();
            GameSettings.Difficulty = difficulty;
            Time.timeScale = 1f;
            Night = 1;
            if (keeper != null) keeper.gameObject.SetActive(true);
            if (wife != null) wife.gameObject.SetActive(true);
            ResetNight();
            State = GameState.Playing;
            Player.Frozen = false;
            Player.extraOffset = Player.extraEuler = Vector3.zero;
            if (Player.flashlight != null) Player.flashlight.enabled = false;
            UIManager.I.HideMenus();
            UIManager.I.SetFade(0f);
            if (titleCamera != null) titleCamera.gameObject.SetActive(false);
            if (cutCamera != null) cutCamera.gameObject.SetActive(false);
            SetPlayerCamera(true);
            UIManager.I.ShowHud(true);
            huntersAwakeAt = awakeNow ? Time.time : Time.time + GameSettings.Tune.grace;
            wakeCueDone = awakeNow;
        }

        public int[] DebugCode => (int[])code.Clone();
    }
}
