using System.Collections.Generic;
using UnityEngine;

namespace NeonClash.View
{
    /// Loads painted art from Resources/art/ when present (Dec 19 art drop).
    /// Every slot is optional: a missing file keeps the current placeholder
    /// look, so partial art is always safe to ship.
    ///
    /// Expected files (see tools/ART_PACK.md for sizes, pivots and prompts):
    ///   art/backgrounds/{sky,far,mid,near,ground}.png
    ///   art/parts/shared/{part}.png        (shared silhouette set)
    ///   art/parts/{fighter}/{part}.png     (optional per-fighter override)
    ///   art/hair/{style}.png               (bandana, cap, mohawk, ...)
    ///   art/weapons/{kind}.png             (katana, staff, nunchaku, ...)
    ///   art/portraits/{fighter}.png        (salman, raju, ..., tiger_sohel)
    public static class ArtLoader
    {
        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> PortraitCache = new Dictionary<string, Sprite>();

        private static readonly string[] PartNames =
        {
            "leg_back_thigh", "leg_back_shin", "arm_back_upper", "arm_back_fore",
            "torso", "leg_front_thigh", "leg_front_shin", "arm_front_upper",
            "arm_front_fore", "head"
        };

        public static string Key(string fighterName)
        {
            if (string.IsNullOrEmpty(fighterName)) return "";
            return fighterName.Trim().ToLowerInvariant().Replace(' ', '_');
        }

        private static Texture2D Load(string path)
        {
            if (TexCache.TryGetValue(path, out Texture2D cached)) return cached;
            Texture2D tex = Resources.Load<Texture2D>(path);
            TexCache[path] = tex;
            return tex;
        }

        public static void ApplyBackground(BackgroundView bg)
        {
            Texture2D sky = Load("art/backgrounds/sky");
            Texture2D far = Load("art/backgrounds/far");
            Texture2D mid = Load("art/backgrounds/mid");
            Texture2D near = Load("art/backgrounds/near");
            Texture2D ground = Load("art/backgrounds/ground");
            if (sky == null && far == null && mid == null && near == null && ground == null) return;
            bg.SetLayerTextures(sky, far, mid, near, ground);
        }

        public static void ApplyFighter(SpriteFighterView view, string fighterName)
        {
            // Sprite-sheet art is the production art now; nothing to swap.
        }

        /// Painted portrait medallion for a fighter, or null to keep the
        /// generated placeholder portrait.
        public static Sprite Portrait(string fighterName)
        {
            string key = Key(fighterName);
            if (key == "you") key = "salman";
            if (key.Length == 0 || key == "rival") return null;
            if (PortraitCache.TryGetValue(key, out Sprite cached)) return cached;
            Texture2D tex = Load("art/portraits/" + key);
            Sprite sprite = tex == null
                ? null
                : Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 1f);
            PortraitCache[key] = sprite;
            return sprite;
        }
    }
}
