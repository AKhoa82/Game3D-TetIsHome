using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Icon trang ve bang code (khong can file anh) cho bang Cai dat va nut menu.
/// Icon mau trang, to mau bang Image.color. Ve bang ham khoang cach (SDF) nen vien muot.
/// Toa do ve: p trong [-1, 1], truc y huong len.
/// </summary>
public static class TetUIIcons
{
    private const int Size = 96;
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // ------------------------------------------------------------------ icon

    public static Sprite Gear => Get("Gear", p =>
    {
        float d = Circle(p, Vector2.zero, 0.56f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 q = Rotate(p, i * Mathf.PI / 4f);
            d = Mathf.Min(d, Box(q, new Vector2(0f, 0.7f), new Vector2(0.14f, 0.2f), 0.04f));
        }

        return Mathf.Max(d, -Circle(p, Vector2.zero, 0.24f));
    });

    public static Sprite Speaker => Get("Speaker", p =>
    {
        float body = Box(p, new Vector2(-0.62f, 0f), new Vector2(0.16f, 0.22f), 0.04f);
        float cone = Polygon(p, new Vector2(-0.5f, 0.22f), new Vector2(-0.05f, 0.62f),
            new Vector2(-0.05f, -0.62f), new Vector2(-0.5f, -0.22f));
        float waves = Mathf.Min(Ring(p, new Vector2(-0.05f, 0f), 0.4f, 0.07f),
            Ring(p, new Vector2(-0.05f, 0f), 0.72f, 0.07f));
        waves = Mathf.Max(waves, Mathf.Abs(p.y) - (p.x + 0.05f) * 1.1f);
        waves = Mathf.Max(waves, -(p.x - 0.12f));
        return Mathf.Min(Mathf.Min(body, cone), waves);
    });

    public static Sprite MusicNote => Get("MusicNote", p =>
    {
        float head = Circle(p, new Vector2(-0.28f, -0.5f), 0.26f);
        float stem = Segment(p, new Vector2(-0.06f, -0.5f), new Vector2(-0.06f, 0.68f), 0.08f);
        float flag = Segment(p, new Vector2(-0.06f, 0.68f), new Vector2(0.42f, 0.38f), 0.08f);
        return Mathf.Min(head, Mathf.Min(stem, flag));
    });

    public static Sprite Sparkle => Get("Sparkle", p =>
        Mathf.Min(Star(p, new Vector2(-0.15f, -0.1f), 0.78f), Star(p, new Vector2(0.55f, 0.55f), 0.34f)));

    public static Sprite Microphone => Get("Microphone", p =>
    {
        float capsule = Segment(p, new Vector2(0f, 0.22f), new Vector2(0f, 0.55f), 0.24f);
        float arc = Mathf.Max(Ring(p, new Vector2(0f, 0.25f), 0.44f, 0.065f), p.y - 0.25f);
        float stand = Segment(p, new Vector2(0f, -0.2f), new Vector2(0f, -0.62f), 0.065f);
        float foot = Segment(p, new Vector2(-0.3f, -0.66f), new Vector2(0.3f, -0.66f), 0.065f);
        return Mathf.Min(Mathf.Min(capsule, arc), Mathf.Min(stand, foot));
    });

    public static Sprite Monitor => Get("Monitor", p =>
    {
        float screen = Mathf.Abs(Box(p, new Vector2(0f, 0.15f), new Vector2(0.82f, 0.55f), 0.08f)) - 0.07f;
        float stand = Segment(p, new Vector2(0f, -0.42f), new Vector2(0f, -0.64f), 0.07f);
        float foot = Segment(p, new Vector2(-0.36f, -0.7f), new Vector2(0.36f, -0.7f), 0.07f);
        return Mathf.Min(screen, Mathf.Min(stand, foot));
    });

    public static Sprite Mouse => Get("Mouse", p =>
    {
        float shell = Mathf.Abs(Box(p, Vector2.zero, new Vector2(0.46f, 0.74f), 0.46f)) - 0.07f;
        float wheel = Segment(p, new Vector2(0f, 0.5f), new Vector2(0f, 0.18f), 0.07f);
        return Mathf.Min(shell, wheel);
    });

    /// <summary>Bon goc vuong: do phan giai / che do hien thi.</summary>
    public static Sprite Expand => Get("Expand", p =>
    {
        float d = float.MaxValue;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                var corner = new Vector2(0.72f * sx, 0.72f * sy);
                d = Mathf.Min(d, Segment(p, corner, corner - new Vector2(0.4f * sx, 0f), 0.08f));
                d = Mathf.Min(d, Segment(p, corner, corner - new Vector2(0f, 0.4f * sy), 0.08f));
            }
        }

        return d;
    });

    /// <summary>Cac lop chong nhau: chat luong do hoa.</summary>
    public static Sprite Layers => Get("Layers", p =>
    {
        float top = Polygon(p, new Vector2(0f, 0.75f), new Vector2(0.8f, 0.35f),
            new Vector2(0f, -0.05f), new Vector2(-0.8f, 0.35f));
        float mid = Mathf.Min(Segment(p, new Vector2(-0.8f, 0.0f), new Vector2(0f, -0.4f), 0.075f),
            Segment(p, new Vector2(0f, -0.4f), new Vector2(0.8f, 0.0f), 0.075f));
        float low = Mathf.Min(Segment(p, new Vector2(-0.8f, -0.32f), new Vector2(0f, -0.72f), 0.075f),
            Segment(p, new Vector2(0f, -0.72f), new Vector2(0.8f, -0.32f), 0.075f));
        return Mathf.Min(top, Mathf.Min(mid, low));
    });

    /// <summary>Mat troi toa tia: bong do.</summary>
    public static Sprite Sun => Get("Sun", p =>
    {
        float d = Circle(p, Vector2.zero, 0.3f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = new Vector2(Mathf.Cos(i * Mathf.PI / 4f), Mathf.Sin(i * Mathf.PI / 4f));
            d = Mathf.Min(d, Segment(p, dir * 0.5f, dir * 0.74f, 0.07f));
        }

        return d;
    });

    /// <summary>Dau thang: khu rang cua.</summary>
    public static Sprite Hash => Get("Hash", p => Mathf.Min(
        Mathf.Min(Segment(p, new Vector2(-0.2f, 0.75f), new Vector2(-0.38f, -0.75f), 0.08f),
            Segment(p, new Vector2(0.38f, 0.75f), new Vector2(0.2f, -0.75f), 0.08f)),
        Mathf.Min(Segment(p, new Vector2(-0.75f, 0.28f), new Vector2(0.75f, 0.28f), 0.08f),
            Segment(p, new Vector2(-0.75f, -0.28f), new Vector2(0.75f, -0.28f), 0.08f))));

    /// <summary>Mui ten len xuong: dao truc Y.</summary>
    public static Sprite UpDown => Get("UpDown", p =>
    {
        float d = Segment(p, new Vector2(0f, -0.72f), new Vector2(0f, 0.72f), 0.08f);
        d = Mathf.Min(d, Segment(p, new Vector2(-0.32f, 0.4f), new Vector2(0f, 0.74f), 0.08f));
        d = Mathf.Min(d, Segment(p, new Vector2(0.32f, 0.4f), new Vector2(0f, 0.74f), 0.08f));
        d = Mathf.Min(d, Segment(p, new Vector2(-0.32f, -0.4f), new Vector2(0f, -0.74f), 0.08f));
        return Mathf.Min(d, Segment(p, new Vector2(0.32f, -0.4f), new Vector2(0f, -0.74f), 0.08f));
    });

    /// <summary>Ghim ban do (giot nuoc co lo tron): diem den cua nhiem vu.</summary>
    public static Sprite MapPin => Get("MapPin", p =>
    {
        float head = Circle(p, new Vector2(0f, 0.25f), 0.58f);
        float tip = Polygon(p, new Vector2(-0.5f, 0.02f), new Vector2(0.5f, 0.02f), new Vector2(0f, -0.92f));
        return Mathf.Max(Mathf.Min(head, tip), -Circle(p, new Vector2(0f, 0.25f), 0.23f));
    });

    /// <summary>Tam giac chi len (xoay de chi huong).</summary>
    public static Sprite ArrowUp => Get("ArrowUp", p =>
        Polygon(p, new Vector2(0f, 0.85f), new Vector2(0.75f, -0.6f), new Vector2(-0.75f, -0.6f)));

    /// <summary>Than bao li xi (to mau do). Dung chung voi LiXiTrim (to mau vang) de thanh bao li xi.</summary>
    public static Sprite LiXiBody => Get("LiXiBody", LiXiShape);

    /// <summary>Vien, nap gap hinh chu V va con dau tron cua bao li xi (to mau vang).</summary>
    public static Sprite LiXiTrim => Get("LiXiTrim", p =>
    {
        float outline = Mathf.Abs(LiXiShape(p)) - 0.055f;
        float flap = Mathf.Min(Segment(p, new Vector2(-0.56f, 0.5f), new Vector2(0f, 0.08f), 0.055f),
            Segment(p, new Vector2(0f, 0.08f), new Vector2(0.56f, 0.5f), 0.055f));
        float seal = Circle(p, new Vector2(0f, 0.08f), 0.24f);
        return Mathf.Min(outline, Mathf.Min(flap, seal));
    });

    /// <summary>Tam con dau tren bao li xi, theo toa do [-1, 1] cua icon.</summary>
    public static readonly Vector2 LiXiSealCenter = new Vector2(0f, 0.08f);

    private static float LiXiShape(Vector2 p) => Box(p, new Vector2(0f, -0.02f), new Vector2(0.6f, 0.86f), 0.12f);

    public static Sprite Check => Get("Check", p => Mathf.Min(
        Segment(p, new Vector2(-0.62f, 0.02f), new Vector2(-0.18f, -0.44f), 0.13f),
        Segment(p, new Vector2(-0.18f, -0.44f), new Vector2(0.66f, 0.52f), 0.13f)));

    /// <summary>Mui ten vong: khoi phuc mac dinh.</summary>
    public static Sprite Reset => Get("Reset", p =>
    {
        // Cung tron 3/4, bo trong goc phan tu tren ben trai; dau mui ten o dau ben trai
        float arc = Ring(p, Vector2.zero, 0.56f, 0.09f);
        float topLeft = Mathf.Max(p.x + 0.05f, 0.05f - p.y);
        arc = Mathf.Max(arc, -topLeft);
        float head = Polygon(p, new Vector2(-0.88f, 0.08f), new Vector2(-0.24f, 0.08f), new Vector2(-0.56f, 0.5f));
        return Mathf.Min(arc, head);
    });

    public static Sprite Close => Get("Close", p => Mathf.Min(
        Segment(p, new Vector2(-0.5f, -0.5f), new Vector2(0.5f, 0.5f), 0.12f),
        Segment(p, new Vector2(-0.5f, 0.5f), new Vector2(0.5f, -0.5f), 0.12f)));

    /// <summary>Trai tim (Mau).</summary>
    public static Sprite Heart => Get("Heart", p => Mathf.Min(
        Mathf.Min(Circle(p, new Vector2(-0.3f, 0.25f), 0.38f), Circle(p, new Vector2(0.3f, 0.25f), 0.38f)),
        Polygon(p, new Vector2(-0.66f, 0.12f), new Vector2(0f, -0.8f), new Vector2(0.66f, 0.12f))));

    /// <summary>Tia set (The luc / Stamina).</summary>
    public static Sprite Bolt => Get("Bolt", p => Mathf.Min(
        Polygon(p, new Vector2(0.22f, 0.9f), new Vector2(-0.5f, -0.1f), new Vector2(0.12f, -0.1f)),
        Polygon(p, new Vector2(-0.12f, 0.1f), new Vector2(0.5f, 0.1f), new Vector2(-0.22f, -0.9f))));

    /// <summary>Hai vach dung (nut tam dung).</summary>
    public static Sprite Pause => Get("Pause", p => Mathf.Min(
        Box(p, new Vector2(-0.3f, 0f), new Vector2(0.15f, 0.56f), 0.07f),
        Box(p, new Vector2(0.3f, 0f), new Vector2(0.15f, 0.56f), 0.07f)));

    public static Sprite CaretDown => Get("CaretDown", p =>
        Polygon(p, new Vector2(-0.62f, 0.32f), new Vector2(0.62f, 0.32f), new Vector2(0f, -0.4f)));

    public static Sprite Warning => Get("Warning", p =>
    {
        float tri = Polygon(p, new Vector2(0f, 0.86f), new Vector2(0.92f, -0.72f), new Vector2(-0.92f, -0.72f));
        float mark = Mathf.Min(Segment(p, new Vector2(0f, 0.36f), new Vector2(0f, -0.18f), 0.1f),
            Circle(p, new Vector2(0f, -0.45f), 0.11f));
        return Mathf.Max(tri, -mark);
    });

    // ------------------------------------------------------------------ hinh nen

    /// <summary>Chu nhat bo goc trang, dung Image.Type.Sliced de to mau nen nut / o.</summary>
    public static Sprite RoundRect => GetSliced("RoundRect", 64, 18f, false);

    /// <summary>Vien chu nhat bo goc (khong co nen), dung Image.Type.Sliced.</summary>
    public static Sprite RoundRectOutline => GetSliced("RoundRectOutline", 64, 18f, true);

    /// <summary>Hinh vien thuoc 2:1, dung cho nen cong tac bat/tat.</summary>
    public static Sprite Pill => Get("Pill", p => Segment(p, new Vector2(-1f, 0f), new Vector2(1f, 0f), 0.96f), 128, 64);

    public static Sprite Dot => Get("Dot", p => Circle(p, Vector2.zero, 0.96f));

    // ------------------------------------------------------------------ ve

    private static Sprite Get(string key, Func<Vector2, float> sdf, int width = Size, int height = Size)
    {
        if (cache.TryGetValue(key, out var sprite) && sprite != null)
            return sprite;

        var pixels = new Color[width * height];
        float scale = Mathf.Min(width, height) * 0.5f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var p = new Vector2((x + 0.5f - width * 0.5f) / scale, (y + 0.5f - height * 0.5f) / scale);
                float a = Mathf.Clamp01(0.5f - sdf(p) * scale);
                pixels[y * width + x] = new Color(1f, 1f, 1f, a);
            }
        }

        sprite = MakeSprite(key, pixels, width, height, Vector4.zero);
        cache[key] = sprite;
        return sprite;
    }

    private static Sprite GetSliced(string key, int size, float radius, bool outlineOnly)
    {
        if (cache.TryGetValue(key, out var sprite) && sprite != null)
            return sprite;

        const float stroke = 4f;
        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                float d = Box(p, Vector2.zero, Vector2.one * (size * 0.5f - 1f), radius);
                if (outlineOnly)
                    d = Mathf.Abs(d + stroke * 0.5f) - stroke * 0.5f;
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
        }

        float border = radius + 2f;
        sprite = MakeSprite(key, pixels, size, size, new Vector4(border, border, border, border));
        cache[key] = sprite;
        return sprite;
    }

    private static Sprite MakeSprite(string name, Color[] pixels, int width, int height, Vector4 border)
    {
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.name = "TetUIIcon_" + name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels(pixels);
        tex.Apply(false, true);

        var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        return sprite;
    }

    // ------------------------------------------------------------------ ham khoang cach

    private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    private static float Ring(Vector2 p, Vector2 c, float r, float halfThickness) =>
        Mathf.Abs((p - c).magnitude - r) - halfThickness;

    private static float Box(Vector2 p, Vector2 c, Vector2 half, float radius)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * radius;
        Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - radius;
    }

    /// <summary>Da giac loi, dinh theo chieu kim dong ho hoac nguoc lai deu duoc.</summary>
    private static float Polygon(Vector2 p, params Vector2[] points)
    {
        float area = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            area += a.x * b.y - b.x * a.y;
        }

        float sign = area > 0f ? 1f : -1f;
        float d = float.MinValue;

        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            Vector2 edge = (b - a).normalized;
            var outward = new Vector2(edge.y, -edge.x) * sign;
            d = Mathf.Max(d, Vector2.Dot(p - a, outward));
        }

        return d;
    }

    /// <summary>Ngoi sao 4 canh.</summary>
    private static float Star(Vector2 p, Vector2 c, float size)
    {
        Vector2 q = (p - c) / size;
        float d = Mathf.Sqrt(Mathf.Abs(q.x)) + Mathf.Sqrt(Mathf.Abs(q.y)) - 1f;
        return d * size * 0.5f;
    }

    private static Vector2 Rotate(Vector2 p, float angle)
    {
        float s = Mathf.Sin(angle);
        float c = Mathf.Cos(angle);
        return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
    }
}
