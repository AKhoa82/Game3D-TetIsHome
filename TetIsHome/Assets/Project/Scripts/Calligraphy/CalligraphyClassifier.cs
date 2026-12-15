using UnityEngine;
using Unity.InferenceEngine;

/// <summary>
/// Chay model CalligraphyNet (Resources/Calligraphy/CalligraphyNet.onnx, train bang tools/calligraphy/train.py)
/// bang Unity Inference Engine tren CPU. Dau vao: 64x64 tu CalligraphyPreprocess.ToInput.
/// Dau ra: xac suat cho 5 chu theo thu tu CalligraphyLabels.
/// Khong co model / loi -> Classify tra null (ong do quay ve cach chon chu cu).
/// </summary>
public static class CalligraphyClassifier
{
    private const string ModelResource = "Calligraphy/CalligraphyNet";
    private static Worker worker;
    private static bool failed;

    public static bool Available => EnsureWorker();

    public static float[] Classify(float[] input)
    {
        if (input == null || input.Length != CalligraphyPreprocess.Size * CalligraphyPreprocess.Size || !EnsureWorker())
            return null;

        try
        {
            using var tensor = new Tensor<float>(
                new TensorShape(1, 1, CalligraphyPreprocess.Size, CalligraphyPreprocess.Size), input);
            worker.Schedule(tensor);
            var output = worker.PeekOutput() as Tensor<float>;
            if (output == null)
                return null;
            float[] logits = output.DownloadToArray();
            return Softmax(logits);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Calligraphy] Loi chay model: " + e.Message);
            return null;
        }
    }

    public static float[] Softmax(float[] logits)
    {
        float max = float.MinValue;
        foreach (float v in logits) max = Mathf.Max(max, v);
        var p = new float[logits.Length];
        float sum = 0f;
        for (int i = 0; i < logits.Length; i++) { p[i] = Mathf.Exp(logits[i] - max); sum += p[i]; }
        for (int i = 0; i < p.Length; i++) p[i] /= sum;
        return p;
    }

    private static bool EnsureWorker()
    {
        if (worker != null) return true;
        if (failed) return false;

        var asset = Resources.Load<ModelAsset>(ModelResource);
        if (asset == null)
        {
            failed = true;
            Debug.LogWarning("[Calligraphy] Chua co model Resources/" + ModelResource + ".onnx -> ong do chi cho chon chu");
            return false;
        }
        try
        {
            worker = new Worker(ModelLoader.Load(asset), Unity.InferenceEngine.DeviceType.CPU); // UnityEngine cung co DeviceType
            Application.quitting += Release;
            return true;
        }
        catch (System.Exception e)
        {
            failed = true;
            Debug.LogWarning("[Calligraphy] Khong nap duoc model: " + e.Message);
            return false;
        }
    }

    private static void Release()
    {
        worker?.Dispose();
        worker = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Release();
        failed = false;
    }
}
