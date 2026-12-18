using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace NeonClash.EditorTools
{
    /// Applies mobile-optimized import settings to downloaded art:
    /// fighter frames -> sprite, bilinear, no mipmaps, ASTC 4x4, feet pivot;
    /// backgrounds -> sprite, bilinear, mipmaps, ASTC 6x6.
    public static class ArtImportScript
    {
        [System.Serializable]
        private sealed class CharInfo
        {
            public string key;
            public float pivotX, pivotY;
        }
        [System.Serializable]
        private sealed class Manifest { public CharInfo[] chars; }

        public static void ApplyFromCli()
        {
            ApplyImportSettings();
            EditorApplication.Exit(0);
        }

        public static void ApplyImportSettings()
        {
            var pivots = new Dictionary<string, Vector2>();
            string manifestPath = "Assets/Resources/art/sprites/manifest.json";
            if (File.Exists(manifestPath))
            {
                Manifest m = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
                if (m != null && m.chars != null)
                    foreach (CharInfo c in m.chars) pivots[c.key] = new Vector2(c.pivotX, c.pivotY);
            }
            int count = 0;
            var files = new List<string>();
            foreach (string root in new[] { "Assets/Resources/art", "Assets/Resources/ui", "Assets/Resources/labels" })
                if (Directory.Exists(root)) files.AddRange(Directory.GetFiles(root, "*.png", SearchOption.AllDirectories));
            foreach (string file in files)
            {
                string path = file.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                bool isBackground = path.Contains("/backgrounds/");
                bool isUi = path.Contains("/ui/") || path.Contains("/labels/");
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = isUi ? FilterMode.Bilinear : FilterMode.Point; // pixel art stays crisp
                importer.mipmapEnabled = isBackground;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.spritePixelsPerUnit = 1f; // world units are pixels
                importer.isReadable = path.EndsWith("Idle_0.png"); // portrait head crops
                if (!isBackground)
                {
                    string[] parts = path.Split('/');
                    string key = parts[parts.Length - 2];
                    if (pivots.TryGetValue(key, out Vector2 pivot))
                    {
                        var settings = new TextureImporterSettings();
                        importer.ReadTextureSettings(settings);
                        settings.spritePivot = pivot;
                        settings.spriteAlignment = (int)SpriteAlignment.Custom;
                        importer.SetTextureSettings(settings);
                    }
                }
                var android = new TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = isBackground ? 2048 : 1024,
                    format = isBackground ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4,
                    textureCompression = TextureImporterCompression.Compressed,
                };
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
                count++;
            }
            Debug.Log("NEONCLASH_ART_IMPORT applied to " + count + " textures");
        }
    }
}
