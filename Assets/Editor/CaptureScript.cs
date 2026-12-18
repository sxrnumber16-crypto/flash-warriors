using System.IO;
using NeonClash.Sim;
using NeonClash.View;
using UnityEditor;
using UnityEngine;

namespace NeonClash.EditorTools
{
    /// Screenshot audit harness: builds the scene in edit mode, forces fight poses,
    /// renders them to PNGs under shots/ for position/layer auditing.
    public static class CaptureScript
    {
        public static void CaptureAll()
        {
            BuildScript.SetupScene();
            var main = Object.FindObjectOfType<Main>();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../shots"));
            Directory.CreateDirectory(dir);

            Capture(dir + "/01-menu.png");
            var sim = new MatchSim(777);
            sim.Setup(-1, 7, false, true);
            sim.Mode = "fight";
            sim.P1.X = 430f;
            sim.P2.X = 500f;
            SetSim(main, sim);
            StepViews(main, sim, 5);
            Capture(dir + "/02-idle-close.png");

            sim.P1.StartMove("punch", sim);
            sim.P1.StateT = 8;
            sim.P2.State = "hit";
            sim.P2.StateT = 1;
            sim.P2.Hp = 94f;
            sim.P2.Flash = 4;
            StepViews(main, sim, 1);
            Capture(dir + "/03-punch.png");

            sim.P1.StartMove("kick", sim);
            sim.P1.StateT = 15;
            sim.P2.State = "hit";
            sim.P2.StateT = 1;
            sim.P2.Hp = 83f;
            StepViews(main, sim, 1);
            Capture(dir + "/04-kick.png");

            sim.P1.Meter = 60f;
            sim.P1.StartMove("special", sim);
            sim.P1.StateT = 12;
            sim.P1.Combo = 2;
            sim.P2.State = "hit";
            sim.P2.StateT = 2;
            sim.P2.Hp = 66f;
            StepViews(main, sim, 1);
            Capture(dir + "/05-special.png");

            sim.P2.State = "ko";
            sim.P2.KoT = 40;
            sim.P2.Hp = 0f;
            StepViews(main, sim, 1);
            Capture(dir + "/06-ko.png");
            Debug.Log("NEONCLASH_CAPTURE_OK");
        }

        private static void SetSim(Main main, MatchSim sim)
        {
            var field = typeof(Main).GetField("_sim", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field.SetValue(main, sim);
            var modeField = typeof(Main).GetField("_mode", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            modeField.SetValue(main, "solo");
        }

        private static void StepViews(Main main, MatchSim sim, int frames)
        {
            var v1 = Object.FindObjectsOfType<FighterView>()[0];
            var v2 = Object.FindObjectsOfType<FighterView>()[1];
            for (int i = 0; i < frames; i++)
            {
                v1.UpdateFromSim(sim.P1);
                v2.UpdateFromSim(sim.P2);
            }
            Canvas.ForceUpdateCanvases();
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
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
