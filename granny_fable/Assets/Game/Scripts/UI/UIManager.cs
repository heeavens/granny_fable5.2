using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GlukhoyMys
{
    // Builds and drives every screen: HUD, title, setup, options, credits, pause, notes, code lock, cards, ending.
    public class UIManager : MonoBehaviour
    {
        public static UIManager I { get; private set; }

        public TMP_FontAsset displayFont, bodyFont, boldFont, handFont;

        Canvas canvas;
        RectTransform root;

        // HUD
        CanvasGroup hud;
        UnityEngine.UI.Image crossDot, crossRing;
        TextMeshProUGUI promptText, heldText, heldHint, nightText, stanceText, toastTitle, toastBody;
        CanvasGroup toastGroup, promptGroup;
        float toastTimer, crossTarget, crossValue;
        UnityEngine.UI.Image dangerImage, dreadImage, fadeImage, flashImage;
        float dangerTarget, dangerValue, dreadTarget, dreadValue;
        UnityEngine.UI.Image alertBack, alertFill;
        TextMeshProUGUI alertText;
        CanvasGroup alertGroup;
        float alertTarget, alertValue, alertShown;

        // Screens
        GameObject titleScreen, setupScreen, optionsScreen, creditsScreen, pauseScreen, noteScreen, codeScreen, endScreen;
        readonly List<GameObject> screens = new List<GameObject>();
        GameObject optionsReturn;
        TextMeshProUGUI difficultyHint;
        readonly List<Action> refreshers = new List<Action>();

        // Cards
        CanvasGroup cardGroup;
        TextMeshProUGUI cardTitle, cardBody;

        // Note
        TextMeshProUGUI noteTitle, noteBody;

        // Code lock
        CodeLock activeLock;
        readonly int[] digits = new int[4];
        readonly TextMeshProUGUI[] digitTexts = new TextMeshProUGUI[4];
        RectTransform codePanel;

        // End
        TextMeshProUGUI endTitle, endStats, endEpilogue;

        public bool ModalOpen => noteScreen.activeSelf || codeScreen.activeSelf;

        void Awake()
        {
            I = this;
            UIKit.Display = displayFont;
            UIKit.Body = bodyFont;
            UIKit.Bold = boldFont != null ? boldFont : bodyFont;
            UIKit.Hand = handFont != null ? handFont : bodyFont;
            GameSettings.Load();
            Build();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            root = (RectTransform)canvasGo.transform;

            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            BuildOverlays();
            BuildHud();
            BuildTitle();
            BuildSetup();
            BuildOptions();
            BuildCredits();
            BuildPause();
            BuildNote();
            BuildCode();
            BuildEnd();
            BuildCards();

            foreach (var s in screens) s.SetActive(false);
            hud.alpha = 0f;
        }

        void BuildOverlays()
        {
            dangerImage = UIKit.Image("Danger", root, Palette.Danger.WithAlpha(0f), UIKit.Vignette());
            dangerImage.rectTransform.Stretch(-80, -80, -80, -80);
            dreadImage = UIKit.Image("Dread", root, Palette.GhostLight.WithAlpha(0f), UIKit.Vignette());
            dreadImage.rectTransform.Stretch(-40, -40, -40, -40);
        }

        void BuildHud()
        {
            var hudRt = UIKit.Rect("HUD", root).Stretch();
            hud = UIKit.Group(hudRt.gameObject);
            hud.interactable = false;
            hud.blocksRaycasts = false;

            hudRt.gameObject.AddComponent<ItemMarkers>().Init(hudRt);
            crossRing = UIKit.Image("CrossRing", hudRt, Palette.Amber.WithAlpha(0f), UIKit.Ring());
            crossRing.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(34, 34), Vector2.zero);
            crossDot = UIKit.Image("CrossDot", hudRt, Palette.Bone.WithAlpha(0.7f), UIKit.Dot());
            crossDot.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(7, 7), Vector2.zero);

            var promptRt = UIKit.Rect("Prompt", hudRt).Place(new Vector2(0.5f, 0.5f), new Vector2(900, 60), new Vector2(0, -92));
            promptGroup = UIKit.Group(promptRt.gameObject);
            var promptBack = UIKit.Image("Back", promptRt, Palette.Ink.WithAlpha(0.55f), UIKit.Dot());
            promptBack.rectTransform.Stretch(120, -6, 120, -6);
            promptText = UIKit.Text("Text", promptRt, "", 30, Palette.Bone, UIKit.Body);
            promptText.rectTransform.Stretch();
            promptGroup.alpha = 0f;

            nightText = UIKit.Text("Night", hudRt, "", 26, Palette.Bone.WithAlpha(0.75f), UIKit.Display, TextAlignmentOptions.TopLeft);
            nightText.rectTransform.Place(new Vector2(0, 1), new Vector2(600, 40), new Vector2(44, -34), new Vector2(0, 1));
            nightText.characterSpacing = 6f;

            stanceText = UIKit.Text("Stance", hudRt, "", 22, Palette.Bone.WithAlpha(0.6f), UIKit.Body, TextAlignmentOptions.BottomLeft);
            stanceText.rectTransform.Place(new Vector2(0, 0), new Vector2(500, 36), new Vector2(46, 38), new Vector2(0, 0));

            // How close the hunters are to noticing you.
            var alertRt = UIKit.Rect("Alert", hudRt).Place(new Vector2(0, 0), new Vector2(420, 40), new Vector2(46, 82), new Vector2(0, 0));
            alertGroup = UIKit.Group(alertRt.gameObject);
            alertBack = UIKit.Image("Ring", alertRt, Palette.Bone.WithAlpha(0.18f), UIKit.Ring());
            alertBack.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(34, 34), new Vector2(17, 0));
            alertFill = UIKit.Image("Fill", alertRt, Palette.Amber, UIKit.Ring());
            alertFill.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(34, 34), new Vector2(17, 0));
            alertFill.type = UnityEngine.UI.Image.Type.Filled;
            alertFill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
            alertFill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
            alertFill.fillAmount = 0f;
            alertText = UIKit.Text("Label", alertRt, "", 22, Palette.Bone, UIKit.Body, TextAlignmentOptions.Left);
            alertText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(360, 36), new Vector2(230, 0));
            alertGroup.alpha = 0f;

            heldText = UIKit.Text("Held", hudRt, "", 30, Palette.Amber, UIKit.Bold, TextAlignmentOptions.BottomRight);
            heldText.rectTransform.Place(new Vector2(1, 0), new Vector2(700, 40), new Vector2(-46, 64), new Vector2(1, 0));
            heldHint = UIKit.Text("HeldHint", hudRt, "", 20, Palette.Bone.WithAlpha(0.55f), UIKit.Body, TextAlignmentOptions.BottomRight);
            heldHint.rectTransform.Place(new Vector2(1, 0), new Vector2(700, 30), new Vector2(-46, 36), new Vector2(1, 0));

            var toastRt = UIKit.Rect("Toast", hudRt).Place(new Vector2(0.5f, 1), new Vector2(1000, 110), new Vector2(0, -120), new Vector2(0.5f, 1));
            toastGroup = UIKit.Group(toastRt.gameObject);
            toastTitle = UIKit.Text("Title", toastRt, "", 36, Palette.Amber, UIKit.Bold);
            toastTitle.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1000, 50), new Vector2(0, 0), new Vector2(0.5f, 1));
            toastBody = UIKit.Text("Body", toastRt, "", 24, Palette.Bone.WithAlpha(0.85f), UIKit.Body);
            toastBody.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1000, 40), new Vector2(0, -52), new Vector2(0.5f, 1));
            toastGroup.alpha = 0f;
        }

        RectTransform Screen(string name, out GameObject go, float scrim)
        {
            var rt = UIKit.Rect(name, root).Stretch();
            go = rt.gameObject;
            screens.Add(go);
            if (scrim > 0f)
            {
                var back = UIKit.Image("Scrim", rt, Palette.Ink.WithAlpha(scrim), null, true);
                back.rectTransform.Stretch();
            }
            return rt;
        }

        RectTransform Panel(Transform parent, Vector2 size, Vector2 offset)
        {
            var back = UIKit.Image("Panel", parent, new Color(0.055f, 0.07f, 0.085f, 0.94f), UIKit.Grime(), true);
            back.type = UnityEngine.UI.Image.Type.Tiled;
            back.rectTransform.Place(new Vector2(0.5f, 0.5f), size, offset);
            Line(back.rectTransform, true, true);
            Line(back.rectTransform, true, false);
            return back.rectTransform;
        }

        void Line(RectTransform parent, bool horizontal, bool first)
        {
            var img = UIKit.Image("Line", parent, Palette.Amber.WithAlpha(0.55f));
            var rt = img.rectTransform;
            if (horizontal)
            {
                rt.anchorMin = new Vector2(0, first ? 1 : 0);
                rt.anchorMax = new Vector2(1, first ? 1 : 0);
                rt.sizeDelta = new Vector2(-48, 2);
                rt.anchoredPosition = new Vector2(0, first ? -18 : 18);
            }
        }

        TextMeshProUGUI Header(Transform parent, string text, float y)
        {
            var t = UIKit.Text("Header", parent, text, 54, Palette.Bone, UIKit.Display);
            t.characterSpacing = 10f;
            t.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1200, 70), new Vector2(0, y), new Vector2(0.5f, 1));
            return t;
        }

        void BuildTitle()
        {
            var rt = Screen("Title", out titleScreen, 0f);
            // Left-hand scrim so the menu reads over the live scene.
            var shade = UIKit.Image("Shade", rt, Palette.Ink.WithAlpha(0.62f), UIKit.Vignette());
            shade.rectTransform.Stretch(-500, -300, -500, -300);

            var title = UIKit.Text("Name", rt, Texts.Title, 150, Palette.Bone, UIKit.Display, TextAlignmentOptions.Left);
            title.characterSpacing = 8f;
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1500, 190), new Vector2(110, -110), new Vector2(0, 1));
            var shadow = UIKit.Text("Sub", rt, Texts.Subtitle, 40, Palette.Amber, UIKit.Body, TextAlignmentOptions.Left);
            shadow.fontStyle = FontStyles.Italic;
            shadow.characterSpacing = 14f;
            shadow.rectTransform.Place(new Vector2(0, 1), new Vector2(1200, 60), new Vector2(120, -290), new Vector2(0, 1));
            var rule = UIKit.Image("Rule", rt, Palette.Danger.WithAlpha(0.9f));
            rule.rectTransform.Place(new Vector2(0, 1), new Vector2(520, 4), new Vector2(120, -350), new Vector2(0, 1));

            float y = -440f;
            void Add(string label, Action act)
            {
                var b = UIKit.Button(label, rt, label, 46, act);
                ((RectTransform)b.transform).Place(new Vector2(0, 1), new Vector2(620, 74), new Vector2(120, y), new Vector2(0, 1));
                y -= 84f;
            }
            Add(Texts.MenuPlay, () => Show(setupScreen));
            Add(Texts.MenuOptions, () => OpenOptions(titleScreen));
            Add(Texts.MenuCredits, () => Show(creditsScreen));
            Add(Texts.MenuQuit, () => GameManager.I.Quit());

            var controls = UIKit.Text("Controls", rt, Texts.Controls, 22, Palette.Bone.WithAlpha(0.6f), UIKit.Body, TextAlignmentOptions.BottomLeft);
            controls.rectTransform.Place(new Vector2(0, 0), new Vector2(1100, 110), new Vector2(120, 60), new Vector2(0, 0));
        }

        // Label + "‹ value ›" selector row.
        void Selector(Transform parent, string label, float y, Func<string> value, Action<int> step, float labelX = -430f)
        {
            var l = UIKit.Text(label, parent, label, 30, Palette.Bone.WithAlpha(0.8f), UIKit.Body, TextAlignmentOptions.Left);
            l.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(420, 50), new Vector2(labelX + 210, y), new Vector2(0.5f, 1));
            var v = UIKit.Text("Value", parent, value(), 32, Palette.Amber, UIKit.Bold);
            v.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(330, 50), new Vector2(230, y), new Vector2(0.5f, 1));
            Action refresh = () => v.text = value();
            var prev = UIKit.Button("Prev", parent, "‹", 44, () => { step(-1); RefreshAll(); }, TextAlignmentOptions.Center, 60);
            ((RectTransform)prev.transform).Place(new Vector2(0.5f, 1), new Vector2(60, 56), new Vector2(30, y + 2), new Vector2(0.5f, 1));
            var next = UIKit.Button("Next", parent, "›", 44, () => { step(1); RefreshAll(); }, TextAlignmentOptions.Center, 60);
            ((RectTransform)next.transform).Place(new Vector2(0.5f, 1), new Vector2(60, 56), new Vector2(430, y + 2), new Vector2(0.5f, 1));
            refreshers.Add(refresh);
        }

        void Toggle(Transform parent, string label, float y, Func<bool> get, Action<bool> set, float labelX = -430f)
        {
            var l = UIKit.Text(label, parent, label, 30, Palette.Bone.WithAlpha(0.8f), UIKit.Body, TextAlignmentOptions.Left);
            l.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(420, 50), new Vector2(labelX + 210, y), new Vector2(0.5f, 1));
            var box = UIKit.Image("Box", parent, Palette.Bone.WithAlpha(0.2f), null, true);
            box.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(40, 40), new Vector2(230, y - 5), new Vector2(0.5f, 1));
            var fill = UIKit.Image("Fill", box.rectTransform, Palette.Amber);
            fill.rectTransform.Stretch(7, 7, 7, 7);
            var btn = box.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.transition = UnityEngine.UI.Selectable.Transition.None;
            Action refresh = () => fill.enabled = get();
            btn.onClick.AddListener(() =>
            {
                set(!get());
                Sfx.Play("ui_click", 0.7f);
                RefreshAll();
            });
            refresh();
            refreshers.Add(refresh);
        }

        void SliderRow(Transform parent, string label, float y, float min, float max, Func<float> get, Action<float> set)
        {
            var l = UIKit.Text(label, parent, label, 30, Palette.Bone.WithAlpha(0.8f), UIKit.Body, TextAlignmentOptions.Left);
            l.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(420, 50), new Vector2(-220, y), new Vector2(0.5f, 1));
            var rt = UIKit.Rect("Slider", parent).Place(new Vector2(0.5f, 1), new Vector2(400, 40), new Vector2(230, y - 5), new Vector2(0.5f, 1));
            var back = UIKit.Image("Back", rt, Palette.Bone.WithAlpha(0.18f), null, true);
            back.rectTransform.Stretch(0, 16, 0, 16);
            var fillArea = UIKit.Rect("FillArea", rt).Stretch(0, 16, 0, 16);
            var fill = UIKit.Image("Fill", fillArea, Palette.Amber.WithAlpha(0.85f));
            fill.rectTransform.Stretch();
            var handleArea = UIKit.Rect("HandleArea", rt).Stretch(8, 0, 8, 0);
            var handle = UIKit.Image("Handle", handleArea, Palette.Bone, null, true);
            handle.rectTransform.sizeDelta = new Vector2(16, 0);
            var slider = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = get();
            slider.onValueChanged.AddListener(v =>
            {
                set(v);
                GameSettings.NotifyChanged();
            });
            refreshers.Add(() => slider.SetValueWithoutNotify(get()));
        }

        void RefreshAll()
        {
            foreach (var r in refreshers) r();
            if (difficultyHint != null) difficultyHint.text = GameSettings.DifficultyHint(GameSettings.Difficulty);
            GameSettings.Save();
        }

        static int Wrap(int v, int count) => (v % count + count) % count;

        void BuildSetup()
        {
            var rt = Screen("Setup", out setupScreen, 0.72f);
            var panel = Panel(rt, new Vector2(1180, 860), Vector2.zero);
            Header(panel, "ПЕРЕД НОЧЬЮ", -44);

            float y = -150f;
            Selector(panel, Texts.OptDifficulty, y, () => GameSettings.DifficultyName(GameSettings.Difficulty),
                d => GameSettings.Difficulty = (Difficulty)Wrap((int)GameSettings.Difficulty + d, 5));
            y -= 70f;

            var hintBack = UIKit.Image("HintBack", panel, Palette.Ink.WithAlpha(0.6f));
            hintBack.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(900, 110), new Vector2(0, y), new Vector2(0.5f, 1));
            difficultyHint = UIKit.Text("Hint", hintBack.rectTransform, "", 26, Palette.Bone, UIKit.Body);
            difficultyHint.fontStyle = FontStyles.Italic;
            difficultyHint.rectTransform.Stretch(20, 8, 20, 8);
            y -= 140f;

            Selector(panel, Texts.OptHunters, y, () => GameSettings.HunterModeName(GameSettings.Hunters),
                d => GameSettings.Hunters = (HunterMode)Wrap((int)GameSettings.Hunters + d, 3));
            y -= 70f;
            Toggle(panel, Texts.OptDarker, y, () => GameSettings.Darker, v => GameSettings.Darker = v);
            y -= 64f;
            Toggle(panel, Texts.OptExtraLocks, y, () => GameSettings.ExtraLocks, v => GameSettings.ExtraLocks = v);
            y -= 64f;
            Toggle(panel, Texts.OptMusic, y, () => GameSettings.Music, v => GameSettings.Music = v);
            y -= 70f;
            Selector(panel, Texts.OptQuality, y, () => GameSettings.QualityName(GameSettings.Quality),
                d => { GameSettings.Quality = Wrap(GameSettings.Quality + d, 3); GameManager.I.ApplyQuality(); });

            var start = UIKit.Button("Start", panel, Texts.MenuStart, 50, () => GameManager.I.BeginRun(), TextAlignmentOptions.Center, 360);
            ((RectTransform)start.transform).Place(new Vector2(0.5f, 0), new Vector2(360, 80), new Vector2(240, 70), new Vector2(0.5f, 0));
            var back = UIKit.Button("Back", panel, Texts.MenuBack, 38, () => Show(titleScreen), TextAlignmentOptions.Center, 300);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(300, 70), new Vector2(-260, 72), new Vector2(0.5f, 0));
        }

        void BuildOptions()
        {
            var rt = Screen("Options", out optionsScreen, 0.72f);
            var panel = Panel(rt, new Vector2(1180, 950), Vector2.zero);
            Header(panel, Texts.OptionsTitle, -44);
            float y = -150f;
            SliderRow(panel, Texts.OptMusicVol, y, 0f, 1f, () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            y -= 70f;
            SliderRow(panel, Texts.OptSfxVol, y, 0f, 1f, () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v);
            y -= 70f;
            SliderRow(panel, Texts.OptSensitivity, y, 0.3f, 2.5f, () => GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
            y -= 70f;
            Toggle(panel, Texts.OptMusic, y, () => GameSettings.Music, v => GameSettings.Music = v);
            y -= 62f;
            Toggle(panel, Texts.OptHeadBob, y, () => GameSettings.HeadBob, v => GameSettings.HeadBob = v);
            y -= 68f;
            Selector(panel, Texts.OptQuality, y, () => GameSettings.QualityName(GameSettings.Quality),
                d => { GameSettings.Quality = Wrap(GameSettings.Quality + d, 3); GameManager.I.ApplyQuality(); });
            y -= 64f;
            Selector(panel, Texts.OptResolution, y, () => DisplayOptions.Name(GameSettings.ResolutionHeight),
                d => { GameSettings.ResolutionHeight = DisplayOptions.Step(GameSettings.ResolutionHeight, d); DisplayOptions.Apply(); });
            y -= 64f;
            Toggle(panel, Texts.OptFullscreen, y, () => GameSettings.Fullscreen,
                v => { GameSettings.Fullscreen = v; DisplayOptions.Apply(); });
            y -= 62f;
            Toggle(panel, Texts.OptItemMarkers, y, () => GameSettings.ItemMarkers, v => GameSettings.ItemMarkers = v);
            y -= 66f;
            var hint =UIKit.Text("Hint", panel, Texts.OptQualityHint, 22, Palette.Bone.WithAlpha(0.55f), UIKit.Body);
            hint.fontStyle = FontStyles.Italic;
            hint.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1000, 40), new Vector2(0, y), new Vector2(0.5f, 1));

            var back = UIKit.Button("Back", panel, Texts.MenuBack, 40, () =>
            {
                GameSettings.Save();
                Show(optionsReturn != null ? optionsReturn : titleScreen);
            }, TextAlignmentOptions.Center, 300);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(300, 70), new Vector2(0, 66), new Vector2(0.5f, 0));
        }

        void OpenOptions(GameObject returnTo)
        {
            optionsReturn = returnTo;
            Show(optionsScreen);
        }

        void BuildCredits()
        {
            var rt = Screen("Credits", out creditsScreen, 0.72f);
            var panel = Panel(rt, new Vector2(1100, 900), Vector2.zero);
            Header(panel, Texts.CreditsTitle, -44);
            var body = UIKit.Text("Body", panel, Texts.Credits, 24, Palette.Bone, UIKit.Body);
            body.lineSpacing = 2f;
            body.rectTransform.Stretch(60, 150, 60, 130);
            var back = UIKit.Button("Back", panel, Texts.MenuBack, 40, () => Show(titleScreen), TextAlignmentOptions.Center, 300);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(300, 70), new Vector2(0, 60), new Vector2(0.5f, 0));
        }

        void BuildPause()
        {
            var rt = Screen("Pause", out pauseScreen, 0.7f);
            var panel = Panel(rt, new Vector2(760, 640), Vector2.zero);
            Header(panel, Texts.PausedTitle, -48);
            float y = -170f;
            void Add(string label, Action act)
            {
                var b = UIKit.Button(label, panel, label, 42, act, TextAlignmentOptions.Center, 600);
                ((RectTransform)b.transform).Place(new Vector2(0.5f, 1), new Vector2(600, 70), new Vector2(0, y), new Vector2(0.5f, 1));
                y -= 86f;
            }
            Add(Texts.MenuResume, () => GameManager.I.SetPaused(false));
            Add(Texts.MenuOptions, () => OpenOptions(pauseScreen));
            Add(Texts.MenuRestart, () => GameManager.I.Restart());
            Add(Texts.MenuToTitle, () => GameManager.I.ToTitle());
        }

        void BuildNote()
        {
            var rt = Screen("Note", out noteScreen, 0.6f);
            var paper = UIKit.Image("Paper", rt, new Color(0.80f, 0.74f, 0.60f, 1f), UIKit.Grime(), true);
            paper.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(820, 940), new Vector2(0, 10));
            paper.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f);
            noteTitle = UIKit.Text("Title", paper.rectTransform, "", 34, new Color(0.25f, 0.13f, 0.08f), UIKit.Bold, TextAlignmentOptions.TopLeft);
            noteTitle.rectTransform.Stretch(70, 0, 70, 60);
            noteBody = UIKit.Text("Body", paper.rectTransform, "", 44, new Color(0.10f, 0.09f, 0.12f), UIKit.Hand, TextAlignmentOptions.TopLeft);
            noteBody.lineSpacing = -8f;
            noteBody.rectTransform.Stretch(70, 70, 70, 130);
            var hint = UIKit.Text("Hint", rt, "E / Esc: отложить", 24, Palette.Bone.WithAlpha(0.7f), UIKit.Body);
            hint.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(600, 40), new Vector2(0, 28), new Vector2(0.5f, 0));
        }

        void BuildCode()
        {
            var rt = Screen("Code", out codeScreen, 0.6f);
            codePanel = Panel(rt, new Vector2(760, 520), Vector2.zero);
            Header(codePanel, "КОДОВЫЙ ЗАМОК", -40);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                float x = -225f + i * 150f;
                var up = UIKit.Button("Up" + i, codePanel, "▲", 34, () => Spin(index, 1), TextAlignmentOptions.Center, 110);
                ((RectTransform)up.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(110, 56), new Vector2(x, 118));
                var cell = UIKit.Image("Cell" + i, codePanel, Palette.Ink.WithAlpha(0.85f));
                cell.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(110, 140), new Vector2(x, 20));
                digitTexts[i] = UIKit.Text("Digit", cell.rectTransform, "0", 92, Palette.Amber, UIKit.Bold);
                digitTexts[i].rectTransform.Stretch();
                var down = UIKit.Button("Down" + i, codePanel, "▼", 34, () => Spin(index, -1), TextAlignmentOptions.Center, 110);
                ((RectTransform)down.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(110, 56), new Vector2(x, -80));
            }
            var open = UIKit.Button("Open", codePanel, "Открыть", 42, TryCode, TextAlignmentOptions.Center, 300);
            ((RectTransform)open.transform).Place(new Vector2(0.5f, 0), new Vector2(300, 70), new Vector2(160, 52), new Vector2(0.5f, 0));
            var back = UIKit.Button("Back", codePanel, Texts.MenuBack, 36, CloseModal, TextAlignmentOptions.Center, 260);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0), new Vector2(260, 70), new Vector2(-180, 52), new Vector2(0.5f, 0));
        }

        void BuildEnd()
        {
            var rt = Screen("End", out endScreen, 0.86f);
            endTitle = UIKit.Text("Title", rt, "", 96, Palette.Bone, UIKit.Display);
            endTitle.characterSpacing = 8f;
            endTitle.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(1700, 130), new Vector2(0, -170), new Vector2(0.5f, 1));
            var rule = UIKit.Image("Rule", rt, Palette.Danger.WithAlpha(0.9f));
            rule.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(420, 4), new Vector2(0, -320), new Vector2(0.5f, 1));
            endStats = UIKit.Text("Stats", rt, "", 36, Palette.Bone, UIKit.Body);
            endStats.lineSpacing = 14f;
            endStats.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1200, 260), new Vector2(0, 40));
            endEpilogue = UIKit.Text("Epilogue", rt, "", 30, Palette.Amber, UIKit.Body);
            endEpilogue.fontStyle = FontStyles.Italic;
            endEpilogue.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1400, 80), new Vector2(0, -150));
            var again = UIKit.Button("Again", rt, Texts.MenuRestart, 42, () => GameManager.I.Restart(), TextAlignmentOptions.Center, 420);
            ((RectTransform)again.transform).Place(new Vector2(0.5f, 0), new Vector2(420, 70), new Vector2(-260, 130), new Vector2(0.5f, 0));
            var menu = UIKit.Button("Menu", rt, Texts.MenuToTitle, 42, () => GameManager.I.ToTitle(), TextAlignmentOptions.Center, 420);
            ((RectTransform)menu.transform).Place(new Vector2(0.5f, 0), new Vector2(420, 70), new Vector2(260, 130), new Vector2(0.5f, 0));
        }

        void BuildCards()
        {
            fadeImage = UIKit.Image("Fade", root, Palette.Ink.WithAlpha(0f));
            fadeImage.rectTransform.Stretch();
            var cardRt = UIKit.Rect("Card", root).Stretch();
            cardGroup = UIKit.Group(cardRt.gameObject);
            cardGroup.interactable = false;
            cardGroup.blocksRaycasts = false;
            // Soft dark band so the line reads over a bright dawn sky as well as over black.
            var band = UIKit.Image("Band", cardRt, Palette.Ink.WithAlpha(0.72f), UIKit.Dot());
            band.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(2600, 520), new Vector2(0, -10));
            cardTitle = UIKit.Text("Title", cardRt, "", 110, Palette.Bone, UIKit.Display);
            cardTitle.characterSpacing = 14f;
            cardTitle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1700, 150), new Vector2(0, 50));
            cardBody = UIKit.Text("Body", cardRt, "", 38, Palette.Bone.WithAlpha(0.9f), UIKit.Body);
            cardBody.fontStyle = FontStyles.Italic;
            cardBody.lineSpacing = 10f;
            cardBody.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(1400, 240), new Vector2(0, -60));
            cardGroup.alpha = 0f;
            flashImage = UIKit.Image("Flash", root, Palette.Bone.WithAlpha(0f));
            flashImage.rectTransform.Stretch();
        }

        // ------------------------------------------------------------------ screens

        void Show(GameObject screen)
        {
            foreach (var s in screens) s.SetActive(s == screen);
            if (screen != null) RefreshAll();
        }

        public void ShowTitle()
        {
            Show(titleScreen);
            hud.alpha = 0f;
        }

        public void HideMenus() => Show(null);

        public void ShowPause(bool on)
        {
            if (on) Show(pauseScreen);
            else Show(null);
        }

        public bool AnyMenuOpen
        {
            get
            {
                foreach (var s in screens) if (s.activeSelf) return true;
                return false;
            }
        }

        public void ShowEnd(string title, string stats, string epilogue, Color titleColor)
        {
            endTitle.text = title;
            endTitle.color = titleColor;
            endStats.text = stats;
            endEpilogue.text = epilogue;
            // The ending arrives on a black fade: the result screen has to sit above it.
            endScreen.transform.SetAsLastSibling();
            Show(endScreen);
            StartCoroutine(Ease.Tween(0.6f, t => endTitle.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, t), Ease.OutBack));
        }

        public void ShowHud(bool on) => StartCoroutine(Ease.Tween(0.4f, t => hud.alpha = on ? t : 1f - t));

        // ------------------------------------------------------------------ hud api

        public void SetPrompt(string text, bool hasTarget)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (show) promptText.text = text;
            promptGroup.alpha = Ease.Damp(promptGroup.alpha, show ? 1f : 0f, 14f, Time.unscaledDeltaTime);
            crossTarget = hasTarget ? 1f : 0f;
        }

        public void SetHeld(ItemId id, int flares)
        {
            if (id == ItemId.None)
            {
                heldText.text = flares > 0 ? $"Сигнальные патроны: {flares}" : "";
                heldHint.text = "";
                return;
            }
            heldText.text = id == ItemId.FlareGun ? $"{Texts.ItemName(id)}  ·  {flares}" : Texts.ItemName(id);
            heldHint.text = Texts.DropHint;
            StartCoroutine(Ease.Tween(0.2f, t => heldText.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.2f, 1f, t), Ease.OutBack));
        }

        public void SetNight(int night, int total) => nightText.text = $"НОЧЬ {night} ИЗ {total}";

        public void Toast(string title, string body, float seconds = 3.2f)
        {
            toastTitle.text = title;
            toastBody.text = body;
            toastTimer = seconds;
        }

        public void SetDanger(float v) => dangerTarget = Mathf.Clamp01(v);

        public void SetAlert(float awareness, bool chase, bool searching)
        {
            alertTarget = Mathf.Clamp01(awareness);
            string text;
            Color color;
            if (chase) { text = "погоня"; color = Palette.Danger; }
            else if (awareness >= 0.15f) { text = "вас замечают"; color = Palette.Amber; }
            else if (searching) { text = "вас ищут"; color = Palette.Bone; }
            else { text = ""; color = Palette.Bone; }
            if (text.Length > 0)
            {
                alertText.text = text;
                alertText.color = Palette.Bone.WithAlpha(chase ? 1f : 0.85f);
                alertFill.color = color;
                alertShown = 1f;
            }
            else alertShown = 0f;
            if (searching && !chase && awareness < 0.15f) alertTarget = 0.3f;
        }
        public void SetDread(float v) => dreadTarget = Mathf.Clamp01(v);

        public void Flash(Color color, float alpha, float seconds)
        {
            StartCoroutine(Ease.Tween(seconds, t => flashImage.color = color.WithAlpha(alpha * (1f - t)), Ease.OutCubic));
        }

        public void SetFade(float alpha) => fadeImage.color = Palette.Ink.WithAlpha(alpha);

        public IEnumerator Fade(float to, float seconds)
        {
            float from = fadeImage.color.a;
            yield return Ease.Tween(seconds, t => fadeImage.color = Palette.Ink.WithAlpha(Mathf.Lerp(from, to, t)), Ease.InOutSine);
        }

        public IEnumerator Card(string title, string body, float hold, float fade = 0.9f)
        {
            cardTitle.text = title ?? "";
            cardBody.text = body ?? "";
            cardBody.rectTransform.anchoredPosition = new Vector2(0, string.IsNullOrEmpty(title) ? 0 : -70);
            cardTitle.rectTransform.localScale = Vector3.one;
            yield return Ease.Tween(fade, t => cardGroup.alpha = t, Ease.InOutSine);
            yield return Ease.Wait(hold);
            yield return Ease.Tween(fade, t => cardGroup.alpha = 1f - t, Ease.InOutSine);
        }

        // ------------------------------------------------------------------ modals

        public void ShowNote(string title, string body, bool handwritten)
        {
            noteTitle.text = title;
            noteBody.text = body;
            noteBody.font = handwritten ? UIKit.Hand : UIKit.Body;
            noteBody.fontSize = handwritten ? 44 : 30;
            Show(noteScreen);
            GameManager.I.SetModal(true);
        }

        public void OpenCodeLock(CodeLock codeLock)
        {
            activeLock = codeLock;
            for (int i = 0; i < 4; i++) digitTexts[i].text = digits[i].ToString();
            Show(codeScreen);
            GameManager.I.SetModal(true);
        }

        void Spin(int index, int dir)
        {
            digits[index] = Wrap(digits[index] + dir, 10);
            digitTexts[index].text = digits[index].ToString();
            Sfx.Play("code_click", 0.8f);
            StartCoroutine(Ease.Tween(0.14f, t => digitTexts[index].rectTransform.localScale = Vector3.one * Mathf.Lerp(1.18f, 1f, t)));
        }

        void TryCode()
        {
            if (activeLock == null) return;
            if (activeLock.Try(digits))
            {
                Flash(Palette.Amber, 0.25f, 0.4f);
                CloseModal();
                Toast(Texts.GateCode, "Скоба отошла.");
            }
            else
            {
                Sfx.Play("door_locked", 0.8f);
                NoiseSystem.Emit(activeLock.transform.position, 4f);
                StartCoroutine(Ease.Tween(0.35f, t => codePanel.anchoredPosition = new Vector2(Mathf.Sin(t * 28f) * 14f * (1f - t), 0), Ease.Linear));
            }
        }

        public void CloseModal()
        {
            if (!ModalOpen) return;
            Show(null);
            activeLock = null;
            GameManager.I.SetModal(false);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.I;

            crossValue = Ease.Damp(crossValue, crossTarget, 16f, dt);
            crossRing.color = Palette.Amber.WithAlpha(crossValue * 0.9f);
            crossRing.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, crossValue);
            crossDot.color = Color.Lerp(Palette.Bone.WithAlpha(0.6f), Palette.Amber, crossValue);

            if (toastTimer > 0f)
            {
                toastTimer -= dt;
                toastGroup.alpha = Ease.Damp(toastGroup.alpha, 1f, 10f, dt);
            }
            else toastGroup.alpha = Ease.Damp(toastGroup.alpha, 0f, 4f, dt);

            dangerValue = Ease.Damp(dangerValue, dangerTarget, 4f, dt);
            alertValue = Ease.Damp(alertValue, alertTarget, 8f, dt);
            if (alertFill != null)
            {
                alertFill.fillAmount = alertValue;
                alertGroup.alpha = Ease.Damp(alertGroup.alpha, alertShown, 6f, dt);
            }
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6.5f);
            dangerImage.color = Palette.Danger.WithAlpha(dangerValue * 0.55f * pulse);
            dreadValue = Ease.Damp(dreadValue, dreadTarget, 5f, dt);
            dreadImage.color = Palette.GhostLight.WithAlpha(dreadValue * 0.6f);

            if (gm != null && gm.Player != null && gm.State == GameState.Playing)
                stanceText.text = gm.Player.IsHidden ? "в укрытии" : gm.Player.IsCrouching ? "пригнувшись, тихо" : gm.Player.IsSprinting ? "бег, слышно далеко" : "";

            if (ModalOpen)
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || (noteScreen.activeSelf && kb.eKey.wasPressedThisFrame && modalFrames > 2)))
                    CloseModal();
                modalFrames++;
            }
            else modalFrames = 0;
        }

        int modalFrames;
    }
}
