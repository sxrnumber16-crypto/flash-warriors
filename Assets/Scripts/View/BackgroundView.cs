using UnityEngine;

namespace NeonClash.View
{
    /// Layered sunset Dhaka rooftop, painted procedurally layer by layer:
    /// gradient sky + sun, hazy far skyline with crane, mid skyline with mosque
    /// dome/minaret, water tanks and clothesline, dark near rooftops, ground
    /// with grass. Parallax follows the camera. Painted layer textures
    /// (Resources/art/backgrounds/) replace these via SetLayerTextures.
    /// World space: 960x540 pixels, origin bottom-left.
    public sealed class BackgroundView : MonoBehaviour
    {
        private SpriteRenderer _sky, _far, _mid, _near, _ground, _front;
        private SpriteRenderer _sun, _sunHalo;
        private readonly SpriteRenderer[] _clouds = new SpriteRenderer[4];
        private readonly SpriteRenderer[] _birds = new SpriteRenderer[3];
        private readonly SpriteRenderer[] _leaves = new SpriteRenderer[10];
        private readonly float[] _cloudX = new float[4];
        private readonly float[] _birdX = new float[3];
        private readonly Vector2[] _leafPos = new Vector2[10];
        private readonly float[] _leafSeed = new float[10];
        private float _t;
        private bool _painted;
        private float _parallax;

        private const float BaseX = -80f;
        private const float LayerW = 1120f;
        private float _baseX = BaseX;

        /// Scales the painted pack layers to cover wide screens (21:9 phones
        /// showed black bars with the fixed 1120px layers). The pack ground
        /// line sits 20% up from the layer bottom; anchoring that line at
        /// y=78 keeps fighter feet planted at every aspect.
        public void LayoutForAspect(float aspect)
        {
            if (!_painted) return;
            float visW = 540f * aspect;
            float needW = visW + 220f; // camera pan (+-60) + parallax margin
            float s = Mathf.Max(1f, needW / LayerW);
            float w = LayerW * s;
            float h = 540f * s;
            _baseX = 480f - w / 2f;
            float topY = 78f + 0.8f * h;
            Place(_sky, _baseX, topY, w, h);
            Place(_far, _baseX, topY, w, h);
            Place(_mid, _baseX, topY, w, h);
            Place(_near, _baseX, topY, w, h);
            if (_front != null)
            {
                _front.transform.localScale = new Vector3(w / _front.sprite.rect.width, h / _front.sprite.rect.height, 1f);
                _front.transform.localPosition = new Vector3(_baseX, 78f - 0.2f * h, 0f);
            }
            ApplyParallax();
        }

        private void Awake()
        {
            _sky = Layer("sky", -10);
            _sky.sprite = MakeSkySprite();
            Place(_sky, BaseX, 540f, LayerW, 540f);
            _sunHalo = Layer("sun_halo", -9);
            _sunHalo.sprite = MakeGlowSprite(new Color(1f, 0.72f, 0.38f));
            Place(_sunHalo, 640f, 335f, 360f, 360f);
            _sun = Layer("sun", -9);
            _sun.sprite = MakeGlowSprite(new Color(1f, 0.88f, 0.58f));
            Place(_sun, 640f, 335f, 165f, 165f);
            for (int i = 0; i < _clouds.Length; i++)
            {
                _clouds[i] = Layer("cloud" + i, -8);
                _clouds[i].sprite = MakeCloudSprite(new Color(1f, 0.78f, 0.6f, 0.5f), i * 7 + 3);
                _cloudX[i] = 60f + i * 260f;
                Place(_clouds[i], _cloudX[i], 445f + (i % 2) * 38f, 210f, 40f);
            }
            _far = Layer("far", -7);
            _far.sprite = MakeFarSprite();
            Place(_far, BaseX, 262f, LayerW, 262f);
            _mid = Layer("mid", -6);
            _mid.sprite = MakeMidSprite();
            Place(_mid, BaseX, 205f, LayerW, 205f);
            for (int i = 0; i < _birds.Length; i++)
            {
                _birds[i] = Layer("bird" + i, -5);
                _birds[i].sprite = MakeBirdSprite(new Color(0.14f, 0.07f, 0.1f));
                _birdX[i] = 150f + i * 300f;
                Place(_birds[i], _birdX[i], 472f - i * 18f, 22f, 7f);
            }
            _near = Layer("near", -4);
            _near.sprite = MakeNearSprite();
            Place(_near, BaseX, 78f, LayerW, 84f);
            _ground = Layer("ground", -3);
            _ground.sprite = MakeGroundSprite();
            Place(_ground, BaseX, 0f, LayerW, 80f);
            Texture2D skyTex = Resources.Load<Texture2D>("art/backgrounds/sky");
            Texture2D farTex = Resources.Load<Texture2D>("art/backgrounds/far");
            Texture2D midTex = Resources.Load<Texture2D>("art/backgrounds/mid");
            Texture2D nearTex = Resources.Load<Texture2D>("art/backgrounds/near");
            if (skyTex != null && farTex != null && midTex != null)
            {
                SetLayerTextures(skyTex, farTex, midTex, nearTex);
                _ground.enabled = false;
                // pack ground line sits ~108px up; shift layers so it meets fighter feet (78)
                foreach (SpriteRenderer r in new[] { _sky, _far, _mid, _near })
                {
                    Vector3 lp = r.transform.localPosition;
                    r.transform.localPosition = new Vector3(lp.x, lp.y - 30f, lp.z);
                }
                Texture2D frontTex = Resources.Load<Texture2D>("art/backgrounds/front");
                if (frontTex != null)
                {
                    _front = Layer("front", 8);
                    _front.sprite = Sprite.Create(frontTex, new Rect(0, 0, frontTex.width, frontTex.height), Vector2.zero, 1f);
                    _front.transform.localScale = new Vector3(LayerW / frontTex.width, 540f / frontTex.height, 1f);
                    _front.transform.localPosition = new Vector3(BaseX, -30f, 0f);
                }
            }
            for (int i = 0; i < _leaves.Length; i++)
            {
                _leaves[i] = Layer("leaf" + i, -2);
                _leaves[i].sprite = MakeLeafSprite(new Color(0.2f, 0.09f, 0.08f, 0.8f));
                _leafSeed[i] = i * 1.37f;
                _leafPos[i] = new Vector2((i * 97f) % 960f, 120f + (i * 53f) % 380f);
                Place(_leaves[i], _leafPos[i].x, _leafPos[i].y, 7f, 5f);
            }
        }

        private SpriteRenderer Layer(string layerName, int z)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = z;
            return sr;
        }

        private static void Place(SpriteRenderer sr, float x, float topY, float w, float h)
        {
            sr.transform.localPosition = new Vector3(x, topY, 0f);
            float sw = sr.sprite.rect.width;
            float sh = sr.sprite.rect.height;
            sr.transform.localScale = new Vector3(w / sw, h / sh, 1f);
            sr.color = Color.white;
        }

        public void SetParallax(float camOffset)
        {
            _parallax = camOffset;
            ApplyParallax();
        }

        private void ApplyParallax()
        {
            SetX(_far, _baseX - _parallax * 0.1f);
            SetX(_mid, _baseX - _parallax * 0.2f);
            SetX(_near, _baseX - _parallax * 0.32f);
            SetX(_ground, _baseX - _parallax * 0.32f);
            if (_painted) return;
            SetX(_sun, 640f - _parallax * 0.05f);
            SetX(_sunHalo, 640f - _parallax * 0.05f);
        }

        private static void SetX(SpriteRenderer sr, float x)
        {
            Vector3 p = sr.transform.localPosition;
            sr.transform.localPosition = new Vector3(x, p.y, 0f);
        }

        /// Painted layers are full-frame 1120x540 (authored 2240x1080),
        /// transparent where the layer has nothing; ground is 1120x80.
        /// Any layer may be null to keep its placeholder.
        public void SetLayerTextures(Texture2D sky, Texture2D far, Texture2D mid, Texture2D near, Texture2D ground = null)
        {
            _painted = true;
            SetTex(_sky, sky);
            SetTex(_far, far);
            SetTex(_mid, mid);
            SetTex(_near, near);
            if (ground != null)
            {
                _ground.sprite = Sprite.Create(ground, new Rect(0, 0, ground.width, ground.height), new Vector2(0f, 0f), 1f);
                Place(_ground, BaseX, 0f, LayerW, 80f);
            }
            if (_sun != null) _sun.enabled = false;
            if (_sunHalo != null) _sunHalo.enabled = false;
            if (_clouds != null) foreach (SpriteRenderer c in _clouds) c.enabled = false;
            ApplyParallax();
        }

        private static void SetTex(SpriteRenderer sr, Texture2D tex)
        {
            if (tex == null) return;
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0f, 1f), 1f);
            Place(sr, BaseX, 540f, LayerW, 540f);
        }

        private void Update()
        {
            _t += Time.deltaTime;
            for (int i = 0; i < _clouds.Length; i++)
            {
                _cloudX[i] += Time.deltaTime * (6f + i * 2f);
                if (_cloudX[i] > 1020f) _cloudX[i] = -220f;
                Vector3 p = _clouds[i].transform.localPosition;
                _clouds[i].transform.localPosition = new Vector3(_cloudX[i], p.y, 0f);
            }
            for (int i = 0; i < _birds.Length; i++)
            {
                _birdX[i] += Time.deltaTime * (24f + i * 6f);
                if (_birdX[i] > 1010f) _birdX[i] = -40f;
                Vector3 p = _birds[i].transform.localPosition;
                _birds[i].transform.localPosition = new Vector3(_birdX[i], 472f - i * 18f + Mathf.Sin(_t * 2f + i) * 5f, 0f);
                float flap = 0.55f + Mathf.Abs(Mathf.Sin(_t * 7f + i * 1.3f)) * 0.6f;
                _birds[i].transform.localScale = new Vector3(22f / 24f, 7f * flap / 10f, 1f);
            }
            for (int i = 0; i < _leaves.Length; i++)
            {
                _leafPos[i].y -= Time.deltaTime * (14f + (i % 3) * 5f);
                _leafPos[i].x += Mathf.Sin(_t * 1.6f + _leafSeed[i]) * Time.deltaTime * 22f;
                if (_leafPos[i].y < 70f) _leafPos[i] = new Vector2((_leafSeed[i] * 173f + _t * 31f) % 960f, 520f);
                _leaves[i].transform.localPosition = new Vector3(_leafPos[i].x, _leafPos[i].y, 0f);
                _leaves[i].transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_t * 2.2f + _leafSeed[i]) * 40f);
            }
        }

        // ---------- tiny painter ----------
        private sealed class Painter
        {
            public readonly int W, H;
            public readonly Color[] Px;
            public Painter(int w, int h) { W = w; H = h; Px = new Color[w * h]; }
            public void Set(int x, int y, Color c) { if (x >= 0 && x < W && y >= 0 && y < H) Px[y * W + x] = c; }
            public void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) Set(x, y, c); }
            public void Circle(int cx, int cy, int r, Color c)
            {
                for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) Set(x, y, c);
            }
            public void Ellipse(int cx, int cy, int rx, int ry, Color c)
            {
                for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                    if (dx * dx + dy * dy <= 1f) Set(x, y, c);
                }
            }
            public void Tri(int x0, int y0, int x1, int y1, int x2, int y2, Color c)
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
                    float cc = 1f - a - b;
                    if (a >= 0f && b >= 0f && cc >= 0f) Set(x, y, c);
                }
            }
            public void Line(int x0, int y0, int x1, int y1, int thick, Color c)
            {
                int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)) * 2 + 1;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                    int y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                    Circle(x, y, thick, c);
                }
            }
            public Sprite ToSprite(float pivotX, float pivotY)
            {
                var tex = new Texture2D(W, H);
                tex.SetPixels(Px);
                tex.Apply();
                return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(pivotX, pivotY), 1f);
            }
        }

        private static Sprite MakeSkySprite()
        {
            var p = new Painter(1120, 540);
            Color[] stops =
            {
                new Color(1f, 0.93f, 0.78f), new Color(1f, 0.76f, 0.5f),
                new Color(0.97f, 0.55f, 0.42f), new Color(0.82f, 0.38f, 0.44f),
                new Color(0.5f, 0.24f, 0.38f),
            };
            for (int y = 0; y < p.H; y++)
            {
                float t = 1f - y / (float)(p.H - 1);
                float seg = t * (stops.Length - 1);
                int i = Mathf.Min((int)seg, stops.Length - 2);
                Color c = Color.Lerp(stops[i], stops[i + 1], seg - i);
                for (int x = 0; x < p.W; x++) p.Set(x, y, c);
            }
            // soft horizontal cloud bands
            var rng = new System.Random(41);
            for (int b = 0; b < 7; b++)
            {
                int cy = 300 + b * 34 + rng.Next(-8, 8);
                int cx = rng.Next(80, 1040);
                int rx = rng.Next(120, 300);
                Color cc = new Color(1f, 0.8f, 0.62f, 0.16f);
                for (int y = cy - 12; y < cy + 12; y++)
                for (int x = cx - rx; x < cx + rx; x++)
                {
                    if (x < 0 || x >= p.W || y < 0 || y >= p.H) continue;
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / 12f;
                    float a = Mathf.Clamp01(1f - (dx * dx + dy * dy)) * cc.a;
                    Color cur = p.Px[y * p.W + x];
                    p.Set(x, y, Color.Lerp(cur, new Color(cc.r, cc.g, cc.b), a));
                }
            }
            return p.ToSprite(0f, 1f);
        }

        private static Sprite MakeGlowSprite(Color col)
        {
            const int s = 128;
            var p = new Painter(s, s);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 64f) / 64f, dy = (y - 64f) / 64f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d < 0.42f ? 1f : Mathf.Clamp01((1f - d) / 0.58f);
                a = a * a * (3f - 2f * a);
                p.Set(x, y, new Color(col.r, col.g, col.b, a));
            }
            return p.ToSprite(0.5f, 0.5f);
        }

        private static Sprite MakeCloudSprite(Color col, int seed)
        {
            var p = new Painter(220, 44);
            var rng = new System.Random(seed);
            for (int i = 0; i < 6; i++)
            {
                int cx = 30 + i * 32 + rng.Next(-6, 6);
                int cy = 22 + rng.Next(-5, 5);
                int rx = rng.Next(24, 44), ry = rng.Next(8, 13);
                for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    float dx = (x - cx) / (float)rx, dy = (y - cy) / (float)ry;
                    float d = dx * dx + dy * dy;
                    if (d < 1f)
                    {
                        Color cur = p.Px[Mathf.Clamp(y, 0, 43) * 220 + Mathf.Clamp(x, 0, 219)];
                        float a = Mathf.Clamp01(1f - d) * col.a;
                        p.Set(x, y, new Color(col.r, col.g, col.b, Mathf.Max(cur.a, a)));
                    }
                }
            }
            return p.ToSprite(0f, 1f);
        }

        private static Sprite MakeBirdSprite(Color col)
        {
            var p = new Painter(24, 10);
            for (int i = 0; i < 10; i++)
            {
                int y = 2 + i / 2;
                p.Rect(2 + i, y, 3 + i, y + 2, col);
                p.Rect(21 - i, y, 22 - i, y + 2, col);
            }
            return p.ToSprite(0.5f, 0.5f);
        }

        private static Sprite MakeLeafSprite(Color col)
        {
            var p = new Painter(12, 8);
            p.Ellipse(6, 4, 5, 3, col);
            return p.ToSprite(0.5f, 0.5f);
        }

        private static Sprite MakeFarSprite()
        {
            var p = new Painter(1120, 262);
            Color col = new Color(0.72f, 0.4f, 0.46f);
            var rng = new System.Random(7);
            int x = 0;
            while (x < 1120)
            {
                int bw = rng.Next(34, 88);
                int bh = rng.Next(70, 210);
                p.Rect(x, 0, Mathf.Min(x + bw, 1120), bh, col);
                if (rng.Next(0, 3) == 0) p.Rect(x + bw / 3, bh, x + bw / 3 + 10, bh + rng.Next(8, 20), col); // water tower
                if (rng.Next(0, 4) == 0) p.Rect(x + bw / 2, bh, x + bw / 2 + 2, bh + rng.Next(12, 26), col); // antenna
                x += bw + rng.Next(3, 16);
            }
            // construction crane
            int cx = 820;
            p.Rect(cx, 90, cx + 5, 250, col);
            p.Rect(cx - 70, 244, cx + 110, 249, col);
            p.Rect(cx - 70, 232, cx - 62, 244, col);
            p.Line(cx + 2, 250, cx + 100, 246, 1, col);
            p.Line(cx + 88, 246, cx + 88, 205, 1, col);
            p.Rect(cx + 82, 198, cx + 94, 206, col);
            // thin minaret
            p.Rect(180, 0, 188, 225, col);
            p.Rect(176, 190, 192, 196, col);
            p.Tri(176, 225, 192, 225, 184, 244, col);
            // haze fade at bottom
            for (int y = 0; y < 40; y++)
            for (int xx = 0; xx < 1120; xx++)
            {
                Color cur = p.Px[y * 1120 + xx];
                if (cur.a > 0f) p.Set(xx, y, new Color(cur.r, cur.g, cur.b, Mathf.Lerp(0.55f, 1f, y / 40f)));
            }
            return p.ToSprite(0f, 0f);
        }

        private static Sprite MakeMidSprite()
        {
            var p = new Painter(1120, 205);
            Color col = new Color(0.5f, 0.24f, 0.34f);
            Color dark = new Color(0.42f, 0.19f, 0.29f);
            var rng = new System.Random(11);
            int x = 0;
            while (x < 1120)
            {
                int bw = rng.Next(70, 150);
                int bh = rng.Next(55, 130);
                p.Rect(x, 0, Mathf.Min(x + bw, 1120), bh, col);
                p.Rect(x, bh - 4, Mathf.Min(x + bw, 1120), bh, dark); // parapet shadow line
                if (rng.Next(0, 2) == 0)
                {
                    int tx = x + rng.Next(8, Mathf.Max(10, bw - 30));
                    p.Rect(tx, bh, tx + 22, bh + 16, col); // water tank
                    p.Rect(tx - 2, bh + 16, tx + 24, bh + 19, col);
                }
                if (rng.Next(0, 3) == 0) p.Rect(x + bw - 16, bh, x + bw - 4, bh + 10, col); // AC unit
                x += bw + rng.Next(6, 24);
            }
            // mosque: dome + minaret
            int mx = 330;
            p.Rect(mx, 0, mx + 150, 78, col);
            for (int y = 0; y < 52; y++)
            {
                float t = y / 52f;
                int half = (int)(52 * Mathf.Sqrt(1f - t * t * 0.85f));
                p.Rect(mx + 75 - half, 78 + y, mx + 75 + half, 79 + y, col);
            }
            p.Rect(mx + 73, 130, mx + 77, 142, col);
            p.Circle(mx + 75, 146, 3, col);
            p.Rect(mx + 168, 0, mx + 178, 168, col); // minaret
            p.Rect(mx + 162, 140, mx + 184, 147, col);
            p.Tri(mx + 162, 168, mx + 184, 168, mx + 173, 190, col);
            // clothesline between two roofs
            int lx0 = 640, lx1 = 800, ly = 118;
            p.Rect(lx0 - 3, 60, lx0, ly + 4, col);
            p.Rect(lx1, 60, lx1 + 3, ly + 4, col);
            for (int i = 0; i <= 60; i++)
            {
                float t = i / 60f;
                int xx = (int)Mathf.Lerp(lx0, lx1, t);
                int yy = ly - (int)(Mathf.Sin(t * Mathf.PI) * 8f);
                p.Set(xx, yy, dark);
            }
            Color[] cloth = { new Color(0.75f, 0.45f, 0.4f), new Color(0.6f, 0.5f, 0.55f), new Color(0.7f, 0.6f, 0.45f), new Color(0.55f, 0.42f, 0.5f) };
            for (int i = 0; i < 4; i++)
            {
                int cxp = lx0 + 18 + i * 36;
                int cyp = ly - (int)(Mathf.Sin((cxp - lx0) / (float)(lx1 - lx0) * Mathf.PI) * 8f);
                p.Rect(cxp, cyp - 20, cxp + 24, cyp, cloth[i]);
            }
            // pigeons on a roof edge
            for (int i = 0; i < 5; i++) p.Ellipse(120 + i * 14, 96, 4, 3, dark);
            return p.ToSprite(0f, 0f);
        }

        private static Sprite MakeNearSprite()
        {
            var p = new Painter(1120, 84);
            Color col = new Color(0.17f, 0.08f, 0.13f);
            Color edge = new Color(0.3f, 0.16f, 0.2f);
            var rng = new System.Random(23);
            p.Rect(0, 0, 1120, 20, col);
            int x = 0;
            while (x < 1120)
            {
                int bw = rng.Next(90, 210);
                int bh = rng.Next(30, 72);
                p.Rect(x, 0, Mathf.Min(x + bw, 1120), bh, col);
                p.Rect(x, bh - 3, Mathf.Min(x + bw, 1120), bh, edge); // warm parapet rim
                for (int rx = x + 6; rx < Mathf.Min(x + bw - 4, 1120); rx += 14)
                    p.Rect(rx, bh, rx + 2, bh + 7, col); // railing posts
                if (rng.Next(0, 2) == 0)
                {
                    int pxp = x + rng.Next(10, Mathf.Max(12, bw - 24));
                    p.Rect(pxp, bh, pxp + 10, bh + 6, col); // plant pot
                    p.Circle(pxp + 5, bh + 10, 6, col);
                }
                x += bw + rng.Next(12, 42);
            }
            // hanging wire
            for (int i = 0; i <= 120; i++)
            {
                float t = i / 120f;
                int xx = (int)Mathf.Lerp(60, 1060, t);
                int yy = 74 - (int)(Mathf.Sin(t * Mathf.PI) * 10f);
                p.Set(xx, yy, col);
            }
            return p.ToSprite(0f, 0f);
        }

        private static Sprite MakeGroundSprite()
        {
            var p = new Painter(1120, 80);
            Color baseCol = new Color(0.05f, 0.03f, 0.04f);
            Color rim = new Color(0.45f, 0.22f, 0.16f);
            p.Rect(0, 0, 1120, 80, baseCol);
            for (int y = 74; y < 80; y++)
            {
                float t = (y - 74) / 6f;
                p.Rect(0, y, 1120, y + 1, Color.Lerp(baseCol, rim, t * 0.8f));
            }
            var rng = new System.Random(31);
            for (int i = 0; i < 260; i++)
            {
                int x = rng.Next(0, 1120), y = rng.Next(4, 72);
                p.Set(x, y, new Color(0.09f, 0.06f, 0.07f));
            }
            // grass tufts along the top edge
            Color grass = new Color(0.08f, 0.05f, 0.05f);
            for (int i = 0; i < 46; i++)
            {
                int x = rng.Next(4, 1116);
                int hgt = rng.Next(4, 9);
                p.Line(x, 78, x - 2, 78 + hgt, 0, grass);
                p.Line(x + 2, 78, x + 4, 78 + hgt - 2, 0, grass);
            }
            return p.ToSprite(0f, 0f);
        }
    }
}
