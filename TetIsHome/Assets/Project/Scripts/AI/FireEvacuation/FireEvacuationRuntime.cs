using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TetIsHome.FireEvacuation
{
    public static class FireEvacuationRuntime
    {
        public const string TrainingScene = "AI_Training_FireRescue";
        public const string GroupEvaluationScene = "AI_Evaluation_FireRescueGroup";
        static readonly bool TrainingSwitch = Array.IndexOf(System.Environment.GetCommandLineArgs(), "--fire-evacuation-training") >= 0;
        static readonly string ProcessFolder = System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
        public static string TrainingSaveFolder => Path.Combine(Application.persistentDataPath, "MLTrainingSaves", ProcessFolder);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SeedEvaluation()
        {
            if (Argument("--evacuation-evaluate").Length == 0) return;
            if (!int.TryParse(Argument("--evacuation-evaluation-seed", "30001"), out int seed)) seed = 30001;
            UnityEngine.Random.InitState(seed);
            Unity.MLAgents.Academy.Instance.InferenceSeed = seed;
        }
        public static string Argument(string name, string fallback = "")
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }
        // The command-line switch is available even before any scene is loaded.
        public static bool IsTrainingSession => TrainingSwitch ||
            SceneManager.GetActiveScene().name == TrainingScene || SceneManager.GetActiveScene().name == GroupEvaluationScene;
    }
}
