
using UnityEngine;

[RequireComponent(typeof(WildDogAI))]
public class DogFeedingVisual : MonoBehaviour
{
    [Header("Food Visual Settings")]
    [SerializeField] private GameObject foodPrefab;
    [SerializeField] private Transform foodSpawnPoint;

    [Header("Ground Settings")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundOffset = 0.01f;

    private WildDogAI dog;
    private GameObject currentFood;
    private float removeFoodAt;

    private void Awake()
    {
        dog = GetComponent<WildDogAI>();
    }

    public void ShowFood(float duration)
    {
        if (dog == null) dog = GetComponent<WildDogAI>();
        if (!isActiveAndEnabled || dog == null || !dog.IsEating) return;
        if (foodPrefab == null || foodSpawnPoint == null)
        {
            Debug.LogWarning("[DogFeedingVisual] Missing Food Prefab or Food Spawn Point on " + name, this);
            return;
        }

        ClearFood();

        Vector3 position = foodSpawnPoint.position;

        RaycastHit[] hits = Physics.RaycastAll(
            position + Vector3.up * 0.5f,
            Vector3.down,
            2f,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        float nearestDistance = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<WildDogAI>() != null)
                continue;

            if (hit.collider.GetComponentInParent<PlayerMovement>() != null)
                continue;

            if (hit.normal.y < 0.5f)
                continue;

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                position = hit.point;
            }
        }

        if (nearestDistance == float.MaxValue)
        {
            Debug.LogWarning("[DogFeedingVisual] No ground below FoodSpawnPoint on " + name + "; food was not spawned.", this);
            return;
        }

        currentFood = Instantiate(
            foodPrefab,
            position,
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f)
        );

        // Can day model sat mat dat.
        Renderer[] renderers =
            currentFood.GetComponentsInChildren<Renderer>();

        if (renderers.Length > 0)
        {
            float lowestY = renderers[0].bounds.min.y;

            foreach (Renderer r in renderers)
            {
                lowestY = Mathf.Min(
                    lowestY,
                    r.bounds.min.y
                );
            }

            currentFood.transform.position += Vector3.up *
                (position.y - lowestY + groundOffset);
        }

        removeFoodAt = Time.time + duration;
        Debug.Log("[DogFeedingVisual] Spawned food for " + name + " at " + currentFood.transform.position + " for " + duration + " seconds.", this);
    }

    private void LateUpdate()
    {
        if (currentFood == null)
            return;

        if (Time.time >= removeFoodAt ||
            dog == null || !dog.IsEating)
        {
            ClearFood();
        }
    }

    public void ClearFood()
    {
        if (currentFood != null)
        {
            currentFood.SetActive(false);
            if (Application.isPlaying) Destroy(currentFood);
            else DestroyImmediate(currentFood);
            currentFood = null;
        }
    }

    private void OnDisable()
    {
        ClearFood();
    }
}
