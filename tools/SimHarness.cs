using System;
using NeonClash.Sim;

/// Standalone balance harness — compiled with Unity's bundled csc/mono to validate
/// the sim before editor license activation. Mirrors the EditMode tests.
/// v4.4: ladder runs with per-character styles + throws; scripted unit checks
/// cover throw/fireball/armor/triple-slash/air-dive mechanics.
public static class SimHarness
{
    private static readonly string[] LadderChars =
        { "fantasy_warrior", "mh2", "hero_knight", "huntress", "mh3", "evil_wizard", "mh2", "mh3" };

    private static float WinRate(int p2Level, string policy, int matches, int difficulty = 1)
    {
        int wins = 0;
        for (int i = 0; i < matches; i++)
        {
            var sim = new MatchSim(1000 + i * 37);
            sim.Setup(3, p2Level, policy == "proxy", true, difficulty, "mh1", LadderChars[p2Level]);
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

    private static int CountHits(MatchSim sim, string move)
    {
        int n = 0;
        foreach (SimEvent e in sim.DrainEvents())
            if (e.Type == "hit" && e.Move == move) n++;
        return n;
    }

    public static int Main()
    {
        bool ok = true;
        void Check(string name, bool pass, string detail)
        {
            Console.WriteLine((pass ? "PASS " : "FAIL ") + name + " — " + detail);
            if (!pass) ok = false;
        }

        // ---------- scripted mechanic checks ----------
        // Throw: connects on a blocking grounded defender (unblockable), 14 dmg.
        {
            var sim = new MatchSim(11);
            sim.Setup(-1, 0, false, false, 1, "mh1", "mh1");
            sim.Mode = "fight";
            sim.P1.X = 440f; sim.P2.X = 500f;
            float hp0 = sim.P2.Hp;
            for (int i = 0; i < 40; i++)
                sim.Step(new InputState { Throw = i == 0 }, new InputState { Block = true });
            Check("throw beats block", sim.P2.Hp <= hp0 - 13f, "p2 hp " + hp0 + " -> " + sim.P2.Hp);
        }
        // Fireball: spawns, travels, hits for 10.
        {
            var sim = new MatchSim(12);
            sim.Setup(-1, 0, false, false, 1, "evil_wizard", "mh1");
            sim.Mode = "fight";
            sim.P1.X = 200f; sim.P2.X = 600f;
            sim.P1.Meter = 100f;
            float hp0 = sim.P2.Hp;
            bool spawned = false;
            for (int i = 0; i < 140; i++)
            {
                sim.Step(new InputState { Special = i == 0 }, new InputState());
                if (sim.Projectiles[0].Active) spawned = true;
            }
            Check("fireball spawns and hits", spawned && sim.P2.Hp <= hp0 - 9f, "spawned=" + spawned + " p2 hp " + hp0 + " -> " + sim.P2.Hp);
        }
        // Armor: dash strike into Shield Bash startup deals x0.35 and does not interrupt.
        {
            var sim = new MatchSim(13);
            sim.Setup(-1, 0, false, false, 1, "mh1", "hero_knight");
            sim.Mode = "fight";
            sim.P1.X = 380f; sim.P2.X = 500f;
            sim.P1.Meter = 100f; sim.P2.Meter = 100f;
            float hp0 = sim.P2.Hp;
            string stateAt13 = "";
            for (int i = 0; i < 20; i++)
            {
                sim.Step(new InputState { Special = i == 0 }, new InputState { Special = i == 0 });
                if (i == 13) stateAt13 = sim.P2.State;
            }
            Check("armor reduces and does not interrupt", stateAt13 == "special" && sim.P2.Hp > hp0 - 8f && sim.P2.Hp < hp0,
                "p2 state@13=" + stateAt13 + " hp " + hp0 + " -> " + sim.P2.Hp);
        }
        // Armor absorbs ONE hit: Triple Slash hit 1 is absorbed, hit 2 interrupts.
        {
            var sim = new MatchSim(16);
            sim.Setup(-1, 0, false, false, 1, "mh3", "hero_knight");
            sim.Mode = "fight";
            sim.P1.X = 430f; sim.P2.X = 500f;
            sim.P1.Meter = 100f; sim.P2.Meter = 100f;
            float hp0 = sim.P2.Hp;
            bool sawHit = false;
            for (int i = 0; i < 30; i++)
            {
                sim.Step(new InputState { Special = i == 0 }, new InputState { Special = i == 6 });
                if (sim.P2.State == "hit") sawHit = true;
            }
            Check("armor absorbs one hit only", sawHit && sim.P2.Hp < hp0 - 7f,
                "sawHit=" + sawHit + " p2 hp " + hp0 + " -> " + sim.P2.Hp);
        }
        // Throws ignore armor: throw grabs Shield Bash during its armor window.
        {
            var sim = new MatchSim(17);
            sim.Setup(-1, 0, false, false, 1, "mh1", "hero_knight");
            sim.Mode = "fight";
            sim.P1.X = 300f; sim.P2.X = 500f;
            sim.P2.Meter = 100f;
            float hp0 = sim.P2.Hp;
            bool sawHit = false;
            for (int i = 0; i < 30; i++)
            {
                sim.Step(new InputState { Throw = i == 0 }, new InputState { Special = i == 0 });
                if (sim.P2.State == "hit") sawHit = true;
            }
            Check("throw ignores armor", sawHit && sim.P2.Hp <= hp0 - 13f,
                "sawHit=" + sawHit + " p2 hp " + hp0 + " -> " + sim.P2.Hp);
        }
        // Input buffer: a kick pressed during hitstun fires on recovery; an early press expires.
        {
            var sim = new MatchSim(18);
            sim.Setup(-1, 0, false, false, 1, "mh1", "mh1");
            sim.Mode = "fight";
            sim.P1.X = 440f; sim.P2.X = 500f;
            bool kicked = false;
            for (int i = 0; i < 24; i++)
            {
                sim.Step(new InputState { Kick = i == 14 }, new InputState { Punch = i == 0 });
                if (sim.P1.State == "kick") kicked = true;
            }
            var sim2 = new MatchSim(18);
            sim2.Setup(-1, 0, false, false, 1, "mh1", "mh1");
            sim2.Mode = "fight";
            sim2.P1.X = 440f; sim2.P2.X = 500f;
            bool kicked2 = false;
            for (int i = 0; i < 24; i++)
            {
                sim2.Step(new InputState { Kick = i == 8 }, new InputState { Punch = i == 0 });
                if (sim2.P1.State == "kick") kicked2 = true;
            }
            Check("input buffer fires on recovery, expires early", kicked && !kicked2,
                "buffered=" + kicked + " expired=" + !kicked2);
        }
        // Triple Slash: exactly 3 hits.
        {
            var sim = new MatchSim(14);
            sim.Setup(-1, 0, false, false, 1, "mh3", "mh1");
            sim.Mode = "fight";
            sim.P1.X = 430f; sim.P2.X = 500f;
            sim.P1.Meter = 100f;
            int hits = 0;
            for (int i = 0; i < 70; i++)
            {
                sim.Step(new InputState { Special = i == 0 }, new InputState());
                hits += CountHits(sim, "special");
            }
            Check("triple slash lands 3 hits", hits == 3, "hits=" + hits);
        }
        // Air special dive: vy dives, vx=620 in active, landing extends recovery.
        {
            var sim = new MatchSim(15);
            sim.Setup(-1, 0, false, false, 1, "mh1", "mh1");
            sim.Mode = "fight";
            sim.P1.X = 300f; sim.P2.X = 800f;
            sim.P1.Meter = 100f;
            float vyAt11 = 0f, vxAt22 = 0f;
            int totalAfterLand = 0;
            for (int i = 0; i < 60; i++)
            {
                var inp = new InputState { Jump = i == 0, Special = i == 10 };
                sim.Step(inp, new InputState());
                if (i == 11) vyAt11 = sim.P1.Vy;
                if (i == 22) vxAt22 = sim.P1.Vx;
                if (sim.P1.OnGround && i > 12 && totalAfterLand == 0) totalAfterLand = sim.P1.MoveTotal;
            }
            Check("air special dives", vyAt11 > 250f && vxAt22 == 620f && totalAfterLand == 48,
                "vy@11=" + vyAt11 + " vx@22=" + vxAt22 + " moveTotal=" + totalAfterLand);
        }

        // ---------- ladder balance ----------
        float[] ladder = new float[8];
        for (int lvl = 0; lvl < 8; lvl++) ladder[lvl] = WinRate(lvl, "proxy", 40);
        Console.WriteLine("proxy ladder: " + string.Join("/", Array.ConvertAll(ladder, v => v.ToString("0.00"))));
        Check("proxy L1 >= 90%", ladder[0] >= 0.90f, ladder[0].ToString("0.00"));
        Check("proxy L4 in 25-75%", ladder[3] >= 0.25f && ladder[3] <= 0.75f, ladder[3].ToString("0.00"));
        Check("proxy L8 <= 35%", ladder[7] <= 0.35f, ladder[7].ToString("0.00"));
        Check("ladder descending-ish", ladder[7] < ladder[0] && ladder[4] < ladder[0], ladder[7].ToString("0.00") + " < " + ladder[0].ToString("0.00"));
        float mash3 = WinRate(2, "mash", 20);
        float mash5 = WinRate(4, "mash", 20);
        Check("mash L3 == 0", mash3 == 0f, mash3.ToString("0.00"));
        Check("mash L5 == 0", mash5 == 0f, mash5.ToString("0.00"));
        float idle = WinRate(0, "idle", 5);
        Check("idle never wins", idle == 0f, idle.ToString("0.00"));
        // Easy difficulty: a beginner (mash) must be able to win L1, and the
        // ladder must still get harder.
        float easyMash1 = WinRate(0, "mash", 20, 0);
        float easyProxy1 = WinRate(0, "proxy", 20, 0);
        float easyProxy8 = WinRate(7, "proxy", 20, 0);
        float hardProxy1 = WinRate(0, "proxy", 20, 2);
        Console.WriteLine("easy mash L1 " + easyMash1.ToString("0.00") + " easy proxy L1 " + easyProxy1.ToString("0.00") + " L8 " + easyProxy8.ToString("0.00") + " hard proxy L1 " + hardProxy1.ToString("0.00"));
        Check("easy: beginner mash wins L1 == 100%", easyMash1 == 1f, easyMash1.ToString("0.00"));
        Check("easy: proxy L1 >= 80%", easyProxy1 >= 0.80f, easyProxy1.ToString("0.00"));
        Check("easy: L8 harder than L1", easyProxy8 < easyProxy1, easyProxy8.ToString("0.00"));
        Check("hard: L1 harder than easy L1", hardProxy1 <= easyProxy1, hardProxy1.ToString("0.00"));

        // Determinism with projectiles + throws in play: wizard (P1) vs mh3 (P2).
        var a = new MatchSim(4242);
        var b = new MatchSim(4242);
        a.Setup(5, 4, true, true, 1, "evil_wizard", "mh3");
        b.Setup(5, 4, true, true, 1, "evil_wizard", "mh3");
        int fireballs = 0;
        for (int i = 0; i < 4000; i++)
        {
            a.Step(a.AiInput(a.P1, a.P2), a.AiInput(a.P2, a.P1));
            b.Step(b.AiInput(b.P1, b.P2), b.AiInput(b.P2, b.P1));
            foreach (SimEvent e in a.DrainEvents()) if (e.Type == "fireball") fireballs++;
            b.DrainEvents();
        }
        Check("determinism hash (wizard vs mh3)", a.StateHash() == b.StateHash(), a.StateHash() + " vs " + b.StateHash());
        Check("projectile exercised in determinism run", fireballs > 0, "fireballs=" + fireballs);
        Console.WriteLine(ok ? "ALL BALANCE CHECKS PASSED" : "BALANCE CHECKS FAILED");
        return ok ? 0 : 1;
    }
}
