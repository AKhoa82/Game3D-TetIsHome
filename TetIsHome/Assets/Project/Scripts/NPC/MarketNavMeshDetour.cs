using UnityEngine;
using UnityEngine.AI;

/// <summary>Finds a reachable side step when a market agent stops making progress.</summary>
public static class MarketNavMeshDetour
{
    public static bool TryFind(NavMeshAgent agent, Vector3 goal, int preferredSide,
        Transform personToAvoid, out Vector3 detour)
    {
        Vector3 origin = agent.transform.position;
        Vector3 forward = goal - origin;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.01f)
        {
            detour = origin;
            return false;
        }
        forward.Normalize();
        Vector3 side = new Vector3(-forward.z, 0f, forward.x);
        NavMeshPath path = new NavMeshPath();
        float[] offsets = preferredSide < 0 ? new[] { -2.5f, 2.5f, -4f, 4f } :
            new[] { 2.5f, -2.5f, 4f, -4f };
        foreach (float offset in offsets)
        {
            Vector3 candidate = origin + forward * 1.5f + side * offset;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.2f, agent.areaMask))
                continue;
            if (Vector3.Distance(hit.position, origin) < 1.2f ||
                (personToAvoid != null && Vector3.Distance(hit.position, personToAvoid.position) < 1.5f))
                continue;
            if (!NavMesh.CalculatePath(origin, hit.position, agent.areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            if (!NavMesh.CalculatePath(hit.position, goal, agent.areaMask, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                continue;
            detour = hit.position;
            return true;
        }
        detour = origin;
        return false;
    }
}
