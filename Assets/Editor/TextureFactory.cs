using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paints the game's textures in code (wood floor, rug, grass, screens, posters, window view,
/// UI sprites, app icon) and saves them as PNG files.
/// </summary>
public static class TextureFactory
{
    public const string Folder = "Assets/Art/Textures";
    public const string UIFolder = "Assets/Resources/UI";

    // ------------------------------------------------------------------
    //  Saving
    // ------------------------------------------------------------------

    static Texture2D Save(string path, Texture2D tex, bool clamp = false, bool sprite = false, float border = 0f)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture = true;
        imp.alphaIsTransparency = true;
        imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        imp.filterMode = FilterMode.Trilinear;
        imp.anisoLevel = 4;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        if (sprite)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spriteBorder = new Vector4(border, border, border, border);
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
        }
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D New(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false);

    static float Fbm(float x, float y, int octaves = 4)
    {
        float sum = 0f, amp = 0.5f, freq = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x * freq + 31.7f * i, y * freq + 17.3f * i) * amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum;
    }

    static float Hash(int a, int b)
    {
        int h = a * 374761393 + b * 668265263;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xffff) / 65535f;
    }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }

    static float RoundRectSdf(Vector2 p, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * r;
        return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - r;
    }

    static Color Over(Color dst, Color src, float a)
    {
        a = Mathf.Clamp01(a) * src.a;
        return new Color(Mathf.Lerp(dst.r, src.r, a), Mathf.Lerp(dst.g, src.g, a), Mathf.Lerp(dst.b, src.b, a), Mathf.Max(dst.a, a));
    }

    static void FillRoundRect(Color[] px, int w, int h, float cx, float cy, float hw, float hh, float r, Color c)
    {
        int x0 = Mathf.Max(0, (int)(cx - hw - 2)), x1 = Mathf.Min(w - 1, (int)(cx + hw + 2));
        int y0 = Mathf.Max(0, (int)(cy - hh - 2)), y1 = Mathf.Min(h - 1, (int)(cy + hh + 2));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = RoundRectSdf(new Vector2(x + 0.5f - cx, y + 0.5f - cy), new Vector2(hw, hh), r);
                px[y * w + x] = Over(px[y * w + x], c, 0.5f - d);
            }
    }

    static void FillCircle(Color[] px, int w, int h, float cx, float cy, float radius, Color c)
    {
        FillRoundRect(px, w, h, cx, cy, radius, radius, radius, c);
    }

    // ------------------------------------------------------------------
    //  Surfaces
    // ------------------------------------------------------------------

    public static Texture2D WoodFloor()
    {
        const int S = 512, planks = 8, plankH = S / planks;
        var tex = New(S, S);
        var px = new Color[S * S];
        Color a = Hex("#C99467"), b = Hex("#B07A50"), c = Hex("#D6A577");
        for (int y = 0; y < S; y++)
        {
            int row = y / plankH;
            int inRow = y % plankH;
            int offset = (int)(Hash(row, 7) * S);
            for (int x = 0; x < S; x++)
            {
                int sx = (x + offset) % S;
                int seg = sx / 256;
                int inSeg = sx % 256;
                float tone = Hash(row, seg);
                Color baseCol = tone < 0.33f ? a : tone < 0.66f ? b : c;
                float grain = Fbm(x * 0.012f + seg * 13f, y * 0.22f + row * 5f, 3);
                float fine = Mathf.PerlinNoise(x * 0.25f, y * 1.4f);
                Color col = baseCol * (0.82f + grain * 0.32f + fine * 0.06f);
                if (inRow < 2 || inSeg < 2) col *= 0.55f;
                else if (inRow < 4) col *= 0.88f;
                col.a = 1f;
                px[y * S + x] = col;
            }
        }
        tex.SetPixels(px);
        return Save($"{Folder}/WoodFloor.png", tex);
    }

    public static Texture2D Plaster()
    {
        const int S = 256;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float n = Fbm(x * 0.04f, y * 0.04f, 4);
                float v = 0.93f + n * 0.09f;
                px[y * S + x] = new Color(v, v, v, 1f);
            }
        tex.SetPixels(px);
        return Save($"{Folder}/Plaster.png", tex);
    }

    public static Texture2D Rug()
    {
        const int W = 512, H = 368;
        var tex = New(W, H);
        var px = new Color[W * H];
        Color field = Hex("#D46F52"), cream = Hex("#F3E3C7"), teal = Hex("#2F8C88"), navy = Hex("#2E3657");
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                float edge = Mathf.Min(Mathf.Min(u, 1f - u) * W, Mathf.Min(v, 1f - v) * H);
                Color col = field;
                if (edge < 14f) col = navy;
                else if (edge < 30f) col = cream;
                else if (edge < 40f) col = teal;
                else
                {
                    float du = Mathf.Abs(u - 0.5f) * W, dv = Mathf.Abs(v - 0.5f) * H;
                    float diamond = du + dv * 1.3f;
                    if (diamond < 60f) col = cream;
                    else if (diamond < 80f) col = teal;
                    else if (Mathf.Repeat(diamond, 70f) < 10f) col = Color.Lerp(field, cream, 0.55f);
                    float zig = Mathf.Repeat(x * 0.08f + Mathf.Abs(Mathf.Repeat(y * 0.08f, 2f) - 1f) * 2f, 4f);
                    if (edge < 70f && zig < 1.2f) col = Color.Lerp(col, navy, 0.6f);
                }
                float fiber = 0.92f + Mathf.PerlinNoise(x * 0.6f, y * 0.6f) * 0.12f;
                col *= fiber;
                col.a = 1f;
                px[y * W + x] = col;
            }
        tex.SetPixels(px);
        return Save($"{Folder}/Rug.png", tex, true);
    }

    public static Texture2D Grass()
    {
        const int S = 512;
        var tex = New(S, S);
        var px = new Color[S * S];
        Color dark = Hex("#4E8C3A"), light = Hex("#79B552"), yellow = Hex("#A6C25A");
        var rng = new System.Random(3);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float n = Fbm(x * 0.012f, y * 0.012f, 4);
                float m = Mathf.PerlinNoise(x * 0.08f + 50f, y * 0.08f);
                Color col = Color.Lerp(dark, light, Mathf.Clamp01(n * 1.3f - 0.1f));
                col = Color.Lerp(col, yellow, Mathf.Clamp01(m - 0.65f) * 1.5f);
                col *= 0.95f + (float)rng.NextDouble() * 0.1f;
                col.a = 1f;
                px[y * S + x] = col;
            }
        tex.SetPixels(px);
        return Save($"{Folder}/Grass.png", tex);
    }

    public static Texture2D Dirt()
    {
        const int S = 256;
        var tex = New(S, S);
        var px = new Color[S * S];
        Color a = Hex("#D9BE8F"), b = Hex("#BF9F6E");
        var rng = new System.Random(5);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float n = Fbm(x * 0.03f, y * 0.03f, 4);
                Color col = Color.Lerp(a, b, n);
                col *= 0.94f + (float)rng.NextDouble() * 0.08f;
                col.a = 1f;
                px[y * S + x] = col;
            }
        for (int i = 0; i < 60; i++)
            FillCircle(px, S, S, (float)rng.NextDouble() * S, (float)rng.NextDouble() * S, 1.5f + (float)rng.NextDouble() * 3f, Hex("#A88A60"));
        tex.SetPixels(px);
        return Save($"{Folder}/Dirt.png", tex);
    }

    // ------------------------------------------------------------------
    //  Screens, posters, window view
    // ------------------------------------------------------------------

    public static Texture2D CodeScreen()
    {
        const int W = 512, H = 288;
        var tex = New(W, H);
        var px = new Color[W * H];
        Color bg = Hex("#151826");
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        FillRoundRect(px, W, H, W / 2f, H - 12f, W / 2f, 12f, 0f, Hex("#232741"));
        FillCircle(px, W, H, 16, H - 12, 5, Hex("#FF6B6B"));
        FillCircle(px, W, H, 32, H - 12, 5, Hex("#FFD24D"));
        FillCircle(px, W, H, 48, H - 12, 5, Hex("#5BD67A"));
        FillRoundRect(px, W, H, 60, (H - 24) / 2f, 60, (H - 24) / 2f, 0, Hex("#1B1F33"));

        Color[] palette = { Hex("#FF79C6"), Hex("#8BE9FD"), Hex("#F1FA8C"), Hex("#BD93F9"), Hex("#C9CCE0"), Hex("#50FA7B"), Hex("#FFB86C") };
        var rng = new System.Random(11);
        int indent = 0;
        for (int line = 0; line < 14; line++)
        {
            float y = H - 40 - line * 17;
            FillRoundRect(px, W, H, 22, y, 10, 3, 2, Hex("#4A5070"));
            float x = 140 + indent * 22;
            int tokens = 1 + rng.Next(4);
            for (int t = 0; t < tokens && x < W - 30; t++)
            {
                float len = 18 + rng.Next(70);
                FillRoundRect(px, W, H, x + len / 2f, y, len / 2f, 4, 3, palette[rng.Next(palette.Length)]);
                x += len + 10;
            }
            indent = Mathf.Clamp(indent + rng.Next(3) - 1, 0, 4);
        }
        FillRoundRect(px, W, H, 140 + 2, H - 40 - 14 * 17 + 6, 2, 8, 1, Color.white);
        tex.SetPixels(px);
        return Save($"{Folder}/CodeScreen.png", tex, true);
    }

    public static Texture2D WindowView()
    {
        const int W = 512, H = 384;
        var tex = New(W, H);
        var px = new Color[W * H];
        Color top = Hex("#7FB6F0"), horizon = Hex("#FFE2B8");
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = y / (float)H;
                Color col = Color.Lerp(horizon, top, Mathf.SmoothStep(0.15f, 1f, v));
                float sun = Vector2.Distance(new Vector2(x, y), new Vector2(W * 0.72f, H * 0.62f));
                col = Color.Lerp(col, Hex("#FFF6DA"), Mathf.Clamp01(1f - sun / 120f) * 0.75f);
                if (sun < 26f) col = Hex("#FFFBEA");
                col.a = 1f;
                px[y * W + x] = col;
            }
        var rng = new System.Random(2);
        for (int i = 0; i < 5; i++)
        {
            float cx = 40 + (float)rng.NextDouble() * (W - 80), cy = H * 0.7f + (float)rng.NextDouble() * H * 0.22f;
            for (int k = 0; k < 4; k++)
                FillCircle(px, W, H, cx + k * 16 - 24, cy + (k % 2) * 6, 14 + (float)rng.NextDouble() * 8, new Color(1f, 1f, 1f, 0.85f));
        }
        Color[] hills = { Hex("#9FC3C4"), Hex("#7FAE8E"), Hex("#5E9466"), Hex("#467C4F") };
        for (int layer = 0; layer < hills.Length; layer++)
        {
            float baseH = H * (0.42f - layer * 0.09f);
            float amp = 22f + layer * 8f;
            float freq = 0.012f + layer * 0.006f;
            for (int x = 0; x < W; x++)
            {
                float height = baseH + Mathf.Sin(x * freq + layer * 2f) * amp + Fbm(x * 0.02f, layer * 10f, 2) * 30f;
                for (int y = 0; y < Mathf.Min(H, (int)height); y++) px[y * W + x] = hills[layer];
            }
            if (layer >= 2)
            {
                for (int tr = 0; tr < 9; tr++)
                {
                    float tx = (float)rng.NextDouble() * W;
                    float ty = baseH + Mathf.Sin(tx * freq + layer * 2f) * amp + 6;
                    float th = 26 + layer * 8 + (float)rng.NextDouble() * 14;
                    for (int y = 0; y < th; y++)
                    {
                        float half = (1f - y / th) * th * 0.32f;
                        for (int x = (int)(tx - half); x <= tx + half; x++)
                            if (x >= 0 && x < W && ty + y < H && ty + y >= 0) px[(int)(ty + y) * W + x] = hills[layer] * 0.82f;
                    }
                }
            }
        }
        tex.SetPixels(px);
        return Save($"{Folder}/WindowView.png", tex, true);
    }

    public static Texture2D PosterSunset()
    {
        const int W = 256, H = 352;
        var tex = New(W, H);
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float v = y / (float)H;
                Color col = Color.Lerp(Hex("#FF9A5A"), Hex("#6A4C93"), v);
                px[y * W + x] = col;
            }
        FillCircle(px, W, H, W / 2f, H * 0.5f, 62, Hex("#FFD36E"));
        for (int s = 0; s < 4; s++)
            FillRoundRect(px, W, H, W / 2f, H * 0.5f - 20 - s * 14, 70, 3, 0, Hex("#FF9A5A"));
        for (int y = 0; y < H * 0.36f; y++)
            for (int x = 0; x < W; x++)
            {
                float m1 = H * 0.30f - Mathf.Abs(x - W * 0.3f) * 0.9f;
                float m2 = H * 0.24f - Mathf.Abs(x - W * 0.75f) * 0.7f;
                if (y < m1) px[y * W + x] = Hex("#3B2F63");
                else if (y < m2) px[y * W + x] = Hex("#4B3B78");
            }
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (x < 12 || x >= W - 12 || y < 12 || y >= H - 12) px[y * W + x] = Hex("#FFF8EE");
        tex.SetPixels(px);
        return Save($"{Folder}/PosterSunset.png", tex, true);
    }

    public static Texture2D PosterShapes()
    {
        const int W = 352, H = 256;
        var tex = New(W, H);
        var px = new Color[W * H];
        for (int i = 0; i < px.Length; i++) px[i] = Hex("#F4EBDD");
        FillCircle(px, W, H, 120, 140, 70, Hex("#2F8C88"));
        FillRoundRect(px, W, H, 240, 110, 60, 60, 60, Hex("#FF8A4C"));
        FillRoundRect(px, W, H, 240, 110, 60, 30, 0, Hex("#F4EBDD"));
        FillRoundRect(px, W, H, 240, 95, 60, 15, 0, Hex("#FF8A4C"));
        FillRoundRect(px, W, H, 90, 50, 50, 8, 8, Hex("#2E3657"));
        FillRoundRect(px, W, H, 285, 200, 30, 8, 8, Hex("#2E3657"));
        FillCircle(px, W, H, 300, 50, 16, Hex("#FFD24D"));
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                if (x < 10 || x >= W - 10 || y < 10 || y >= H - 10) px[y * W + x] = Color.white;
        tex.SetPixels(px);
        return Save($"{Folder}/PosterShapes.png", tex, true);
    }

    public static Texture2D PhoneScreen()
    {
        const int W = 384, H = 224;
        var tex = New(W, H);
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                px[y * W + x] = Color.Lerp(Hex("#2B1E5C"), Hex("#4A2C8C"), y / (float)H);
        Color[] dots = { Hex("#FF4F6D"), Hex("#4FC3FF"), Hex("#FFD24D"), Hex("#5BD67A") };
        for (int i = 0; i < 4; i++)
        {
            float cy = H - 40 - i * 46;
            FillRoundRect(px, W, H, W / 2f, cy, W / 2f - 24, 18, 12, new Color(1f, 1f, 1f, 0.92f));
            FillCircle(px, W, H, 48, cy, 10, dots[i]);
            FillRoundRect(px, W, H, 150, cy + 5, 80, 4, 3, Hex("#4A4A68"));
            FillRoundRect(px, W, H, 130, cy - 6, 60, 3, 3, Hex("#9A9AB8"));
        }
        FillCircle(px, W, H, W - 26, H - 20, 16, Hex("#FF3B55"));
        tex.SetPixels(px);
        return Save($"{Folder}/PhoneScreen.png", tex, true);
    }

    public static Texture2D AppTiles()
    {
        const int S = 256;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int i = 0; i < px.Length; i++) px[i] = Hex("#22203A");
        Color[] colors = { Hex("#FF4F6D"), Hex("#4FC3FF"), Hex("#FFD24D"), Hex("#5BD67A"), Hex("#B57BFF"), Hex("#FF8A4C"), Hex("#2FD3C1"), Hex("#FF6FB5"), Hex("#6C8CFF") };
        for (int gy = 0; gy < 3; gy++)
            for (int gx = 0; gx < 3; gx++)
            {
                float cx = 46 + gx * 82, cy = 46 + gy * 82;
                FillRoundRect(px, S, S, cx, cy, 30, 30, 12, colors[gy * 3 + gx]);
                FillCircle(px, S, S, cx, cy, 10, new Color(1f, 1f, 1f, 0.85f));
            }
        tex.SetPixels(px);
        return Save($"{Folder}/AppTiles.png", tex, true);
    }


    public static Texture2D Cork()
    {
        const int S = 512;
        var tex = New(S, S);
        var px = new Color[S * S];
        var rng = new System.Random(17);
        Color a = Hex("#B98A5A"), b = Hex("#8E6239"), c = Hex("#D2A877");
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float n = Fbm(x * 0.05f, y * 0.05f, 4);
                float speck = (float)rng.NextDouble();
                Color col = Color.Lerp(a, b, n);
                if (speck > 0.93f) col = Color.Lerp(col, b * 0.7f, 0.7f);
                else if (speck < 0.06f) col = Color.Lerp(col, c, 0.6f);
                col.a = 1f;
                px[y * S + x] = col;
            }
        tex.SetPixels(px);
        return Save($"{Folder}/Cork.png", tex);
    }

    // ------------------------------------------------------------------
    //  UI sprites, particles, icon
    // ------------------------------------------------------------------

    public static Sprite UIRounded()
    {
        const int S = 64;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = RoundRectSdf(new Vector2(x + 0.5f - S / 2f, y + 0.5f - S / 2f), new Vector2(S / 2f, S / 2f), 22f);
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
        tex.SetPixels(px);
        Save($"{UIFolder}/Rounded.png", tex, true, true, 26f);
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{UIFolder}/Rounded.png");
    }

    public static Sprite UICircle()
    {
        const int S = 128;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) - (S / 2f - 1f);
                px[y * S + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
        tex.SetPixels(px);
        Save($"{UIFolder}/Circle.png", tex, true, true, 0f);
        return AssetDatabase.LoadAssetAtPath<Sprite>($"{UIFolder}/Circle.png");
    }

    public static Texture2D SoftDot()
    {
        const int S = 64;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                float a = Mathf.Clamp01(1f - d);
                px[y * S + x] = new Color(1f, 1f, 1f, a * a);
            }
        tex.SetPixels(px);
        return Save($"{Folder}/SoftDot.png", tex, true);
    }

    public static Texture2D AppIcon()
    {
        const int S = 256;
        var tex = New(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = RoundRectSdf(new Vector2(x + 0.5f - S / 2f, y + 0.5f - S / 2f), new Vector2(S / 2f - 6, S / 2f - 6), 56f);
                Color col = Color.Lerp(Hex("#FF8A3D"), Hex("#FFB255"), y / (float)S);
                col.a = Mathf.Clamp01(0.5f - d);
                px[y * S + x] = col;
            }
        FillRoundRect(px, S, S, 128, 82, 14, 40, 6, Hex("#7A4A2A"));
        FillCircle(px, S, S, 128, 150, 64, Hex("#2F8C5A"));
        FillCircle(px, S, S, 98, 132, 36, Hex("#3FAE6E"));
        FillCircle(px, S, S, 160, 168, 34, Hex("#3FAE6E"));
        FillCircle(px, S, S, 128, 150, 22, Hex("#FFF4E0"));
        FillRoundRect(px, S, S, 128, 158, 3, 12, 2, Hex("#2E3657"));
        FillRoundRect(px, S, S, 136, 150, 10, 3, 2, Hex("#2E3657"));
        tex.SetPixels(px);
        return Save($"{Folder}/AppIcon.png", tex, true);
    }
}
