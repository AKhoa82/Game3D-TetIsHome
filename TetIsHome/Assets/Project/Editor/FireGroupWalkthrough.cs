using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TetIsHome.FireEvacuation;
using UnityEngine;

/// <summary>Editor-only collision-checked player autopilot; never steers evacuation policies.</summary>
public static class FireGroupWalkthrough
{
    static FireIncidentController incident;
    static PlayerWaterBucket bucket;
    static PlayerMovement movement;
    static CharacterController character;
    static FireEvacuationMotor probe;
    static Interactable target;
    static readonly List<Vector3> path = new List<Vector3>();
    static int step, node, frame;
    static float stationary;
    static Vector3 progress;
    static bool pouring;
    public static bool Finished { get; private set; }
    public static float Seconds { get; private set; }
    public static Vector3 StartFeet { get; private set; }
    static Vector3 Feet => character.transform.TransformPoint(character.center - Vector3.up * character.height * .5f);
    public static void Begin(FireIncidentController owner)
    {
        incident = owner; bucket = UnityEngine.Object.FindFirstObjectByType<PlayerWaterBucket>();
        if (bucket == null) throw new InvalidOperationException("Missing actual player bucket.");
        movement = bucket.GetComponent<PlayerMovement>(); character = bucket.GetComponent<CharacterController>();
        probe = bucket.gameObject.AddComponent<FireEvacuationMotor>(); probe.enabled = false;
        probe.height = character.height; probe.radius = character.radius; probe.animator = null;
        // Controlled timing scenario starts at the incident's open courtyard approach.
        // This is a transient test pose, never saved into the Player prefab or scene.
        Vector3 preferred = owner.Residents[0].spawnAnchor.position + Vector3.right * 3;
        if (!probe.GroundAt(preferred, out float ground)) throw new InvalidOperationException("Missing local player start ground.");
        preferred.y = ground;
        if (!probe.CanStep(preferred, preferred + Vector3.right * .01f, owner.Residents[0].agent.hazards, true)) throw new InvalidOperationException("Blocked local player start.");
        Vector3 rootOffset = character.transform.position - Feet;
        character.enabled = false; character.transform.position = preferred + rootOffset; character.enabled = true; Physics.SyncTransforms();
        StartFeet = Feet;
        step = node = 0; frame = -1; stationary = 0; Finished = pouring = false; Seconds = 0;
        incident.StartIncident(); RouteTo(incident.Residents[0].agent.GetComponent<FireRescueInteractable>());
    }
    public static void Tick()
    {
        if (Finished || frame == Time.frameCount) return;
        frame = Time.frameCount;
        if (!incident.IsIncidentActive)
        {
            if (incident.SafeResidents != 3 || step < 9) throw new InvalidOperationException("Walkthrough expired at step " + step + " after " + Seconds + " seconds.");
            Finished = true; movement.SetMovementLocked(false); UnityEngine.Object.Destroy(probe); return;
        }
        Seconds = incident.ConfiguredDuration - incident.RemainingSeconds;
        if (pouring)
        {
            if (bucket.IsPouring) return;
            pouring = false; Next(); return;
        }
        if (step == 3)
        {
            if (incident.GetComponentsInChildren<FirePointInteraction>(true).Count(f => incident.IsBurning(f.gameObject)) < 3) return;
            Next(); return;
        }
        if (node < path.Count)
        {
            Vector3 direction = path[node] - Feet; direction.y = 0;
            if (direction.magnitude < .12f) { node++; stationary = 0; return; }
            float distance = Mathf.Min(movement.walkSpeed * Time.deltaTime, direction.magnitude);
            character.Move(direction.normalized * distance + Vector3.down * .02f);
            Physics.SyncTransforms();
            if (Vector3.Distance(Feet, progress) > .12f) { progress = Feet; stationary = 0; }
            else stationary += Time.deltaTime;
            if (stationary > 1.5f) RouteTo(target); // Re-plan only the test player's walk when a resident crosses it.
            return;
        }
        movement.SetMovementLocked(false);
        LookAndInteract();
        if (step < 3)
        {
            if (incident.Residents[step].State == FireResidentState.WaitingForRescue) throw new InvalidOperationException("Walking E interaction failed at NPC " + step);
            Next();
        }
        else if (step % 2 == 0)
        {
            if (!incident.HasWater || !bucket.IsHolding) throw new InvalidOperationException("Actual bucket collection failed at " + character.transform.position);
            Next();
        }
        else
        {
            if (!bucket.IsPouring) throw new InvalidOperationException("Actual throw animation rejected at " + character.transform.position + " target=" + target.name);
            pouring = true;
        }
    }
    static void LookAndInteract()
    {
        var input = bucket.GetComponent<PlayerInteraction>();
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var camera = (Camera)typeof(PlayerInteraction).GetField("playerCamera", hidden).GetValue(input);
        if (camera == null) camera = Camera.main;
        Vector3 savedPosition = camera.transform.position; Quaternion savedRotation = camera.transform.rotation;
        try
        {
            camera.transform.position = bucket.transform.position + Vector3.up * 1.4f;
            var collider = target.GetComponent<Collider>();
            camera.transform.LookAt(collider != null ? collider.bounds.center : target.transform.position);
            typeof(PlayerInteraction).GetMethod("DetectInteractable", hidden).Invoke(input, null);
            var resolved = (Interactable)typeof(PlayerInteraction).GetField("currentInteractable", hidden).GetValue(input);
            if (resolved != target) throw new InvalidOperationException("Actual look ray selected " + resolved?.name + " instead of " + target.name);
            target.Interact(bucket.gameObject);
        }
        finally { camera.transform.SetPositionAndRotation(savedPosition, savedRotation); }
    }
    static void Next()
    {
        step++; path.Clear(); node = 0;
        if (step < 3) RouteTo(incident.Residents[step].agent.GetComponent<FireRescueInteractable>());
        else if (step == 3) movement.SetMovementLocked(false);
        else if (step < 10 && step % 2 == 0) RouteTo(UnityEngine.Object.FindFirstObjectByType<WaterWellInteraction>());
        else if (step < 10) RouteTo(incident.GetComponentsInChildren<FirePointInteraction>(true).OrderBy(f => f.name).ElementAt((step - 5) / 2));
    }
    static void RouteTo(Interactable interaction)
    {
        if (interaction == null) throw new InvalidOperationException("Missing walkthrough interaction at step " + step);
        target = interaction; path.Clear(); node = 0; stationary = 0; progress = Feet;
        // No keyboard input is injected. Do not lock PlayerMovement while carrying:
        // the existing bucket intentionally cancels when another system locks movement.
        movement.SetMovementLocked(false);
        var collider = interaction.GetComponent<Collider>();
        Vector3 aim = collider != null ? collider.bounds.center : interaction.transform.position;
        var hazards = incident.Residents[0].agent.hazards;
        for (int ring = 0; ring < 3; ring++) for (int angle = 0; angle < 16; angle++)
        {
            Vector3 end = aim + Quaternion.Euler(0, angle * 22.5f, 0) * Vector3.forward * (1.5f + ring * .35f);
            end.y = incident.Residents[0].spawnAnchor.position.y;
            if (!probe.GroundAt(end, out float y)) continue; end.y = y;
            if (!probe.CanStep(end, end + Vector3.right * .01f, hazards, true)) continue;
            Vector3 origin = end + Vector3.up; Vector3 delta = aim - origin;
            if (Physics.RaycastAll(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore).Any(hit =>
                !hit.transform.IsChildOf(character.transform) && !hit.transform.IsChildOf(interaction.transform))) continue;
            if (FindRoute(Feet, end, hazards)) return;
        }
        throw new InvalidOperationException("No collision-checked player approach to " + target.name + " from " + character.transform.position + " feet=" + Feet + " capsule=" + character.center + "/" + character.height + "/" + character.radius);
    }
    static bool FindRoute(Vector3 start, Vector3 goal, FireHazardZone[] hazards)
    {
        const float cell = .45f;
        var source = Vector2Int.zero;
        var destination = new Vector2Int(Mathf.RoundToInt((goal.x - start.x) / cell), Mathf.RoundToInt((goal.z - start.z) / cell));
        int half = Mathf.Max(Mathf.Abs(destination.x), Mathf.Abs(destination.y)) + 12;
        var queue = new List<Vector2Int>(); var parent = new Dictionary<Vector2Int, Vector2Int>();
        var costs = new Dictionary<Vector2Int, int>(); var closed = new HashSet<Vector2Int>();
        var positions = new Dictionary<Vector2Int, Vector3>(); positions[source] = start;
        queue.Add(source); parent[source] = source; costs[source] = 0;
        var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        Vector3 Point(Vector2Int p)
        {
            return positions[p];
        }
        int checkedNodes = 0;
        while (queue.Count > 0 && checkedNodes++ < 7000)
        {
            int best = 0, score = int.MaxValue;
            for (int i = 0; i < queue.Count; i++)
            {
                int estimate = costs[queue[i]] + Mathf.Abs(queue[i].x - destination.x) + Mathf.Abs(queue[i].y - destination.y);
                if (estimate < score) { score = estimate; best = i; }
            }
            var current = queue[best]; queue.RemoveAt(best); closed.Add(current); Vector3 from = Point(current);
            if (Vector3.Distance(from, goal) < .6f && probe.CanStep(from, goal, hazards, true))
            {
                var cursor = current; var reverse = new List<Vector3>();
                while (cursor != source) { reverse.Add(Point(cursor)); cursor = parent[cursor]; }
                reverse.Reverse(); path.AddRange(reverse); path.Add(goal); return true;
            }
            foreach (var direction in directions)
            {
                var next = current + direction;
                int candidateCost = costs[current] + 1;
                if (closed.Contains(next) || (costs.TryGetValue(next, out int known) && known <= candidateCost) || Mathf.Abs(next.x) > half || Mathf.Abs(next.y) > half) continue;
                Vector3 to = new Vector3(start.x + next.x * cell, from.y, start.z + next.y * cell);
                if (!probe.GroundAt(to, out float ground)) continue; to.y = ground;
                if (!probe.CanStep(from, to, hazards, true)) continue;
                positions[next] = to;
                parent[next] = current; costs[next] = candidateCost; if (!queue.Contains(next)) queue.Add(next);
            }
        }
        return false;
    }
}
