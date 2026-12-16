using UnityEngine;

namespace TetIsHome.FireEvacuation
{
    public sealed class FireEvacuationDiagnostics : MonoBehaviour
    {
        public FireEvacuationController controller;
        string inferenceError;
        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }
        void OnLog(string message, string trace, LogType type)
        {
            if (controller == null || controller.Mode != "PPO" || (type != LogType.Error && type != LogType.Exception)) return;
            if (trace.Contains("Unity.MLAgents") || trace.Contains("Unity.InferenceEngine")) inferenceError = message;
        }
        void Update()
        {
            if (inferenceError == null || controller == null) return;
            string reason = inferenceError;
            inferenceError = null;
            controller.ReportInferenceError(reason);
        }
        void OnGUI()
        {
            if (controller == null || !controller.debugAI) return;
            GUI.Box(new Rect(12, 12, 400, 125), "Fire Evacuation Debug");
            GUI.Label(new Rect(24, 37, 380, 85), "Mode: " + controller.Mode +
                " | Time: " + (controller.agent != null ? controller.agent.Elapsed.ToString("F1") : "0") + "s\nFallback: " + controller.UsedFallback +
                "\n" + controller.FallbackReason);
        }
        void OnDrawGizmos()
        {
            if (controller == null || !controller.debugAI || controller.agent == null) return;
            Gizmos.color = Color.green;
            if (controller.safeZone != null) Gizmos.DrawWireSphere(controller.safeZone.transform.position, controller.safeZone.radius);
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(controller.agent.transform.position + Vector3.up * .6f, controller.agent.Motor.Velocity.normalized * 1.5f);
            Gizmos.color = Color.red;
            foreach (var hazard in controller.agent.hazards)
                if (hazard != null && hazard.Burning) Gizmos.DrawWireSphere(hazard.WorldCenter, hazard.radius);
        }
    }
}
