using UnityEngine;
using UnityEngine.AI;
using Unity.MLAgents.Policies;

/// <summary>Isolated training arena. The target position is used for reward, never observations.</summary>
public sealed class WildDogSearchTraining : MonoBehaviour
{
    public Transform target;
    public float episodeSeconds = 18f;
    public float arenaHalfSize = 9f;
    public float soundError = 2.5f;
    public int successes { get; private set; }
    public int failures { get; private set; }
    private int episode;
    private int evaluationEpisodes;

    private void Awake()
    {
        foreach (string argument in System.Environment.GetCommandLineArgs())
        {
            if (argument.StartsWith("--wild-dog-eval="))
                int.TryParse(argument.Substring("--wild-dog-eval=".Length), out evaluationEpisodes);
            if (argument == "--wild-dog-baseline")
            {
                var behavior = FindFirstObjectByType<BehaviorParameters>();
                if (behavior != null) behavior.BehaviorType = BehaviorType.HeuristicOnly;
            }
        }
        if (evaluationEpisodes > 0)
        {
            Random.InitState(42817);
            Time.timeScale = 10f;
        }
    }

    public void ResetEpisode(WildDogSearchAgent dog)
    {
        if (target == null) return;
        episode++;
        Vector3 dogPosition = RandomPoint();
        Vector3 targetPosition = RandomPoint();
        for (int i = 0; i < 12 && Vector3.Distance(dogPosition, targetPosition) < 4f; i++)
            targetPosition = RandomPoint();
        dog.GetComponent<NavMeshAgent>().Warp(dogPosition);
        target.position = targetPosition;
        Vector2 error = Random.insideUnitCircle * soundError;
        dog.BeginSearch(targetPosition + new Vector3(error.x, 0f, error.y), 0.7f);
        if (episode % 100 == 0)
            Debug.Log($"WildDogSearch episodes={episode} found={successes} missed={failures}");
    }

    private Vector3 RandomPoint()
    {
        for (int i = 0; i < 30; i++)
        {
            Vector3 point = transform.position + new Vector3(Random.Range(-arenaHalfSize, arenaHalfSize), 0f,
                Random.Range(-arenaHalfSize, arenaHalfSize));
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 1f, NavMesh.AllAreas)) return hit.position;
        }
        return transform.position;
    }

    public bool CanSeeTarget(Vector3 dogPosition)
    {
        if (target == null || Vector3.Distance(dogPosition, target.position) > 7f) return false;
        Vector3 origin = dogPosition + Vector3.up * 0.8f;
        Vector3 aim = target.position + Vector3.up * 0.8f - origin;
        return Physics.Raycast(origin, aim.normalized, out RaycastHit hit, aim.magnitude + 0.1f,
            ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.root == target;
    }
    public void RecordSuccess() { successes++; FinishEvaluationIfReady(); }
    public void RecordFailure() { failures++; FinishEvaluationIfReady(); }

    private void FinishEvaluationIfReady()
    {
        if (evaluationEpisodes <= 0 || successes + failures < evaluationEpisodes) return;
        Debug.Log($"WILD_DOG_EVAL episodes={evaluationEpisodes} found={successes} missed={failures} " +
            $"success_rate={(float)successes / evaluationEpisodes:0.000}");
        Application.Quit();
    }
}
