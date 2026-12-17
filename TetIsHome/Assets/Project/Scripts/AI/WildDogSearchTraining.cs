using UnityEngine;
using UnityEngine.AI;
using Unity.MLAgents.Policies;

/// <summary>Isolated training arena. The target position is used for reward, never observations.</summary>
public sealed class WildDogSearchTraining : MonoBehaviour
{
    public Transform target;
    public float episodeSeconds = 18f;
    public float arenaHalfSize = 9f;
    public float soundError = 5f;
    public float sightRange = 2.5f;
    public int successes { get; private set; }
    public int failures { get; private set; }
    private int episode;
    private int evaluationEpisodes;
    private WildDogSearchAgent currentDog;
    private float initialTargetDistance;
    public bool IsEvaluation => evaluationEpisodes > 0;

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
        currentDog = dog;
        initialTargetDistance = Vector3.Distance(dog.transform.position, targetPosition);
        Vector2 error = Random.insideUnitCircle * soundError;
        Vector3 soundPoint = targetPosition + new Vector3(error.x, 0f, error.y);
        dog.BeginSearch(soundPoint, 0.7f);
        if (evaluationEpisodes > 0)
            Debug.Log($"WILD_DOG_START episode={episode} dog={dog.transform.position.ToString("F3")} " +
                $"target={targetPosition.ToString("F3")} sound={soundPoint.ToString("F3")}");
        if (evaluationEpisodes > 0 && episode == 1)
        {
            var mesh = NavMesh.CalculateTriangulation();
            Debug.Log($"WILD_DOG_NAV vertices={mesh.vertices.Length} triangles={mesh.indices.Length / 3} " +
                $"dog={dog.transform.position} area_mask={dog.GetComponent<NavMeshAgent>().areaMask}");
        }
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
        if (target == null || Vector3.Distance(dogPosition, target.position) > sightRange) return false;
        Vector3 origin = dogPosition + Vector3.up * 0.8f;
        Vector3 aim = target.position + Vector3.up * 0.8f - origin;
        return Physics.Raycast(origin, aim.normalized, out RaycastHit hit, aim.magnitude + 0.1f,
            ~0, QueryTriggerInteraction.Ignore) && hit.collider.transform.root == target;
    }
    public void RecordSuccess() { successes++; LogEvaluationEpisode(true); FinishEvaluationIfReady(); }
    public void RecordFailure() { failures++; LogEvaluationEpisode(false); FinishEvaluationIfReady(); }

    private void LogEvaluationEpisode(bool found)
    {
        if (evaluationEpisodes <= 0 || currentDog == null) return;
        Debug.Log($"WILD_DOG_EP episode={episode} found={found} initial_distance={initialTargetDistance:0.00} " +
            $"final_distance={Vector3.Distance(currentDog.transform.position, target.position):0.00} " +
            $"travelled={currentDog.distanceTravelled:0.00} actions={currentDog.actionsTaken} " +
            $"idle={currentDog.idleActions} sampled={currentDog.sampledDestinations} " +
            $"accepted={currentDog.acceptedDestinations} on_navmesh={currentDog.GetComponent<NavMeshAgent>().isOnNavMesh}");
    }

    private void FinishEvaluationIfReady()
    {
        if (evaluationEpisodes <= 0 || successes + failures < evaluationEpisodes) return;
        Debug.Log($"WILD_DOG_EVAL episodes={evaluationEpisodes} found={successes} missed={failures} " +
            $"success_rate={(float)successes / evaluationEpisodes:0.000}");
        Application.Quit();
    }
}
