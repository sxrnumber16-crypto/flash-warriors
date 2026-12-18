using System.Collections.Generic;

namespace NeonClash.Sim
{
    public struct InputState
    {
        public bool Left, Right, Block;
        public bool Punch, Kick, Special, Jump, Dash;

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
            };
        }
    }

    public struct MoveData
    {
        public float Dmg;
        public int Startup, Active, Recovery, Hitstun, Total;
        public float Range, Kb, MeterHit, Cost;
    }

    public struct SimEvent
    {
        public string Type;
        public Fighter Att, Def;
        public string Move;
        public float Dmg;
        public int Combo;
        public int Round;
        public Fighter Winner;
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
        };

        public float X, Y = Ground, Vx, Vy;
        public float Hp = 100f, MaxHp = 100f, Meter;
        public string State = "idle"; // idle walk block air hit ko punch kick special
        public int StateT;
        public int Facing = 1;
        public bool OnGround = true;
        public MoveData? Move;
        public string MoveName = "";
        public int MoveTotal;
        public Dictionary<string, int> MoveTotals = new Dictionary<string, int>();
        public bool HasHit;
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
            Hitstun = 0; Blockstun = 0;
            Combo = 0; ComboT = 0;
            DashT = 0; DashCd = 0;
            Flash = 0; Squash = 0f; KoT = 0; WalkPhase = 0f;
        }

        public bool StartMove(string moveId, MatchSim match)
        {
            MoveData m = Moves[moveId];
            if (moveId == "special")
            {
                if (Meter < m.Cost) return false;
                Meter -= m.Cost;
                match.Events.Add(new SimEvent { Type = "special_start", Att = this });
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
            return true;
        }

        public void TryHit(Fighter def, MatchSim match)
        {
            if (!Move.HasValue || HasHit) return;
            MoveData m = Move.Value;
            float dx = (def.X - X) * Facing;
            if (dx < -14f || dx > m.Range + 34f) return;
            if (System.Math.Abs(Y - def.Y) > 125f) return;
            HasHit = true;
            bool facingAtt = System.Math.Sign(X - def.X) == def.Facing || X == def.X;
            bool blocking = def.State == "block" && def.OnGround && facingAtt && def.State != "ko";
            if (blocking)
            {
                def.Hp = System.Math.Max(1f, def.Hp - 1f);
                def.Blockstun = 8;
                def.StateT = 0;
                def.Vx = Facing * 150f;
                MoveTotal += 6; // blocked attack = attacker is punishable (anti-mash)
                MoveTotals[MoveName] = (MoveTotals.TryGetValue(MoveName, out int mt) ? mt : m.Total) + 6;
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
            def.Vx = Facing * m.Kb;
            if (MoveName == "kick" || MoveName == "special")
            {
                def.Vy = -170f;
                def.OnGround = false;
            }
            def.Flash = 5;
            def.Squash = 1f;
            Meter = Clamp(Meter + m.MeterHit, 0f, 100f);
            def.Meter = Clamp(def.Meter + 4f, 0f, 100f);
            match.Events.Add(new SimEvent { Type = "hit", Att = this, Def = def, Move = MoveName, Dmg = dmg, Combo = Combo });
            if (def.Hp <= 0f)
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
        }

        public void Update(Fighter opp, InputState inp, MatchSim match)
        {
            StateT++;
            if (Flash > 0) Flash--;
            if (Squash > 0f) Squash = System.Math.Max(0f, Squash - 0.12f);
            if (ComboT > 0) { ComboT--; if (ComboT == 0) Combo = 0; }
            if (DashCd > 0) DashCd--;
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
                    if (StateT >= 2 && StateT <= m.Startup) Vx = Facing * SpecialDashSpeed;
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
                }
            }
            else if (match.Mode == "fight" || match.Mode == "menu")
            {
                if (Blockstun > 0)
                {
                    Blockstun--;
                    Vx *= 0.8f;
                }
                else if (inp.Special && StartMove("special", match)) { }
                else if (inp.Punch && StartMove("punch", match)) { }
                else if (inp.Kick && OnGround && StartMove("kick", match)) { }
                else if (inp.Block && OnGround && Blockstun <= 0)
                {
                    State = "block";
                    Vx *= 0.7f;
                }
                else
                {
                    if (inp.Jump && OnGround)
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
