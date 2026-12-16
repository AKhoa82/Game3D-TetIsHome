using UnityEngine;

namespace TetIsHome.FireEvacuation
{
    public sealed class FireEvacuationDiagnostics : MonoBehaviour
    {
        public FireEvacuationController controller;
        string inferenceError;
        Rect window;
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
            if (UIState.IsMenuOpen) return;
            var incident = controller.incident;
            if (incident != null && incident.HasResidentGroup && incident.Residents[0] != controller) return;
            float height = incident != null && incident.HasResidentGroup ? 45 + incident.TotalResidents * 49 : 125;
            if (window.width == 0) window = new Rect(12, Mathf.Max(300, Screen.height - height - 16), 430, height);
            window = GUI.Window(GetInstanceID(), window, _ =>
            {
                if (incident != null && incident.HasResidentGroup)
                {
                    int row = 0;
                    foreach (var npc in incident.Residents)
                    {
                        GUI.Label(new Rect(12, 24 + row * 49, 410, 48), npc.displayName + " | " + npc.persistentId +
                            "\n" + npc.Mode + " · " + npc.EvacuationSeconds.ToString("F1") + "s · " + npc.State + " · Fallback: " + npc.UsedFallback);
                        row++;
                    }
                }
                else GUI.Label(new Rect(12, 28, 410, 90), "Mode: " + controller.Mode + "\nFallback: " + controller.UsedFallback + "\n" + controller.FallbackReason);
                GUI.DragWindow(new Rect(0, 0, 430, 22));
            }, "Shared PPO · Fire Evacuation Debug");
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
