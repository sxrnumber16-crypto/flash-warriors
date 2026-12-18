using UnityEngine;

namespace NeonClash.View
{
    /// Circular portrait medallions: warm gradient disc, head + shoulders
    /// silhouette with the fighter's hair, gold ring. Matches the SF2 HUD look.
    public static class PortraitFactory
    {
        /// Medallion from a sprite frame's head crop (Unity rect coords, y from bottom).
        public static Sprite MakeFromSprite(Texture2D frameTex, int hx, int hy, int hw, int hh, Color tint)
        {
            const int s = 128;
            var tex = new Texture2D(s, s);
            var px = new Color[s * s];
            Color top = Color.Lerp(tint, new Color(1f, 0.85f, 0.6f), 0.45f);
            Color bottom = Color.Lerp(tint, new Color(0.45f, 0.18f, 0.22f), 0.55f);
            Color ring = new Color(0.98f, 0.78f, 0.25f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 64f) / 62f, dy = (y - 64f) / 62f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 1f) { px[y * s + x] = Color.clear; continue; }
                Color c = Color.Lerp(bottom, top, y / (float)s);
                if (d > 0.92f) c = ring;
                px[y * s + x] = c;
            }
            if (frameTex != null && hw > 0 && hh > 0)
            {
                Color[] head = frameTex.GetPixels(hx, hy, hw, hh);
                int dw = 84, dh = Mathf.RoundToInt(84f * hh / hw);
                int ox = 64 - dw / 2, oy = 64 - dh / 2;
                for (int y = 0; y < dh; y++)
                for (int x = 0; x < dw; x++)
                {
                    int sx = Mathf.Clamp(x * hw / dw, 0, hw - 1);
                    int sy = Mathf.Clamp(y * hh / dh, 0, hh - 1);
                    Color c = head[sy * hw + sx];
                    if (c.a < 0.05f) continue;
                    int pxX = ox + x, pxY = oy + y;
                    if (pxX < 0 || pxX >= s || pxY < 0 || pxY >= s) continue;
                    float dx = (pxX - 64f) / 62f, dy = (pxY - 64f) / 62f;
                    if (dx * dx + dy * dy > 0.85f) continue;
                    px[pxY * s + pxX] = Color.Lerp(px[pxY * s + pxX], c, c.a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 1f);
        }

        public static Sprite Make(string hair, Color tint)
        {
            const int s = 128;
            var tex = new Texture2D(s, s);
            var px = new Color[s * s];
            Color top = Color.Lerp(tint, new Color(1f, 0.85f, 0.6f), 0.45f);
            Color bottom = Color.Lerp(tint, new Color(0.45f, 0.18f, 0.22f), 0.55f);
            Color ring = new Color(0.98f, 0.78f, 0.25f);
            Color dark = new Color(0.03f, 0.02f, 0.03f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 64f) / 62f, dy = (y - 64f) / 62f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 1f) { px[y * s + x] = Color.clear; continue; }
                Color c = Color.Lerp(bottom, top, y / (float)s);
                if (d > 0.92f) c = ring;
                px[y * s + x] = c;
            }
            void Set(int x, int y) { if (x >= 0 && x < s && y >= 0 && y < s) px[y * s + x] = dark; }
            // shoulders
            for (int y = 8; y < 44; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 64f) / 44f;
                float topY = 44f - Mathf.Abs(dx) * 14f;
                if (y < topY)
                {
                    float ddx = (x - 64f) / 62f, ddy = (y - 64f) / 62f;
                    if (ddx * ddx + ddy * ddy < 0.85f) Set(x, y);
                }
            }
            // head
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x - 64f) / 21f, dy = (y - 74f) / 24f;
                if (dx * dx + dy * dy < 1f) Set(x, y);
            }
            // hair
            switch (hair)
            {
                case "bandana":
                    for (int y = 88; y < 96; y++) for (int x = 42; x < 86; x++) Set(x, y);
                    for (int i = 0; i < 14; i++) for (int y = 74 + i; y < 80 + i; y++) Set(40 - i, y);
                    break;
                case "mohawk":
                    for (int i = 0; i < 16; i++) for (int x = 60; x < 68; x++) Set(x, 92 + i);
                    break;
                case "spiky":
                    for (int i = 0; i < 5; i++)
                    {
                        int bx = 46 + i * 9;
                        for (int k = 0; k < 14; k++) for (int x = bx + k / 3; x < bx + 8 - k / 3; x++) Set(x, 90 + k);
                    }
                    break;
                case "long":
                    for (int y = 44; y < 96; y++) for (int x = 40; x < 50; x++) Set(x, y);
                    break;
                case "mane":
                    for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x - 64f) / 30f, dy = (y - 72f) / 32f;
                        float d = dx * dx + dy * dy;
                        if (d < 1f && d > 0.5f) Set(x, y);
                    }
                    break;
                case "beard":
                    for (int y = 48; y < 66; y++) for (int x = 52; x < 76; x++) Set(x, y);
                    break;
                case "cap":
                    for (int y = 90; y < 98; y++) for (int x = 42; x < 86; x++) Set(x, y);
                    for (int y = 88; y < 92; y++) for (int x = 82; x < 98; x++) Set(x, y);
                    break;
                default:
                    for (int y = 90; y < 97; y++) for (int x = 44; x < 84; x++) Set(x, y);
                    break;
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
