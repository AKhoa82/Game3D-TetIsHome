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
}
