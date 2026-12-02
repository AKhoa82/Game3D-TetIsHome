using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(EnemyHealth))]
public class EnemyHealthBar : MonoBehaviour
{
    [SerializeField] private Canvas worldCanvas;
    [SerializeField] private Image fillImage;
    [SerializeField, Min(0f)] private float visibleDuration = 3f;

    private EnemyHealth health;
    private Camera viewCamera;
    private float hideAt;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        UpdateFill();
        SetVisible(false);
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void Start()
    {
        UpdateFill();
        if (health.IsDead || health.CurrentHealth == health.MaxHealth)
            SetVisible(false);
    }

    private void OnDisable()
    {
        if (health == null)
            return;

        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
    }

    private void LateUpdate()
    {
        if (worldCanvas == null || !worldCanvas.enabled)
            return;

        if (Time.time >= hideAt)
        {
            SetVisible(false);
            return;
        }

        if (viewCamera == null)
            viewCamera = Camera.main;
        if (viewCamera != null)
            worldCanvas.transform.rotation = viewCamera.transform.rotation;
    }

    private void OnDamaged(int amount)
    {
        UpdateFill();
        if (health.IsDead)
            return;

        hideAt = Time.time + visibleDuration;
        SetVisible(true);
    }

    private void OnDied()
    {
        UpdateFill();
        SetVisible(false);
    }

    private void UpdateFill()
    {
        if (health != null && fillImage != null)
            fillImage.fillAmount = (float)health.CurrentHealth / health.MaxHealth;
    }

    private void SetVisible(bool visible)
    {
        if (worldCanvas != null)
            worldCanvas.enabled = visible;
    }
}
