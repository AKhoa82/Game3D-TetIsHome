using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Doi anh sang cua map theo gio cua DayNightManager: goc + mau + do sang mat troi (dem thanh anh trang),
/// ambient, skybox, mau suong mu. DayNightManager tu tao khi vao map co Player; huy cung map.
/// Do sang ban ngay lay theo gia tri goc nguoi dung map da chinh, nen khong pha thiet ke anh sang cua map.
/// </summary>
[DefaultExecutionOrder(100)]
public class DayNightLighting : MonoBehaviour
{
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");

    // Mau mat troi theo do cao (-1..1), noi suy giua cac moc
    private static readonly Color DawnColor = new Color(1f, 0.58f, 0.32f);
    private static readonly Color MoonColor = new Color(0.55f, 0.66f, 1f);
    private static readonly Color NightAmbientTint = new Color(0.45f, 0.52f, 0.85f);
    private static readonly Color DuskFogTint = new Color(1f, 0.7f, 0.5f);
    private static readonly Color NightFogColor = new Color(0.04f, 0.05f, 0.11f);

    private DayNightSceneSettings settings;
    private Light sun;
    private bool createdSun;
    private float baseIntensity;
    private Color baseColor;
    private float baseYaw;
    private LightShadows baseShadows;

    private AmbientMode ambientMode;
    private Color baseAmbient, baseSky, baseEquator, baseGround;
    private float baseAmbientIntensity;
    private Color baseFog;

    private Material originalSkybox;
    private Material skyboxCopy;
    private float baseExposure = 1f;

    private float lastGiUpdate = -10f;
    private float lastGiMinutes = -1000f;
    private bool active;

    private void Start()
    {
        settings = FindFirstObjectByType<DayNightSceneSettings>();
        if (settings != null && !settings.driveLighting)
            return;

        if (settings == null)
        {
            // Gia tri mac dinh (khong them component vao scene)
            settings = gameObject.AddComponent<DayNightSceneSettings>();
        }

        sun = settings.sun != null ? settings.sun : FindSun();
        if (sun == null && settings.createSunIfMissing)
        {
            var go = new GameObject("DayNight_Sun");
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            createdSun = true;
        }

        if (sun != null)
        {
            baseIntensity = sun.intensity;
            baseColor = sun.color;
            baseYaw = sun.transform.eulerAngles.y;
            baseShadows = sun.shadows;
            RenderSettings.sun = sun;
        }

        ambientMode = RenderSettings.ambientMode;
        baseAmbient = RenderSettings.ambientLight;
        baseSky = RenderSettings.ambientSkyColor;
        baseEquator = RenderSettings.ambientEquatorColor;
        baseGround = RenderSettings.ambientGroundColor;
        baseAmbientIntensity = RenderSettings.ambientIntensity;
        baseFog = RenderSettings.fogColor;

        // Sua ban sao cua skybox, khong dong vao file material that
        originalSkybox = RenderSettings.skybox;
        if (settings.driveSkybox && originalSkybox != null && originalSkybox.HasProperty(ExposureId))
        {
            skyboxCopy = new Material(originalSkybox) { name = originalSkybox.name + " (DayNight)" };
            baseExposure = skyboxCopy.GetFloat(ExposureId);
            RenderSettings.skybox = skyboxCopy;
        }

        active = true;
        Apply(true);
    }

    private static Light FindSun()
    {
        if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional && RenderSettings.sun.isActiveAndEnabled)
            return RenderSettings.sun;

        Light best = null;
        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional || !light.isActiveAndEnabled)
                continue;
            if (best == null || light.intensity > best.intensity)
                best = light;
        }

        return best;
    }

    private void LateUpdate()
    {
        if (active)
            Apply(false);
    }

    private void Apply(bool force)
    {
        var clock = DayNightManager.Instance;
        float minutes = clock.Minutes;
        float height = DayNightManager.SunHeightAt(minutes);   // -1..1
        float night = DayNightManager.NightFactorAt(minutes);  // 0..1
        float day = 1f - night;

        // Do "vang cam" manh nhat khi mat troi sat chan troi
        float lowSun = 1f - Mathf.Clamp01(Mathf.Abs(height) / 0.35f);

        if (sun != null)
        {
            // 06:00 moc o phuong dong (0 do), 12:00 tren dinh (90), 18:00 lan (180).
            // Ban dem den chuyen thanh anh trang o phia doi dien.
            float angle = minutes / DayNightManager.MinutesPerDay * 360f - 90f;
            float pitch = height >= 0f ? angle : angle - 180f;
            // Khong de den qua sat mat dat (bong dai vo tan)
            pitch = Mathf.Clamp(Mathf.Repeat(pitch, 360f), 8f, 172f);
            sun.transform.rotation = Quaternion.Euler(pitch, baseYaw, 0f);

            float sunPart = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.35f, height));
            float moonPart = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, -0.25f, height));
            float dayIntensity = baseIntensity * settings.dayIntensityMultiplier;
            sun.intensity = dayIntensity * sunPart + baseIntensity * settings.moonIntensity * moonPart;

            Color sunColor = Color.Lerp(baseColor, DawnColor, lowSun * 0.85f);
            sun.color = height >= 0f ? sunColor : MoonColor;

            // Khoang chuyen mat troi -> mat trang: tat bong cho khoi nhay
            sun.shadows = sun.intensity < 0.02f ? LightShadows.None : baseShadows;
        }

        // Ambient
        float ambientScale = Mathf.Lerp(settings.nightAmbient, 1f, day);
        Color ambientTint = Color.Lerp(Color.white, NightAmbientTint, night);
        switch (ambientMode)
        {
            case AmbientMode.Flat:
                RenderSettings.ambientLight = baseAmbient * ambientTint * ambientScale;
                break;
            case AmbientMode.Trilight:
                RenderSettings.ambientSkyColor = baseSky * ambientTint * ambientScale;
                RenderSettings.ambientEquatorColor = Color.Lerp(baseEquator, baseEquator * DawnColor, lowSun * day) * ambientTint * ambientScale;
                RenderSettings.ambientGroundColor = baseGround * ambientTint * ambientScale;
                break;
            default:
                RenderSettings.ambientIntensity = baseAmbientIntensity * ambientScale;
                break;
        }

        // Bau troi
        if (skyboxCopy != null)
            skyboxCopy.SetFloat(ExposureId, Mathf.Lerp(baseExposure * settings.nightSkyExposure, baseExposure, day));

        // Suong mu
        if (RenderSettings.fog)
        {
            Color fog = Color.Lerp(baseFog, baseFog * DuskFogTint, lowSun * day);
            RenderSettings.fogColor = Color.Lerp(fog, NightFogColor, night);
        }

        // Ambient tu skybox chi cap nhat khi bake lai: lam toi da 2 lan / giay khi gio da doi
        if (ambientMode == AmbientMode.Skybox &&
            (force || (Time.unscaledTime - lastGiUpdate > 0.5f && Mathf.Abs(minutes - lastGiMinutes) > 2f)))
        {
            lastGiUpdate = Time.unscaledTime;
            lastGiMinutes = minutes;
            DynamicGI.UpdateEnvironment();
        }
    }

    private void OnDestroy()
    {
        if (!active)
            return;

        // Tra lai anh sang goc (map dang unload, nhung van don cho sach trong Editor)
        if (sun != null && !createdSun)
        {
            sun.intensity = baseIntensity;
            sun.color = baseColor;
            sun.shadows = baseShadows;
        }

        if (skyboxCopy != null)
        {
            if (RenderSettings.skybox == skyboxCopy)
                RenderSettings.skybox = originalSkybox;
            Destroy(skyboxCopy);
        }
    }
}
