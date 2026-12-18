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

        public struct Projectile
        {
            public float X, Y, Vx;
            public int Owner;
            public bool Active;
            public float Dmg, Kb;
            public int Hitstun;
        }

        /// One live projectile per fighter (index 0 = P1, 1 = P2).
        public readonly Projectile[] Projectiles = new Projectile[2];

        public MatchSim(int seed)
        {
            Rng = new Rng(seed);
        }

        public void Setup(int p1Level, int p2Level, bool p1IsAi, bool p2IsAi, int difficulty = 1, string p1Char = "mh1", string p2Char = "mh1")
        {
            P1 = new Fighter();
            P2 = new Fighter();
            ApplyLevel(P1, p1Level, p1IsAi, difficulty);
            ApplyLevel(P2, p2Level, p2IsAi, difficulty);
            if (p1IsAi) P1.Ai = new AiController(AiController.Scaled(p1Level, difficulty));
            if (p2IsAi) P2.Ai = new AiController(AiController.Scaled(p2Level, difficulty));
            P1.CharKey = p1Char;
            P1.SpecialMove = Styles.Get(p1Char).Special;
            P2.CharKey = p2Char;
            P2.SpecialMove = Styles.Get(p2Char).Special;
            foreach (Fighter f in new[] { P1, P2 })
            {
                f.MoveTotals = new Dictionary<string, int>
                {
                    { "punch", 22 }, { "kick", 38 }, { "special", f.SpecialMove.Total }, { "throw", 36 },
                };
            }
            Projectiles[0].Active = false;
            Projectiles[1].Active = false;
            RoundsWon = new int[2];
            RoundNum = 1;
            MatchWinner = null;
            BestCombo = 0;
            StartRound();
        }

        public void SpawnProjectile(Fighter owner)
        {
            int idx = owner == P1 ? 0 : 1;
            if (Projectiles[idx].Active) return;
            MoveData m = owner.SpecialMove;
            Projectiles[idx] = new Projectile
            {
                X = owner.X + owner.Facing * 40f,
                Y = owner.Y - 40f,
                Vx = owner.Facing * m.ProjSpeed,
                Owner = idx,
                Active = true,
                Dmg = m.ProjDmg,
                Kb = m.Kb,
                Hitstun = m.Hitstun,
            };
            Events.Add(new SimEvent { Type = "fireball", Att = owner });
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
            Projectiles[0].Active = false;
            Projectiles[1].Active = false;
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
            StepProjectiles();
            for (int i = evBefore; i < Events.Count; i++)
            {
                SimEvent e = Events[i];
                if (e.Type == "hit")
                {
                    if (e.Move == "punch") HitStop(3);
                    else if (e.Move == "kick") HitStop(4);
                    else if (e.Move == "throw") HitStop(5);
                    else if (e.Move == "fireball") HitStop(4);
                    else if (e.Move == "special") HitStop(e.Hits > 1 ? 4 : 7);
                }
            }
            if (P1.Combo > BestCombo) BestCombo = P1.Combo;
        }

        private void StepProjectiles()
        {
            if (Mode != "fight") return;
            if (Projectiles[0].Active && Projectiles[1].Active &&
                System.Math.Abs(Projectiles[0].X - Projectiles[1].X) < 24f &&
                System.Math.Abs(Projectiles[0].Y - Projectiles[1].Y) < 60f)
            {
                Projectiles[0].Active = false;
                Projectiles[1].Active = false;
                Events.Add(new SimEvent { Type = "fireball_clash", Att = P1, Def = P2 });
                return;
            }
            for (int i = 0; i < 2; i++)
            {
                if (!Projectiles[i].Active) continue;
                Projectile p = Projectiles[i];
                p.X += p.Vx * Fighter.DT;
                Fighter def = i == 0 ? P2 : P1;
                Fighter att = i == 0 ? P1 : P2;
                bool dead = p.X < Fighter.MinX - 40f || p.X > Fighter.MaxX + 40f;
                if (!dead && def.State != "ko" &&
                    System.Math.Abs(p.X - def.X) < 30f && System.Math.Abs(p.Y - def.Y) < 110f)
                {
                    dead = true;
                    ResolveProjectileHit(att, def, p);
                }
                p.Active = !dead;
                Projectiles[i] = p;
            }
        }

        private void ResolveProjectileHit(Fighter att, Fighter def, Projectile p)
        {
            int dir = p.Vx >= 0f ? 1 : -1;
            bool facingAtt = System.Math.Sign(p.X - def.X) == def.Facing || p.X == def.X;
            bool blocking = def.State == "block" && def.OnGround && facingAtt;
            if (blocking)
            {
                def.Hp = System.Math.Max(1f, def.Hp - 1f);
                def.Blockstun = 8;
                def.StateT = 0;
                def.Vx = dir * 150f;
                if (def.Ai != null && Rng.NextFloat() < def.Ai.Level.CounterChance)
                    def.Ai.CounterT = 22;
                att.Meter = System.Math.Min(100f, att.Meter + 3f);
                def.Flash = 3;
                Events.Add(new SimEvent { Type = "block", Att = att, Def = def });
                return;
            }
            if (!FirstHitDone && Mode == "fight")
            {
                FirstHitDone = true;
                Events.Add(new SimEvent { Type = "first_strike", Att = att });
            }
            if (!def.ArmorUsed && def.Move.HasValue && def.Move.Value.Armor && def.StateT <= def.Move.Value.Startup + def.Move.Value.Active)
            {
                def.ArmorUsed = true;
                float admg = p.Dmg * att.DmgMult * 0.35f;
                def.Hp -= admg;
                def.Flash = 5;
                def.Meter = System.Math.Min(100f, def.Meter + 4f);
                Events.Add(new SimEvent { Type = "hit", Att = att, Def = def, Move = "fireball", Dmg = admg, Combo = att.Combo });
                if (def.Hp <= 0f) KoByProjectile(att, def, dir);
                return;
            }
            bool continuing = def.State == "hit" || att.ComboT > 0;
            att.Combo = continuing ? att.Combo + 1 : 1;
            att.ComboT = 70;
            float scale = System.Math.Max(0.55f, 1f - 0.09f * (att.Combo - 1));
            float dmg = p.Dmg * att.DmgMult * scale;
            def.Hp -= dmg;
            def.State = "hit";
            def.StateT = 0;
            def.Hitstun = p.Hitstun;
            def.Move = null;
            def.MoveName = "";
            def.AirDive = false;
            def.Vx = dir * p.Kb;
            def.Flash = 5;
            def.Squash = 1f;
            def.Meter = System.Math.Min(100f, def.Meter + 4f);
            Events.Add(new SimEvent { Type = "hit", Att = att, Def = def, Move = "fireball", Dmg = dmg, Combo = att.Combo });
            if (def.Hp <= 0f) KoByProjectile(att, def, dir);
        }

        private void KoByProjectile(Fighter att, Fighter def, int dir)
        {
            def.Hp = 0f;
            def.State = "ko";
            def.StateT = 0;
            def.KoT = 0;
            def.Vx = dir * 260f;
            def.Vy = -260f;
            def.OnGround = false;
            if (Mode == "fight") EndRound(att, true);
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
                Mix(f.HitsDone);
                Mix(f.MoveTotal);
                Mix(f.HasHit ? 1 : 0);
                Mix(f.ArmorUsed ? 1 : 0);
                Mix(f.PendingBits);
                Mix(f.PendingTtl);
            }
            foreach (Projectile p in Projectiles)
            {
                Mix(p.Active ? 1 : 0);
                Mix((int)(p.X * 1000f));
                Mix((int)(p.Y * 1000f));
                Mix((int)(p.Vx * 1000f));
            }
            return h;
        }
    }
}
