namespace NeonClash.Sim
{
    public struct LevelData
    {
        public string Name, Title, ColorHex, Weapon, Hair;
        public float Hp, DmgMult, ReactionMs;
        public float BlockChance, Aggression, ComboChance, SpecialChance, DashChance, JumpChance, CounterChance;
    }

    /// AI opponent: FSM + 8 Hz perception + per-level reaction delay.
    /// Ported 1:1 from the verified HTML/Godot builds.
    public sealed class AiController
    {
        public static readonly LevelData[] Levels =
        {
            new LevelData { Name = "RAJU", Title = "The Rookie", ColorHex = "#fb923c", Hp = 85f, DmgMult = 0.78f, ReactionMs = 380f, BlockChance = 0.05f, Aggression = 0.30f, ComboChance = 0.20f, SpecialChance = 0.25f, DashChance = 0.00f, JumpChance = 0.00f, CounterChance = 0.15f, Weapon = "stick", Hair = "cap" },
            new LevelData { Name = "MILON", Title = "Street Spark", ColorHex = "#a3e635", Hp = 95f, DmgMult = 0.90f, ReactionMs = 340f, BlockChance = 0.10f, Aggression = 0.42f, ComboChance = 0.28f, SpecialChance = 0.30f, DashChance = 0.04f, JumpChance = 0.00f, CounterChance = 0.35f, Weapon = "nunchaku", Hair = "mohawk" },
            new LevelData { Name = "KALU", Title = "The Wall", ColorHex = "#f472b6", Hp = 100f, DmgMult = 0.95f, ReactionMs = 300f, BlockChance = 0.16f, Aggression = 0.48f, ComboChance = 0.36f, SpecialChance = 0.35f, DashChance = 0.08f, JumpChance = 0.04f, CounterChance = 0.45f, Weapon = "club", Hair = "beard" },
            new LevelData { Name = "SHAHIN", Title = "Falcon", ColorHex = "#a78bfa", Hp = 100f, DmgMult = 1.00f, ReactionMs = 265f, BlockChance = 0.22f, Aggression = 0.55f, ComboChance = 0.45f, SpecialChance = 0.40f, DashChance = 0.12f, JumpChance = 0.07f, CounterChance = 0.55f, Weapon = "twin_sticks", Hair = "spiky" },
            new LevelData { Name = "RASEL", Title = "Iron Leg", ColorHex = "#f87171", Hp = 105f, DmgMult = 1.05f, ReactionMs = 230f, BlockChance = 0.28f, Aggression = 0.60f, ComboChance = 0.54f, SpecialChance = 0.45f, DashChance = 0.16f, JumpChance = 0.10f, CounterChance = 0.65f, Weapon = "staff", Hair = "long" },
            new LevelData { Name = "TANVIR", Title = "Night Blade", ColorHex = "#38bdf8", Hp = 110f, DmgMult = 1.08f, ReactionMs = 185f, BlockChance = 0.40f, Aggression = 0.64f, ComboChance = 0.62f, SpecialChance = 0.50f, DashChance = 0.14f, JumpChance = 0.08f, CounterChance = 0.72f, Weapon = "blade", Hair = "mask" },
            new LevelData { Name = "ARIF", Title = "The Surgeon", ColorHex = "#e2e8f0", Hp = 112f, DmgMult = 1.08f, ReactionMs = 175f, BlockChance = 0.44f, Aggression = 0.68f, ComboChance = 0.70f, SpecialChance = 0.55f, DashChance = 0.16f, JumpChance = 0.10f, CounterChance = 0.80f, Weapon = "dagger", Hair = "slick" },
            new LevelData { Name = "TIGER SOHEL", Title = "CHAMPION", ColorHex = "#facc15", Hp = 116f, DmgMult = 1.12f, ReactionMs = 160f, BlockChance = 0.42f, Aggression = 0.78f, ComboChance = 0.78f, SpecialChance = 0.60f, DashChance = 0.18f, JumpChance = 0.12f, CounterChance = 0.88f, Weapon = "katana", Hair = "mane" },
        };

        public LevelData Level;
        public int CounterT;
        private int _percT, _reactT, _intentT;
        private string _intent = "approach";
        private float _bbDist;
        private bool _bbOppAttacking, _bbOppHit, _bbOppBlocking;
        private float _bbOppMeter;
        private bool _dashDone, _jumpDone;
        private string _moveChoice = "";

        public AiController(int levelIndex)
        {
            Level = Levels[System.Math.Max(0, System.Math.Min(levelIndex, Levels.Length - 1))];
        }

        public AiController(LevelData level)
        {
            Level = level;
        }

        /// difficulty: 0 Easy, 1 Normal, 2 Hard. Easy is tuned so a new
        /// touch player can win early ladder fights while learning.
        public static LevelData Scaled(int levelIndex, int difficulty)
        {
            LevelData l = Levels[System.Math.Max(0, System.Math.Min(levelIndex, Levels.Length - 1))];
            if (difficulty == 0)
            {
                l.ReactionMs *= 1.7f;
                l.BlockChance *= 0.3f;
                l.Aggression *= 0.5f;
                l.ComboChance *= 0.45f;
                l.SpecialChance *= 0.45f;
                l.CounterChance *= 0.35f;
                l.DashChance *= 0.4f;
                l.JumpChance *= 0.4f;
                l.DmgMult *= 0.72f;
                l.Hp *= 0.88f;
            }
            else if (difficulty == 2)
            {
                l.ReactionMs *= 0.78f;
                l.BlockChance = System.Math.Min(0.62f, l.BlockChance * 1.3f);
                l.Aggression = System.Math.Min(0.9f, l.Aggression * 1.15f);
                l.ComboChance = System.Math.Min(0.9f, l.ComboChance * 1.15f);
                l.CounterChance = System.Math.Min(0.95f, l.CounterChance * 1.1f);
                l.DmgMult *= 1.1f;
            }
            return l;
        }

        public InputState Control(Fighter f, Fighter opp, Rng rng)
        {
            var inp = new InputState();
            if (f.State == "ko" || f.State == "hit") return inp;
            _percT--;
            if (_percT <= 0)
            {
                _percT = 8;
                _bbDist = System.Math.Abs(opp.X - f.X);
                _bbOppAttacking = opp.Move.HasValue;
                _bbOppHit = opp.State == "hit";
                _bbOppMeter = opp.Meter;
                _bbOppBlocking = opp.State == "block";
                if (_bbOppAttacking && _bbDist < 185f && !f.Move.HasValue && f.State != "hit" && rng.NextFloat() < Level.BlockChance)
                {
                    _intent = "block";
                    _intentT = 14;
                }
            }
            if (CounterT > 0)
            {
                CounterT--;
                if (System.Math.Abs(opp.X - f.X) <= 132f && !f.Move.HasValue && f.State != "hit" && f.Blockstun <= 0)
                {
                    if (rng.NextFloat() < 0.55f) inp.Punch = true; else inp.Kick = true;
                    CounterT = 0;
                }
            }
            float dist = _bbDist;
            bool towardRight = opp.X >= f.X;
            _reactT--;
            if (_reactT <= 0 && !(_intent == "special" && f.Meter >= 50f && f.State != "hit"))
            {
                _reactT = System.Math.Max(4, (int)System.Math.Round((Level.ReactionMs / 16.7f) * (0.8f + rng.NextFloat() * 0.4f)));
                if (_bbOppAttacking && dist < 175f && rng.NextFloat() < Level.BlockChance)
                {
                    _intent = "block"; _intentT = 15;
                }
                else if (_bbOppHit && dist < 125f && rng.NextFloat() < Level.ComboChance)
                {
                    _intent = "attack"; _intentT = 14;
                }
                else if (_bbOppBlocking && dist < 150f && rng.NextFloat() < 0.78f)
                {
                    // throws beat blocking: sometimes walk in and grab the turtle
                    float rr = rng.NextFloat();
                    _intent = rr < 0.35f ? "throw" : rr < 0.675f ? "retreat" : "block"; _intentT = 15;
                }
                else if (dist > 135f)
                {
                    if (f.SpecialMove.IsProjectile)
                    {
                        // zoner: hold 240-380 range; cast only when the opponent
                        // cannot reach during the 16-frame startup. 240px is safe
                        // vs dash+punch (13f approach + 6f startup > 17f spawn)
                        // and vs dash-specials (80px dash + 126px reach < 240).
                        bool castSafe = dist >= 240f
                            || (opp.Move.HasValue && opp.MoveTotal - opp.StateT >= 8 && dist >= 180f)
                            || (_bbOppHit && dist >= 160f);
                        if (f.Meter >= 50f && castSafe && rng.NextFloat() < Level.SpecialChance + 0.35f) { _intent = "special"; _intentT = 34; }
                        else if (dist > 380f) { _intent = "approach"; _intentT = 22; }
                        else if (dist < 200f) { _intent = rng.NextFloat() < 0.7f ? "retreat" : "block"; _intentT = 22; }
                        else { _intent = rng.NextFloat() < (f.Meter >= 50f && dist < 240f ? 0.85f : dist < 270f ? 0.65f : 0.5f) ? "retreat" : "approach"; _intentT = 22; }
                    }
                    else
                    {
                        float r = rng.NextFloat();
                        if (dist > 230f && r < Level.DashChance) _intent = "dash";
                        else if (dist > 190f && r < Level.DashChance + Level.JumpChance) _intent = "jumpin";
                        else _intent = "approach";
                        _intentT = 22;
                    }
                }
                else
                {
                    float r = rng.NextFloat();
                    float agg = Level.Aggression * (_bbOppMeter >= 50f ? 0.55f : 1f);
                    if (dist <= 78f && rng.NextFloat() < Level.Aggression * 0.30f) _intent = "throw";
                    else if (f.SpecialMove.IsProjectile && f.Meter >= 50f && rng.NextFloat() < 0.55f) _intent = "special"; // execution dash-backs into cast range
                    else if (f.SpecialMove.IsProjectile && dist < 160f && rng.NextFloat() < 0.4f) _intent = "retreat";
                    else if (f.Meter >= 50f && (!f.SpecialMove.IsProjectile || _bbOppHit) && rng.NextFloat() < Level.SpecialChance) _intent = "special";
                    else if (r < agg) _intent = "attack";
                    else if (r < agg + 0.12f) _intent = "retreat";
                    else _intent = "block";
                    _intentT = _intent == "special" ? 34 : 16;
                }
            }
            if (_intentT > 0) _intentT--;
            else _intent = f.SpecialMove.IsProjectile && f.Meter >= 50f && _bbDist < 240f ? "retreat" : "approach";
            switch (_intent)
            {
                case "approach":
                    if (towardRight) inp.Right = true; else inp.Left = true;
                    break;
                case "dash":
                    if (_bbOppAttacking && dist < 165f) inp.Block = true;
                    else
                    {
                        if (towardRight) inp.Right = true; else inp.Left = true;
                        if (!_dashDone) { inp.Dash = true; _dashDone = true; }
                    }
                    break;
                case "jumpin":
                    if (towardRight) inp.Right = true; else inp.Left = true;
                    if (!_jumpDone) { inp.Jump = true; _jumpDone = true; }
                    if (!f.OnGround && dist < 118f && !f.Move.HasValue) inp.Punch = true;
                    break;
                case "attack":
                    if (dist <= 118f)
                    {
                        if (!f.Move.HasValue)
                        {
                            if (_moveChoice == "") _moveChoice = rng.NextFloat() < 0.62f ? "punch" : "kick";
                            if (_moveChoice == "punch") inp.Punch = true; else inp.Kick = true;
                        }
                    }
                    else
                    {
                        if (towardRight) inp.Right = true; else inp.Left = true;
                    }
                    break;
                case "special":
                    if (f.SpecialMove.IsProjectile)
                    {
                        // maneuver into a safe cast window, then fire
                        // safe only if the opponent cannot land a hit within the
                        // 17 frames until spawn: busy/hitstun remaining >= 12
                        // (12 + fastest startup 6 = 18 > 17), or range vs a walker
                        bool oppBusyLong = (opp.Move.HasValue && opp.MoveTotal - opp.StateT >= 12)
                            || (opp.State == "hit" && opp.Hitstun - opp.StateT >= 12);
                        bool execSafe = dist >= 200f || oppBusyLong
                            || (dist >= 185f && opp.DashT <= 0 && !opp.Move.HasValue);
                        if (execSafe && !f.Move.HasValue && f.Meter >= 50f) inp.Special = true;
                        else if (dist < 200f)
                        {
                            // dash back to open cast range (walk speed alone never escapes a chaser)
                            if (towardRight) inp.Left = true; else inp.Right = true;
                            if (f.DashCd <= 0 && f.OnGround && !f.Move.HasValue) inp.Dash = true;
                        }
                        else if (dist > 380f) { if (towardRight) inp.Right = true; else inp.Left = true; }
                    }
                    else if (!f.Move.HasValue && f.Meter >= 50f) inp.Special = true;
                    break;
                case "throw":
                    if (dist <= 80f)
                    {
                        if (!f.Move.HasValue && f.OnGround && f.Blockstun <= 0) inp.Throw = true;
                    }
                    else
                    {
                        if (towardRight) inp.Right = true; else inp.Left = true;
                    }
                    break;
                case "block":
                    inp.Block = true;
                    break;
                case "retreat":
                    if (towardRight) inp.Left = true; else inp.Right = true;
                    break;
            }
            if (_intentT <= 0)
            {
                _dashDone = false;
                _jumpDone = false;
                _moveChoice = "";
            }
            return inp;
        }

        public static InputState MashControl(Fighter f, Fighter opp)
        {
            var inp = new InputState();
            if (f.State != "ko" && f.State != "hit")
            {
                if (opp.X >= f.X) inp.Right = true; else inp.Left = true;
                inp.Punch = true;
            }
            return inp;
        }

        public static InputState IdleControl()
        {
            return new InputState();
        }
    }
}
