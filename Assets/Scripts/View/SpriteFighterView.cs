using System.Collections.Generic;
using NeonClash.Sim;
using UnityEngine;

namespace NeonClash.View
{
    /// Sprite-sheet fighter view: hand-drawn frame animation (LuizMelo packs)
    /// driven by the deterministic sim. Clip timing is mapped onto the move
    /// frame data (startup -> windup frames, active -> strike frame,
    /// recovery -> settle frames) so visuals and hitboxes stay in sync.
    /// Frames live in Resources/art/sprites/<key>/<Clip>_<i>.png with a
    /// manifest.json describing frame counts, pivots and strike frames.
    public sealed class SpriteFighterView : MonoBehaviour
    {
        [System.Serializable]
        public sealed class ClipInfo { public int frames; public int strike; }
        [System.Serializable]
        public sealed class CharInfo
        {
            public string key;
            public float scale;
            public float pivotX, pivotY;
            public int headX, headY, headW, headH, texW, texH;
            public ClipInfo idle, run, jump, fall, attack1, attack2, attack3, takehit, death;
        }
        [System.Serializable]
        private sealed class Manifest { public CharInfo[] chars; }

        private static Dictionary<string, CharInfo> _chars;
        private static readonly Dictionary<string, Sprite[]> _clipCache = new Dictionary<string, Sprite[]>();

        private SpriteRenderer _sr, _shadow;
        private CharInfo _info;
        private string _key = "";
        public Color Tint = Color.white;
        private bool _victory;
        private float _victoryT;

        /// Match-end victory pose: winner loops the Attack3 clip slowly.
        public void SetVictory(bool victory)
        {
            if (victory && !_victory) _victoryT = 0f;
            _victory = victory;
        }

        // afterimage ghosts
        private const int Ghosts = 5;
        private readonly SpriteRenderer[] _ghostSr = new SpriteRenderer[Ghosts];
        private readonly float[] _ghostAge = new float[Ghosts];
        private int _ghostHead;
        private float _ghostTimer;

        private void Awake()
        {
            LoadManifest();
            var shadowGo = new GameObject("shadow");
            shadowGo.transform.SetParent(transform, false);
            _shadow = shadowGo.AddComponent<SpriteRenderer>();
            _shadow.sprite = MakeDisc();
            _shadow.color = new Color(0f, 0f, 0f, 0.38f);
            _shadow.sortingOrder = 0;
            var go = new GameObject("sprite");
            go.transform.SetParent(transform, false);
            _sr = go.AddComponent<SpriteRenderer>();
            _sr.sortingOrder = 5;
            for (int g = 0; g < Ghosts; g++)
            {
                var gg = new GameObject("ghost" + g);
                gg.transform.SetParent(transform, false);
                _ghostSr[g] = gg.AddComponent<SpriteRenderer>();
                _ghostSr[g].sortingOrder = 4;
                _ghostSr[g].enabled = false;
                _ghostAge[g] = 99f;
            }
        }

        private static void LoadManifest()
        {
            if (_chars != null) return;
            _chars = new Dictionary<string, CharInfo>();
            TextAsset ta = Resources.Load<TextAsset>("art/sprites/manifest");
            if (ta == null) return;
            Manifest m = JsonUtility.FromJson<Manifest>(ta.text);
            if (m == null || m.chars == null) return;
            foreach (CharInfo c in m.chars) _chars[c.key] = c;
        }

        public bool HasSprites(string key)
        {
            LoadManifest();
            return _chars.ContainsKey(key);
        }

        public CharInfo Info => _info;
        public string CharKey => _key;

        public void SetCharacter(string key)
        {
            if (_key == key && _info != null) return;
            _key = key;
            LoadManifest();
            _chars.TryGetValue(key, out _info);
        }

        private Sprite[] Clip(string clipName)
        {
            string id = _key + "/" + clipName;
            if (_clipCache.TryGetValue(id, out Sprite[] cached)) return cached;
            ClipInfo ci = ClipInfoFor(clipName);
            var list = new List<Sprite>();
            if (ci != null)
            {
                for (int i = 0; i < ci.frames; i++)
                {
                    Sprite s = Resources.Load<Sprite>($"art/sprites/{_key}/{clipName}_{i}");
                    if (s != null) list.Add(s);
                }
            }
            Sprite[] arr = list.ToArray();
            if (arr.Length == 0 && clipName != "Idle" && clipName != "Death")
                arr = Clip("Idle");
            _clipCache[id] = arr;
            return arr;
        }

        private ClipInfo ClipInfoFor(string clipName)
        {
            if (_info == null) return null;
            switch (clipName)
            {
                case "Idle": return _info.idle;
                case "Run": return _info.run;
                case "Jump": return _info.jump;
                case "Fall": return _info.fall;
                case "Attack1": return _info.attack1;
                case "Attack2": return _info.attack2;
                case "Attack3": return _info.attack3;
                case "TakeHit": return _info.takehit;
                case "Death": return _info.death;
                default: return _info.idle;
            }
        }

        private static Sprite Pick(Sprite[] frames, float t)
        {
            if (frames == null || frames.Length == 0) return null;
            int i = Mathf.Clamp(Mathf.FloorToInt(t * frames.Length), 0, frames.Length - 1);
            return frames[i];
        }

        private Sprite MoveFrame(string clipName, Fighter f)
        {
            Sprite[] frames = Clip(clipName);
            if (frames.Length == 0) return null;
            ClipInfo ci = ClipInfoFor(clipName);
            int strike = ci != null ? Mathf.Clamp(ci.strike, 0, frames.Length - 1) : frames.Length / 2;
            MoveData m = f.Move.Value;
            int idx;
            if (f.StateT <= m.Startup)
            {
                float t = m.Startup > 0 ? (float)f.StateT / m.Startup : 1f;
                idx = Mathf.Clamp(Mathf.FloorToInt(t * strike), 0, strike);
            }
            else if (f.StateT <= m.Startup + m.Active)
            {
                int hits = m.Hits <= 0 ? 1 : m.Hits;
                if (hits > 1 && m.HitInterval > 0)
                {
                    // multi-hit move (Triple Slash): cycle windup->strike per hit
                    int ph = (f.StateT - m.Startup) % m.HitInterval;
                    idx = Mathf.Clamp(strike - 2 + (ph * 2) / m.HitInterval, 0, frames.Length - 1);
                }
                else idx = strike;
            }
            else
            {
                float t = m.Recovery > 0 ? (float)(f.StateT - m.Startup - m.Active) / m.Recovery : 1f;
                int rest = frames.Length - 1 - strike;
                idx = strike + Mathf.Clamp(Mathf.FloorToInt(t * (rest + 1)), 0, rest);
            }
            return frames[Mathf.Clamp(idx, 0, frames.Length - 1)];
        }

        public void UpdateFromSim(Fighter f)
        {
            if (_info == null) return;
            transform.position = new Vector3(f.X, 540f - f.Y, 0f);
            float hgt = Mathf.Clamp(1f - (462f - f.Y) / 320f, 0.35f, 1f);
            _shadow.transform.localPosition = new Vector3(0f, -(462f - f.Y) - 3f, 0f);
            _shadow.transform.localScale = new Vector3(92f * hgt / 64f, 14f * hgt / 64f, 1f);

            Sprite frame;
            if (_victory && f.State != "ko")
            {
                _victoryT += Time.deltaTime;
                ClipInfo a3v = ClipInfoFor("Attack3");
                frame = Pick(Clip(a3v != null && a3v.frames > 0 ? "Attack3" : "Attack2"), (_victoryT * 0.5f) % 1f);
            }
            else switch (f.State)
            {
                case "walk":
                {
                    Sprite[] run = Clip("Run");
                    float speed = Mathf.Clamp(Mathf.Abs(f.Vx) / 265f, 0.4f, 1.6f);
                    frame = Pick(run, (f.WalkPhase * speed) / (Mathf.PI * 2f) % 1f);
                    break;
                }
                case "punch": frame = MoveFrame("Attack1", f); break;
                case "throw": frame = MoveFrame("Attack1", f); break;
                case "kick": frame = MoveFrame("Attack2", f); break;
                case "special":
                {
                    ClipInfo a3 = ClipInfoFor("Attack3");
                    frame = MoveFrame(a3 != null && a3.frames > 0 ? "Attack3" : "Attack2", f);
                    break;
                }
                case "block":
                {
                    Sprite[] idle = Clip("Idle");
                    frame = idle.Length > 0 ? idle[0] : null;
                    break;
                }
                case "hit": frame = Pick(Clip("TakeHit"), Mathf.Clamp01(f.StateT / 9f)); break;
                case "air": frame = Pick(Clip(f.Vy < 0f ? "Jump" : "Fall"), 0.5f); break;
                case "ko": frame = Pick(Clip("Death"), Mathf.Clamp01(f.KoT / 30f)); break;
                default: frame = Pick(Clip("Idle"), (f.StateT / 7.5f) % 1f); break;
            }
            if (frame != null) _sr.sprite = frame;
            _sr.flipX = f.Facing < 0;
            float sc = _info.scale;
            _sr.transform.localScale = new Vector3(sc, sc, 1f);
            _sr.transform.localPosition = Vector3.zero;
            _sr.color = f.Flash > 0 ? new Color(1.9f, 1.9f, 1.9f) : Tint;
            UpdateGhosts(f);
        }

        private void UpdateGhosts(Fighter f)
        {
            bool trailing = f.State == "special" || Mathf.Abs(f.Vx) > 400f;
            _ghostTimer -= Time.deltaTime;
            if (trailing && _ghostTimer <= 0f && _sr.sprite != null)
            {
                _ghostTimer = 0.045f;
                int g = _ghostHead;
                _ghostHead = (_ghostHead + 1) % Ghosts;
                SpriteRenderer sr = _ghostSr[g];
                sr.sprite = _sr.sprite;
                sr.flipX = _sr.flipX;
                sr.transform.SetParent(null, true);
                sr.transform.position = transform.position;
                sr.transform.localScale = _sr.transform.localScale;
                sr.enabled = true;
                _ghostAge[g] = 0f;
            }
            for (int g = 0; g < Ghosts; g++)
            {
                _ghostAge[g] += Time.deltaTime;
                float life = 0.22f;
                bool show = _ghostAge[g] < life;
                _ghostSr[g].enabled = show;
                if (show)
                {
                    Color c = Tint;
                    c.a = 0.35f * (1f - _ghostAge[g] / life);
                    _ghostSr[g].color = c;
                }
            }
        }

        private static Sprite MakeDisc()
        {
            const int size = 64;
            var tex = new Texture2D(size, size);
            var px = new Color[size * size];
            float c = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f));
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
