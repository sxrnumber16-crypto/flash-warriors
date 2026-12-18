using System;
using NeonClash.Sim;

/// Standalone balance harness — compiled with Unity's bundled csc/mono to validate
/// the sim before editor license activation. Mirrors the EditMode tests.
public static class SimHarness
{
    private static float WinRate(int p2Level, string policy, int matches, int difficulty = 1)
    {
        int wins = 0;
        for (int i = 0; i < matches; i++)
        {
            var sim = new MatchSim(1000 + i * 37);
            sim.Setup(3, p2Level, policy == "proxy", true, difficulty);
            int guard = 0;
            while (sim.Mode != "match_end" && guard++ < 20000)
            {
                InputState p1Input;
                switch (policy)
                {
                    case "mash": p1Input = AiController.MashControl(sim.P1, sim.P2); break;
                    case "idle": p1Input = AiController.IdleControl(); break;
                    default: p1Input = sim.AiInput(sim.P1, sim.P2); break;
                }
                sim.Step(p1Input, sim.AiInput(sim.P2, sim.P1));
            }
            if (sim.MatchWinner == sim.P1) wins++;
        }
        return wins / (float)matches;
    }

    public static int Main()
    {
        bool ok = true;
        float[] ladder = new float[8];
        for (int lvl = 0; lvl < 8; lvl++) ladder[lvl] = WinRate(lvl, "proxy", 40);
        Console.WriteLine("proxy ladder: " + string.Join("/", Array.ConvertAll(ladder, v => v.ToString("0.00"))));
        void Check(string name, bool pass, string detail)
        {
            Console.WriteLine((pass ? "PASS " : "FAIL ") + name + " — " + detail);
            if (!pass) ok = false;
        }
        Check("proxy L1 >= 65%", ladder[0] >= 0.65f, ladder[0].ToString("0.00"));
        Check("proxy L4 in 35-65%", ladder[3] >= 0.35f && ladder[3] <= 0.65f, ladder[3].ToString("0.00"));
        Check("proxy L8 <= 35%", ladder[7] <= 0.35f, ladder[7].ToString("0.00"));
        Check("ladder monotonic-ish", ladder[7] < ladder[0], ladder[7].ToString("0.00") + " < " + ladder[0].ToString("0.00"));
        float mash3 = WinRate(2, "mash", 20);
        float mash5 = WinRate(4, "mash", 20);
        Check("mash L3 <= 20%", mash3 <= 0.20f, mash3.ToString("0.00"));
        Check("mash L5 <= 20%", mash5 <= 0.20f, mash5.ToString("0.00"));
        float idle = WinRate(0, "idle", 5);
        Check("idle never wins", idle == 0f, idle.ToString("0.00"));
        // Easy difficulty: a beginner (mash) must be able to win L1, and the
        // ladder must still get harder.
        float easyMash1 = WinRate(0, "mash", 20, 0);
        float easyProxy1 = WinRate(0, "proxy", 20, 0);
        float easyProxy8 = WinRate(7, "proxy", 20, 0);
        float hardProxy1 = WinRate(0, "proxy", 20, 2);
        Console.WriteLine("easy mash L1 " + easyMash1.ToString("0.00") + " easy proxy L1 " + easyProxy1.ToString("0.00") + " L8 " + easyProxy8.ToString("0.00") + " hard proxy L1 " + hardProxy1.ToString("0.00"));
        Check("easy: beginner mash wins L1 >= 40%", easyMash1 >= 0.40f, easyMash1.ToString("0.00"));
        Check("easy: proxy L1 >= 80%", easyProxy1 >= 0.80f, easyProxy1.ToString("0.00"));
        Check("easy: L8 harder than L1", easyProxy8 < easyProxy1, easyProxy8.ToString("0.00"));
        Check("hard: L1 harder than easy L1", hardProxy1 <= easyProxy1, hardProxy1.ToString("0.00"));
        var a = new MatchSim(4242);
        var b = new MatchSim(4242);
        a.Setup(3, 5, true, true);
        b.Setup(3, 5, true, true);
        for (int i = 0; i < 3000; i++)
        {
            a.Step(a.AiInput(a.P1, a.P2), a.AiInput(a.P2, a.P1));
            b.Step(b.AiInput(b.P1, b.P2), b.AiInput(b.P2, b.P1));
        }
        Check("determinism hash", a.StateHash() == b.StateHash(), a.StateHash() + " vs " + b.StateHash());
        Console.WriteLine(ok ? "ALL BALANCE CHECKS PASSED" : "BALANCE CHECKS FAILED");
        return ok ? 0 : 1;
    }
}
