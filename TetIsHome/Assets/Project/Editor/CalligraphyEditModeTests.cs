using System.Linq;
using NUnit.Framework;

public class CalligraphyEditModeTests
{
    private const int W = 200, H = 100;

    private static float[] Rect(int x0, int y0, int x1, int y1)
    {
        var ink = new float[W * H];
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            ink[y * W + x] = 1f;
        return ink;
    }

    [Test]
    public void BlankPaperGivesNoInput()
    {
        Assert.That(CalligraphyPreprocess.ToInput(new float[W * H], W, H), Is.Null);
    }

    [Test]
    public void InputIsCroppedCenteredAndScaled()
    {
        // Net nho o goc: sau tien xu ly phai nam giua, chiem phan lon khung 64x64
        var input = CalligraphyPreprocess.ToInput(Rect(10, 10, 49, 29), W, H);
        int n = CalligraphyPreprocess.Size;
        Assert.That(input.Length, Is.EqualTo(n * n));

        float mass = 0f, cx = 0f, cy = 0f;
        for (int row = 0; row < n; row++)
        for (int x = 0; x < n; x++)
        {
            float v = input[row * n + x];
            mass += v; cx += v * (x + 0.5f); cy += v * (row + 0.5f);
        }
        Assert.That(cx / mass, Is.EqualTo(n / 2f).Within(1f), "giua theo chieu ngang");
        Assert.That(cy / mass, Is.EqualTo(n / 2f).Within(1f), "giua theo chieu doc");
        // Net 40x20 -> canh dai chiem 1/(1+2*0.12) ~ 80% chieu rong
        int inkColumns = Enumerable.Range(0, n).Count(x => input[(n / 2) * n + x] > 0.5f);
        Assert.That(inkColumns, Is.InRange(48, 54));
    }

    [Test]
    public void TopRowOfInputIsTopOfDrawing()
    {
        // Texture2D: y = 0 o duoi. Net o nua tren (y lon) phai ra hang dau cua anh
        var ink = Rect(50, 60, 150, 99);
        for (int x = 95; x <= 105; x++) ink[0 * W + x] = 1f; // cham nho duoi day de khung cao
        var input = CalligraphyPreprocess.ToInput(ink, W, H);
        int n = CalligraphyPreprocess.Size;
        float top = 0f, bottom = 0f;
        for (int x = 0; x < n; x++) { top += input[(n / 4) * n + x]; bottom += input[(3 * n / 4) * n + x]; }
        Assert.That(top, Is.GreaterThan(bottom));
    }

    [Test]
    public void SoftmaxSumsToOne()
    {
        var p = CalligraphyClassifier.Softmax(new[] { 2f, 1f, 0.1f, -3f, 0f });
        Assert.That(p.Sum(), Is.EqualTo(1f).Within(1e-5f));
        Assert.That(p[0], Is.GreaterThan(p[1]));
    }

    [Test]
    public void CommentMatchesConfidence()
    {
        StringAssert.Contains("có hồn", CalligraphyJudge.Comment("Phúc", 0.95f));
        StringAssert.Contains("hơi run", CalligraphyJudge.Comment("Lộc", 0.8f));
        StringAssert.Contains("có tâm", CalligraphyJudge.Comment("An", 0.65f));
    }

    [Test]
    public void ModelLoadsAndGivesFiveProbabilities()
    {
        Assume.That(CalligraphyClassifier.Available, "Chua co Resources/Calligraphy/CalligraphyNet.onnx (chay tools/calligraphy/train.py)");
        var input = CalligraphyPreprocess.ToInput(Rect(20, 20, 180, 80), W, H);
        var p = CalligraphyClassifier.Classify(input);
        Assert.That(p, Is.Not.Null);
        Assert.That(p.Length, Is.EqualTo(CalligraphyLabels.Count));
        Assert.That(p.Sum(), Is.EqualTo(1f).Within(1e-3f));
    }
}
