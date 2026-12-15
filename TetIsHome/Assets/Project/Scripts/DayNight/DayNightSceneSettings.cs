using UnityEngine;

/// <summary>
/// Tuy chinh Day/Night cho rieng mot map (khong bat buoc). Dat 1 cai bat ky dau trong scene.
/// Khong co component nay thi DayNightLighting tu tim den Directional sang nhat lam mat troi.
/// </summary>
public class DayNightSceneSettings : MonoBehaviour
{
    [Tooltip("Tat = map nay giu nguyen anh sang goc (vd: canh trong nha, cinematic)")]
    public bool driveLighting = true;

    [Tooltip("Den dong vai mat troi / mat trang (de trong = tu tim)")]
    public Light sun;

    [Tooltip("Map khong co den Directional thi tu tao mot cai")]
    public bool createSunIfMissing = true;

    [Tooltip("Luon la nua dem giao thua (23:59), khong theo dong ho. Dung cho scene ket thuc 07_Ending.")]
    public bool alwaysMidnight;

    [Header("NPC")]
    [Tooltip("Gio NPC cua map nay ve nha (phut tu 00:00, vd 960 = 16:00). -1 = theo gio chung cua DayNightManager (20:00).")]
    [Range(-1f, 1439f)] public float npcHomeMinutes = -1f;

    /// <summary>Gio NPC ve nha cho map nay (-1 = dung gio chung).</summary>
    public static float NpcHomeMinutesFor(DayNightSceneSettings settings) =>
        settings != null && settings.npcHomeMinutes >= 0f ? settings.npcHomeMinutes : -1f;

    /// <summary>Gio dung de chieu sang map nay.</summary>
    public static float MinutesFor(DayNightSceneSettings settings)
    {
        return settings != null && settings.alwaysMidnight ? DayNightManager.MinutesPerDay - 1f : DayNightManager.Instance.Minutes;
    }

    [Header("Do sang")]
    [Tooltip("Nhan do sang mat troi buoi trua (1 = giu nhu luc dung map)")]
    [Min(0f)] public float dayIntensityMultiplier = 1f;
    [Tooltip("Do sang anh trang so voi do sang mat troi goc")]
    [Range(0f, 1f)] public float moonIntensity = 0.18f;
    [Tooltip("Do sang moi truong (ambient) luc nua dem, so voi ban ngay")]
    [Range(0f, 1f)] public float nightAmbient = 0.28f;

    [Header("Bau troi")]
    [Tooltip("Doi do sang skybox (_Exposure) theo gio")]
    public bool driveSkybox = true;
    [Range(0f, 1f)] public float nightSkyExposure = 0.12f;

    [Header("Den long (LanternNightGlow)")]
    [Tooltip("Tu thap den long trong map khi troi toi (object co ten chua 'lantern' / 'den long')")]
    public bool autoLanternGlow = true;
    [Tooltip("Bat dau sang khi do toi vuot muc nay")]
    [Range(0f, 1f)] public float lanternThreshold = 0.25f;
    [Tooltip("Do phat sang cua vo den (chi vung do / cam / vang tren texture)")]
    [Min(0f)] public float lanternEmission = 1.6f;
    [Tooltip("Do sang den diem tu them")]
    [Min(0f)] public float lanternLightIntensity = 2.2f;
}
