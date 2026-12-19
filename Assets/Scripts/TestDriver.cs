using System;
using System.Collections.Generic;
using System.IO;
using NeonClash.Sim;
using UnityEngine;

namespace NeonClash
{
    /// Play-mode screenshot audit driver (active only with -ncCapture).
    /// Forces fight poses and renders PNGs, runs visibility + synthetic
    /// touch tests, then quits. -ncRes WxH selects the capture resolution
    /// (default 960x540; 2520x1080 audits the 21:9 phone layout).
    public sealed class TestDriver : MonoBehaviour
    {
        private Main _main;
        private MatchSim _sim;
        private int _stage;
        private int _stageFrame;
        private string _dir;
        private int _resW = 960, _resH = 540;
        private readonly List<string> _results = new List<string>();

        // touch-test state
        private int _ttStep;
        private int _ttFrame;
        private float _ttX0;
        private bool _ttJoyOk, _ttPunchOk, _ttJumpOk, _ttThrowOk, _ttThrowBtnOk;

        private void Awake()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-ncCapture") < 0)
            {
                Destroy(this);
                return;
            }
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-ncRes" && i + 1 < args.Length)
                {
                    string[] wh = args[i + 1].Split('x');
                    if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h))
                    {
                        _resW = w;
                        _resH = h;
                    }
                }
            }
            _main = GetComponent<Main>();
            Screen.SetResolution(_resW, _resH, false);
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, _resW / (float)_resH >= 2f ? "../shots-219" : "../shots-169"));
            Directory.CreateDirectory(_dir);
        }

        private void Update()
        {
            if (_main == null) return;
            _stageFrame++;
            switch (_stage)
            {
                case 0:
                    if (_stageFrame == 2) CallMain("RefreshBackgroundLayout");
                    if (_stageFrame == 12) Capture(_dir + "/00-intro.png");
                    if (_stageFrame == 20) CallMain("DismissIntro");
                    if (_stageFrame > 40) { Capture(_dir + "/01-menu.png"); Next(); }
                    break;
                case 20:
                    CallMain("ShowModePanel");
                    if (_stageFrame > 10) { Capture(_dir + "/07-mode.png"); Next(); }
                    break;
                case 27:
                    CallMain("ShowHowPanel");
                    if (_stageFrame > 10) { Capture(_dir + "/07b-howto.png"); Next(); }
                    break;
                case 21:
                    CallMain("ShowCharPanel", "arcade");
                    if (_stageFrame > 10) { Capture(_dir + "/08-char.png"); Next(); }
                    break;
                case 22:
                    CallMain("ShowPracticePanel");
                    if (_stageFrame > 10) { Capture(_dir + "/09-practice.png"); Next(); }
                    break;
                case 23:
                    CallMain("ShowLadderPanel");
                    if (_stageFrame > 10) { Capture(_dir + "/10-ladder.png"); Next(); }
                    break;
                case 24:
                    CallMain("ShowLanPanel");
                    if (_stageFrame > 10) { Capture(_dir + "/11-lan.png"); Next(); }
                    break;
                case 41:
                    CallMain("CaptureLanState", "hostwait");
                    if (_stageFrame > 10) { Capture(_dir + "/11b-lan-host.png"); Next(); }
                    break;
                case 42:
                    CallMain("CaptureLanState", "discover");
                    if (_stageFrame > 10) { Capture(_dir + "/11c-lan-join.png"); Next(); }
                    break;
                case 43:
                    CallMain("CaptureLanState", "lobby");
                    if (_stageFrame > 10) { Capture(_dir + "/11d-lan-lobby.png"); Next(); }
                    break;
                case 44:
                    CallMain("CaptureLanState", "countdown");
                    if (_stageFrame > 10) { Capture(_dir + "/11e-lan-countdown.png"); Next(); }
                    break;
                case 25:
                    CallMain("CaptureLanState", "bracket");
                    SetBracketSample();
                    if (_stageFrame > 10) { Capture(_dir + "/12-bracket.png"); Next(); }
                    break;
                case 26:
                {
                    // regression test for the invisible-fighters bug: start a
                    // fight straight from a panel that hid the attract views
                    if (_stageFrame == 1) CallMainInt("StartSolo", 0);
                    if (_stageFrame == 8)
                    {
                        bool vis = ViewsActive();
                        _results.Add(vis ? "VISIBILITY PASS" : "VISIBILITY FAIL");
                        Debug.Log("VISIBILITY " + (vis ? "PASS" : "FAIL"));
                        Capture(_dir + "/15-fight-real.png");
                        Next();
                    }
                    break;
                }
                case 1:
                    _sim = new MatchSim(777);
                    _sim.Setup(-1, 7, false, true, 1, "mh1", "mh3");
                    _sim.Mode = "fight";
                    _sim.P1.X = 430f;
                    _sim.P2.X = 500f;
                    SetSim();
                    Next();
                    break;
                case 2:
                    if (_stageFrame > 12) { Capture(_dir + "/02-idle-close.png"); Next(); }
                    break;
                case 3:
                    _sim.P1.StartMove("punch", _sim);
                    _sim.P1.StateT = 8;
                    _sim.P2.State = "hit"; _sim.P2.StateT = 1; _sim.P2.Hp = 94f; _sim.P2.Flash = 4;
                    Next();
                    break;
                case 4:
                    if (_stageFrame > 3) { Capture(_dir + "/03-punch.png"); Next(); }
                    break;
                case 5:
                    _sim.P1.StartMove("kick", _sim);
                    _sim.P1.StateT = 15;
                    _sim.P2.State = "hit"; _sim.P2.StateT = 1; _sim.P2.Hp = 83f;
                    Next();
                    break;
                case 6:
                    if (_stageFrame > 3) { Capture(_dir + "/04-kick.png"); Next(); }
                    break;
                case 7:
                    _sim.P1.Meter = 60f;
                    _sim.P1.StartMove("special", _sim);
                    _sim.P1.StateT = 12;
                    _sim.P1.Combo = 2;
                    _sim.P2.State = "hit"; _sim.P2.StateT = 2; _sim.P2.Hp = 66f;
                    Next();
                    break;
                case 8:
                    if (_stageFrame > 3) { Capture(_dir + "/05-special.png"); Next(); }
                    break;
                case 9:
                    _sim.P2.State = "ko"; _sim.P2.KoT = 40; _sim.P2.Hp = 0f;
                    Next();
                    break;
                case 10:
                    if (_stageFrame > 3) { Capture(_dir + "/06-ko.png"); Next(); }
                    break;
                case 40:
                    TouchTest();
                    break;
                case 30:
                    CallMainBool("SetPaused", true);
                    if (_stageFrame > 10) { Capture(_dir + "/13-pause.png"); Next(); }
                    break;
                case 31:
                    CallMainBool("SetPaused", false);
                    ForceEndPanel();
                    if (_stageFrame > 10) { Capture(_dir + "/14-end.png"); Next(); }
                    break;
                case 32:
                    File.WriteAllLines(_dir + "/test-results.txt", _results);
                    Debug.Log("NEONCLASH_CAPTURE_OK");
                    _stage = 99;
                    Application.Quit(0);
                    break;
            }
        }

        private void Next()
        {
            _stage = _stage == 0 ? 20
                : _stage == 20 ? 27
                : _stage == 27 ? 21
                : _stage == 24 ? 41
                : _stage == 44 ? 25
                : _stage == 25 ? 26
                : _stage == 26 ? 1
                : _stage == 10 ? 40
                : _stage == 40 ? 30
                : _stage + 1;
            _stageFrame = 0;
        }

        // ---------- synthetic touch test ----------
        private void TouchTest()
        {
            if (_ttStep == 0)
            {
                CallMainInt("StartSolo", 0);
                _sim = new MatchSim(999);
                _sim.Setup(-1, 0, false, true, 1, "mh1", "fantasy_warrior");
                _sim.Mode = "fight";
                _sim.P1.X = 200f;
                _sim.P2.X = 880f;
                _sim.P2.Ai = null;
                SetSimField(_sim);
                _ttX0 = _sim.P1.X;
                _ttStep = 1;
                _ttFrame = 0;
                return;
            }
            _ttFrame++;
            float cw = CanvasWidth();
            var ptrs = new List<(int, Vector2, bool, bool)>();
            switch (_ttStep)
            {
                case 1: // joystick: press left zone, drag right
                    if (_ttFrame == 1) ptrs.Add((7, new Vector2(150f, 430f), true, false));
                    else ptrs.Add((7, new Vector2(210f, 430f), false, false));
                    if (_ttFrame >= 40)
                    {
                        _ttJoyOk = _sim.P1.X - _ttX0 >= 30f;
                        ptrs.Clear();
                        ptrs.Add((7, new Vector2(210f, 430f), false, true));
                        _ttStep = 2; _ttFrame = 0;
                    }
                    break;
                case 2: // punch button
                    if (_ttFrame == 1) ptrs.Add((8, new Vector2(cw - 82f, 442f), true, false));
                    if (_sim.P1.State == "punch") _ttPunchOk = true;
                    if (_ttFrame >= 12)
                    {
                        ptrs.Add((8, new Vector2(cw - 82f, 442f), false, true));
                        _ttStep = 3; _ttFrame = 0;
                    }
                    break;
                case 3: // wait for idle, then jump button
                    if (_ttFrame == 1)
                    {
                        if (_sim.P1.State != "idle" && _sim.P1.State != "walk") { _ttFrame = 0; break; }
                        ptrs.Add((9, new Vector2(cw - 168f, 362f), true, false));
                    }
                    if (_sim.P1.Y < 462f) _ttJumpOk = true;
                    if (_ttFrame >= 14)
                    {
                        ptrs.Add((9, new Vector2(cw - 168f, 362f), false, true));
                        _ttStep = 4; _ttFrame = 0;
                    }
                    break;
                case 4: // wait grounded+idle, teleport close, PUNCH+KICK = throw
                    if (_ttFrame == 1)
                    {
                        if (!_sim.P1.OnGround || _sim.P1.Move.HasValue || _sim.P1.State == "hit") { _ttFrame = 0; break; }
                        _sim.P1.X = _sim.P2.X - 60f;
                        _sim.P1.Facing = 1;
                        ptrs.Add((10, new Vector2(cw - 82f, 442f), true, false));
                        ptrs.Add((11, new Vector2(cw - 192f, 470f), true, false));
                    }
                    if (_sim.P1.State == "throw") _ttThrowOk = true;
                    if (_ttFrame >= 14)
                    {
                        ptrs.Add((10, new Vector2(cw - 82f, 442f), false, true));
                        ptrs.Add((11, new Vector2(cw - 192f, 470f), false, true));
                        Capture(_dir + "/16-touchtest.png");
                        _ttStep = 5; _ttFrame = 0;
                    }
                    break;
                case 5: // dedicated THROW button
                    if (_ttFrame == 1)
                    {
                        if (!_sim.P1.OnGround || _sim.P1.Move.HasValue || _sim.P1.State == "hit") { _ttFrame = 0; break; }
                        _sim.P1.X = _sim.P2.X - 60f;
                        _sim.P1.Facing = 1;
                        ptrs.Add((12, new Vector2(cw - 372f, 392f), true, false));
                    }
                    if (_sim.P1.State == "throw") _ttThrowBtnOk = true;
                    if (_ttFrame >= 14)
                    {
                        ptrs.Add((12, new Vector2(cw - 372f, 392f), false, true));
                        _ttStep = 6; _ttFrame = 0;
                    }
                    break;
                case 6: // meter-full punch: SP pulse + damage trail evidence shot
                    if (_ttFrame == 1)
                    {
                        if (!_sim.P1.OnGround || _sim.P1.Move.HasValue || _sim.P1.State == "hit") { _ttFrame = 0; break; }
                        _sim.P1.Meter = 80f;
                        _sim.P1.X = _sim.P2.X - 60f;
                        _sim.P1.Facing = 1;
                        ptrs.Add((13, new Vector2(cw - 82f, 442f), true, false));
                    }
                    if (_ttFrame == 16)
                    {
                        Capture(_dir + "/17-fight-meter.png");
                        bool pass = _ttJoyOk && _ttPunchOk && _ttJumpOk && _ttThrowOk && _ttThrowBtnOk;
                        string line = (pass ? "TOUCHTEST PASS" : "TOUCHTEST FAIL")
                            + " joy=" + _ttJoyOk + " punch=" + _ttPunchOk + " jump=" + _ttJumpOk
                            + " throwCombo=" + _ttThrowOk + " throwBtn=" + _ttThrowBtnOk;
                        _results.Add(line);
                        Debug.Log(line);
                        Next();
                    }
                    break;
            }
            SetTestPointers(ptrs);
        }

        private float CanvasWidth()
        {
            var f = typeof(Main).GetField("_touchLayer",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f?.GetValue(_main) is GameObject go)
            {
                var rt = go.GetComponent<RectTransform>();
                if (rt != null) return rt.rect.width;
            }
            return 960f;
        }

        private void SetTestPointers(List<(int, Vector2, bool, bool)> ptrs)
        {
            var f = typeof(Main).GetField("_testPointers",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            f?.SetValue(_main, ptrs);
        }

        private bool ViewsActive()
        {
            foreach (string name in new[] { "_view1", "_view2" })
            {
                var f = typeof(Main).GetField(name,
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f?.GetValue(_main) is MonoBehaviour mb)
                {
                    if (!mb.gameObject.activeInHierarchy) return false;
                }
                else return false;
            }
            return true;
        }

        private void CallMain(string method, string arg = null)
        {
            var m = typeof(Main).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (m == null) return;
            if (m.GetParameters().Length == 0) m.Invoke(_main, null);
            else m.Invoke(_main, new object[] { arg });
        }

        private void CallMainInt(string method, int arg)
        {
            var m = typeof(Main).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            m?.Invoke(_main, new object[] { arg });
        }

        private void CallMainBool(string method, bool arg)
        {
            var m = typeof(Main).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            m?.Invoke(_main, new object[] { arg });
        }

        private void SetBracketSample()
        {
            var f = typeof(Main).GetField("_bracketLabel",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f?.GetValue(_main) is UnityEngine.UI.Text t)
                t.text = "QUARTER-FINAL\n  SALMAN  vs  RAJU\n  MILON  vs  KALU\n  SHAHIN  vs  RASEL\n  TANVIR  vs  ARIF\nSEMI-FINAL\n  SALMAN  vs  KALU\n  SHAHIN  vs  TANVIR\nFINAL\n  SALMAN  vs  TANVIR";
        }

        private void ForceEndPanel()
        {
            var f = typeof(Main).GetField("_sim",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f?.GetValue(_main) is MatchSim sim)
            {
                sim.Mode = "match_end";
                sim.MatchWinner = sim.P1;
                sim.RoundsWon = new[] { 2, 1 };
            }
            CallMain("OnSoloMatchEnd");
        }

        private void SetSimField(MatchSim sim)
        {
            var field = typeof(Main).GetField("_sim", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field.SetValue(_main, sim);
        }

        private void SetSim()
        {
            var startSolo = typeof(Main).GetMethod("StartSolo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startSolo.Invoke(_main, new object[] { 7 });
            SetSimField(_sim);
        }

        private void Capture(string path)
        {
            var cam = Camera.main;
            var canvas = FindObjectOfType<Canvas>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCam = canvas.worldCamera;
            float oldAspect = cam.aspect;
            int oldSort = canvas.sortingOrder;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = 100; // match on-device Overlay: UI above sprites
            Canvas.ForceUpdateCanvases();
            cam.aspect = _resW / (float)_resH;
            CallMain("RefreshBackgroundLayout"); // layout for the capture aspect, not the xvfb screen
            var rt = new RenderTexture(_resW, _resH, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(_resW, _resH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, _resW, _resH), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            cam.aspect = oldAspect;
            CallMain("RefreshBackgroundLayout");
            RenderTexture.active = null;
            Destroy(rt);
            Destroy(tex);
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCam;
            canvas.sortingOrder = oldSort;
        }
    }
}
