using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Doi bau troi dem cua scene 07_Ending theo ket thuc dang chieu. Nen troi luon xanh dem (23:59 giao thua);
/// A trong nhieu sao, B diu, C sam hon va nhieu may.
/// Chi lam khi skybox cua scene dung shader TetIsHome/NightSky (gan bang menu Tools/TetIsHome/Ending/Bau troi dem).
/// Sua mot BAN SAO material (khong dong vao file .mat). Trang dat lech phai, phia tren khung hinh camera.
/// </summary>
public static class EndingSky
{
    public const string ShaderName = "TetIsHome/NightSky";

    // Trang: lech phai / cao so voi huong camera nhin (do)
    private const float MoonYawOffset = 24f;
    private const float MoonElevation = 22f;

    private static Material instance;
    private static Color baseGlow;
    private static float baseGlowStrength;

    /// <summary>Phao hoa no: chan troi loe theo mau phao (amount 1 -> 0 do EndingAtmosphere giam dan).</summary>
    public static void Flash(Color color, float amount)
    {
        if (instance == null)
            return;
        instance.SetColor("_GlowColor", Color.Lerp(baseGlow, color, Mathf.Clamp01(amount)));
        instance.SetFloat("_GlowStrength", baseGlowStrength + 0.9f * amount);
    }

    private struct Preset
    {
        public Color zenith, horizon, glow, cloud, moon;
        public float glowStrength, starDensity, starBrightness, moonBrightness, cloudCover;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        instance = null;
        EndingSequence.OnSequenceStarted -= Apply;
        EndingSequence.OnSequenceStarted += Apply;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void Apply(EndingType ending)
    {
        if (SceneManager.GetActiveScene().name != EndingManager.EndingSceneName)
            return;
        var sky = RenderSettings.skybox;
        if (sky == null || sky.shader == null || sky.shader.name != ShaderName)
            return;

        if (instance == null || sky != instance)
        {
            instance = new Material(sky) { name = sky.name + " (" + ending + ")" };
            RenderSettings.skybox = instance;
        }

        var p = PresetFor(ending);
        instance.SetColor("_ZenithColor", p.zenith);
        instance.SetColor("_HorizonColor", p.horizon);
        instance.SetColor("_GlowColor", p.glow);
        instance.SetFloat("_GlowStrength", p.glowStrength);
        instance.SetFloat("_StarDensity", p.starDensity);
        instance.SetFloat("_StarBrightness", p.starBrightness);
        instance.SetColor("_MoonColor", p.moon);
        instance.SetFloat("_MoonBrightness", p.moonBrightness);
        instance.SetColor("_CloudColor", p.cloud);
        instance.SetFloat("_CloudCover", p.cloudCover);
        instance.SetVector("_MoonDir", MoonDirection());
        baseGlow = p.glow;
        baseGlowStrength = p.glowStrength;

        DynamicGI.UpdateEnvironment();
    }

    /// <summary>Trang nam trong khung hinh: lay huong camera dang nhin, lech phai va nang len.</summary>
    private static Vector4 MoonDirection()
    {
        // "Ending Camera" cua scene khong gan tag MainCamera: lay camera dang bat dau tien
        var cam = Camera.main;
        if (cam == null)
        {
            foreach (var c in Camera.allCameras)
            {
                if (c.gameObject.scene == SceneManager.GetActiveScene())
                {
                    cam = c;
                    break;
                }
            }
        }
        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        Vector3 dir = Quaternion.Euler(-MoonElevation, yaw + MoonYawOffset, 0f) * Vector3.forward;
        return new Vector4(dir.x, dir.y, dir.z, 0f);
    }

    // Moi ket thuc deu la 23:59 dem giao thua: nen troi LUON xanh dem; chi khac sao / may / trang / quang chan troi.
    private static readonly Color NightZenith = new Color(0.012f, 0.035f, 0.13f);
    private static readonly Color NightHorizon = new Color(0.06f, 0.13f, 0.32f);

    private static Preset PresetFor(EndingType ending)
    {
        switch (ending)
        {
            case EndingType.A: // Tet tron ven: troi xanh trong, nhieu sao, trang sang, chan troi am rat nhe (den long)
                return new Preset
                {
                    zenith = NightZenith, horizon = NightHorizon,
                    glow = new Color(0.95f, 0.55f, 0.28f), glowStrength = 0.12f,
                    starDensity = 0.45f, starBrightness = 1.5f,
                    moon = new Color(1f, 0.96f, 0.86f), moonBrightness = 1.8f,
                    cloud = new Color(0.07f, 0.11f, 0.22f), cloudCover = 0.12f
                };
            case EndingType.B: // Tet binh yen: troi xanh, sao vua, may mong
                return new Preset
                {
                    zenith = NightZenith * 0.92f, horizon = NightHorizon * 0.9f,
                    glow = new Color(0.55f, 0.55f, 0.65f), glowStrength = 0.05f,
                    starDensity = 0.35f, starBrightness = 1.2f,
                    moon = new Color(0.95f, 0.96f, 0.9f), moonBrightness = 1.4f,
                    cloud = new Color(0.06f, 0.10f, 0.20f), cloudCover = 0.3f
                };
            default: // Tet vang: van xanh dem nhung sam hon, may xanh xam phu nhieu, it sao, trang mo
                return new Preset
                {
                    zenith = NightZenith * 0.7f, horizon = NightHorizon * 0.68f,
                    glow = new Color(0.4f, 0.45f, 0.6f), glowStrength = 0f,
                    starDensity = 0.15f, starBrightness = 0.7f,
                    moon = new Color(0.8f, 0.85f, 0.95f), moonBrightness = 0.75f,
                    cloud = new Color(0.05f, 0.075f, 0.15f), cloudCover = 0.6f
                };
        }
    }

    private static void OnSceneUnloaded(Scene scene)
    {
        if (instance == null || scene.name != EndingManager.EndingSceneName)
            return;
        Object.Destroy(instance);
        instance = null;
    }
}
