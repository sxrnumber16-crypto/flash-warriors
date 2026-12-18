using System;
using System.IO;
using NeonClash.Sim;
using UnityEditor;
using UnityEngine;

namespace NeonClash.EditorTools
{
    /// Batchmode play-mode runner: capture audit (-ncCapture) and LAN tests
    /// (-lanHost/-lanGuest/-lan1v1Host/-lan1v1Guest/-lanRelayHost/-lanRelayGuest,
    /// parsed by Main itself). Exits the editor with a result code.
    public static class PlayTestRunner
    {
        private static double _startTime;
        private static bool _captureMode;
        private static int _stage;
        private static int _stageFrame;
        private static Main _main;
        private static MatchSim _sim;

        public static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            _captureMode = Array.IndexOf(args, "-ncCapture") >= 0;
            _startTime = EditorApplication.timeSinceStartup;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            if (_captureMode)
            {
                var main = UnityEngine.Object.FindObjectOfType<Main>();
                if (main != null && main.GetComponent<TestDriver>() == null) main.gameObject.AddComponent<TestDriver>();
            }
            EditorApplication.playModeStateChanged += OnStateChanged;
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void OnStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode && _captureMode)
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../shots"));
                bool pass = File.Exists(dir + "/06-ko.png");
                Debug.Log("NEONCLASH_CAPTURE_" + (pass ? "PASS" : "FAIL"));
                EditorApplication.Exit(pass ? 0 : 1);
                return;
            }
            if (state == PlayModeStateChange.ExitingPlayMode && !_captureMode)
            {
                // Main called Application.Quit after a LAN test: judge by its log.
                string mode = "host";
                string[] args = Environment.GetCommandLineArgs();
                foreach (string a in args)
                {
                    if (a.StartsWith("-lan")) mode = a.Substring(4).ToLowerInvariant();
                }
                string log = Path.Combine(Application.persistentDataPath, "lantest_" + mode + ".log");
                string text = File.Exists(log) ? File.ReadAllText(log) : "";
                bool pass = text.Contains("TEST RESULT") && text.Contains("desync=0");
                Debug.Log("NEONCLASH_LANTEST_" + (pass ? "PASS" : "FAIL") + " mode=" + mode);
                EditorApplication.Exit(pass ? 0 : 1);
            }
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _startTime > 900)
            {
                Debug.Log("NEONCLASH_RUNNER_TIMEOUT");
                EditorApplication.Exit(2);
                return;
            }
            if (!_captureMode || !EditorApplication.isPlaying) return;
            if (_main == null)
            {
                _main = UnityEngine.Object.FindObjectOfType<Main>();
                if (_main == null) return;
            }
            _stageFrame++;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../shots"));
            Directory.CreateDirectory(dir);
            switch (_stage)
            {
                case 0:
                    if (_stageFrame > 30) { Capture(dir + "/01-menu.png"); Next(); }
                    break;
                case 1:
                    _sim = new MatchSim(777);
                    _sim.Setup(-1, 7, false, true);
                    _sim.Mode = "fight";
                    _sim.P1.X = 430f;
                    _sim.P2.X = 500f;
                    SetSim(_sim);
                    Next();
                    break;
                case 2:
                    if (_stageFrame > 10) { Capture(dir + "/02-idle-close.png"); Next(); }
                    break;
                case 3:
                    _sim.P1.StartMove("punch", _sim);
                    _sim.P1.StateT = 8;
                    _sim.P2.State = "hit"; _sim.P2.StateT = 1; _sim.P2.Hp = 94f; _sim.P2.Flash = 4;
                    Next();
                    break;
                case 4:
                    if (_stageFrame > 3) { Capture(dir + "/03-punch.png"); Next(); }
                    break;
                case 5:
                    _sim.P1.StartMove("kick", _sim);
                    _sim.P1.StateT = 15;
                    _sim.P2.State = "hit"; _sim.P2.StateT = 1; _sim.P2.Hp = 83f;
                    Next();
                    break;
                case 6:
                    if (_stageFrame > 3) { Capture(dir + "/04-kick.png"); Next(); }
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
                    if (_stageFrame > 3) { Capture(dir + "/05-special.png"); Next(); }
                    break;
                case 9:
                    _sim.P2.State = "ko"; _sim.P2.KoT = 40; _sim.P2.Hp = 0f;
                    Next();
                    break;
                case 10:
                    if (_stageFrame > 3)
                    {
                        Capture(dir + "/06-ko.png");
                        Debug.Log("NEONCLASH_CAPTURE_OK");
                        EditorApplication.Exit(0);
                    }
                    break;
            }
        }

        private static void Next()
        {
            _stage++;
            _stageFrame = 0;
        }

        private static void SetSim(MatchSim sim)
        {
            var field = typeof(Main).GetField("_sim", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field.SetValue(_main, sim);
            var modeField = typeof(Main).GetField("_mode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            modeField.SetValue(_main, "solo");
        }

        private static void Capture(string path)
        {
            var cam = Camera.main;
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
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
