using UnityEngine;

/// <summary>
/// Sprite UI phong cach Tet ve bang code (khong can file anh):
/// bang son mai do vien vang, quang sang vang, hoa mai 5 canh, vong tron tien trinh.
/// Ve o do phan giai x2 (pixelsPerUnit 200) de net tren man hinh lon.
/// </summary>
public static class TetUISprites
{
    private static Sprite plaque;
    private static Sprite glow;
    private static Sprite maiFlower;
    private static Sprite ring;

    /// <summary>Bang do son mai, vien vang kep, bo goc. Dung Image.Type.Sliced.</summary>
    public static Sprite Plaque => plaque != null ? plaque : (plaque = CreatePlaque());

    /// <summary>Quang sang vang mem quanh nut. Dung Image.Type.Sliced, tran ra ngoai nut 26 don vi.</summary>
    public static Sprite Glow => glow != null ? glow : (glow = CreateGlow());

    /// <summary>Hoa mai vang 5 canh.</summary>
    public static Sprite MaiFlower => maiFlower != null ? maiFlower : (maiFlower = CreateMaiFlower());

    /// <summary>Vong tron vien day cho vong tien trinh.</summary>
    public static Sprite Ring => ring != null ? ring : (ring = CreateRing());

    public const float GlowSpread = 26f;

    private static readonly Color DarkGap = new Color(0.30f, 0.04f, 0.03f);
    private static readonly Color RedTop = new Color(0.88f, 0.22f, 0.12f);
    private static readonly Color RedBottom = new Color(0.55f, 0.08f, 0.05f);

    private static Sprite CreatePlaque()
    {
        const int size = 192;
        const float radius = 44f;
        const float border = 60f;

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            // t = 0 o canh tren, 1 o canh duoi (hang 0 cua texture la day)
            float t = 1f - (y + 0.5f) / size;
            Color gold = GoldAt(t);
            Color red = Color.Lerp(RedTop, RedBottom, t);

            for (int x = 0; x < size; x++)
            {
                float d = SdRoundRect(x + 0.5f, y + 0.5f, size, size, radius);

                // Tu ngoai vao: vien vang 8px, khe toi 6px, chi vang 3px, nen do
                Color c = gold;
                c = Color.Lerp(c, DarkGap, Coverage(d + 8f));
                c = Color.Lerp(c, gold, Coverage(d + 14f));
                float inner = Coverage(d + 17f);
                c = Color.Lerp(c, red, inner);

                // Vet bong nhe o phan tren cua nen do
                float sheen = Mathf.Clamp01(1f - t * 3f) * 0.10f * inner;
                c.r = Mathf.Clamp01(c.r + sheen);
                c.g = Mathf.Clamp01(c.g + sheen);
                c.b = Mathf.Clamp01(c.b + sheen);
                c.a = Coverage(d);

                pixels[y * size + x] = c;
            }
        }

        return MakeSprite(pixels, size, size, new Vector4(border, border, border, border));
    }

    private static Sprite CreateGlow()
    {
        const int size = 256;
        const float spread = GlowSpread * 2f;
        const float radius = 44f + spread;
        const float border = radius;

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = SdRoundRect(x + 0.5f, y + 0.5f, size, size, radius) + spread;
                float a = Mathf.Clamp01(1f - Mathf.Max(d, 0f) / spread);
                pixels[y * size + x] = new Color(1f, 0.82f, 0.35f, a * a * 0.85f);
            }
        }

        return MakeSprite(pixels, size, size, new Vector4(border, border, border, border));
    }

    private static Sprite CreateMaiFlower()
    {
        const int size = 128;
        const float c = size * 0.5f;

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - c;
                float dy = y + 0.5f - c;
                float rr = Mathf.Sqrt(dx * dx + dy * dy) / c;
                float angle = Mathf.Atan2(dy, dx);

                // 5 canh hoa
                float petal = 0.55f + 0.45f * Mathf.Abs(Mathf.Cos(2.5f * (angle + Mathf.PI * 0.5f)));
                float alpha = Mathf.Clamp01((petal * 0.95f - rr) * size * 0.5f);

                float k = Mathf.Clamp01(rr / 0.95f);
                var col = new Color(1f, 0.92f - 0.25f * k, 0.35f - 0.25f * k, alpha);

                // Nhuy hoa cam o giua
                float center = Mathf.Clamp01((0.22f - rr) * size * 0.5f);
                col = Color.Lerp(col, new Color(0.85f, 0.35f, 0.05f, alpha), center);

                pixels[y * size + x] = col;
            }
        }

        return MakeSprite(pixels, size, size, Vector4.zero);
    }

    private static Sprite CreateRing()
    {
        const int size = 128;
        const float outer = size * 0.5f - 1f;
        const float inner = outer - 14f;
        var center = new Vector2(size * 0.5f, size * 0.5f);

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        return MakeSprite(pixels, size, size, Vector4.zero, 100f);
    }

    private static Color GoldAt(float t)
    {
        return new Color(1f - 0.2f * t, 0.86f - 0.32f * t, 0.45f - 0.30f * t);
    }

    // Khoang cach co dau toi hinh chu nhat bo goc (am = ben trong)
    private static float SdRoundRect(float x, float y, float w, float h, float r)
    {
        float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(qx, 0f);
        float oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    private static float Coverage(float d)
    {
        return Mathf.Clamp01(0.5f - d);
    }

    private static Sprite MakeSprite(Color[] pixels, int width, int height, Vector4 border,
        float pixelsPerUnit = 200f)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(pixels);
        tex.Apply(false, true);

        return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
    }
}
