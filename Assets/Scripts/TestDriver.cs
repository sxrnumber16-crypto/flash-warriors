using System;
using System.IO;
using NeonClash.Sim;
using UnityEngine;

namespace NeonClash
{
    /// Play-mode screenshot audit driver (active only with -ncCapture).
    /// Forces fight poses and renders PNGs to shots/, then quits.
    public sealed class TestDriver : MonoBehaviour
    {
        private Main _main;
        private MatchSim _sim;
        private int _stage;
        private int _stageFrame;
        private string _dir;

        private void Awake()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ncCapture") < 0)
            {
                Destroy(this);
                return;
            }
            _main = GetComponent<Main>();
            Screen.SetResolution(960, 540, false);
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../shots"));
            Directory.CreateDirectory(_dir);
        }

        private void Update()
        {
            if (_main == null) return;
            _stageFrame++;
            switch (_stage)
            {
                case 0:
                    if (_stageFrame == 12) Capture(_dir + "/00-intro.png");
                    if (_stageFrame == 20) CallMain("DismissIntro");
                    if (_stageFrame > 40) { Capture(_dir + "/01-menu.png"); Next(); }
                    break;
                case 20:
                    CallMain("ShowModePanel");
                    if (_stageFrame > 10) { Capture(_dir + "/07-mode.png"); Next(); }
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
                case 25:
                    SetBracketSample();
                    if (_stageFrame > 10) { Capture(_dir + "/12-bracket.png"); Next(); }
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
                    Debug.Log("NEONCLASH_CAPTURE_OK");
                    _stage = 99;
                    Application.Quit(0);
                    break;
                case 1:
                    _sim = new MatchSim(777);
                    _sim.Setup(-1, 7, false, true);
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
            }
        }

        private void Next()
        {
            _stage = _stage == 0 ? 20 : _stage == 25 ? 1 : _stage == 10 ? 30 : _stage + 1;
            _stageFrame = 0;
        }

        private void CallMain(string method, string arg = null)
        {
            var m = typeof(Main).GetMethod(method,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (m == null) return;
            if (m.GetParameters().Length == 0) m.Invoke(_main, null);
            else m.Invoke(_main, new object[] { arg });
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

        private void SetSim()
        {
            var startSolo = typeof(Main).GetMethod("StartSolo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            startSolo.Invoke(_main, new object[] { 7 });
            var field = typeof(Main).GetField("_sim", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field.SetValue(_main, _sim);
        }

        private void Capture(string path)
        {
            var cam = Camera.main;
            var canvas = FindObjectOfType<Canvas>();
            RenderMode oldMode = canvas.renderMode;
            Camera oldCam = canvas.worldCamera;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(960, 540, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Destroy(rt);
            Destroy(tex);
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCam;
        }
    }
}
