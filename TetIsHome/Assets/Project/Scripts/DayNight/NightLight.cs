using UnityEngine;

/// <summary>
/// Gan len den long / den duong / cua so: tu sang dan khi troi toi, tat dan khi troi sang.
/// - Light con: do sang = do sang goc * muc toi.
/// - Renderer con co Emission: mau phat sang = mau goc * muc toi (dung MaterialPropertyBlock, khong sua material).
/// - nightOnlyObjects: bat khi toi, tat khi sang (vd: hieu ung lua, particle dom dom).
/// </summary>
public class NightLight : MonoBehaviour
{
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    [Tooltip("Bat sang khi do toi vuot muc nay (0 = luon sang mot chut, 1 = chi luc nua dem)")]
    [Range(0f, 1f)] public float threshold = 0.25f;
    [Tooltip("Chi bat khi la dem giao thua (30 Tet), vd: den trang tri san dinh")]
    public bool onlyOnNewYearsEve;
    [Tooltip("Do sang ban ngay (0 = tat han)")]
    [Range(0f, 1f)] public float dayLevel;
    [Tooltip("Tat/bat cac object nay theo dem")]
    public GameObject[] nightOnlyObjects;

    private Light[] lights;
    private float[] lightBase;
    private Renderer[] emissive;
    private Color[] emissionBase;
    private MaterialPropertyBlock block;
    private float shown = -1f;

    private void Awake()
    {
        lights = GetComponentsInChildren<Light>(true);
        lightBase = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            lightBase[i] = lights[i].intensity;

        var renderers = GetComponentsInChildren<Renderer>(true);
        var list = new System.Collections.Generic.List<Renderer>();
        var colors = new System.Collections.Generic.List<Color>();
        foreach (var r in renderers)
        {
            var mat = r.sharedMaterial;
            if (mat == null || !mat.HasProperty(EmissionId) || !mat.IsKeywordEnabled("_EMISSION"))
                continue;
            list.Add(r);
            colors.Add(mat.GetColor(EmissionId));
        }

        emissive = list.ToArray();
        emissionBase = colors.ToArray();
        block = new MaterialPropertyBlock();
    }

    private DayNightSceneSettings sceneSettings;
    private bool settingsChecked;

    private void Update()
    {
        var clock = DayNightManager.Instance;
        if (!settingsChecked)
        {
            settingsChecked = true;
            sceneSettings = FindFirstObjectByType<DayNightSceneSettings>();
        }

        float target;
        if (sceneSettings != null && sceneSettings.alwaysMidnight)
            target = 1f; // scene ket thuc: luon la dem giao thua
        else if (onlyOnNewYearsEve && !clock.IsNewYearsEve)
            target = dayLevel;
        else
            target = Mathf.Lerp(dayLevel, 1f, Mathf.InverseLerp(threshold, Mathf.Min(1f, threshold + 0.25f), clock.NightFactor));

        if (Mathf.Abs(target - shown) < 0.002f)
            return;
        shown = target;

        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            lights[i].intensity = lightBase[i] * shown;
            lights[i].enabled = shown > 0.01f;
        }

        for (int i = 0; i < emissive.Length; i++)
        {
            if (emissive[i] == null) continue;
            emissive[i].GetPropertyBlock(block);
            block.SetColor(EmissionId, emissionBase[i] * shown);
            emissive[i].SetPropertyBlock(block);
        }

        if (nightOnlyObjects != null)
        {
            bool on = shown > 0.5f;
            foreach (var go in nightOnlyObjects)
            {
                if (go != null && go.activeSelf != on)
                    go.SetActive(on);
            }
        }
    }
}
