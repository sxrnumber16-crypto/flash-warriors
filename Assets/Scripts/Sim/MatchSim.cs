using System.Collections.Generic;

namespace NeonClash.Sim
{
    /// Match flow: intro -> fight -> round end -> next round / match end.
    /// Hit-stop and KO slow-mo are frame counters inside the sim (deterministic).
    public sealed class MatchSim
    {
        public const int RoundFrames = 3600;
        public const int IntroFrames = 85;
        public const int RoundEndFrames = 130;
        public const int RoundsToWin = 2;

        public Rng Rng;
        public Fighter P1, P2;
        public string Mode = "menu"; // menu intro fight round_end match_end
        public int Frame;
        public int IntroT, RoundEndT, RoundNum = 1;
        public int TimerFrames = RoundFrames;
        public int[] RoundsWon = new int[2];
        public Fighter RoundWinner, MatchWinner;
        public bool FirstHitDone;
        public int FreezeFrames, SlowFrames;
        public float SlowScale = 1f, SlowAcc;
        public List<SimEvent> Events = new List<SimEvent>();
        public int BestCombo;

        public MatchSim(int seed)
        {
            Rng = new Rng(seed);
        }

        public void Setup(int p1Level, int p2Level, bool p1IsAi, bool p2IsAi, int difficulty = 1)
        {
            P1 = new Fighter();
            P2 = new Fighter();
            ApplyLevel(P1, p1Level, p1IsAi, difficulty);
            ApplyLevel(P2, p2Level, p2IsAi, difficulty);
            if (p1IsAi) P1.Ai = new AiController(AiController.Scaled(p1Level, difficulty));
            if (p2IsAi) P2.Ai = new AiController(AiController.Scaled(p2Level, difficulty));
            foreach (Fighter f in new[] { P1, P2 })
            {
                f.MoveTotals = new Dictionary<string, int> { { "punch", 22 }, { "kick", 38 }, { "special", 40 } };
            }
            RoundsWon = new int[2];
            RoundNum = 1;
            MatchWinner = null;
            BestCombo = 0;
            StartRound();
        }

        private void ApplyLevel(Fighter f, int levelIndex, bool isAi = false, int difficulty = 1)
        {
            if (levelIndex < 0)
            {
                f.FighterName = "SALMAN";
                f.MaxHp = 100f;
                f.DmgMult = 1f;
                return;
            }
            LevelData l = isAi ? AiController.Scaled(levelIndex, difficulty) : AiController.Levels[levelIndex];
            f.FighterName = l.Name;
            f.MaxHp = l.Hp;
            f.DmgMult = l.DmgMult;
        }

        /// Practice mode: refill and restart the round, no match end.
        public void PracticeReset()
        {
            RoundsWon = new int[2];
            RoundNum = 1;
            MatchWinner = null;
            StartRound();
        }

        private void StartRound()
        {
            P1.Reset(260f, 1);
            P2.Reset(700f, -1);
            Mode = "intro";
            IntroT = 0;
            TimerFrames = RoundFrames;
            FirstHitDone = false;
            FreezeFrames = 0;
            SlowFrames = 0;
            SlowAcc = 0f;
            RoundWinner = null;
            Events.Add(new SimEvent { Type = "round_start", Round = RoundNum });
        }

        public void EndRound(Fighter winner, bool byKo)
        {
            if (Mode != "fight") return;
            RoundWinner = winner;
            if (winner == P1) RoundsWon[0]++;
            else if (winner == P2) RoundsWon[1]++;
            Mode = "round_end";
            RoundEndT = 0;
            if (byKo)
            {
                SlowFrames = 51;
                SlowScale = 0.22f;
                SlowAcc = 0f;
                Events.Add(new SimEvent { Type = "ko", Winner = winner });
            }
            else
            {
                Events.Add(new SimEvent { Type = "timeout", Winner = winner });
            }
        }

        public void HitStop(int frames)
        {
            if (frames > FreezeFrames) FreezeFrames = frames;
        }

        public void Step(InputState p1Input, InputState p2Input)
        {
            Frame++;
            if (FreezeFrames > 0)
            {
                FreezeFrames--;
                return;
            }
            if (SlowFrames > 0)
            {
                SlowFrames--;
                SlowAcc += SlowScale;
                if (SlowAcc < 1f) return;
                SlowAcc -= 1f;
            }
            switch (Mode)
            {
                case "intro":
                    IntroT++;
                    StepFighters(p1Input, p2Input);
                    if (IntroT >= IntroFrames)
                    {
                        Mode = "fight";
                        Events.Add(new SimEvent { Type = "fight_start" });
                    }
                    break;
                case "fight":
                    TimerFrames--;
                    StepFighters(p1Input, p2Input);
                    if (Mode == "fight" && TimerFrames <= 0)
                    {
                        if (P1.Hp > P2.Hp) EndRound(P1, false);
                        else if (P2.Hp > P1.Hp) EndRound(P2, false);
                        else EndRound(null, false);
                    }
                    break;
                case "round_end":
                    RoundEndT++;
                    StepFighters(p1Input, p2Input);
                    if (RoundEndT >= RoundEndFrames)
                    {
                        if (RoundsWon[0] >= RoundsToWin || RoundsWon[1] >= RoundsToWin)
                        {
                            MatchWinner = RoundsWon[0] >= RoundsToWin ? P1 : P2;
                            Mode = "match_end";
                            Events.Add(new SimEvent { Type = "match_end", Winner = MatchWinner });
                        }
                        else
                        {
                            RoundNum++;
                            StartRound();
                        }
                    }
                    break;
            }
        }

        private void StepFighters(InputState p1Input, InputState p2Input)
        {
            int evBefore = Events.Count;
            P1.Update(P2, p1Input, this);
            P2.Update(P1, p2Input, this);
            Fighter.SeparateBodies(P1, P2);
            for (int i = evBefore; i < Events.Count; i++)
            {
                SimEvent e = Events[i];
                if (e.Type == "hit")
                {
                    if (e.Move == "punch") HitStop(3);
                    else if (e.Move == "kick") HitStop(4);
                    else if (e.Move == "special") HitStop(7);
                }
            }
            if (P1.Combo > BestCombo) BestCombo = P1.Combo;
        }

        public InputState AiInput(Fighter f, Fighter opp)
        {
            return f.Ai != null ? f.Ai.Control(f, opp, Rng) : new InputState();
        }

        public List<SimEvent> DrainEvents()
        {
            var outEvents = Events;
            Events = new List<SimEvent>();
            return outEvents;
        }

        /// FNV-1a hash of the quantized sim state — lockstep desync detection.
        public uint StateHash()
        {
            uint h = 2166136261u;
            void Mix(int v)
            {
                h = (h ^ (uint)(v & 0xFF)) * 16777619u;
                h = (h ^ (uint)((v >> 8) & 0xFF)) * 16777619u;
            }
            Mix(Frame);
            Mix(RoundsWon[0]);
            Mix(RoundsWon[1]);
            Mix(TimerFrames);
            foreach (Fighter f in new[] { P1, P2 })
            {
                Mix((int)(f.X * 10f));
                Mix((int)(f.Y * 10f));
                Mix((int)(f.Hp * 10f));
                Mix((int)(f.Meter * 10f));
                Mix(f.StateT);
                Mix(f.Facing);
                Mix(f.Combo);
            }
            return h;
        }
    }
}
