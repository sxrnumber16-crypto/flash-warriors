using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using NeonClash.Net;
using NeonClash.Sim;
using NeonClash.View;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NeonClash
{
    public sealed class Main : MonoBehaviour
    {
        private MatchSim _sim;
        private SpriteFighterView _view1, _view2;
        private BackgroundView _bg;
        private Particles _particles;
        private Camera _cam;
        private Sfx _sfx;
        private Font _font;

        // HUD
        private Image _hp1, _hp2, _meter1, _meter2;
        private Image _port1, _port2;
        private string _portHair1 = "", _portHair2 = "";
        private Text _name1, _name2, _timer, _roundLabel, _combo, _announce;
        private Text[] _pips1 = new Text[2], _pips2 = new Text[2];
        private GameObject _menuPanel, _endPanel, _lanPanel, _touchLayer;
        private GameObject _introPanel, _modePanel, _charPanel, _ladderPanel, _practicePanel, _settingsPanel;
        private Image _tapImg;
        private GameObject _taglineGo;
        private bool _soundOn = true;
        private int _ladderSel;
        private Image _charPreviewImg, _ladderPreviewImg, _endTitleImg, _endSubImg;
        private Text _charPreviewName, _ladderPreviewName, _ladderPreviewTitle;
        private readonly List<AngledBtn> _charRows = new List<AngledBtn>();
        private readonly List<AngledBtn> _ladderRows = new List<AngledBtn>();
        private readonly List<AngledBtn> _practiceOppChips = new List<AngledBtn>();
        private readonly List<AngledBtn> _practiceBehChips = new List<AngledBtn>();
        private readonly List<AngledBtn> _diffChips = new List<AngledBtn>();
        private readonly List<AngledBtn> _soundChips = new List<AngledBtn>();

        private sealed class AngledBtn
        {
            public Button Btn;
            public Image Bg;
            public Image Label;
            public Image Icon;
            public Text Latin;
            public bool Locked;
        }
        private string _flowTarget = "arcade";
        private string _playerChar = "mh1";
        private int _difficulty; // 0 Easy 1 Normal 2 Hard
        private int _practiceLevel;
        private int _practiceBehavior = 2; // 0 dummy 1 block 2 easy fight 3 normal fight
        private GameObject _practiceExitBtn;
        private GameObject _hudRoot;
        private readonly List<Image> _diffBtnImgs = new List<Image>();
        private readonly List<Image> _charBtnImgs = new List<Image>();
        private readonly List<Image> _practiceLevelImgs = new List<Image>();
        private readonly List<Image> _practiceBehaviorImgs = new List<Image>();
        private static readonly (string key, string name)[] Roster =
        {
            ("mh1", "MARTIAL HERO"), ("mh2", "MARTIAL HERO 2"), ("mh3", "MARTIAL HERO 3"),
            ("fantasy_warrior", "FANTASY WARRIOR"), ("hero_knight", "HERO KNIGHT"),
            ("huntress", "HUNTRESS"), ("evil_wizard", "EVIL WIZARD"),
        };
        private Text _endTitle, _endSub, _lanStatus, _lobbyLabel, _bracketLabel;
        private InputField _ipField;
        private Button _startTourneyBtn;
        private Text _sizeBtnText;

        // state
        private string _mode = "menu"; // menu solo net ai_match
        private int _unlocked, _bestCombo, _currentLevel;
        private int _frameNo;
        private readonly Dictionary<string, int> _buffer = new Dictionary<string, int>();
        private bool _pendingDash;
        private int _lastTapDir, _lastTapFrame = -100;
        private float _trauma, _announceT;
        private readonly Dictionary<string, bool> _touchHeld = new Dictionary<string, bool>();
        private readonly Dictionary<string, bool> _touchPressed = new Dictionary<string, bool>();

        // touch controls v2: virtual joystick + big action buttons, raw multi-touch
        private sealed class TouchBtn
        {
            public string Action;
            public Vector2 Center;
            public float Radius;
            public Image Img;
            public RectTransform Rt;
            public Color BaseColor;
            public int Owner = -999;
        }
        private readonly List<TouchBtn> _touchBtns = new List<TouchBtn>();
        private RectTransform _joyBaseRt, _joyKnobRt;
        private Image _joyBaseImg, _joyKnobImg;
        private Vector2 _joyHome = new Vector2(118f, 448f);
        private Vector2 _joyBase;
        private int _joyOwner = -999;
        private Vector2 _joyAxis;
        private bool _joyJumpArmed = true;
        private float _joyPrevAx;
        private bool _paused;
        private GameObject _pausePanel;

        // net lockstep
        private LanManager _lan;
        private const int InputDelay = 3;
        private int _netFrame, _netSendFrame, _netOppPeer, _netMatchId, _netDesync;
        private readonly Dictionary<int, int> _localInputs = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _remoteInputs = new Dictionary<int, int>();
        private readonly Dictionary<int, uint> _remoteHashes = new Dictionary<int, uint>();
        private bool _netReported, _netP1IsMe;
        private int _aiMatchId, _aiMatchMySide;
        private bool _tourneyMode;
        private int _tourneySize = 8;
        private Tournament _tourney;
        private bool _tourneyActive;
        private AiController _proxyAi;
        private Rng _proxyRng;

        // test autopilot
        private string _testMode = "";
        private bool _testStarted;
        private float _testTimeout;

        private static readonly string[] LadderChars =
            { "fantasy_warrior", "mh2", "hero_knight", "huntress", "mh3", "evil_wizard", "mh2", "mh3" };
        private static readonly Color[] LadderTints =
        {
            Color.white, Color.white, Color.white, Color.white,
            Color.white, Color.white, new Color(0.72f, 0.8f, 1.05f), new Color(1.18f, 0.88f, 0.62f),
        };

        private void SetPlayerChar(SpriteFighterView v)
        {
            v.SetCharacter(_playerChar);
            v.Tint = Color.white;
        }

        private void SetLadderChar(SpriteFighterView v, int level)
        {
            level = Mathf.Clamp(level, 0, 7);
            v.SetCharacter(LadderChars[level]);
            v.Tint = LadderTints[level];
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _cam = Camera.main;
            if (_cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _cam = camGo.AddComponent<Camera>();
            }
            _cam.orthographic = true;
            _cam.orthographicSize = 270f;
            _cam.transform.position = new Vector3(480f, 270f, -10f);
            _cam.backgroundColor = new Color(0.08f, 0.04f, 0.07f);
            _cam.clearFlags = CameraClearFlags.SolidColor;

            var bgGo = new GameObject("Background");
            _bg = bgGo.AddComponent<BackgroundView>();
            var pGo = new GameObject("Particles");
            _particles = pGo.AddComponent<Particles>();
            var v1Go = new GameObject("Fighter1");
            _view1 = v1Go.AddComponent<SpriteFighterView>();
            var v2Go = new GameObject("Fighter2");
            _view2 = v2Go.AddComponent<SpriteFighterView>();
            ArtLoader.ApplyBackground(_bg);
            var sfxGo = new GameObject("Sfx");
            _sfx = sfxGo.AddComponent<Sfx>();
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            BuildHud();
            BuildMenu();
            BuildEndPanel();
            BuildLanPanel();
            BuildTouchControls();
            LoadSave();
            _proxyAi = new AiController(3);
            _proxyRng = new Rng(999);
            _lan = new LanManager();
            WireLanEvents();
            StartAttract();
            ShowMenu();
            _menuPanel.SetActive(false);
            if (_introPanel != null) _introPanel.SetActive(true);
            CheckTestArgs();
        }

        // ---------- save ----------
        private void LoadSave()
        {
            _unlocked = PlayerPrefs.GetInt("unlocked", 0);
            _playerChar = PlayerPrefs.GetString("player_char", "mh1");
            _difficulty = PlayerPrefs.GetInt("difficulty", 0);
            _soundOn = PlayerPrefs.GetInt("sound_on", 1) == 1;
            _bestCombo = PlayerPrefs.GetInt("best_combo", 0);
        }

        private void SaveProgress()
        {
            PlayerPrefs.SetInt("unlocked", _unlocked);
            PlayerPrefs.SetInt("best_combo", _bestCombo);
            PlayerPrefs.Save();
        }

        // ---------- HUD ----------
        private Text MakeText(Transform parent, string text, int size, Color col, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = _font;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }

        private Image MakeImage(Transform parent, Color col)
        {
            var go = new GameObject("Image");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return img;
        }

        private static void Rect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private void BuildHud()
        {
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _hudRoot = new GameObject("HudRoot");
            _hudRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform hrt = _hudRoot.AddComponent<RectTransform>();
            hrt.anchorMin = Vector2.zero;
            hrt.anchorMax = Vector2.one;
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;
            Transform c = _hudRoot.transform;

            // portrait medallions (generated; painted versions swap in Dec 19)
            _port1 = MakeImage(c, Color.white);
            Rect(_port1.rectTransform, 12f, 10f, 48f, 48f);
            _port2 = MakeImage(c, Color.white);
            Rect(_port2.rectTransform, 900f, 10f, 48f, 48f);

            _name1 = MakeText(c, "SALMAN", 15, Color.white, TextAnchor.MiddleLeft);
            Rect(_name1.rectTransform, 66f, 12f, 300f, 20f);
            _name2 = MakeText(c, "RAJU", 15, Color.white, TextAnchor.MiddleRight);
            Rect(_name2.rectTransform, 594f, 12f, 300f, 20f);

            Image hpBg1 = MakeImage(c, new Color(0.15f, 0.12f, 0.12f));
            Rect(hpBg1.rectTransform, 66f, 34f, 340f, 16f);
            _hp1 = MakeImage(c, new Color(1f, 0.55f, 0.1f));
            Rect(_hp1.rectTransform, 68f, 36f, 336f, 12f);
            Image hpBg2 = MakeImage(c, new Color(0.15f, 0.12f, 0.12f));
            Rect(hpBg2.rectTransform, 554f, 34f, 340f, 16f);
            _hp2 = MakeImage(c, new Color(1f, 0.55f, 0.1f));
            Rect(_hp2.rectTransform, 556f, 36f, 336f, 12f);
            _hp2.rectTransform.pivot = new Vector2(1f, 1f);
            _hp2.rectTransform.anchoredPosition = new Vector2(892f, -36f);

            Image mBg1 = MakeImage(c, new Color(0.15f, 0.12f, 0.12f));
            Rect(mBg1.rectTransform, 66f, 52f, 340f, 8f);
            _meter1 = MakeImage(c, new Color(0.98f, 0.8f, 0.08f));
            Rect(_meter1.rectTransform, 67f, 53f, 338f, 6f);
            Image mBg2 = MakeImage(c, new Color(0.15f, 0.12f, 0.12f));
            Rect(mBg2.rectTransform, 554f, 52f, 340f, 8f);
            _meter2 = MakeImage(c, new Color(0.98f, 0.8f, 0.08f));
            Rect(_meter2.rectTransform, 555f, 53f, 338f, 6f);
            _meter2.rectTransform.pivot = new Vector2(1f, 1f);
            _meter2.rectTransform.anchoredPosition = new Vector2(893f, -53f);

            for (int i = 0; i < 2; i++)
            {
                _pips1[i] = MakeText(c, "●", 14, new Color(0.35f, 0.35f, 0.35f));
                Rect(_pips1[i].rectTransform, 66f + i * 20f, 62f, 18f, 18f);
                _pips2[i] = MakeText(c, "●", 14, new Color(0.35f, 0.35f, 0.35f));
                Rect(_pips2[i].rectTransform, 876f - i * 20f, 62f, 18f, 18f);
            }

            _timer = MakeText(c, "60", 30, Color.white);
            Rect(_timer.rectTransform, 430f, 10f, 100f, 34f);
            _roundLabel = MakeText(c, "ROUND 1", 12, new Color(0.85f, 0.85f, 0.85f));
            Rect(_roundLabel.rectTransform, 430f, 44f, 100f, 16f);
            _combo = MakeText(c, "", 22, new Color(0.98f, 0.8f, 0.08f));
            Rect(_combo.rectTransform, 380f, 110f, 200f, 28f);
            _announce = MakeText(c, "", 44, Color.white);
            Rect(_announce.rectTransform, 180f, 200f, 600f, 56f);
        }

        private Button MakeButton(Transform parent, string label, float x, float y, float w, float h, Action onClick, int fontSize = 16)
        {
            var go = new GameObject("Button_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.1f, 0.07f, 0.16f, 0.92f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.25f, 0.18f, 0.4f, 0.95f);
            colors.pressedColor = new Color(0.4f, 0.28f, 0.6f, 0.95f);
            btn.colors = colors;
            Rect(go.GetComponent<RectTransform>(), x, y, w, h);
            Text t = MakeText(go.transform, label, fontSize, Color.white);
            RectTransform trt = t.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            return btn;
        }

        private GameObject MakePanel(float x, float y, float w, float h)
        {
            Transform canvas = FindObjectOfType<Canvas>().transform;
            var go = new GameObject("Panel");
            go.transform.SetParent(canvas, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.05f, 0.03f, 0.09f, 0.94f);
            Rect(go.GetComponent<RectTransform>(), x, y, w, h);
            return go;
        }

        private void HideAllPanels()
        {
            foreach (GameObject panel in new[] { _menuPanel, _modePanel, _charPanel, _ladderPanel, _practicePanel, _settingsPanel, _lanPanel, _endPanel })
                if (panel != null) panel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);
            if (_taglineGo != null) _taglineGo.SetActive(false);
        }

        private void ShowHud()
        {
            if (_hudRoot != null) _hudRoot.SetActive(true);
        }

        // ---------- premium menu design (reference-style) ----------
        private static Sprite UiSprite(string name) => Resources.Load<Sprite>("ui/" + name);
        private static Sprite LabelSprite(string key) => Resources.Load<Sprite>("labels/" + key);

        private Image MakeUiImage(Transform parent, Sprite sprite, float x, float y, float w, float h, Color? tint = null)
        {
            var go = new GameObject("UiImg");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.raycastTarget = false;
            Rect(go.GetComponent<RectTransform>(), x, y, w, h);
            return img;
        }

        private Image MakeLabel(Transform parent, string key, float x, float y, float h, Color? tint = null)
        {
            Sprite sp = LabelSprite(key);
            float w = sp != null ? h * sp.rect.width / sp.rect.height : h * 3f;
            return MakeUiImage(parent, sp, x, y, w, h, tint);
        }

        private GameObject MakeLeftPanel()
        {
            Transform canvas = FindObjectOfType<Canvas>().transform;
            var go = new GameObject("LeftPanel");
            go.transform.SetParent(canvas, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            MakeUiImage(go.transform, UiSprite("panel_left"), 0f, 0f, 450f, 540f);
            return go;
        }

        private void MakeLogo(Transform parent, float x, float y, float scale = 1f)
        {
            MakeUiImage(parent, UiSprite("logo_peaks"), x + 30f * scale, y, 150f * scale, 46f * scale);
            Text title = MakeText(parent, "FLASH WARRIORS", Mathf.RoundToInt(30f * scale), new Color(0.96f, 0.91f, 0.79f));
            title.fontStyle = FontStyle.Bold;
            Rect(title.rectTransform, x - 10f * scale, y + 50f * scale, 360f * scale, 40f * scale);
            Text sub = MakeText(parent, "S U N S E T   D U E L S", Mathf.RoundToInt(11f * scale), new Color(0.85f, 0.8f, 0.68f));
            Rect(sub.rectTransform, x + 2f, y + 88f * scale, 320f * scale, 18f * scale);
        }

        private AngledBtn MakeAngledButton(Transform parent, string iconKey, string labelKey, string latin,
            float x, float y, float w, float h, Action onClick, bool primary = false, bool chip = false)
        {
            var go = new GameObject("AngledBtn");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.sprite = UiSprite(chip ? "chip_normal" : "btn_normal");
            Rect(go.GetComponent<RectTransform>(), x, y, w, h);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            var ab = new AngledBtn { Btn = btn, Bg = bg };
            float lx = 20f;
            if (iconKey != null)
            {
                ab.Icon = MakeUiImage(go.transform, UiSprite("icon_" + iconKey), 18f, (h - 24f) / 2f, 24f, 24f);
                lx = 54f;
            }
            if (labelKey != null)
            {
                Sprite sp = LabelSprite(labelKey);
                float lh = h * 0.52f;
                float lw = sp != null ? lh * sp.rect.width / sp.rect.height : lh * 3f;
                float maxW = chip ? w - 20f : w - lx - 16f;
                if (lw > maxW) { lh *= maxW / lw; lw = maxW; }
                float labelX = chip ? (w - lw) / 2f : lx;
                ab.Label = MakeUiImage(go.transform, sp, labelX, (h - lh) / 2f, lw, lh);
            }
            if (latin != null)
            {
                ab.Latin = MakeText(go.transform, latin, 15, Color.white);
                ab.Latin.fontStyle = FontStyle.Bold;
                Rect(ab.Latin.rectTransform, lx, (h - 22f) / 2f, w - lx - 10f, 22f);
            }
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            SetAngledState(ab, primary, false, chip);
            return ab;
        }

        private void SetAngledState(AngledBtn ab, bool selected, bool locked, bool chip = false)
        {
            ab.Locked = locked;
            ab.Bg.sprite = UiSprite(locked ? "btn_locked" : selected ? (chip ? "chip_selected" : "btn_selected") : (chip ? "chip_normal" : "btn_normal"));
            ab.Btn.interactable = !locked;
            Color labelTint = locked ? new Color(0.55f, 0.58f, 0.6f) : selected ? new Color(0.16f, 0.09f, 0.02f) : Color.white;
            if (ab.Label != null) ab.Label.color = labelTint;
            if (ab.Icon != null) ab.Icon.color = labelTint;
            if (ab.Latin != null) ab.Latin.color = labelTint;
        }

        private void BuildTagline()
        {
            Transform canvas = FindObjectOfType<Canvas>().transform;
            _taglineGo = new GameObject("Tagline");
            _taglineGo.transform.SetParent(canvas, false);
            RectTransform rt = _taglineGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Sprite sp = LabelSprite("tagline");
            float h = 34f;
            float w = sp != null ? h * sp.rect.width / sp.rect.height : 200f;
            MakeUiImage(_taglineGo.transform, sp, 940f - w, 472f, w, h, new Color(0.96f, 0.91f, 0.79f));
            MakeUiImage(_taglineGo.transform, null, 940f - w, 512f, 64f, 4f, new Color(1f, 0.6f, 0.1f));
            _taglineGo.SetActive(false);
        }

        private void ShowTagline()
        {
            if (_taglineGo != null) _taglineGo.SetActive(true);
        }

        private void BuildMenu()
        {
            BuildTagline();
            _menuPanel = MakeLeftPanel();
            Transform p = _menuPanel.transform;
            MakeLogo(p, 36f, 30f);
            MakeAngledButton(p, "play", "play", null, 30f, 168f, 320f, 52f, ShowModePanel, primary: true);
            MakeAngledButton(p, "swords", "lan_tourney", null, 30f, 230f, 320f, 52f, ShowLanPanel);
            MakeAngledButton(p, "gear", "settings", null, 30f, 292f, 320f, 52f, ShowSettingsPanel);
            MakeLabel(p, "controls_hint", 34f, 470f, 15f, new Color(0.75f, 0.82f, 0.85f));

            BuildModePanel();
            BuildSettingsPanel();
            BuildCharPanel();
            BuildLadderPanel();
            BuildPracticePanel();
            BuildIntroPanel();
        }

        private void BuildIntroPanel()
        {
            Transform canvas = FindObjectOfType<Canvas>().transform;
            _introPanel = new GameObject("IntroPanel");
            _introPanel.transform.SetParent(canvas, false);
            RectTransform rt = _introPanel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            MakeUiImage(_introPanel.transform, UiSprite("panel_left"), 0f, 0f, 450f, 540f);
            MakeLogo(_introPanel.transform, 40f, 120f, 1.35f);
            _tapImg = MakeLabel(_introPanel.transform, "tap_start", 44f, 430f, 26f);
        }

        private void DismissIntro()
        {
            if (_introPanel == null || !_introPanel.activeSelf) return;
            _introPanel.SetActive(false);
            ShowMenu();
        }

        private void SetAttractVisible(bool visible)
        {
            if (_view1 != null) _view1.gameObject.SetActive(visible);
            if (_view2 != null) _view2.gameObject.SetActive(visible);
        }

        private void ShowModePanel()
        {
            HideAllPanels();
            SetAttractVisible(true);
            _modePanel.SetActive(true);
            ShowTagline();
            RefreshDifficultyButtons();
        }

        private void BuildModePanel()
        {
            _modePanel = MakeLeftPanel();
            Transform p = _modePanel.transform;
            MakeLabel(p, "select_mode", 36f, 34f, 30f, new Color(0.96f, 0.91f, 0.79f));
            MakeAngledButton(p, "swords", "arcade", null, 30f, 92f, 320f, 52f, () => ShowCharPanel("arcade"));
            MakeAngledButton(p, "star", "practice", null, 30f, 154f, 320f, 52f, () => ShowCharPanel("practice"));
            MakeAngledButton(p, "list", "lan_tourney", null, 30f, 216f, 320f, 52f, ShowLanPanel);
            MakeLabel(p, "difficulty", 36f, 292f, 20f, new Color(0.85f, 0.88f, 0.9f));
            string[] diffKeys = { "easy", "normal", "hard" };
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                AngledBtn chip = MakeAngledButton(p, null, diffKeys[i], null, 30f + i * 118f, 322f, 110f, 42f, () =>
                {
                    _difficulty = d;
                    PlayerPrefs.SetInt("difficulty", d);
                    PlayerPrefs.Save();
                    RefreshDifficultyButtons();
                }, chip: true);
                _diffChips.Add(chip);
            }
            MakeAngledButton(p, "home", "back_main", null, 30f, 392f, 320f, 52f, ShowMenu);
            _modePanel.SetActive(false);
        }

        private void RefreshDifficultyButtons()
        {
            for (int i = 0; i < _diffChips.Count; i++)
                SetAngledState(_diffChips[i], i == _difficulty, false, chip: true);
        }

        private void ShowSettingsPanel()
        {
            HideAllPanels();
            SetAttractVisible(true);
            _settingsPanel.SetActive(true);
            ShowTagline();
            RefreshDifficultyButtons();
            RefreshSoundButtons();
        }

        private void BuildSettingsPanel()
        {
            _settingsPanel = MakeLeftPanel();
            Transform p = _settingsPanel.transform;
            MakeLabel(p, "settings", 36f, 34f, 30f, new Color(0.96f, 0.91f, 0.79f));
            MakeLabel(p, "difficulty", 36f, 96f, 20f, new Color(0.85f, 0.88f, 0.9f));
            string[] diffKeys = { "easy", "normal", "hard" };
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                AngledBtn chip = MakeAngledButton(p, null, diffKeys[i], null, 30f + i * 118f, 126f, 110f, 42f, () =>
                {
                    _difficulty = d;
                    PlayerPrefs.SetInt("difficulty", d);
                    PlayerPrefs.Save();
                    RefreshDifficultyButtons();
                }, chip: true);
                _diffChips.Add(chip);
            }
            MakeLabel(p, "sound_label", 36f, 196f, 20f, new Color(0.85f, 0.88f, 0.9f));
            string[] soundKeys = { "on", "off" };
            for (int i = 0; i < 2; i++)
            {
                int v = i;
                AngledBtn chip = MakeAngledButton(p, "sound", soundKeys[i], null, 30f + i * 140f, 226f, 130f, 42f, () =>
                {
                    _soundOn = v == 0;
                    PlayerPrefs.SetInt("sound_on", _soundOn ? 1 : 0);
                    PlayerPrefs.Save();
                    RefreshSoundButtons();
                }, chip: true);
                _soundChips.Add(chip);
            }
            MakeLabel(p, "controls_hint", 34f, 300f, 15f, new Color(0.75f, 0.82f, 0.85f));
            MakeAngledButton(p, "home", "back_main", null, 30f, 392f, 320f, 52f, ShowMenu);
            _settingsPanel.SetActive(false);
        }

        private void RefreshSoundButtons()
        {
            for (int i = 0; i < _soundChips.Count; i++)
                SetAngledState(_soundChips[i], (i == 0) == _soundOn, false, chip: true);
        }

        private void ShowCharPanel(string target)
        {
            _flowTarget = target;
            HideAllPanels();
            SetAttractVisible(false);
            _charPanel.SetActive(true);
            ShowTagline();
            RefreshCharButtons();
            RefreshCharPreview();
        }

        private void BuildCharPanel()
        {
            _charPanel = MakeLeftPanel();
            Transform p = _charPanel.transform;
            MakeLabel(p, "choose_fighter", 36f, 30f, 28f, new Color(0.96f, 0.91f, 0.79f));
            var tempGo = new GameObject("PortraitTemp");
            var tempView = tempGo.AddComponent<SpriteFighterView>();
            for (int i = 0; i < Roster.Length; i++)
            {
                int idx = i;
                AngledBtn row = MakeAngledButton(p, null, null, Roster[i].name, 30f, 78f + i * 52f, 320f, 46f, () =>
                {
                    _playerChar = Roster[idx].key;
                    PlayerPrefs.SetString("player_char", _playerChar);
                    PlayerPrefs.Save();
                    RefreshCharButtons();
                    RefreshCharPreview();
                });
                tempView.SetCharacter(Roster[i].key);
                Image port = MakeUiImage(row.Btn.transform, MakePortrait(tempView, new Color(0.16f, 0.5f, 0.62f)), 12f, 4f, 38f, 38f);
                row.Latin.rectTransform.anchoredPosition = new Vector2(60f, -12f);
                _charRows.Add(row);
            }
            Destroy(tempGo);
            MakeAngledButton(p, "back", "back", null, 30f, 456f, 150f, 46f, ShowModePanel);
            // right preview
            _charPreviewImg = MakeUiImage(p, null, 360f, -200f, 700f, 700f);
            _charPreviewImg.preserveAspect = true;
            _charPreviewName = MakeText(p, "", 24, new Color(0.96f, 0.91f, 0.79f), TextAnchor.MiddleCenter);
            _charPreviewName.fontStyle = FontStyle.Bold;
            var co = _charPreviewName.gameObject.AddComponent<Outline>();
            co.effectColor = new Color(0f, 0f, 0f, 0.85f);
            co.effectDistance = new Vector2(2f, -2f);
            Rect(_charPreviewName.rectTransform, 520f, 322f, 340f, 32f);
            MakeAngledButton(p, "play", "continue", null, 560f, 404f, 260f, 52f, () =>
            {
                if (_flowTarget == "practice") ShowPracticePanel();
                else ShowLadderPanel();
            }, primary: true);
            _charPanel.SetActive(false);
        }

        private void RefreshCharButtons()
        {
            for (int i = 0; i < _charRows.Count; i++)
                SetAngledState(_charRows[i], Roster[i].key == _playerChar, false);
        }

        private void RefreshCharPreview()
        {
            int idx = System.Array.FindIndex(Roster, r => r.key == _playerChar);
            if (idx < 0) idx = 0;
            _charPreviewImg.sprite = Resources.Load<Sprite>($"art/sprites/{Roster[idx].key}/Idle_0");
            _charPreviewName.text = Roster[idx].name;
        }

        private void ShowLadderPanel()
        {
            HideAllPanels();
            SetAttractVisible(false);
            _ladderSel = Mathf.Min(_unlocked, 7);
            BuildLadderButtons();
            _ladderPanel.SetActive(true);
            ShowTagline();
            RefreshLadderPreview();
        }

        private void BuildLadderPanel()
        {
            _ladderPanel = MakeLeftPanel();
            Transform p = _ladderPanel.transform;
            MakeLabel(p, "choose_opp", 36f, 30f, 28f, new Color(0.96f, 0.91f, 0.79f));
            MakeAngledButton(p, "back", "back", null, 30f, 456f, 150f, 46f, () => ShowCharPanel("arcade"));
            _ladderPreviewImg = MakeUiImage(p, null, 400f, -170f, 620f, 620f);
            _ladderPreviewImg.preserveAspect = true;
            _ladderPreviewName = MakeText(p, "", 26, new Color(0.96f, 0.91f, 0.79f), TextAnchor.MiddleCenter);
            _ladderPreviewName.fontStyle = FontStyle.Bold;
            var lo = _ladderPreviewName.gameObject.AddComponent<Outline>();
            lo.effectColor = new Color(0f, 0f, 0f, 0.85f);
            lo.effectDistance = new Vector2(2f, -2f);
            Rect(_ladderPreviewName.rectTransform, 520f, 302f, 340f, 34f);
            _ladderPreviewTitle = MakeText(p, "", 15, new Color(0.85f, 0.88f, 0.9f), TextAnchor.MiddleCenter);
            var to = _ladderPreviewTitle.gameObject.AddComponent<Outline>();
            to.effectColor = new Color(0f, 0f, 0f, 0.85f);
            to.effectDistance = new Vector2(1.5f, -1.5f);
            Rect(_ladderPreviewTitle.rectTransform, 520f, 338f, 340f, 22f);
            MakeAngledButton(p, "play", "fight_now", null, 560f, 404f, 260f, 52f, () => StartSolo(_ladderSel), primary: true);
            _ladderPanel.SetActive(false);
        }

        private void BuildLadderButtons()
        {
            Transform p = _ladderPanel.transform;
            foreach (AngledBtn old in _ladderRows) Destroy(old.Btn.gameObject);
            _ladderRows.Clear();
            for (int i = 0; i < 8; i++)
            {
                int lvl = i;
                bool locked = lvl > _unlocked;
                AngledBtn row = MakeAngledButton(p, locked ? "lock" : null, null,
                    (i + 1) + "  " + AiController.Levels[i].Name, 30f, 74f + i * 46f, 320f, 42f,
                    locked ? null : () => { _ladderSel = lvl; RefreshLadderPreview(); });
                SetAngledState(row, lvl == _ladderSel && !locked, locked);
                _ladderRows.Add(row);
            }
        }

        private void RefreshLadderPreview()
        {
            for (int i = 0; i < _ladderRows.Count; i++)
                SetAngledState(_ladderRows[i], i == _ladderSel, i > _unlocked);
            _ladderPreviewImg.sprite = Resources.Load<Sprite>($"art/sprites/{LadderChars[_ladderSel]}/Idle_0");
            _ladderPreviewName.text = AiController.Levels[_ladderSel].Name;
            _ladderPreviewTitle.text = AiController.Levels[_ladderSel].Title;
        }

        private void ShowPracticePanel()
        {
            HideAllPanels();
            SetAttractVisible(true);
            _practicePanel.SetActive(true);
            ShowTagline();
            RefreshPracticeButtons();
        }

        private void BuildPracticePanel()
        {
            _practicePanel = MakeLeftPanel();
            Transform p = _practicePanel.transform;
            MakeLabel(p, "practice_setup", 36f, 30f, 28f, new Color(0.96f, 0.91f, 0.79f));
            MakeLabel(p, "opponent", 36f, 72f, 19f, new Color(0.85f, 0.88f, 0.9f));
            for (int i = 0; i < 8; i++)
            {
                int lvl = i;
                AngledBtn chip = MakeAngledButton(p, null, null, (i + 1) + " " + AiController.Levels[i].Name,
                    30f + (i % 2) * 176f, 100f + (i / 2) * 46f, 168f, 40f, () =>
                    {
                        _practiceLevel = lvl;
                        RefreshPracticeButtons();
                    }, chip: true);
                chip.Latin.fontSize = 12;
                _practiceOppChips.Add(chip);
            }
            MakeLabel(p, "behavior", 36f, 292f, 19f, new Color(0.85f, 0.88f, 0.9f));
            string[] behKeys = { "dummy", "block_only", "easy_fight", "normal_fight" };
            for (int i = 0; i < 4; i++)
            {
                int beh = i;
                AngledBtn chip = MakeAngledButton(p, null, behKeys[i], null,
                    30f + (i % 2) * 176f, 320f + (i / 2) * 46f, 168f, 40f, () =>
                    {
                        _practiceBehavior = beh;
                        RefreshPracticeButtons();
                    }, chip: true);
                if (chip.Label != null)
                {
                    float maxW = 150f;
                    if (chip.Label.rectTransform.sizeDelta.x > maxW)
                    {
                        float ratio = maxW / chip.Label.rectTransform.sizeDelta.x;
                        chip.Label.rectTransform.sizeDelta *= ratio;
                        chip.Label.rectTransform.anchoredPosition = new Vector2((168f - maxW) / 2f, -(40f - chip.Label.rectTransform.sizeDelta.y) / 2f);
                    }
                }
                _practiceBehChips.Add(chip);
            }
            MakeLabel(p, "practice_hint", 34f, 418f, 13f, new Color(0.75f, 0.82f, 0.85f));
            MakeAngledButton(p, "play", "start_practice", null, 30f, 448f, 220f, 48f, StartPractice, primary: true);
            MakeAngledButton(p, "back", "back", null, 260f, 448f, 130f, 48f, () => ShowCharPanel("practice"));
            _practicePanel.SetActive(false);
        }

        private void RefreshPracticeButtons()
        {
            for (int i = 0; i < _practiceOppChips.Count; i++)
                SetAngledState(_practiceOppChips[i], i == _practiceLevel, false, chip: true);
            for (int i = 0; i < _practiceBehChips.Count; i++)
                SetAngledState(_practiceBehChips[i], i == _practiceBehavior, false, chip: true);
        }

        private void StartPractice()
        {
            _mode = "practice";
            _currentLevel = _practiceLevel;
            HideAllPanels();
            ShowHud();
            _touchLayer.SetActive(true);
            if (_practiceExitBtn != null) _practiceExitBtn.SetActive(true);
            int diff = _practiceBehavior == 2 ? 0 : 1;
            _sim = new MatchSim(UnityEngine.Random.Range(1, 100000));
            _sim.Setup(-1, _practiceLevel, false, true, diff);
            SetPlayerChar(_view1);
            SetLadderChar(_view2, _practiceLevel);
        }

        private void BuildEndPanel()
        {
            _endPanel = MakeLeftPanel();
            Transform p = _endPanel.transform;
            _endTitleImg = MakeUiImage(p, LabelSprite("victory"), 36f, 60f, 200f, 56f);
            _endSubImg = MakeUiImage(p, LabelSprite("next_unlocked"), 38f, 130f, 180f, 26f);
            MakeAngledButton(p, "play", "rematch", null, 30f, 190f, 320f, 52f, () =>
            {
                if (_mode == "solo") StartSolo(_currentLevel);
                else if (_mode == "net" && !_tourneyMode) HostOrJoinRematch();
            }, primary: true);
            MakeAngledButton(p, "swords", "next_fight", null, 30f, 252f, 320f, 52f, () =>
            {
                if (_mode == "solo") StartSolo(Mathf.Min(_currentLevel + 1, 7));
            });
            MakeAngledButton(p, "home", "main_menu", null, 30f, 314f, 320f, 52f, ShowMenu);
            _endPanel.SetActive(false);
        }

        private void SetEndTitle(bool won, bool champion)
        {
            string key = won ? (champion ? "champion" : "victory") : "defeat";
            Sprite sp = LabelSprite(key);
            _endTitleImg.sprite = sp;
            float h = 56f;
            float w = sp != null ? h * sp.rect.width / sp.rect.height : 200f;
            _endTitleImg.rectTransform.sizeDelta = new Vector2(w, h);
            _endTitleImg.color = won ? new Color(1f, 0.85f, 0.3f) : new Color(0.95f, 0.5f, 0.45f);
        }

        private void SetEndSub(string key)
        {
            Sprite sp = LabelSprite(key);
            _endSubImg.sprite = sp;
            float h = 26f;
            float w = sp != null ? h * sp.rect.width / sp.rect.height : 180f;
            _endSubImg.rectTransform.sizeDelta = new Vector2(w, h);
        }

        private void BuildLanPanel()
        {
            _lanPanel = MakeLeftPanel();
            Transform p = _lanPanel.transform;
            MakeLabel(p, "lan_tourney", 36f, 30f, 28f, new Color(0.96f, 0.91f, 0.79f));
            _lanStatus = MakeText(p, "", 12, Color.white);
            Rect(_lanStatus.rectTransform, 36f, 66f, 380f, 20f);
            MakeLabel(p, "lan_hint", 36f, 88f, 13f, new Color(0.75f, 0.82f, 0.85f));
            MakeAngledButton(p, "play", "host1v1", null, 30f, 116f, 320f, 48f, Host1v1, primary: true);
            var ipGo = new GameObject("IpField");
            ipGo.transform.SetParent(p, false);
            var ipImg = ipGo.AddComponent<Image>();
            ipImg.sprite = UiSprite("btn_normal");
            ipImg.color = new Color(0.7f, 0.75f, 0.8f);
            _ipField = ipGo.AddComponent<InputField>();
            _ipField.targetGraphic = ipImg;
            Rect(ipGo.GetComponent<RectTransform>(), 30f, 174f, 200f, 44f);
            Text ipText = MakeText(ipGo.transform, "", 14, Color.white, TextAnchor.MiddleLeft);
            ipText.rectTransform.anchorMin = Vector2.zero;
            ipText.rectTransform.anchorMax = Vector2.one;
            ipText.rectTransform.offsetMin = new Vector2(16f, 0f);
            ipText.rectTransform.offsetMax = Vector2.zero;
            _ipField.textComponent = ipText;
            _ipField.text = "192.168.";
            MakeAngledButton(p, "swords", "join1v1", null, 238f, 174f, 150f, 44f, Join1v1);
            MakeAngledButton(p, "trophy", "host_tourney", null, 30f, 228f, 320f, 48f, HostTournament);
            AngledBtn sizeBtn = MakeAngledButton(p, null, "size", null, 30f, 286f, 150f, 44f, () =>
            {
                _tourneySize = _tourneySize == 8 ? 16 : 8;
                _sizeBtnText.text = _tourneySize.ToString();
            }, chip: true);
            _sizeBtnText = MakeText(sizeBtn.Btn.transform, "8", 16, Color.white, TextAnchor.MiddleCenter);
            _sizeBtnText.fontStyle = FontStyle.Bold;
            Rect(_sizeBtnText.rectTransform, 96f, 10f, 44f, 24f);
            MakeAngledButton(p, "list", "join_tourney", null, 188f, 286f, 200f, 44f, JoinTournament);
            AngledBtn startBtn = MakeAngledButton(p, "play", "start_tourney", null, 30f, 340f, 320f, 48f, StartTournament, primary: true);
            _startTourneyBtn = startBtn.Btn;
            _startTourneyBtn.gameObject.SetActive(false);
            MakeAngledButton(p, "home", "leave", null, 30f, 448f, 200f, 48f, () =>
            {
                _lan.Stop();
                _tourneyMode = false;
                _tourneyActive = false;
                ShowMenu();
            });
            // right side: lobby + bracket on a translucent backing
            MakeUiImage(p, UiSprite("panel_center"), 500f, 40f, 420f, 460f);
            _lobbyLabel = MakeText(p, "", 13, new Color(0.85f, 0.85f, 0.9f), TextAnchor.UpperLeft);
            Rect(_lobbyLabel.rectTransform, 524f, 62f, 380f, 80f);
            _bracketLabel = MakeText(p, "", 12, new Color(0.98f, 0.85f, 0.4f), TextAnchor.UpperLeft);
            Rect(_bracketLabel.rectTransform, 524f, 150f, 380f, 330f);
            _lanPanel.SetActive(false);
        }

        private static Sprite MakeCircleSprite()
        {
            const int size = 128;
            var tex = new Texture2D(size, size);
            var px = new Color[size * size];
            float c = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d <= 0.86f ? 1f : d <= 1f ? 1f : 0f;
                float ring = d > 0.86f && d <= 1f ? 1f : 0f;
                px[y * size + x] = new Color(1f, 1f, 1f, a) * (ring > 0f ? 1.25f : 1f);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        private Image MakeCircle(Transform parent, float cx, float cy, float r, Color color, out RectTransform rt)
        {
            var go = new GameObject("Circle");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = MakeCircleSprite();
            img.color = color;
            img.raycastTarget = false;
            rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            rt.sizeDelta = new Vector2(r * 2f, r * 2f);
            return img;
        }

        private void BuildTouchControls()
        {
            Transform canvas = FindObjectOfType<Canvas>().transform;
            _touchLayer = new GameObject("TouchLayer");
            _touchLayer.transform.SetParent(canvas, false);
            RectTransform rt = _touchLayer.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // joystick (left)
            _joyBase = _joyHome;
            _joyBaseImg = MakeCircle(_touchLayer.transform, _joyHome.x, _joyHome.y, 80f,
                new Color(1f, 1f, 1f, 0.13f), out _joyBaseRt);
            _joyKnobImg = MakeCircle(_touchLayer.transform, _joyHome.x, _joyHome.y, 36f,
                new Color(1f, 1f, 1f, 0.38f), out _joyKnobRt);
            Text joyHint = MakeText(_touchLayer.transform, "MOVE", 11, new Color(1f, 1f, 1f, 0.55f));
            Rect(joyHint.rectTransform, _joyHome.x - 40f, _joyHome.y + 52f, 80f, 16f);
            joyHint.alignment = TextAnchor.MiddleCenter;

            // action buttons (right thumb arc)
            AddTouchBtn("punch", "PUNCH", 878f, 442f, 54f, new Color(1f, 0.55f, 0.15f));
            AddTouchBtn("kick", "KICK", 768f, 470f, 47f, new Color(0.95f, 0.25f, 0.3f));
            AddTouchBtn("special", "SP", 900f, 330f, 43f, new Color(0.62f, 0.35f, 1f));
            AddTouchBtn("jump", "JUMP", 792f, 362f, 43f, new Color(0.2f, 0.75f, 0.8f));
            AddTouchBtn("block", "BLK", 678f, 436f, 41f, new Color(0.3f, 0.5f, 1f));
            AddTouchBtn("pause", "II", 918f, 84f, 24f, new Color(0.85f, 0.85f, 0.9f));

            // pause panel
            _pausePanel = MakeLeftPanel();
            MakeLabel(_pausePanel.transform, "paused", 36f, 60f, 34f, new Color(0.96f, 0.91f, 0.79f));
            MakeAngledButton(_pausePanel.transform, "play", "resume", null, 30f, 130f, 320f, 52f, () => SetPaused(false), primary: true);
            MakeAngledButton(_pausePanel.transform, "home", "main_menu", null, 30f, 192f, 320f, 52f, () => { SetPaused(false); ShowMenu(); });
            _pausePanel.SetActive(false);

            Button exitBtn = MakeButton(_touchLayer.transform, "EXIT", 16f, 64f, 76f, 36f, ShowMenu, 14);
            _practiceExitBtn = exitBtn.gameObject;
            _practiceExitBtn.SetActive(false);

            _touchLayer.SetActive(false);
        }

        private void AddTouchBtn(string action, string label, float cx, float cy, float r, Color color)
        {
            Image img = MakeCircle(_touchLayer.transform, cx, cy, r,
                new Color(color.r, color.g, color.b, 0.42f), out RectTransform brt);
            Text t = MakeText(_touchLayer.transform, label, action == "pause" ? 15 : 16, Color.white);
            Rect(t.rectTransform, cx - r, cy - 12f, r * 2f, 24f);
            t.alignment = TextAnchor.MiddleCenter;
            t.fontStyle = FontStyle.Bold;
            var outline = t.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.75f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            _touchBtns.Add(new TouchBtn
            {
                Action = action,
                Center = new Vector2(cx, cy),
                Radius = r,
                Img = img,
                Rt = brt,
                BaseColor = color,
            });
        }

        private void PlaySfx(string name)
        {
            if (_soundOn) _sfx.Play(name);
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            if (_pausePanel != null) _pausePanel.SetActive(paused);
        }

        private Vector2 ScreenToCanvas(Vector2 screenPos)
        {
            RectTransform rt = _touchLayer.GetComponent<RectTransform>();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out Vector2 local);
            return new Vector2(local.x + 480f, 270f - local.y);
        }

        private void UpdateTouch()
        {
            if (_touchLayer == null || !_touchLayer.activeSelf) return;

            var pointers = new List<(int id, Vector2 pos, bool began, bool ended)>();
            foreach (Touch t in Input.touches)
            {
                pointers.Add((t.fingerId, ScreenToCanvas(t.position),
                    t.phase == TouchPhase.Began,
                    t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled));
            }
            if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
            {
                pointers.Add((-1, ScreenToCanvas(Input.mousePosition),
                    Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0)));
            }

            // buttons
            foreach (TouchBtn b in _touchBtns)
            {
                bool heldNow = false;
                if (b.Owner == -999)
                {
                    foreach (var p in pointers)
                    {
                        if (p.began && Vector2.Distance(p.pos, b.Center) <= b.Radius * 1.2f)
                        {
                            b.Owner = p.id;
                            _touchPressed[b.Action] = true;
                            heldNow = true;
                            break;
                        }
                    }
                }
                else
                {
                    bool found = false;
                    foreach (var p in pointers)
                    {
                        if (p.id != b.Owner) continue;
                        found = true;
                        if (p.ended) { b.Owner = -999; }
                        else heldNow = Vector2.Distance(p.pos, b.Center) <= b.Radius * 1.6f;
                        break;
                    }
                    if (!found) b.Owner = -999;
                }
                _touchHeld[b.Action] = heldNow;
                Color c = b.BaseColor;
                c.a = heldNow ? 0.9f : 0.42f;
                b.Img.color = c;
                float sc = heldNow ? 0.9f : 1f;
                b.Rt.localScale = new Vector3(sc, sc, 1f);
            }
            if (Pressed("pause")) SetPaused(!_paused);

            // joystick
            if (_joyOwner == -999)
            {
                foreach (var p in pointers)
                {
                    if (p.began && p.pos.x < 430f && p.pos.y > 290f)
                    {
                        _joyOwner = p.id;
                        _joyBase = new Vector2(Mathf.Clamp(p.pos.x, 85f, 320f), Mathf.Clamp(p.pos.y, 370f, 478f));
                        break;
                    }
                }
            }
            _joyAxis = Vector2.zero;
            if (_joyOwner != -999)
            {
                bool found = false;
                foreach (var p in pointers)
                {
                    if (p.id != _joyOwner) continue;
                    found = true;
                    if (p.ended) { _joyOwner = -999; }
                    else
                    {
                        Vector2 d = (p.pos - _joyBase) / 58f;
                        if (d.magnitude > 1f) d = d.normalized;
                        _joyAxis = d;
                    }
                    break;
                }
                if (!found) _joyOwner = -999;
            }
            if (_joyOwner == -999) _joyBase = _joyHome;

            _touchHeld["left"] = _joyAxis.x < -0.3f;
            _touchHeld["right"] = _joyAxis.x > 0.3f;
            _touchHeld["block"] = Held("block") || _joyAxis.y > 0.55f;
            if (_joyAxis.y < -0.55f && _joyJumpArmed)
            {
                _touchPressed["jump"] = true;
                _joyJumpArmed = false;
            }
            if (_joyAxis.y > -0.25f) _joyJumpArmed = true;
            if (Mathf.Abs(_joyAxis.x) > 0.62f && Mathf.Abs(_joyPrevAx) <= 0.62f)
                RegisterTap(_joyAxis.x > 0f ? 1 : -1);
            _joyPrevAx = _joyAxis.x;

            Vector2 knob = _joyBase + _joyAxis * 58f;
            _joyBaseRt.anchoredPosition = new Vector2(_joyBase.x, -_joyBase.y);
            _joyKnobRt.anchoredPosition = new Vector2(knob.x, -knob.y);
            _joyKnobImg.color = new Color(1f, 1f, 1f, _joyOwner != -999 ? 0.6f : 0.38f);
        }

        // ---------- flow ----------
        private void ShowMenu()
        {
            SetPaused(false);
            _mode = "menu";
            HideAllPanels();
            SetAttractVisible(true);
            _menuPanel.SetActive(true);
            ShowTagline();
            _touchLayer.SetActive(false);
            if (_practiceExitBtn != null) _practiceExitBtn.SetActive(false);
            _announce.text = "";
            if (_sim == null || _sim.Mode == "match_end") StartAttract();
        }

        private void StartAttract()
        {
            _sim = new MatchSim(1234);
            _sim.Setup(3, 7, true, true);
            SetLadderChar(_view1, 3);
            SetLadderChar(_view2, 7);
        }

        private void StartSolo(int level)
        {
            _mode = "solo";
            _currentLevel = level;
            HideAllPanels();
            ShowHud();
            _touchLayer.SetActive(true);
            if (_practiceExitBtn != null) _practiceExitBtn.SetActive(false);
            _sim = new MatchSim(UnityEngine.Random.Range(1, 100000));
            _sim.Setup(-1, level, false, true, _difficulty);
            SetPlayerChar(_view1);
            SetLadderChar(_view2, level);
        }

        private void ShowLanPanel()
        {
            HideAllPanels();
            SetAttractVisible(false);
            _lanPanel.SetActive(true);
            _touchLayer.SetActive(false);
        }

        // ---------- LAN ----------
        private void WireLanEvents()
        {
            _lan.PeerJoined += peerId =>
            {
                TLog("DBG peer joined " + peerId);
                UpdateLobbyText();
                if (!_tourneyMode && _lan.IsHost) _lan.SendMatchStart(UnityEngine.Random.Range(1, 100000), 1, peerId, 0);
                if (_testMode == "relayhost" && _lan.Peers.Count >= 3 && !_testStarted)
                {
                    _testStarted = true;
                    var guests = new List<int>();
                    foreach (int id in _lan.Peers.Keys) if (id != 1) guests.Add(id);
                    _lan.SetRelay(guests[0], guests[1]);
                    _lan.SendMatchStart(4242, guests[0], guests[1], 0);
                    TLog("DBG relay match started " + guests[0] + " vs " + guests[1]);
                }
            };
            _lan.PeerLeft += peerId =>
            {
                TLog("DBG peer left " + peerId);
                if (_tourneyActive && _lan.IsHost)
                {
                    _tourney.MarkDisconnected(peerId);
                    AdvanceTournament();
                }
                UpdateLobbyText();
            };
            _lan.MatchStartReceived += (seed, p1, p2, matchId) => StartNetMatch(seed, p1, p2, matchId);
            _lan.AiMatchReceived += (matchId, level, side, seed, oppName) => StartAiMatch(matchId, level, side, seed, oppName);
            _lan.InputReceived += (from, frame, mask) => _remoteInputs[frame] = mask;
            _lan.HashReceived += (from, frame, hash) => _remoteHashes[frame] = hash;
            _lan.ResultReceived += (matchId, from, winner, hash) =>
            {
                if (!_tourneyActive || !_lan.IsHost) return;
                string verdict = _tourney.SubmitReport(matchId, from, winner, hash, Time.realtimeSinceStartupAsDouble);
                TLog("DBG report from=" + from + " winner=" + winner + " verdict=" + verdict);
                if (verdict == "replay")
                {
                    TourneyMatch m = _tourney.Matches.Find(x => x.Id == matchId);
                    int pa = _tourney.Slots[m.A].Peer;
                    int pb = _tourney.Slots[m.B].Peer;
                    _lan.SetRelay(pa, pb);
                    _lan.SendMatchStart(UnityEngine.Random.Range(1, 100000), pa, pb, matchId);
                }
                AdvanceTournament();
            };
            _lan.BracketReceived += json =>
            {
                _bracketLabel.text = Tournament.BracketTextFromJson(json);
                int champ = ExtractChampion(json);
                if (champ >= 0 && _testMode != "")
                {
                    TLog("TEST RESULT champion=" + ExtractSlotName(json, champ) + " desync=" + _netDesync);
                    Application.Quit(0);
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.Exit(0);
#endif
                }
            };
            _lan.TourneyStarted += size =>
            {
                _lanStatus.text = "Tournament running (" + size + " players). Your matches will start automatically.";
            };
            _lan.LobbyUpdated += (ids, names, chars) => UpdateLobbyText();
        }

        private static int ExtractChampion(string json)
        {
            int i = json.IndexOf("\"champion\":", StringComparison.Ordinal);
            if (i < 0) return -1;
            i += 11;
            int start = i;
            if (i < json.Length && json[i] == '-') i++;
            while (i < json.Length && char.IsDigit(json[i])) i++;
            return int.TryParse(json.Substring(start, i - start), out int v) ? v : -1;
        }

        private static string ExtractSlotName(string json, int slot)
        {
            int pos = 0;
            for (int i = 0; i <= slot; i++)
            {
                int ni = json.IndexOf("\"name\":\"", pos, StringComparison.Ordinal);
                if (ni < 0) return "?";
                int start = ni + 8;
                int end = json.IndexOf('"', start);
                if (i == slot) return json.Substring(start, end - start);
                pos = end;
            }
            return "?";
        }

        private void UpdateLobbyText()
        {
            var lines = new List<string>();
            foreach (KeyValuePair<int, string> kv in _lan.Peers)
                lines.Add(kv.Value + (kv.Key == _lan.MyId ? " (you)" : "") + (kv.Key == 1 ? " [host]" : ""));
            _lobbyLabel.text = "Lobby:\n" + string.Join("\n", lines);
        }

        private string LocalIpText()
        {
            try
            {
                foreach (IPAddress ip in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        return ip.ToString();
            }
            catch { }
            return "your WiFi IP";
        }

        private void Host1v1()
        {
            _tourneyMode = false;
            if (_lan.HostGame("HOST", _playerChar))
            {
                _lanStatus.text = "Hosting 1v1. Tell your friend to join: " + LocalIpText();
                UpdateLobbyText();
            }
            else _lanStatus.text = "Could not start hosting (port busy?).";
        }

        private void Join1v1()
        {
            _tourneyMode = false;
            if (_lan.JoinGame(_ipField.text.Trim(), "GUEST", _playerChar))
                _lanStatus.text = "Joining…";
            else
                _lanStatus.text = "Could not connect. Check the IP and that both phones share one WiFi/hotspot.";
        }

        private void HostOrJoinRematch()
        {
            if (_lan.IsHost && _netOppPeer > 0)
                _lan.SendMatchStart(UnityEngine.Random.Range(1, 100000), 1, _netOppPeer, 0);
        }

        private void HostTournament()
        {
            _tourneyMode = true;
            if (_lan.HostGame("HOST", _playerChar))
            {
                _lanStatus.text = "Hosting tournament. Friends join with: " + LocalIpText();
                _startTourneyBtn.gameObject.SetActive(true);
                UpdateLobbyText();
            }
            else _lanStatus.text = "Could not start hosting (port busy?).";
        }

        private void JoinTournament()
        {
            _tourneyMode = true;
            if (_lan.JoinGame(_ipField.text.Trim(), "GUEST", _playerChar))
                _lanStatus.text = "Joined. Waiting for the host to start…";
            else
                _lanStatus.text = "Could not connect. Check the IP and WiFi.";
        }

        private void StartTournament()
        {
            if (!_lan.IsHost) return;
            var humans = new List<(int, string)>();
            foreach (KeyValuePair<int, string> kv in _lan.Peers) humans.Add((kv.Key, kv.Value));
            _tourney = new Tournament();
            _tourney.Setup(_tourneySize, humans, UnityEngine.Random.Range(1, 100000));
            _tourneyActive = true;
            _lan.BroadcastTourneyStart(_tourneySize);
            TLog("DBG tourney setup humans=" + humans.Count);
            AdvanceTournament();
        }

        private void AdvanceTournament()
        {
            if (!_tourneyActive || !_lan.IsHost) return;
            while (true)
            {
                TourneyMatch m = _tourney.NextActionable();
                if (m == null) break;
                int pa = _tourney.Slots[m.A].Peer;
                int pb = _tourney.Slots[m.B].Peer;
                TLog("DBG advance match " + m.Id + " a_peer=" + pa + " b_peer=" + pb);
                if (pa == 0 && pb == 0)
                {
                    int winner = _tourney.SimulateAiMatch(m, UnityEngine.Random.Range(1, 100000));
                    _tourney.Finish(m, winner);
                    continue;
                }
                m.State = "playing";
                int seed = UnityEngine.Random.Range(1, 100000);
                if (pa > 0 && pb > 0)
                {
                    _lan.SetRelay(pa, pb);
                    _lan.SendMatchStart(seed, pa, pb, m.Id);
                }
                else if (pa > 0)
                {
                    _lan.SendAiMatch(pa, m.Id, _tourney.Slots[m.B].AiLevel, 1, seed, _tourney.Slots[m.B].Name);
                }
                else
                {
                    _lan.SendAiMatch(pb, m.Id, _tourney.Slots[m.A].AiLevel, 2, seed, _tourney.Slots[m.A].Name);
                }
                break;
            }
            _lan.BroadcastBracket(_tourney.ToJson());
            _bracketLabel.text = Tournament.BracketTextFromJson(_tourney.ToJson());
            if (_tourney.Champion >= 0)
            {
                string champ = _tourney.Slots[_tourney.Champion].Name;
                _lanStatus.text = "Champion: " + champ;
                TLog("TEST RESULT champion=" + champ + " desync=" + _netDesync);
                if (_testMode != "")
                {
                    Application.Quit(0);
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.Exit(0);
#endif
                }
            }
        }

        private void StartNetMatch(int seed, int p1Peer, int p2Peer, int matchId)
        {
            TLog("DBG net_match start id=" + matchId + " me=" + _lan.MyId + " p1=" + p1Peer + " p2=" + p2Peer);
            _mode = "net";
            HideAllPanels();
            ShowHud();
            _netMatchId = matchId;
            _netP1IsMe = _lan.MyId == p1Peer;
            _netOppPeer = _netP1IsMe ? p2Peer : p1Peer;
            _sim = new MatchSim(seed);
            _sim.Setup(-1, -1, false, false);
            _sim.P1.FighterName = _netP1IsMe ? "YOU" : "RIVAL";
            _sim.P2.FighterName = _netP1IsMe ? "RIVAL" : "YOU";
            string p1Char = p1Peer == _lan.MyId ? _playerChar
                : _lan.PeerChars.TryGetValue(p1Peer, out string c1) ? c1 : "mh1";
            string p2Char = p2Peer == _lan.MyId ? _playerChar
                : _lan.PeerChars.TryGetValue(p2Peer, out string c2) ? c2 : "mh3";
            _view1.SetCharacter(p1Char);
            _view1.Tint = Color.white;
            _view2.SetCharacter(p2Char);
            _view2.Tint = Color.white;
            _netFrame = 0;
            _netSendFrame = 0;
            _netDesync = 0;
            _netReported = false;
            _localInputs.Clear();
            _remoteInputs.Clear();
            _remoteHashes.Clear();
            for (int i = 0; i < InputDelay; i++)
            {
                _localInputs[i] = 0;
                _lan.SendInput(_netOppPeer, i, new InputState());
            }
            _netSendFrame = InputDelay;
            _lanPanel.SetActive(false);
            _menuPanel.SetActive(false);
            _endPanel.SetActive(false);
            _touchLayer.SetActive(true);
        }

        private void StartAiMatch(int matchId, int oppLevel, int mySide, int seed, string oppName)
        {
            TLog("DBG ai_match start id=" + matchId + " side=" + mySide + " me=" + _lan.MyId);
            _mode = "ai_match";
            HideAllPanels();
            ShowHud();
            _aiMatchId = matchId;
            _aiMatchMySide = mySide;
            _netReported = false;
            _sim = new MatchSim(seed);
            if (mySide == 1)
            {
                _sim.Setup(-1, oppLevel, false, true);
                SetPlayerChar(_view1);
                SetLadderChar(_view2, oppLevel);
            }
            else
            {
                _sim.Setup(oppLevel, -1, true, false);
                SetPlayerChar(_view2);
                SetLadderChar(_view1, oppLevel);
            }
            _lanPanel.SetActive(false);
            _menuPanel.SetActive(false);
            _endPanel.SetActive(false);
            _touchLayer.SetActive(true);
        }

        // ---------- input ----------
        private void RegisterTap(int dir)
        {
            if (dir == _lastTapDir && _frameNo - _lastTapFrame <= 18)
                _pendingDash = true;
            _lastTapDir = dir;
            _lastTapFrame = _frameNo;
        }

        private InputState HumanInput()
        {
            var inp = new InputState();
            inp.Left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || Held("left");
            inp.Right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || Held("right");
            inp.Block = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) || Held("block");
            if (Input.GetKeyDown(KeyCode.J)) _buffer["punch"] = _frameNo;
            if (Input.GetKeyDown(KeyCode.K)) _buffer["kick"] = _frameNo;
            if (Input.GetKeyDown(KeyCode.L)) _buffer["special"] = _frameNo;
            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) _buffer["jump"] = _frameNo;
            if (Pressed("punch")) _buffer["punch"] = _frameNo;
            if (Pressed("kick")) _buffer["kick"] = _frameNo;
            if (Pressed("special")) _buffer["special"] = _frameNo;
            if (Pressed("jump")) _buffer["jump"] = _frameNo;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) RegisterTap(-1);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) RegisterTap(1);
            var done = new List<string>();
            foreach (KeyValuePair<string, int> kv in _buffer)
            {
                if (_frameNo - kv.Value <= 12)
                {
                    if (kv.Key == "punch") inp.Punch = true;
                    else if (kv.Key == "kick") inp.Kick = true;
                    else if (kv.Key == "special") inp.Special = true;
                    else if (kv.Key == "jump") inp.Jump = true;
                }
                else done.Add(kv.Key);
            }
            foreach (string k in done) _buffer.Remove(k);
            if (_pendingDash)
            {
                inp.Dash = true;
                _pendingDash = false;
            }
            return inp;
        }

        private bool Held(string a) => _touchHeld.TryGetValue(a, out bool v) && v;

        private bool Pressed(string a)
        {
            if (_touchPressed.TryGetValue(a, out bool v) && v)
            {
                _touchPressed[a] = false;
                return true;
            }
            return false;
        }

        private void ConsumeBuffer(InputState inp)
        {
            Fighter me = _mode == "ai_match" && _aiMatchMySide == 2 ? _sim.P2 : _sim.P1;
            if (me.Move.HasValue)
            {
                if (me.MoveName == "punch") _buffer.Remove("punch");
                else if (me.MoveName == "kick") _buffer.Remove("kick");
                else if (me.MoveName == "special") _buffer.Remove("special");
            }
            if (!me.OnGround || me.Vy < 0f) _buffer.Remove("jump");
        }

        // ---------- main loops ----------
        private void FixedUpdate()
        {
            if (_paused && _mode != "menu") return;
            _frameNo++;
            _lan?.Poll();
            if (_sim == null) return;
            switch (_mode)
            {
                case "menu":
                    _sim.Step(_sim.AiInput(_sim.P1, _sim.P2), _sim.AiInput(_sim.P2, _sim.P1));
                    HandleEvents(true);
                    if (_sim.Mode == "match_end") StartAttract();
                    break;
                case "solo":
                {
                    InputState inp = HumanInput();
                    _sim.Step(inp, _sim.AiInput(_sim.P2, _sim.P1));
                    ConsumeBuffer(inp);
                    HandleEvents(false);
                    if (_sim.Mode == "match_end") OnSoloMatchEnd();
                    break;
                }
                case "practice":
                {
                    InputState inp = HumanInput();
                    InputState aiInp;
                    if (_practiceBehavior == 0) aiInp = new InputState();
                    else if (_practiceBehavior == 1) aiInp = new InputState { Block = true };
                    else aiInp = _sim.AiInput(_sim.P2, _sim.P1);
                    _sim.TimerFrames = MatchSim.RoundFrames;
                    _sim.Step(inp, aiInp);
                    ConsumeBuffer(inp);
                    HandleEvents(false);
                    if (_sim.Mode == "match_end") _sim.PracticeReset();
                    break;
                }
                case "ai_match":
                {
                    InputState inp = HumanInput();
                    if (_aiMatchMySide == 1)
                    {
                        _sim.Step(inp, _sim.AiInput(_sim.P2, _sim.P1));
                    }
                    else
                    {
                        _sim.Step(_sim.AiInput(_sim.P1, _sim.P2), inp);
                    }
                    ConsumeBuffer(inp);
                    HandleEvents(false);
                    if (_sim.Mode == "match_end" && !_netReported)
                    {
                        _netReported = true;
                        Fighter me = _aiMatchMySide == 1 ? _sim.P1 : _sim.P2;
                        bool iWon = _sim.MatchWinner == me;
                        TLog("DBG ai_match done id=" + _aiMatchId + " i_won=" + iWon);
                        _lan.SendResult(_aiMatchId, iWon ? _lan.MyId : 0, _sim.StateHash());
                        _mode = "menu";
                        _touchLayer.SetActive(false);
                        _lanPanel.SetActive(true);
                        StartAttract();
                    }
                    break;
                }
                case "net":
                    NetPhysics();
                    break;
            }
            if (_tourneyActive && _lan.IsHost)
            {
                if (_tourney.CheckSingleReportTimeout(Time.realtimeSinceStartupAsDouble, out _))
                    AdvanceTournament();
            }
        }

        private void NetPhysics()
        {
            InputState local;
            if (_testMode != "")
            {
                Fighter me = _netP1IsMe ? _sim.P1 : _sim.P2;
                Fighter opp = _netP1IsMe ? _sim.P2 : _sim.P1;
                local = _proxyAi.Control(me, opp, _proxyRng);
            }
            else
            {
                local = HumanInput();
            }
            _localInputs[_netSendFrame] = local.Encode();
            _lan.SendInput(_netOppPeer, _netSendFrame, local);
            _netSendFrame++;
            int stepped = 0;
            while (stepped < 8 && _localInputs.ContainsKey(_netFrame) && _remoteInputs.ContainsKey(_netFrame))
            {
                var li = InputState.Decode(_localInputs[_netFrame]);
                var ri = InputState.Decode(_remoteInputs[_netFrame]);
                if (_netP1IsMe) _sim.Step(li, ri);
                else _sim.Step(ri, li);
                _netFrame++;
                stepped++;
                if (_netFrame % 60 == 0)
                {
                    uint h = _sim.StateHash();
                    _lan.SendHash(_netOppPeer, _netFrame, h);
                    if (_testMode != "")
                        TLog($"HASH f={_netFrame} h={h} p1x={_sim.P1.X:F1} p2x={_sim.P2.X:F1} p1hp={_sim.P1.Hp:F1} p2hp={_sim.P2.Hp:F1}");
                    if (_remoteHashes.TryGetValue(_netFrame, out uint rh) && rh != h)
                    {
                        _netDesync++;
                        _announce.text = "DESYNC!";
                        _announceT = 1.2f;
                    }
                }
            }
            if (stepped > 0)
            {
                HandleEvents(false);
                if (_testMode != "" && _netFrame % 600 == 0)
                    TLog($"DBG net progress frame={_netFrame} send={_netSendFrame} remote={_remoteInputs.Count} mode={_sim.Mode}");
            }
            if (_sim.Mode == "match_end" && !_netReported)
            {
                _netReported = true;
                Fighter me = _netP1IsMe ? _sim.P1 : _sim.P2;
                int winnerPeer = _sim.MatchWinner == me ? _lan.MyId : _netOppPeer;
                uint finalHash = _sim.StateHash();
                if (_testMode.StartsWith("1v1") || _testMode == "relayguest")
                {
                    TLog($"TEST RESULT winner_peer={winnerPeer} desync={_netDesync} hash={finalHash}");
                    _mode = "menu";
                    Application.Quit(0);
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.Exit(0);
#endif
                    return;
                }
                if (_tourneyMode)
                {
                    _lan.SendResult(_netMatchId, winnerPeer, finalHash);
                    _mode = "menu";
                    _touchLayer.SetActive(false);
                    _lanPanel.SetActive(true);
                    StartAttract();
                }
                else
                {
                    bool iWon = _sim.MatchWinner == me;
                    SetEndTitle(iWon, false);
                    SetEndSub("lan_match");
                    _endPanel.SetActive(true);
                    _touchLayer.SetActive(false);
                }
            }
        }

        private void OnSoloMatchEnd()
        {
            bool playerWon = _sim.MatchWinner == _sim.P1;
            if (playerWon && _currentLevel >= _unlocked && _unlocked < 7)
            {
                _unlocked = _currentLevel + 1;
            }
            if (_sim.BestCombo > _bestCombo) _bestCombo = _sim.BestCombo;
            SaveProgress();
            SetEndTitle(playerWon, playerWon && _currentLevel == 7);
            SetEndSub(playerWon ? (_currentLevel == 7 ? "champion_sub" : "next_unlocked") : "rematch_q");
            _endPanel.SetActive(true);
            _touchLayer.SetActive(false);
        }

        private void HandleEvents(bool attract)
        {
            foreach (SimEvent e in _sim.DrainEvents())
            {
                switch (e.Type)
                {
                    case "round_start":
                        if (!attract) { _announce.text = "ROUND " + e.Round; _announceT = 1.1f; PlaySfx("bell"); }
                        break;
                    case "fight_start":
                        if (!attract) { _announce.text = "FIGHT!"; _announceT = 0.7f; }
                        break;
                    case "first_strike":
                        if (!attract) { _announce.text = "FIRST STRIKE!"; _announceT = 0.9f; }
                        break;
                    case "hit":
                        PlaySfx(e.Move == "kick" ? "kick" : "punch");
                        _trauma = Mathf.Min(1f, _trauma + (e.Move == "special" ? 0.8f : e.Move == "kick" ? 0.5f : 0.35f));
                        if (e.Def != null) _particles.HitSparks(ContactPoint(e.Def), e.Att != null ? e.Att.Facing : 1, e.Move != "punch");
                        break;
                    case "block":
                        PlaySfx("block");
                        if (e.Def != null) _particles.BlockSparks(ContactPoint(e.Def), e.Att != null ? e.Att.Facing : 1);
                        break;
                    case "whiff": PlaySfx("whiff"); break;
                    case "jump": PlaySfx("jump"); break;
                    case "land":
                        PlaySfx("land");
                        if (e.Att != null) _particles.Dust(new Vector2(e.Att.X, 84f), e.Att.Facing, 1f);
                        break;
                    case "dash":
                        PlaySfx("dash");
                        if (e.Att != null) _particles.Dust(new Vector2(e.Att.X, 84f), -e.Att.Facing, 1.4f);
                        break;
                    case "special_start": PlaySfx("special"); break;
                    case "ko":
                        PlaySfx("ko");
                        _trauma = 1f;
                        if (e.Def != null) _particles.HitSparks(ContactPoint(e.Def), e.Att != null ? e.Att.Facing : 1, true);
                        if (!attract) { _announce.text = "K.O.!"; _announceT = 1.4f; }
                        break;
                    case "timeout":
                        if (!attract) { _announce.text = "TIME!"; _announceT = 1.2f; }
                        break;
                }
            }
        }

        private static Vector2 ContactPoint(Fighter def)
        {
            return new Vector2(def.X - def.Facing * 26f, 540f - (def.Y - 96f));
        }

        private string _artKey = "";

        /// Painted art follows the current pair of fighters (Dec 19 drop);
        /// with no art files this keeps the placeholder look untouched.
        private void ApplyViewArtIfChanged()
        {
            string key = _sim.P1.FighterName + "|" + _sim.P2.FighterName + "|" +
                         _view1.CharKey + "|" + _view2.CharKey;
            if (key == _artKey) return;
            _artKey = key;
            ArtLoader.ApplyFighter(_view1, _sim.P1.FighterName);
            ArtLoader.ApplyFighter(_view2, _sim.P2.FighterName);
        }

        private void RefreshPortraits()
        {
            string key1 = _view1.CharKey;
            if (_portHair1 != key1 && _view1.Info != null)
            {
                _portHair1 = key1;
                _port1.sprite = MakePortrait(_view1, new Color(0.16f, 0.5f, 0.62f));
            }
            string key2 = _view2.CharKey;
            if (_portHair2 != key2 && _view2.Info != null)
            {
                _portHair2 = key2;
                _port2.sprite = MakePortrait(_view2, new Color(0.62f, 0.3f, 0.16f));
            }
        }

        private static Sprite MakePortrait(SpriteFighterView v, Color tint)
        {
            Sprite frame = Resources.Load<Sprite>($"art/sprites/{v.CharKey}/Idle_0");
            Texture2D tex = frame != null ? frame.texture : null;
            var info = v.Info;
            if (tex == null || info == null) return PortraitFactory.Make("spiky", tint);
            return PortraitFactory.MakeFromSprite(tex, info.headX, info.headY, info.headW, info.headH, tint);
        }

        private void Update()
        {
            if (_introPanel != null && _introPanel.activeSelf)
            {
                if (_tapImg != null)
                {
                    Color c = _tapImg.color;
                    c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 2.2f));
                    _tapImg.color = c;
                }
                bool tapped = Input.GetMouseButtonDown(0);
                foreach (Touch t in Input.touches) if (t.phase == TouchPhase.Began) tapped = true;
                if (tapped) DismissIntro();
            }
            UpdateTouch();
            if (_mode != "menu" && (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape))) SetPaused(!_paused);
            if (_sim == null) return;
            _view1.UpdateFromSim(_sim.P1);
            _view2.UpdateFromSim(_sim.P2);
            if (_mode == "menu")
            {
                Vector3 vp1 = _view1.transform.position; vp1.x += 170f; _view1.transform.position = vp1;
                Vector3 vp2 = _view2.transform.position; vp2.x += 170f; _view2.transform.position = vp2;
            }
            ApplyViewArtIfChanged();
            RefreshPortraits();
            _hp1.rectTransform.sizeDelta = new Vector2(336f * Mathf.Clamp01(_sim.P1.Hp / _sim.P1.MaxHp), 12f);
            _hp2.rectTransform.sizeDelta = new Vector2(336f * Mathf.Clamp01(_sim.P2.Hp / _sim.P2.MaxHp), 12f);
            _meter1.rectTransform.sizeDelta = new Vector2(338f * (_sim.P1.Meter / 100f), 6f);
            _meter2.rectTransform.sizeDelta = new Vector2(338f * (_sim.P2.Meter / 100f), 6f);
            _name1.text = _sim.P1.FighterName;
            _name2.text = _sim.P2.FighterName + (_mode == "solo" && _currentLevel == 7 ? " · CHAMPION" : "");
            int secs = Mathf.CeilToInt(_sim.TimerFrames / 60f);
            _timer.text = _mode == "practice" ? "∞" : secs.ToString();
            _roundLabel.text = _mode == "practice" ? "PRACTICE" : "ROUND " + _sim.RoundNum;
            for (int i = 0; i < 2; i++)
            {
                _pips1[i].color = _sim.RoundsWon[0] > i ? new Color(0.98f, 0.8f, 0.08f) : new Color(0.35f, 0.35f, 0.35f);
                _pips2[i].color = _sim.RoundsWon[1] > i ? new Color(0.98f, 0.8f, 0.08f) : new Color(0.35f, 0.35f, 0.35f);
            }
            int combo = Mathf.Max(_sim.P1.Combo, _sim.P2.Combo);
            _combo.text = combo >= 2 ? combo + " HITS!" : "";
            if (_announceT > 0f)
            {
                _announceT -= Time.deltaTime;
                if (_announceT <= 0f) _announce.text = "";
            }
            float midX = (_sim.P1.X + _sim.P2.X) / 2f;
            float camX = Mathf.Clamp(midX, 420f, 540f);
            Vector3 pos = _cam.transform.position;
            pos.x = Mathf.Lerp(pos.x, camX, 0.08f);
            _bg.SetParallax(pos.x - 480f);
            pos.y = 270f;
            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 1.6f);
                float sh = _trauma * _trauma * 14f;
                pos.x += UnityEngine.Random.Range(-sh, sh);
                pos.y += UnityEngine.Random.Range(-sh, sh);
            }
            _cam.transform.position = pos;
            if (_testMode != "" && _testTimeout > 0f && Time.realtimeSinceStartup > _testTimeout)
            {
                TLog("TEST TIMEOUT desync=" + _netDesync + " net_frame=" + _netFrame + " send=" + _netSendFrame + " remote=" + _remoteInputs.Count);
                Application.Quit(1);
            }
        }

        // ---------- test autopilot ----------
        private void TLog(string msg)
        {
            if (_testMode == "") return;
            Debug.Log(msg);
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "lantest_" + _testMode + ".log");
                File.AppendAllText(path, msg + "\n");
            }
            catch { }
        }

        private void CheckTestArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            foreach (string a in args)
            {
                if (a == "-lanHost") _testMode = "host";
                else if (a == "-lanGuest") _testMode = "guest";
                else if (a == "-lan1v1Host") _testMode = "1v1host";
                else if (a == "-lan1v1Guest") _testMode = "1v1guest";
                else if (a == "-lanRelayHost") _testMode = "relayhost";
                else if (a == "-lanRelayGuest") _testMode = "relayguest";
            }
            if (_testMode == "") return;
            Time.timeScale = 3f;
            _testTimeout = Time.realtimeSinceStartup + 900f;
            _menuPanel.SetActive(false);
            _lanPanel.SetActive(true);
            switch (_testMode)
            {
                case "host":
                    _tourneyMode = true;
                    _lan.HostGame("HOST", _playerChar);
                    _lan.PeerJoined += _ =>
                    {
                        if (!_testStarted)
                        {
                            _testStarted = true;
                            StartTournament();
                        }
                    };
                    break;
                case "guest":
                    _tourneyMode = true;
                    _lan.JoinGame("127.0.0.1", "GUEST");
                    break;
                case "1v1host":
                    _tourneyMode = false;
                    _lan.HostGame("HOST", _playerChar);
                    break;
                case "1v1guest":
                    _tourneyMode = false;
                    _lan.JoinGame("127.0.0.1", "GUEST");
                    break;
                case "relayhost":
                    _tourneyMode = true;
                    _lan.HostGame("HOST", _playerChar);
                    break;
                case "relayguest":
                    _tourneyMode = true;
                    _lan.JoinGame("127.0.0.1", "GUEST");
                    break;
            }
        }
    }
}
