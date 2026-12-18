using System.Collections.Generic;
using NeonClash.Sim;
using UnityEngine;

namespace NeonClash.View
{
    /// Fighter rig: joint-driven body parts (SF2 method — parts on bones).
    /// Parts are muscle-profile sprites (tapered, anti-aliased) stretched between
    /// joints, with a warm sunset rim pass, per-fighter hair + weapon sprites,
    /// and afterimage trails on special/dash. Painted part textures
    /// (Resources/art/parts/) swap in via SetPartTextures without animation changes.
    /// Sim coordinates: x right, y DOWN, ground y=462, fighter origin at feet.
    /// Unity world: y up. Conversion happens in ToWorld().
    public sealed class FighterView : MonoBehaviour
    {
        private struct PartDef
        {
            public string Name, A, B;
            public float Width;
            public int Z;
            public string Profile;
        }

        private static readonly PartDef[] Defs =
        {
            new PartDef { Name = "leg_back_thigh", A = "hip", B = "knee_b", Width = 25f, Z = 1, Profile = "thigh" },
            new PartDef { Name = "leg_back_shin", A = "knee_b", B = "foot_b", Width = 19f, Z = 1, Profile = "shin" },
            new PartDef { Name = "arm_back_upper", A = "shoulder", B = "elbow_b", Width = 20f, Z = 2, Profile = "upperarm" },
            new PartDef { Name = "arm_back_fore", A = "elbow_b", B = "hand_b", Width = 17f, Z = 2, Profile = "forearm" },
            new PartDef { Name = "torso", A = "hip", B = "chest", Width = 40f, Z = 3, Profile = "torso" },
            new PartDef { Name = "leg_front_thigh", A = "hip", B = "knee_f", Width = 26f, Z = 4, Profile = "thigh" },
            new PartDef { Name = "leg_front_shin", A = "knee_f", B = "foot_f", Width = 20f, Z = 4, Profile = "shin" },
            new PartDef { Name = "arm_front_upper", A = "shoulder", B = "elbow_f", Width = 21f, Z = 5, Profile = "upperarm" },
            new PartDef { Name = "arm_front_fore", A = "elbow_f", B = "hand_f", Width = 18f, Z = 5, Profile = "forearm" },
        };

        private readonly Dictionary<string, SpriteRenderer> _parts = new Dictionary<string, SpriteRenderer>();
        private readonly Dictionary<string, SpriteRenderer> _rims = new Dictionary<string, SpriteRenderer>();
        private SpriteRenderer _head, _headRim, _hair, _weapon, _weaponB, _shadow;
        private readonly Dictionary<string, Sprite> _profileSprites = new Dictionary<string, Sprite>();
        private Sprite _disc;
        private Sprite _headSprite;
        private bool _painted;
        private readonly Dictionary<string, Sprite> _paintedHair = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite> _paintedWeapons = new Dictionary<string, Sprite>();
        private bool _hairPainted, _weaponPainted;

        // afterimage trail
        private const int Ghosts = 5;
        private readonly List<SpriteRenderer>[] _ghostParts = new List<SpriteRenderer>[Ghosts];
        private readonly Dictionary<string, Vector2>[] _ghostJoints = new Dictionary<string, Vector2>[Ghosts];
        private readonly Vector3[] _ghostPos = new Vector3[Ghosts];
        private readonly float[] _ghostFacing = new float[Ghosts];
        private readonly float[] _ghostAge = new float[Ghosts];
        private int _ghostHead;
        private float _ghostTimer;

        public string Weapon = "nunchaku";
        public string Hair = "bandana";
        private static readonly Color Silhouette = new Color(0.02f, 0.02f, 0.02f);
        private static readonly Color RimColor = new Color(0.98f, 0.55f, 0.22f, 0.5f);
        private static readonly Color FlashColor = new Color(0.11f, 0.085f, 0.065f);

        private void Awake()
        {
            _profileSprites["upperarm"] = MakeProfileSprite(new[] { 0.72f, 1.02f, 1.0f, 0.82f, 0.66f }, 0f);
            _profileSprites["forearm"] = MakeProfileSprite(new[] { 0.78f, 0.98f, 0.88f, 0.68f, 0.6f }, 0.95f);
            _profileSprites["thigh"] = MakeProfileSprite(new[] { 1.02f, 1.12f, 0.98f, 0.8f, 0.66f }, 0f);
            _profileSprites["shin"] = MakeProfileSprite(new[] { 0.7f, 0.98f, 0.92f, 0.64f, 0.5f }, 0.55f);
            _profileSprites["torso"] = MakeProfileSprite(new[] { 0.8f, 0.86f, 0.98f, 1.14f, 1.08f }, 0f);
            _disc = MakeDiscSprite(64);
            _shadow = MakePart("shadow", 0);
            _shadow.sprite = _disc;
            _shadow.color = new Color(0f, 0f, 0f, 0.38f);
            foreach (PartDef d in Defs)
            {
                SpriteRenderer rim = MakePart(d.Name + "_rim", d.Z - 1);
                rim.sprite = _profileSprites[d.Profile];
                rim.color = RimColor;
                _rims[d.Name] = rim;
                SpriteRenderer sr = MakePart(d.Name, d.Z);
                sr.sprite = _profileSprites[d.Profile];
                sr.color = Silhouette;
                _parts[d.Name] = sr;
            }
            _headRim = MakePart("head_rim", 5);
            _headRim.sprite = MakeHeadSprite();
            _headRim.color = RimColor;
            _head = MakePart("head", 6);
            _headSprite = _headRim.sprite;
            _head.sprite = _headSprite;
            _head.color = Silhouette;
            _hair = MakePart("hair", 7);
            _hair.color = Silhouette;
            _weapon = MakePart("weapon", 8);
            _weapon.color = Silhouette;
            _weaponB = MakePart("weapon_b", 2);
            _weaponB.color = Silhouette;
            _weaponB.enabled = false;
            for (int g = 0; g < Ghosts; g++)
            {
                _ghostParts[g] = new List<SpriteRenderer>();
                foreach (PartDef d in Defs)
                {
                    SpriteRenderer sr = MakePart("ghost" + g + "_" + d.Name, d.Z - 1);
                    sr.sprite = _profileSprites[d.Profile];
                    sr.color = new Color(0.1f, 0.05f, 0.04f, 0f);
                    sr.enabled = false;
                    _ghostParts[g].Add(sr);
                }
                _ghostAge[g] = 99f;
            }
        }

        private SpriteRenderer MakePart(string partName, int z)
        {
            var go = new GameObject(partName);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = z;
            return sr;
        }

        /// Muscle-profile sprite: half-width varies along length; optional round
        /// blob at the far end (fist/foot). Smooth anti-aliased edges.
        private static Sprite MakeProfileSprite(float[] profile, float endBlob)
        {
            const int w = 160, h = 64;
            var tex = new Texture2D(w, h);
            var px = new Color[w * h];
            float cy = h / 2f;
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float seg = t * (profile.Length - 1);
                int i = Mathf.Min((int)seg, profile.Length - 2);
                float half = Mathf.Lerp(profile[i], profile[i + 1], seg - i) * (h / 2f - 2f);
                for (int y = 0; y < h; y++)
                {
                    float dy = Mathf.Abs(y - cy);
                    float a = Mathf.Clamp01((half - dy) / 2.5f + 0.5f);
                    if (endBlob > 0f)
                    {
                        float bx = w - 14f;
                        float d = Mathf.Sqrt((x - bx) * (x - bx) + (y - cy) * (y - cy));
                        a = Mathf.Max(a, Mathf.Clamp01((endBlob * (h / 2f) - d) / 2.5f + 0.5f));
                    }
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 1f);
        }

        private static Sprite MakeHeadSprite()
        {
            const int s = 64;
            var tex = new Texture2D(s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 32f) / 26f;
                float dy = (y - 34f) / 28f;
                float d = dx * dx + dy * dy;
                float a = Mathf.Clamp01((1f - d) * 6f + 0.5f);
                // jaw taper: narrow the lower front
                if (y < 20 && x > 30) a *= Mathf.Clamp01((58f - x) / 10f + 0.4f);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 1f);
        }

        private static Sprite MakeDiscSprite(int size)
        {
            var tex = new Texture2D(size, size);
            var px = new Color[size * size];
            float c = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / c;
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f));
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f);
        }

        private Sprite MakeHairSprite(string style)
        {
            const int w = 96, h = 96;
            var tex = new Texture2D(w, h);
            var px = new Color[w * h];
            void Set(int x, int y) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = Color.white; }
            void Rect(int x0, int y0, int x1, int y1) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Set(x, y); }
            void Tri(int x0, int y0, int x1, int y1, int x2, int y2)
            {
                int minX = Mathf.Min(x0, Mathf.Min(x1, x2)), maxX = Mathf.Max(x0, Mathf.Max(x1, x2));
                int minY = Mathf.Min(y0, Mathf.Min(y1, y2)), maxY = Mathf.Max(y0, Mathf.Max(y1, y2));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2);
                    if (Mathf.Abs(d) < 0.001f) continue;
                    float a = ((y1 - y2) * (x - x2) + (x2 - x1) * (y - y2)) / d;
                    float b = ((y2 - y0) * (x - x2) + (x0 - x2) * (y - y2)) / d;
                    float c = 1f - a - b;
                    if (a >= 0f && b >= 0f && c >= 0f) Set(x, y);
                }
            }
            switch (style)
            {
                case "bandana":
                    Rect(14, 58, 82, 72);
                    Tri(16, 62, 2, 44, 20, 44);
                    Tri(18, 58, 6, 34, 24, 40);
                    break;
                case "cap":
                    Rect(18, 62, 78, 74);
                    Rect(70, 60, 92, 66);
                    break;
                case "mohawk":
                    Tri(40, 64, 48, 92, 56, 64);
                    Tri(34, 62, 42, 84, 48, 62);
                    Tri(48, 62, 56, 84, 62, 62);
                    break;
                case "spiky":
                    for (int i = 0; i < 5; i++) Tri(22 + i * 12, 62, 28 + i * 12, 88 - (i % 2) * 8, 36 + i * 12, 62);
                    break;
                case "long":
                    Rect(16, 20, 34, 74);
                    Rect(14, 60, 80, 74);
                    break;
                case "mane":
                    for (int y = 14; y < 84; y++) for (int x = 10; x < 88; x++)
                    {
                        float dx = (x - 49f) / 38f, dy = (y - 49f) / 38f;
                        float d = dx * dx + dy * dy;
                        if (d < 1f && d > 0.42f) Set(x, y);
                    }
                    break;
                case "beard":
                    Rect(52, 14, 80, 40);
                    Tri(52, 16, 66, 2, 80, 16);
                    break;
                case "mask":
                    Rect(40, 34, 84, 52);
                    break;
                case "slick":
                    Rect(16, 64, 82, 76);
                    break;
                default:
                    Rect(16, 62, 82, 74);
                    break;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
        }

        private Sprite MakeWeaponSprite(string weapon)
        {
            const int w = 192, h = 48;
            var tex = new Texture2D(w, h);
            var px = new Color[w * h];
            void Set(int x, int y) { if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = Color.white; }
            void Rect(int x0, int y0, int x1, int y1) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Set(x, y); }
            void Tri(int x0, int y0, int x1, int y1, int x2, int y2)
            {
                int minX = Mathf.Min(x0, Mathf.Min(x1, x2)), maxX = Mathf.Max(x0, Mathf.Max(x1, x2));
                int minY = Mathf.Min(y0, Mathf.Min(y1, y2)), maxY = Mathf.Max(y0, Mathf.Max(y1, y2));
                for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2);
                    if (Mathf.Abs(d) < 0.001f) continue;
                    float a = ((y1 - y2) * (x - x2) + (x2 - x1) * (y - y2)) / d;
                    float b = ((y2 - y0) * (x - x2) + (x0 - x2) * (y - y2)) / d;
                    float c = 1f - a - b;
                    if (a >= 0f && b >= 0f && c >= 0f) Set(x, y);
                }
            }
            int cy = h / 2;
            switch (weapon)
            {
                case "katana":
                    Rect(0, cy - 3, 30, cy + 3);
                    Rect(30, cy - 8, 36, cy + 8);
                    Rect(36, cy - 2, 170, cy + 3);
                    Tri(170, cy - 2, 190, cy + 1, 170, cy + 3);
                    break;
                case "blade":
                    Rect(0, cy - 3, 22, cy + 3);
                    Rect(22, cy - 6, 27, cy + 6);
                    Rect(27, cy - 3, 110, cy + 3);
                    Tri(110, cy - 3, 132, cy, 110, cy + 3);
                    break;
                case "dagger":
                    Rect(0, cy - 3, 18, cy + 3);
                    Rect(18, cy - 5, 22, cy + 5);
                    Rect(22, cy - 2, 66, cy + 2);
                    Tri(66, cy - 2, 82, cy, 66, cy + 2);
                    break;
                case "staff":
                    Rect(0, cy - 2, 188, cy + 2);
                    Rect(0, cy - 4, 8, cy + 4);
                    Rect(180, cy - 4, 188, cy + 4);
                    break;
                case "stick":
                case "club":
                case "twin_sticks":
                    Rect(0, cy - 3, 120, cy + 3);
                    Rect(100, cy - 5, 124, cy + 5);
                    break;
                case "nunchaku":
                    Rect(0, cy - 3, 52, cy + 3);
                    for (int i = 0; i < 4; i++) Rect(54 + i * 7, cy - 1, 58 + i * 7, cy + 1);
                    Tri(82, cy - 3, 128, cy + 14, 134, cy + 8);
                    Tri(82, cy + 3, 128, cy + 14, 90, cy - 2);
                    break;
                default:
                    Rect(0, cy - 2, 80, cy + 2);
                    break;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 1f);
        }

        /// Painted part textures: authored pointing +X, pivot at left-center.
        public void SetPartTextures(Dictionary<string, Texture2D> textures)
        {
            _painted = true;
            foreach (PartDef d in Defs)
            {
                if (!textures.TryGetValue(d.Name, out Texture2D tex)) continue;
                _parts[d.Name].sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 0.5f), 1f);
                _parts[d.Name].color = Color.white;
                _rims[d.Name].enabled = false;
            }
            if (textures.TryGetValue("head", out Texture2D headTex))
            {
                _head.sprite = Sprite.Create(headTex, new Rect(0, 0, headTex.width, headTex.height), new Vector2(0.5f, 0.5f), 1f);
                _head.color = Color.white;
                _headRim.enabled = false;
            }
        }

        /// Back to the placeholder profile sprites (fighter with no painted art).
        public void ClearPartTextures()
        {
            _painted = false;
            foreach (PartDef d in Defs)
            {
                _parts[d.Name].sprite = _profileSprites[d.Profile];
                _rims[d.Name].enabled = true;
            }
            _head.sprite = _headSprite;
            _headRim.enabled = true;
        }

        /// Painted hair (pivot center, square canvas) and weapon (pivot
        /// left-center, pointing +X) sprites, keyed by style/kind name.
        public void SetAccessoryTextures(Dictionary<string, Texture2D> hair, Dictionary<string, Texture2D> weapons)
        {
            _paintedHair.Clear();
            foreach (KeyValuePair<string, Texture2D> kv in hair)
                _paintedHair[kv.Key] = Sprite.Create(kv.Value, new Rect(0, 0, kv.Value.width, kv.Value.height), new Vector2(0.5f, 0.5f), 1f);
            _paintedWeapons.Clear();
            foreach (KeyValuePair<string, Texture2D> kv in weapons)
                _paintedWeapons[kv.Key] = Sprite.Create(kv.Value, new Rect(0, 0, kv.Value.width, kv.Value.height), new Vector2(0f, 0.5f), 1f);
            _hairStyle = null;
            _weaponKind = null;
        }

        private static Vector2 ToWorld(Vector2 simLocal)
        {
            return new Vector2(simLocal.x, -simLocal.y);
        }

        private void PlacePart(SpriteRenderer sr, Vector2 aSim, Vector2 bSim, float width, Color col)
        {
            Vector2 a = ToWorld(aSim);
            Vector2 b = ToWorld(bSim);
            Vector2 d = b - a;
            float len = d.magnitude;
            sr.transform.localPosition = new Vector3(a.x, a.y, 0f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            float spriteW = sr.sprite != null ? sr.sprite.rect.width : 64f;
            float spriteH = sr.sprite != null ? sr.sprite.rect.height : 64f;
            sr.transform.localScale = new Vector3(len / spriteW, width / spriteH, 1f);
            sr.color = col;
        }

        public void UpdateFromSim(Fighter f)
        {
            transform.position = new Vector3(f.X, 540f - f.Y, 0f);
            transform.localScale = new Vector3(f.Facing, 1f, 1f);
            Dictionary<string, Vector2> j = ComputeJoints(f);
            float hgt = Mathf.Clamp(1f - (462f - f.Y) / 320f, 0.35f, 1f);
            _shadow.transform.localPosition = new Vector3(0f, -(462f - f.Y) - 4f, 0f);
            _shadow.transform.localScale = new Vector3(96f * hgt / 64f, 15f * hgt / 64f, 1f);
            Color col = f.Flash > 0 ? FlashColor : Silhouette;
            foreach (PartDef d in Defs)
            {
                SpriteRenderer sr = _parts[d.Name];
                PlacePart(sr, j[d.A], j[d.B], d.Width, _painted ? (f.Flash > 0 ? new Color(1.6f, 1.4f, 1.2f) : Color.white) : col);
                if (!_painted)
                {
                    SpriteRenderer rim = _rims[d.Name];
                    PlacePart(rim, j[d.A], j[d.B], d.Width * 1.05f, RimColor);
                    Vector3 p = rim.transform.localPosition;
                    rim.transform.localPosition = new Vector3(p.x + 1.2f, p.y + 1.2f, 0f);
                }
            }
            Vector2 head = ToWorld(j["head"]);
            _head.transform.localPosition = new Vector3(head.x, head.y, 0f);
            float headW = _head.sprite != null ? _head.sprite.rect.width : 64f;
            float headH = _head.sprite != null ? _head.sprite.rect.height : 64f;
            _head.transform.localScale = new Vector3(33f / headW, 35f / headH, 1f);
            if (!_painted)
            {
                _head.color = col;
                _headRim.transform.localPosition = new Vector3(head.x + 1.2f, head.y + 1.2f, 0f);
                _headRim.transform.localScale = new Vector3(33f / 64f, 35f / 64f, 1f);
                _headRim.color = RimColor;
            }
            PlaceHair(j["head"], col);
            PlaceWeapon(j, f, col);
            UpdateGhosts(f, j);
        }

        private void UpdateGhosts(Fighter f, Dictionary<string, Vector2> j)
        {
            bool trailing = f.State == "special" || Mathf.Abs(f.Vx) > 400f;
            _ghostTimer -= Time.deltaTime;
            if (trailing && _ghostTimer <= 0f)
            {
                _ghostTimer = 0.045f;
                int g = _ghostHead;
                _ghostHead = (_ghostHead + 1) % Ghosts;
                _ghostJoints[g] = new Dictionary<string, Vector2>(j);
                _ghostPos[g] = transform.position;
                _ghostFacing[g] = f.Facing;
                _ghostAge[g] = 0f;
            }
            for (int g = 0; g < Ghosts; g++)
            {
                _ghostAge[g] += Time.deltaTime;
                float life = 0.22f;
                bool show = _ghostAge[g] < life && _ghostJoints[g] != null;
                float alpha = show ? 0.32f * (1f - _ghostAge[g] / life) : 0f;
                for (int i = 0; i < Defs.Length; i++)
                {
                    SpriteRenderer sr = _ghostParts[g][i];
                    sr.enabled = show;
                    if (!show) continue;
                    sr.sprite = _parts[Defs[i].Name].sprite;
                    sr.transform.SetParent(null, true);
                    Vector2 a = _ghostJoints[g][Defs[i].A];
                    Vector2 b = _ghostJoints[g][Defs[i].B];
                    Vector2 aw = new Vector2(_ghostPos[g].x + a.x * _ghostFacing[g], _ghostPos[g].y - a.y);
                    Vector2 bw = new Vector2(_ghostPos[g].x + b.x * _ghostFacing[g], _ghostPos[g].y - b.y);
                    Vector2 d = bw - aw;
                    sr.transform.position = new Vector3(aw.x, aw.y, 0f);
                    sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    float gw = sr.sprite != null ? sr.sprite.rect.width : 160f;
                    float gh = sr.sprite != null ? sr.sprite.rect.height : 64f;
                    sr.transform.localScale = new Vector3(d.magnitude / gw, Defs[i].Width / gh, 1f);
                    sr.color = new Color(0.55f, 0.22f, 0.08f, alpha);
                }
            }
        }

        private string _hairStyle;
        private void PlaceHair(Vector2 headSim, Color col)
        {
            if (_hairStyle != Hair)
            {
                _hairStyle = Hair;
                _hairPainted = _paintedHair.TryGetValue(Hair, out Sprite paintedHair);
                _hair.sprite = _hairPainted ? paintedHair : MakeHairSprite(Hair);
            }
            Vector2 p = ToWorld(headSim);
            _hair.transform.localPosition = new Vector3(p.x, p.y, 0f);
            _hair.transform.localRotation = Quaternion.identity;
            float hw = _hair.sprite != null ? _hair.sprite.rect.width : 96f;
            float hh = _hair.sprite != null ? _hair.sprite.rect.height : 96f;
            _hair.transform.localScale = new Vector3(40f / hw, 40f / hh, 1f);
            _hair.color = (_painted || _hairPainted) ? Color.white : col;
            _hair.enabled = true;
        }

        private string _weaponKind;
        private void PlaceWeapon(Dictionary<string, Vector2> j, Fighter f, Color col)
        {
            if (_weaponKind != Weapon)
            {
                _weaponKind = Weapon;
                _weaponPainted = _paintedWeapons.TryGetValue(Weapon, out Sprite paintedWeapon);
                _weapon.sprite = _weaponPainted ? paintedWeapon : MakeWeaponSprite(Weapon);
                _weaponB.sprite = _weapon.sprite;
            }
            float swing = 0f;
            if (f.State == "punch") swing = Mathf.Sin(Mathf.Clamp(f.StateT / 10f, 0f, 1f) * Mathf.PI) * 1.5f;
            if (f.State == "special") swing = Mathf.Sin(Mathf.Clamp(f.StateT / 14f, 0f, 1f) * Mathf.PI) * 1.2f;
            float angle;
            float len;
            float w = 11f;
            switch (Weapon)
            {
                case "nunchaku": angle = 0.8f + swing; len = 34f; break;
                case "stick": case "club": angle = -0.55f + swing; len = 44f; w = 13f; break;
                case "twin_sticks": angle = -0.55f + swing; len = 40f; break;
                case "staff": angle = 0.25f + swing * 0.7f; len = 62f; break;
                case "blade": angle = -0.25f + swing; len = 38f; break;
                case "dagger": angle = -0.2f + swing; len = 26f; break;
                case "katana": angle = -0.4f + swing; len = 58f; break;
                default: _weapon.enabled = false; _weaponB.enabled = false; return;
            }
            _weapon.enabled = true;
            Vector2 hand = j["hand_f"];
            Vector2 tip = hand + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * len;
            PlacePart(_weapon, hand, tip, w, (_painted || _weaponPainted) ? Color.white : col);
            if (Weapon == "twin_sticks")
            {
                _weaponB.enabled = true;
                Vector2 handB = j["hand_b"];
                Vector2 tipB = handB + new Vector2(Mathf.Cos(angle + 0.3f), Mathf.Sin(angle + 0.3f)) * len;
                PlacePart(_weaponB, handB, tipB, w, (_painted || _weaponPainted) ? Color.white : col);
            }
            else _weaponB.enabled = false;
        }

        private struct Pose
        {
            public float HipY, Lean, ShF, ElF, ShB, ElB, HipF, KneeF, HipB, KneeB, HeadDx, ChestDx;
        }

        private static Pose GetPose(string name)
        {
            switch (name)
            {
                case "punch_wind": return new Pose { HipY = -88f, Lean = -0.08f, ShF = 1.35f, ElF = -2.5f, ShB = 0.85f, ElB = -2.05f, HipF = 1.1f, KneeF = 0.4f, HipB = 1.8f, KneeB = 0.35f, HeadDx = 0f, ChestDx = -3f };
                case "punch_hit": return new Pose { HipY = -88f, Lean = 0.34f, ShF = -0.06f, ElF = -0.04f, ShB = 1.25f, ElB = -2.2f, HipF = 1.0f, KneeF = 0.32f, HipB = 1.92f, KneeB = 0.4f, HeadDx = 7f, ChestDx = 5f };
                case "kick_wind": return new Pose { HipY = -88f, Lean = -0.1f, ShF = 0.75f, ElF = -1.95f, ShB = 0.65f, ElB = -1.85f, HipF = 2.0f, KneeF = 1.65f, HipB = 1.62f, KneeB = 0.28f, HeadDx = 0f, ChestDx = -2f };
                case "kick_hit": return new Pose { HipY = -86f, Lean = -0.24f, ShF = 1.35f, ElF = -1.5f, ShB = 0.4f, ElB = -1.4f, HipF = -0.28f, KneeF = -0.04f, HipB = 1.58f, KneeB = 0.22f, HeadDx = 1f, ChestDx = -4f };
                case "block": return new Pose { HipY = -88f, Lean = 0.08f, ShF = 0.3f, ElF = -1.5f, ShB = 0.5f, ElB = -1.6f, HipF = 1.1f, KneeF = 0.45f, HipB = 1.8f, KneeB = 0.4f, HeadDx = 2f, ChestDx = 1f };
                case "hit": return new Pose { HipY = -88f, Lean = -0.36f, ShF = 1.4f, ElF = -0.65f, ShB = 1.6f, ElB = -0.55f, HipF = 1.18f, KneeF = 0.45f, HipB = 1.72f, KneeB = 0.35f, HeadDx = -7f, ChestDx = -5f };
                case "air": return new Pose { HipY = -90f, Lean = 0.14f, ShF = 0.15f, ElF = -0.85f, ShB = 2.0f, ElB = -0.75f, HipF = 0.85f, KneeF = 1.2f, HipB = 1.55f, KneeB = 1.3f, HeadDx = 3f, ChestDx = 2f };
                case "special": return new Pose { HipY = -88f, Lean = 0.48f, ShF = 0.02f, ElF = -0.08f, ShB = 2.5f, ElB = -0.35f, HipF = 0.95f, KneeF = 0.32f, HipB = 1.95f, KneeB = 0.45f, HeadDx = 8f, ChestDx = 6f };
                case "ko": return new Pose { HipY = -15f, Lean = 1.5f, ShF = 1.45f, ElF = -0.25f, ShB = 1.85f, ElB = -0.25f, HipF = 1.52f, KneeF = 0.12f, HipB = 1.62f, KneeB = 0.18f, HeadDx = 0f, ChestDx = 0f };
                default: return new Pose { HipY = -90f, Lean = 0.12f, ShF = 0.5f, ElF = -1.95f, ShB = 0.9f, ElB = -2.1f, HipF = 1.12f, KneeF = 0.38f, HipB = 1.78f, KneeB = 0.34f, HeadDx = 3f, ChestDx = 1f };
            }
        }

        private static Pose LerpPose(Pose a, Pose b, float t)
        {
            return new Pose
            {
                HipY = Mathf.Lerp(a.HipY, b.HipY, t),
                Lean = Mathf.Lerp(a.Lean, b.Lean, t),
                ShF = Mathf.Lerp(a.ShF, b.ShF, t),
                ElF = Mathf.Lerp(a.ElF, b.ElF, t),
                ShB = Mathf.Lerp(a.ShB, b.ShB, t),
                ElB = Mathf.Lerp(a.ElB, b.ElB, t),
                HipF = Mathf.Lerp(a.HipF, b.HipF, t),
                KneeF = Mathf.Lerp(a.KneeF, b.KneeF, t),
                HipB = Mathf.Lerp(a.HipB, b.HipB, t),
                KneeB = Mathf.Lerp(a.KneeB, b.KneeB, t),
                HeadDx = Mathf.Lerp(a.HeadDx, b.HeadDx, t),
                ChestDx = Mathf.Lerp(a.ChestDx, b.ChestDx, t),
            };
        }

        private static float Ss(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static Pose CurrentPose(Fighter f)
        {
            Pose idle = GetPose("idle");
            switch (f.State)
            {
                case "idle":
                    idle.HipY += Mathf.Sin(f.StateT * 0.11f) * 2.4f;
                    idle.ShF += Mathf.Sin(f.StateT * 0.11f + 0.6f) * 0.06f;
                    idle.ShB += Mathf.Sin(f.StateT * 0.11f) * 0.06f;
                    return idle;
                case "walk":
                {
                    Pose p = idle;
                    float s = Mathf.Sin(f.WalkPhase);
                    p.HipF = 1.45f + s * 0.58f;
                    p.HipB = 1.45f - s * 0.58f;
                    p.KneeF = 0.38f + Mathf.Max(0f, -s) * 0.75f;
                    p.KneeB = 0.38f + Mathf.Max(0f, s) * 0.75f;
                    p.ShF = 0.7f + s * 0.32f;
                    p.ShB = 0.7f - s * 0.32f;
                    p.HipY = -88f + Mathf.Abs(Mathf.Cos(f.WalkPhase)) * 2.2f;
                    return p;
                }
                case "punch":
                {
                    MoveData m = f.Move.Value;
                    if (f.StateT <= m.Startup) return LerpPose(idle, GetPose("punch_wind"), Ss((float)f.StateT / m.Startup));
                    if (f.StateT <= m.Startup + m.Active) return LerpPose(GetPose("punch_wind"), GetPose("punch_hit"), Ss((f.StateT - m.Startup) / 2f));
                    return LerpPose(GetPose("punch_hit"), idle, Ss((float)(f.StateT - m.Startup - m.Active) / m.Recovery));
                }
                case "kick":
                {
                    MoveData m = f.Move.Value;
                    if (f.StateT <= m.Startup) return LerpPose(idle, GetPose("kick_wind"), Ss((float)f.StateT / m.Startup));
                    if (f.StateT <= m.Startup + m.Active) return LerpPose(GetPose("kick_wind"), GetPose("kick_hit"), Ss((f.StateT - m.Startup) / 2f));
                    return LerpPose(GetPose("kick_hit"), idle, Ss((float)(f.StateT - m.Startup - m.Active) / m.Recovery));
                }
                case "special":
                {
                    MoveData m = f.Move.Value;
                    if (f.StateT <= m.Startup) return LerpPose(idle, GetPose("special"), Ss((float)f.StateT / m.Startup));
                    return LerpPose(GetPose("special"), idle, Ss((float)(f.StateT - m.Startup) / (m.Active + m.Recovery)));
                }
                case "block": return GetPose("block");
                case "hit":
                    return LerpPose(GetPose("hit"), idle, Ss(Mathf.Clamp01(f.StateT / 6f)) * 0.6f);
                case "air": return GetPose("air");
                case "ko":
                    return LerpPose(GetPose("hit"), GetPose("ko"), Ss(Mathf.Clamp01(f.KoT / 26f)));
                default: return idle;
            }
        }

        private static Vector2 Seg(Vector2 from, float angle, float length)
        {
            return from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
        }

        private static Dictionary<string, Vector2> ComputeJoints(Fighter f)
        {
            Pose p = CurrentPose(f);
            var hip = new Vector2(0f, p.HipY);
            var up = new Vector2(Mathf.Sin(p.Lean), -Mathf.Cos(p.Lean));
            Vector2 chest = hip + up * 42f + new Vector2(p.ChestDx, 0f);
            Vector2 head = chest + up * 14f + new Vector2(p.HeadDx * 0.7f, -2f);
            Vector2 shoulder = chest + up * 6f;
            Vector2 elbowF = Seg(shoulder, p.ShF, 30f);
            Vector2 handF = Seg(elbowF, p.ShF + p.ElF, 27f);
            Vector2 elbowB = Seg(shoulder, p.ShB, 30f);
            Vector2 handB = Seg(elbowB, p.ShB + p.ElB, 27f);
            Vector2 kneeF = Seg(hip, p.HipF, 44f);
            Vector2 footF = Seg(kneeF, p.HipF - p.KneeF, 44f);
            Vector2 kneeB = Seg(hip, p.HipB, 44f);
            Vector2 footB = Seg(kneeB, p.HipB - p.KneeB, 44f);
            if (f.OnGround && f.State != "ko")
            {
                float lowest = Mathf.Max(footF.y, footB.y);
                if (lowest > 0f)
                {
                    float dy = -lowest;
                    hip.y += dy; chest.y += dy; head.y += dy; shoulder.y += dy;
                    elbowF.y += dy; handF.y += dy; elbowB.y += dy; handB.y += dy;
                    kneeF.y += dy; footF.y += dy; kneeB.y += dy; footB.y += dy;
                }
            }
            return new Dictionary<string, Vector2>
            {
                { "hip", hip }, { "chest", chest }, { "head", head }, { "shoulder", shoulder },
                { "elbow_f", elbowF }, { "hand_f", handF }, { "elbow_b", elbowB }, { "hand_b", handB },
                { "knee_f", kneeF }, { "foot_f", footF }, { "knee_b", kneeB }, { "foot_b", footB },
            };
        }
    }
}
