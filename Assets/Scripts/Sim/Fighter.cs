using System.Collections.Generic;

namespace NeonClash.Sim
{
    public struct InputState
    {
        public bool Left, Right, Block;
        public bool Punch, Kick, Special, Jump, Dash, Throw;

        public static InputState Empty => new InputState();

        public int Encode()
        {
            int m = 0;
            if (Left) m |= 1;
            if (Right) m |= 2;
            if (Block) m |= 4;
            if (Punch) m |= 8;
            if (Kick) m |= 16;
            if (Special) m |= 32;
            if (Jump) m |= 64;
            if (Dash) m |= 128;
            if (Throw) m |= 256;
            return m;
        }

        public static InputState Decode(int m)
        {
            return new InputState
            {
                Left = (m & 1) != 0,
                Right = (m & 2) != 0,
                Block = (m & 4) != 0,
                Punch = (m & 8) != 0,
                Kick = (m & 16) != 0,
                Special = (m & 32) != 0,
                Jump = (m & 64) != 0,
                Dash = (m & 128) != 0,
                Throw = (m & 256) != 0,
            };
        }
    }

    public struct MoveData
    {
        public float Dmg;
        public int Startup, Active, Recovery, Hitstun, Total;
        public float Range, Kb, MeterHit, Cost;
        // v4.4 style fields (0 = default behaviour)
        public int Hits;          // <=1: single hit
        public int HitInterval;   // frames between multi-hits
        public bool Armor;        // damage x0.35, no interrupt during startup+active
        public float LaunchVy;    // 0 = default (-170 for kick/special, none otherwise)
        public float BackRange;   // 0 = default -14 (how far behind the attacker still connects)
        public float AirRangeY;   // 0 = default 125 (max |dy| for a connect)
        public bool IsProjectile;
        public float ProjSpeed, ProjDmg;
        public float DashSpeed;   // 0 = default special dash speed
    }

    public struct SimEvent
    {
        public string Type;
        public Fighter Att, Def;
        public string Move;
        public float Dmg;
        public int Combo;
        public int Round;
        public int Hits;
        public Fighter Winner;
    }

    public sealed class StyleData
    {
        public string Name;
        public MoveData Special;
    }

    /// Per-character fighting styles: each fighter's special move (50 meter).
    public static class Styles
    {
        public static readonly Dictionary<string, StyleData> Table = new Dictionary<string, StyleData>
        {
            { "mh1", new StyleData { Name = "DASH STRIKE", Special = new MoveData { Dmg = 17f, Startup = 10, Active = 6, Recovery = 24, Range = 90f, Hitstun = 26, Kb = 525f, MeterHit = 0f, Total = 40, Cost = 50f } } },
            { "mh2", new StyleData { Name = "RISING UPPERCUT", Special = new MoveData { Dmg = 16f, Startup = 9, Active = 5, Recovery = 26, Range = 80f, Hitstun = 24, Kb = 260f, MeterHit = 0f, Total = 40, Cost = 50f, LaunchVy = -330f, AirRangeY = 170f, DashSpeed = 260f } } },
            { "mh3", new StyleData { Name = "TRIPLE SLASH", Special = new MoveData { Dmg = 7f, Startup = 8, Active = 16, Recovery = 20, Range = 92f, Hitstun = 12, Kb = 120f, MeterHit = 0f, Total = 44, Cost = 50f, Hits = 3, HitInterval = 6, LaunchVy = -40f, DashSpeed = 600f } } },
            { "fantasy_warrior", new StyleData { Name = "SPIN SLASH", Special = new MoveData { Dmg = 15f, Startup = 12, Active = 6, Recovery = 24, Range = 120f, Hitstun = 22, Kb = 380f, MeterHit = 0f, Total = 42, Cost = 50f, BackRange = -70f, DashSpeed = 300f } } },
            { "hero_knight", new StyleData { Name = "SHIELD BASH", Special = new MoveData { Dmg = 13f, Startup = 11, Active = 5, Recovery = 22, Range = 78f, Hitstun = 20, Kb = 480f, MeterHit = 0f, Total = 38, Cost = 50f, Armor = true, LaunchVy = -220f, DashSpeed = 900f } } },
            { "huntress", new StyleData { Name = "SPEAR LUNGE", Special = new MoveData { Dmg = 15f, Startup = 12, Active = 5, Recovery = 24, Range = 150f, Hitstun = 22, Kb = 320f, MeterHit = 0f, Total = 41, Cost = 50f, DashSpeed = 1900f } } },
            { "evil_wizard", new StyleData { Name = "FIREBALL", Special = new MoveData { Dmg = 0f, Startup = 16, Active = 2, Recovery = 22, Range = 0f, Hitstun = 16, Kb = 240f, MeterHit = 0f, Total = 40, Cost = 50f, IsProjectile = true, ProjSpeed = 430f, ProjDmg = 10f } } },
        };

        public static StyleData Get(string key)
        {
            return key != null && Table.TryGetValue(key, out StyleData s) ? s : Table["mh1"];
        }
    }

    /// Deterministic fighter simulation, ported 1:1 from the verified HTML/Godot builds.
    /// All numbers (frame data, physics, meter) match the balance-tested originals.
    public sealed class Fighter
    {
        public const float DT = 1f / 60f;
        public const float Ground = 462f;
        public const float MinX = 56f;
        public const float MaxX = 904f;
        private const float Gravity = 2250f;
        private const float WalkGround = 265f;
        private const float WalkAir = 175f;
        private const float JumpVy = -840f;
        private const float DashSpeed = 545f;
        private const float SpecialDashSpeed = 1650f;

        public static readonly Dictionary<string, MoveData> Moves = new Dictionary<string, MoveData>
        {
            { "punch",   new MoveData { Dmg = 6f,  Startup = 6,  Active = 4, Recovery = 12, Range = 84f, Hitstun = 9,  Kb = 145f, MeterHit = 7f,  Total = 22, Cost = 0f } },
            { "kick",    new MoveData { Dmg = 11f, Startup = 13, Active = 5, Recovery = 20, Range = 98f, Hitstun = 18, Kb = 335f, MeterHit = 10f, Total = 38, Cost = 0f } },
            { "special", new MoveData { Dmg = 17f, Startup = 10, Active = 6, Recovery = 24, Range = 90f, Hitstun = 26, Kb = 525f, MeterHit = 0f,  Total = 40, Cost = 50f } },
            // throw: dx in [-10, 70] (Range 36 + 34), unblockable vs grounded, long whiff
            { "throw",   new MoveData { Dmg = 14f, Startup = 11, Active = 5, Recovery = 20, Range = 36f, Hitstun = 30, Kb = 300f, MeterHit = 6f,  Total = 36, Cost = 0f, BackRange = -10f, LaunchVy = -200f } },
        };

        public float X, Y = Ground, Vx, Vy;
        public float Hp = 100f, MaxHp = 100f, Meter;
        public string State = "idle"; // idle walk block air hit ko punch kick special throw
        public int StateT;
        public int Facing = 1;
        public bool OnGround = true;
        public MoveData? Move;
        public string MoveName = "";
        public int MoveTotal;
        public Dictionary<string, int> MoveTotals = new Dictionary<string, int>();
        public bool HasHit;
        public int HitsDone;
        public int NextHitFrame;
        public bool AirDive;
        public bool ArmorUsed; // Shield Bash absorbs one hit per special
        public int PendingBits, PendingTtl; // 6-frame press buffer (1 punch, 2 kick, 4 special, 8 throw)
        public string CharKey = "mh1";
        public MoveData SpecialMove = Moves["special"];
        public int Hitstun, Blockstun;
        public int Combo, ComboT;
        public int DashT, DashCd;
        public int Flash;
        public float Squash;
        public int KoT;
        public float WalkPhase;
        public float DmgMult = 1f;
        public string FighterName = "SALMAN";
        public AiController Ai;

        public void Reset(float startX, int startFacing)
        {
            X = startX; Y = Ground; Vx = 0f; Vy = 0f;
            Hp = MaxHp; Meter = 0f;
            State = "idle"; StateT = 0;
            Facing = startFacing; OnGround = true;
            Move = null; MoveName = ""; MoveTotal = 0; HasHit = false;
            HitsDone = 0; NextHitFrame = 0; AirDive = false;
            ArmorUsed = false; PendingBits = 0; PendingTtl = 0;
            Hitstun = 0; Blockstun = 0;
            Combo = 0; ComboT = 0;
            DashT = 0; DashCd = 0;
            Flash = 0; Squash = 0f; KoT = 0; WalkPhase = 0f;
        }

        public bool StartMove(string moveId, MatchSim match)
        {
            MoveData m = moveId == "special" ? SpecialMove : Moves[moveId];
            if (moveId == "special")
            {
                if (Meter < m.Cost) return false;
                Meter -= m.Cost;
                ArmorUsed = false;
                match.Events.Add(new SimEvent { Type = "special_start", Att = this });
                if (!OnGround && !m.IsProjectile)
                {
                    AirDive = true;
                    Vy = 260f; // dive down-forward
                }
            }
            else
            {
                match.Events.Add(new SimEvent { Type = "whiff", Att = this });
            }
            State = moveId;
            StateT = 0;
            Move = m;
            MoveName = moveId;
            MoveTotal = MoveTotals.TryGetValue(moveId, out int t) ? t : m.Total;
            HasHit = false;
            HitsDone = 0;
            NextHitFrame = 0;
            return true;
        }

        public void TryHit(Fighter def, MatchSim match)
        {
            if (!Move.HasValue) return;
            MoveData m = Move.Value;
            int hits = m.Hits <= 0 ? 1 : m.Hits;
            if (HitsDone >= hits || StateT < NextHitFrame) return;
            if (def.State == "ko") return;
            float back = m.BackRange == 0f ? -14f : m.BackRange;
            float airY = m.AirRangeY == 0f ? 125f : m.AirRangeY;
            float dx = (def.X - X) * Facing;
            if (dx < back || dx > m.Range + 34f) return;
            if (System.Math.Abs(Y - def.Y) > airY) return;
            bool isThrow = MoveName == "throw";
            if (isThrow && !def.OnGround) return; // throws only grab grounded defenders
            HitsDone++;
            NextHitFrame = StateT + (m.HitInterval > 0 ? m.HitInterval : 9999);
            HasHit = HitsDone >= hits;
            bool facingAtt = System.Math.Sign(X - def.X) == def.Facing || X == def.X;
            bool blocking = !isThrow && def.State == "block" && def.OnGround && facingAtt;
            if (blocking)
            {
                def.Hp = System.Math.Max(1f, def.Hp - 1f);
                def.Blockstun = 8;
                def.StateT = 0;
                def.Vx = Facing * 150f;
                if (HitsDone == 1)
                {
                    MoveTotal += 6; // blocked attack = attacker is punishable (anti-mash)
                    MoveTotals[MoveName] = (MoveTotals.TryGetValue(MoveName, out int mt) ? mt : m.Total) + 6;
                }
                if (def.Ai != null && match.Rng.NextFloat() < def.Ai.Level.CounterChance)
                    def.Ai.CounterT = 22;
                Meter = Clamp(Meter + 3f, 0f, 100f);
                def.Flash = 3;
                match.Events.Add(new SimEvent { Type = "block", Att = this, Def = def });
                return;
            }
            if (!match.FirstHitDone && match.Mode == "fight")
            {
                match.FirstHitDone = true;
                match.Events.Add(new SimEvent { Type = "first_strike", Att = this });
            }
            // armored defender (Shield Bash): absorbs ONE hit (throws ignore armor), reduced damage, no interrupt
            if (!isThrow && !def.ArmorUsed && def.Move.HasValue && def.Move.Value.Armor && def.StateT <= def.Move.Value.Startup + def.Move.Value.Active)
            {
                def.ArmorUsed = true;
                float admg = m.Dmg * DmgMult * 0.35f;
                def.Hp -= admg;
                def.Flash = 5;
                Meter = Clamp(Meter + m.MeterHit, 0f, 100f);
                def.Meter = Clamp(def.Meter + 4f, 0f, 100f);
                match.Events.Add(new SimEvent { Type = "hit", Att = this, Def = def, Move = MoveName, Dmg = admg, Combo = Combo, Hits = hits });
                if (def.Hp <= 0f) KoDefender(def, match);
                return;
            }
            bool continuing = def.State == "hit" || ComboT > 0;
            Combo = continuing ? Combo + 1 : 1;
            ComboT = 70;
            float scale = System.Math.Max(0.55f, 1f - 0.09f * (Combo - 1));
            float dmg = m.Dmg * DmgMult * scale;
            def.Hp -= dmg;
            def.State = "hit";
            def.StateT = 0;
            def.Hitstun = m.Hitstun;
            def.Move = null;
            def.MoveName = "";
            def.AirDive = false;
            def.Vx = Facing * m.Kb;
            float launch = m.LaunchVy != 0f ? m.LaunchVy : (MoveName == "kick" || MoveName == "special" ? -170f : 0f);
            if (launch != 0f)
            {
                def.Vy = launch;
                def.OnGround = false;
            }
            def.Flash = 5;
            def.Squash = 1f;
            Meter = Clamp(Meter + m.MeterHit, 0f, 100f);
            def.Meter = Clamp(def.Meter + 4f, 0f, 100f);
            match.Events.Add(new SimEvent { Type = "hit", Att = this, Def = def, Move = MoveName, Dmg = dmg, Combo = Combo, Hits = hits });
            if (def.Hp <= 0f) KoDefender(def, match);
        }

        private void KoDefender(Fighter def, MatchSim match)
        {
            def.Hp = 0f;
            def.State = "ko";
            def.StateT = 0;
            def.KoT = 0;
            def.Vx = Facing * 260f;
            def.Vy = -260f;
            def.OnGround = false;
            if (match.Mode == "fight") match.EndRound(this, true);
        }

        public void Update(Fighter opp, InputState inp, MatchSim match)
        {
            StateT++;
            if (Flash > 0) Flash--;
            if (Squash > 0f) Squash = System.Math.Max(0f, Squash - 0.12f);
            if (ComboT > 0) { ComboT--; if (ComboT == 0) Combo = 0; }
            if (DashCd > 0) DashCd--;
            // 6-frame press buffer: presses made while busy fire on the first actionable frame
            int pressBits = (inp.Punch ? 1 : 0) | (inp.Kick ? 2 : 0) | (inp.Special ? 4 : 0) | (inp.Throw ? 8 : 0);
            bool actionable = !Move.HasValue && State != "hit" && State != "ko" && Blockstun <= 0;
            InputState ein = inp;
            if (actionable && (match.Mode == "fight" || match.Mode == "menu"))
            {
                int eff = pressBits | (PendingTtl > 0 ? PendingBits : 0);
                PendingBits = 0;
                PendingTtl = 0;
                ein.Punch = (eff & 1) != 0;
                ein.Kick = (eff & 2) != 0;
                ein.Special = (eff & 4) != 0;
                ein.Throw = (eff & 8) != 0;
            }
            else if (pressBits != 0 && State != "ko")
            {
                PendingBits |= pressBits;
                PendingTtl = 6;
            }
            else if (PendingTtl > 0)
            {
                PendingTtl--;
            }
            bool free = State == "idle" || State == "walk" || State == "block" || State == "air";
            if (free && State != "ko") Facing = opp.X >= X ? 1 : -1;

            if (State == "ko")
            {
                KoT++;
            }
            else if (State == "hit")
            {
                if (StateT >= Hitstun && OnGround) { State = "idle"; StateT = 0; }
            }
            else if (Move.HasValue)
            {
                MoveData m = Move.Value;
                if (MoveName == "special")
                {
                    if (m.IsProjectile)
                    {
                        Vx *= 0.8f; // caster plants and casts; no dash
                        if (StateT == m.Startup + 1)
                            match.SpawnProjectile(this);
                    }
                    else if (AirDive && StateT > m.Startup && StateT <= m.Startup + m.Active)
                        Vx = Facing * 620f;
                    else if (StateT >= 2 && StateT <= m.Startup)
                        Vx = Facing * (m.DashSpeed != 0f ? m.DashSpeed : SpecialDashSpeed);
                    else if (StateT > m.Startup) Vx *= 0.8f;
                }
                else if (StateT <= m.Startup)
                {
                    Vx = Facing * 55f;
                }
                if (StateT > m.Startup && StateT <= m.Startup + m.Active && match.Mode == "fight")
                    TryHit(opp, match);
                if (StateT >= MoveTotal)
                {
                    State = OnGround ? "idle" : "air";
                    StateT = 0;
                    Move = null;
                    MoveName = "";
                    AirDive = false;
                }
            }
            else if (match.Mode == "fight" || match.Mode == "menu")
            {
                if (Blockstun > 0)
                {
                    Blockstun--;
                    Vx *= 0.8f;
                }
                else if (ein.Special && StartMove("special", match)) { }
                else if (ein.Throw && OnGround && (State == "idle" || State == "walk") && StartMove("throw", match)) { }
                else if (ein.Punch && StartMove("punch", match)) { }
                else if (ein.Kick && OnGround && StartMove("kick", match)) { }
                else if (ein.Block && OnGround && Blockstun <= 0)
                {
                    State = "block";
                    Vx *= 0.7f;
                }
                else
                {
                    if (ein.Jump && OnGround)
                    {
                        Vy = JumpVy;
                        OnGround = false;
                        State = "air";
                        StateT = 0;
                        match.Events.Add(new SimEvent { Type = "jump", Att = this });
                    }
                    int dir = (inp.Right ? 1 : 0) - (inp.Left ? 1 : 0);
                    if (inp.Dash && DashCd <= 0 && OnGround)
                    {
                        DashT = 12;
                        DashCd = 26;
                        Vx = (dir != 0 ? dir : Facing) * DashSpeed;
                        match.Events.Add(new SimEvent { Type = "dash", Att = this });
                    }
                    if (DashT > 0)
                    {
                        DashT--;
                    }
                    else if (dir != 0)
                    {
                        Vx = dir * (OnGround ? WalkGround : WalkAir);
                        if (OnGround) { State = "walk"; WalkPhase += DT * 11f; }
                    }
                    else if (OnGround)
                    {
                        Vx *= 0.55f;
                        if (System.Math.Abs(Vx) < 8f) { Vx = 0f; State = "idle"; }
                    }
                    else
                    {
                        Vx *= 0.985f;
                    }
                    if (!OnGround && State != "air") State = "air";
                    if (OnGround && State == "air") State = "idle";
                    if (OnGround && State == "block" && !inp.Block) State = "idle";
                }
            }

            if (!OnGround) Vy += Gravity * DT;
            X += Vx * DT;
            Y += Vy * DT;
            if (State == "hit" || State == "block") Vx *= 0.86f;
            if (Y >= Ground)
            {
                if (!OnGround && Vy > 260f)
                {
                    Squash = 1f;
                    match.Events.Add(new SimEvent { Type = "land", Att = this });
                }
                if (!OnGround && Move.HasValue && MoveName == "special" && AirDive)
                {
                    MoveTotal += 8; // landing during an air special extends recovery
                    AirDive = false;
                }
                Y = Ground;
                Vy = 0f;
                OnGround = true;
                if (State == "air") { State = "idle"; StateT = 0; }
                if (State == "hit" && StateT >= Hitstun) { State = "idle"; StateT = 0; }
            }
            X = Clamp(X, MinX, MaxX);
        }

        public static void SeparateBodies(Fighter a, Fighter b)
        {
            if (a.State == "ko" || b.State == "ko") return;
            float dx = b.X - a.X;
            const float minDist = 58f;
            if (System.Math.Abs(dx) < minDist && System.Math.Abs(a.Y - b.Y) < 90f)
            {
                float push = (minDist - System.Math.Abs(dx)) / 2f * (dx >= 0f ? 1f : -1f);
                a.X = Clamp(a.X - push, MinX, MaxX);
                b.X = Clamp(b.X + push, MinX, MaxX);
            }
        }

        private static float Clamp(float v, float lo, float hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }
}
