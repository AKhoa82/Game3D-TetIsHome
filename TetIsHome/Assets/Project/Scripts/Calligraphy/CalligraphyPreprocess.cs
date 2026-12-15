using UnityEngine;

/// <summary>
/// Bien net viet (mat na muc) thanh dau vao model: cat khung bao net muc, dua ve hinh vuong co le,
/// thu nho ve Size x Size bang trung binh dien tich. Muc = 1, giay = 0.
/// tools/calligraphy/preprocess.py lam DUNG Y HET (du lieu tong hop tu font cung qua buoc nay).
/// </summary>
public static class CalligraphyPreprocess
{
    public const int Size = 64;
    /// <summary>Le quanh net chu, theo ti le canh dai nhat cua khung bao.</summary>
    public const float MarginRatio = 0.12f;

    /// <summary>
    /// ink: mang w*h, gia tri 0..1 (hang 0 = dong DUOI cung, nhu Texture2D).
    /// Tra ve Size*Size, hang 0 = dong TREN cung (nhu anh PNG / numpy), null neu chua co net nao.
    /// </summary>
    public static float[] ToInput(float[] ink, int w, int h)
    {
        int minX = w, minY = h, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (ink[y * w + x] < 0.5f) continue;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
        if (maxX < 0)
            return null;

        float boxW = maxX - minX + 1, boxH = maxY - minY + 1;
        float side = Mathf.Max(boxW, boxH) * (1f + 2f * MarginRatio);
        float cx = (minX + maxX + 1) * 0.5f, cy = (minY + maxY + 1) * 0.5f;
        float x0 = cx - side * 0.5f, y0 = cy - side * 0.5f;
        float step = side / Size;

        var output = new float[Size * Size];
        // Lay mau day dac (4x4 diem moi o) roi trung binh -> giong area resize cua preprocess.py
        const int sub = 4;
        for (int oy = 0; oy < Size; oy++)
        for (int ox = 0; ox < Size; ox++)
        {
            float sum = 0f;
            for (int sy = 0; sy < sub; sy++)
            for (int sx = 0; sx < sub; sx++)
            {
                float px = x0 + (ox + (sx + 0.5f) / sub) * step;
                float py = y0 + (oy + (sy + 0.5f) / sub) * step;
                int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
                if (ix >= 0 && iy >= 0 && ix < w && iy < h)
                    sum += ink[iy * w + ix];
            }
            // Texture: y tang len tren; anh dau ra: hang 0 o tren
            output[(Size - 1 - oy) * Size + ox] = sum / (sub * sub);
        }
        return output;
    }

    /// <summary>Anh xam Size x Size (muc trang tren nen den) de luu PNG du lieu / xem truoc.</summary>
    public static Texture2D ToTexture(float[] input)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var px = new Color32[Size * Size];
        for (int row = 0; row < Size; row++)
        for (int x = 0; x < Size; x++)
        {
            byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(input[row * Size + x]) * 255f);
            px[(Size - 1 - row) * Size + x] = new Color32(v, v, v, 255); // Texture2D: hang 0 o duoi
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
