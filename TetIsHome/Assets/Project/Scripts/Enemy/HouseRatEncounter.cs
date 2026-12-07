using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class HouseRatEncounter : MonoBehaviour
{
    [Header("Rats and locations")]
    [SerializeField] private HouseRatAI ratPrefab;
    [SerializeField] private Material[] ratMaterials;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private Transform[] fenceTargets;
    [SerializeField, Min(1)] private int minRats = 1;
    [SerializeField, Min(1)] private int maxRats = 2;
    [SerializeField, Min(1)] private int maxVisits = 3;

    [Header("Timing in seconds")]
    [SerializeField] private Vector2 firstVisitDelay = new Vector2(20f, 35f);
    [SerializeField] private Vector2 visitDuration = new Vector2(35f, 50f);
    [SerializeField] private Vector2 timeBetweenVisits = new Vector2(60f, 90f);
    [SerializeField, Min(1f)] private float retryDelay = 8f;

    [Header("Appear and leave out of sight")]
    [SerializeField, Min(0f)] private float playerDistance = 6.5f;

    private readonly List<HouseRatAI> activeRats = new List<HouseRatAI>();
    private readonly List<(int index, Vector3 position)> availableSpawns =
        new List<(int index, Vector3 position)>();
    private PlayerMovement player;
    private float nextVisitAt;
    private float visitEndsAt;
    private int visitsStarted;

    private void Start()
    {
        nextVisitAt = Time.time + RandomDelay(firstVisitDelay);
    }

    private void Update()
    {
        if (activeRats.Count > 0)
        {
            activeRats.RemoveAll(rat => rat == null || rat.State == HouseRatAI.RatState.Captured);
            if (activeRats.Count == 0)
            {
                nextVisitAt = Time.time + RandomDelay(timeBetweenVisits);
                return;
            }
        }

        if (activeRats.Count > 0)
        {
            if (Time.time < visitEndsAt || !CanLeave())
                return;

            foreach (HouseRatAI rat in activeRats)
                if (rat != null)
                    Destroy(rat.gameObject);
            activeRats.Clear();
            nextVisitAt = Time.time + RandomDelay(timeBetweenVisits);
            return;
        }

        if ((visitsStarted >= maxVisits && !BanhChungWorkstation.AnyCakeAtRisk) ||
            Time.time < nextVisitAt)
            return;

        if (!TryStartVisit())
            nextVisitAt = Time.time + retryDelay;
    }

    private bool TryStartVisit()
    {
        if (ratPrefab == null || spawnPoints == null || spawnPoints.Length == 0)
            return false;

        if (player == null)
            player = FindFirstObjectByType<PlayerMovement>();

        var prefabAgent = ratPrefab.GetComponent<NavMeshAgent>();
        if (prefabAgent == null)
            return false;

        var filter = new NavMeshQueryFilter
        {
            agentTypeID = prefabAgent.agentTypeID,
            areaMask = prefabAgent.areaMask
        };

        availableSpawns.Clear();
        for (int i = 0; i < spawnPoints.Length; i++)
        {
            Transform point = spawnPoints[i];
            float minimumDistance = BanhChungWorkstation.AnyCakeAtRisk ? 3.5f : playerDistance;
            if (point == null || TooCloseToPlayer(point.position, minimumDistance) ||
                !NavMesh.SamplePosition(point.position, out NavMeshHit hit, 0.75f, filter))
                continue;
            availableSpawns.Add((i, hit.position));
        }

        int minimum = Mathf.Max(1, minRats);
        if (availableSpawns.Count < minimum)
            return false;

        for (int i = availableSpawns.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            (availableSpawns[i], availableSpawns[swap]) =
                (availableSpawns[swap], availableSpawns[i]);
        }

        int count = Random.Range(minimum,
            Mathf.Min(Mathf.Max(minimum, maxRats), availableSpawns.Count) + 1);
        for (int i = 0; i < count; i++)
        {
            var spawn = availableSpawns[i];
            HouseRatAI rat = Instantiate(ratPrefab, spawn.position,
                spawnPoints[spawn.index].rotation, transform);
            Material selectedMaterial = null;
            if (ratMaterials != null && ratMaterials.Length > 0)
            {
                selectedMaterial = ratMaterials[Random.Range(0, ratMaterials.Length)];
                SkinnedMeshRenderer mesh = rat.GetComponentInChildren<SkinnedMeshRenderer>();
                if (selectedMaterial != null && mesh != null)
                    mesh.sharedMaterial = selectedMaterial;
            }
            rat.ConfigurePatrol(patrolPoints, spawn.index);
            rat.ConfigureEscape(fenceTargets);
            rat.name = "HouseRat_Visit_" + (visitsStarted + 1) + "_" + (i + 1);
            activeRats.Add(rat);
            Debug.Log($"[HouseRatEncounter] Chuột {rat.name} xuất hiện tại " +
                      $"{spawnPoints[spawn.index].name}, tọa độ {spawn.position}, " +
                      $"màu {(selectedMaterial != null ? selectedMaterial.name : "mặc định")}.", rat);
        }

        visitsStarted++;
        visitEndsAt = Time.time + RandomDelay(visitDuration);
        return true;
    }

    private bool CanLeave()
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerMovement>();

        foreach (HouseRatAI rat in activeRats)
            if (rat != null && (rat.IsSabotaging || rat.State == HouseRatAI.RatState.Flee ||
                                TooCloseToPlayer(rat.transform.position) ||
                                IsOnScreen(rat.transform.position)))
                return false;
        return true;
    }

    private static bool IsOnScreen(Vector3 position)
    {
        Camera camera = Camera.main;
        if (camera == null)
            return false;

        Vector3 viewport = camera.WorldToViewportPoint(position + Vector3.up * 0.3f);
        return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f &&
               viewport.y >= 0f && viewport.y <= 1f;
    }

    private bool TooCloseToPlayer(Vector3 position, float distance)
    {
        return player != null &&
               (player.transform.position - position).sqrMagnitude < distance * distance;
    }

    private bool TooCloseToPlayer(Vector3 position) => TooCloseToPlayer(position, playerDistance);

    private static float RandomDelay(Vector2 range)
    {
        return Random.Range(Mathf.Max(0f, range.x), Mathf.Max(0f, range.y, range.x));
    }
}
