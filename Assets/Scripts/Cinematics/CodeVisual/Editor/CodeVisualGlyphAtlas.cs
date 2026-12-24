#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Elemento.Cinematics
{
    // Draws all the characters of a font into ONE picture (16 x 13 boxes of 40 x 66 pixels). Every film uses it.
    public static class CodeVisualGlyphAtlas
    {
        public const string Path = "Assets/Cinematics/CodeVisual/CodeVisual_GlyphAtlas.png";
        public const string DefaultFont = "Assets/ART/Fonts/JetBrainsMono-Bold.ttf";
        private const int BoxW = 40, BoxH = 66, Across = 16, Down = 13, FontSize = 63;

        public static Texture2D Build(Font font)
        {
            string chars = CodeVisualLook.AtlasCharacters;
            int width = BoxW * Across, height = BoxH * Down;

            font.RequestCharactersInTexture(chars, FontSize, FontStyle.Normal);

            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, Color.black);

            var material = new Material(font.material) { hideFlags = HideFlags.HideAndDontSave };
            material.mainTexture = font.material.mainTexture;
            material.color = Color.white;
            material.SetPass(0);

            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, 0f, height);
            GL.Begin(GL.QUADS);
            GL.Color(Color.white);
            for (int i = 0; i < chars.Length; i++)
            {
                if (CodeVisualLook.Blocks.IndexOf(chars[i]) >= 0) continue;   // drawn below, by hand
                if (!font.GetCharacterInfo(chars[i], out CharacterInfo info, FontSize, FontStyle.Normal)) continue;

                float left = i % Across * BoxW, baseline = height - i / Across * BoxH - 50f;
                float x0 = left + Mathf.Max(0f, Mathf.Round((BoxW - info.advance) * 0.5f)) + info.minX, x1 = x0 + (info.maxX - info.minX);
                float y0 = baseline + info.minY, y1 = baseline + info.maxY;
                GL.TexCoord(info.uvBottomLeft); GL.Vertex3(x0, y0, 0f);
                GL.TexCoord(info.uvTopLeft); GL.Vertex3(x0, y1, 0f);
                GL.TexCoord(info.uvTopRight); GL.Vertex3(x1, y1, 0f);
                GL.TexCoord(info.uvBottomRight); GL.Vertex3(x1, y0, 0f);
            }
            GL.End();
            GL.PopMatrix();

            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(material);

            Color32[] pixels = picture.GetPixels32();
            int bright = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte level = pixels[i].r;
                if (level > 128) bright++;
                pixels[i] = new Color32(level, level, level, 255);
            }

            for (int b = 0; b < CodeVisualLook.Blocks.Length; b++)
            {
                int index = chars.IndexOf(CodeVisualLook.Blocks[b]);
                int left = index % Across * BoxW, bottom = height - (index / Across + 1) * BoxH;
                for (int y = 0; y < BoxH; y++)
                    for (int x = 0; x < BoxW; x++)
                    {
                        int cx = x / 5 % 2, cy = y / 6 % 2;      // little squares: 1 of 4, 2 of 4, 3 of 4, full
                        int order = cy == 0 ? (cx == 0 ? 0 : 2) : (cx == 0 ? 3 : 1);
                        byte level = (byte)(order <= b ? 255 : 0);
                        pixels[(bottom + y) * width + left + x] = new Color32(level, level, level, 255);
                    }
            }

            // a font that is not ready gives an empty picture: better to say it now
            if (bright < 2000)
            {
                Object.DestroyImmediate(picture);
                return null;
            }

            picture.SetPixels32(pixels);
            CodeVisualFiles.EnsureFolder(System.IO.Path.GetDirectoryName(Path).Replace("\\", "/"));
            File.WriteAllBytes(Path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(Path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Path);
        }
    }

    public static class CodeVisualFiles
    {
        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace("\\", "/");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }

        public static string Safe(string name)
        {
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace(' ', '_').Trim('_', '.');
            return name.Length == 0 ? "CINE_NEW" : name;
        }
    }
}
#endif
