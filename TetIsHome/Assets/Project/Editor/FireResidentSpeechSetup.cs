using System;
using System.IO;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class FireResidentSpeechSetup
{
    public static void ValidateSaved()
    {
        EditorSceneManager.OpenScene(FireEvacuationSetup.Residential);
        Validate(); FireMultiNpcSetup.Validate();
        Debug.Log("[FireSpeech] Saved scene speech, rescue agents and water references validated.");
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Configure Rescue Speech")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save your open scenes first.");
        var scene = EditorSceneManager.OpenScene(FireEvacuationSetup.Residential);
        Directory.CreateDirectory("../ML/.local/speech-backup");
        string backup = "../ML/.local/speech-backup/Residential.before-speech.unity";
        if (!File.Exists(backup)) File.Copy(FireEvacuationSetup.Residential, backup);
        var owner = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        if (owner == null || !owner.HasResidentGroup) throw new InvalidOperationException("Configure rescue residents first.");
        var speech = owner.GetComponent<FireResidentSpeech>();
        if (speech == null) speech = owner.gameObject.AddComponent<FireResidentSpeech>();
        Undo.RecordObject(speech, "Configure rescue speech");
        speech.incident = owner;
        var hud = new SerializedObject(owner).FindProperty("hud").objectReferenceValue as FireIncidentHUD;
        if (hud == null) throw new InvalidOperationException("Missing existing fire HUD.");
        var label = new SerializedObject(hud).FindProperty("npcStatusText").objectReferenceValue as TMP_Text;
        if (label == null || label.font == null) throw new InvalidOperationException("Missing existing Vietnamese TMP font.");
        speech.font = label.font;
        if (speech.profiles == null || speech.profiles.Length == 0) speech.profiles = FireResidentSpeechCatalog.CreateDefaults();
        Validate();
        EditorUtility.SetDirty(speech); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("[FireSpeech] Configured one speech director, existing font, independent non-repeating lines for all rescue NPCs.");
    }
    [MenuItem("Tools/TetIsHome/Fire Evacuation/Validate Rescue Speech")]
    public static void Validate()
    {
        var owner = UnityEngine.Object.FindFirstObjectByType<FireIncidentController>();
        var speech = owner != null ? owner.GetComponent<FireResidentSpeech>() : null;
        if (speech == null || speech.incident != owner || speech.font == null || owner.GetComponents<FireResidentSpeech>().Length != 1)
            throw new InvalidOperationException("Invalid speech component/reference/font.");
        var ids = new HashSet<string>(); var lines = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in speech.profiles)
        {
            if (profile == null || string.IsNullOrWhiteSpace(profile.persistentId) || !ids.Add(profile.persistentId))
                throw new InvalidOperationException("Missing or duplicate speech profile ID.");
            for (int channel = 0; channel < 4; channel++)
            {
                var bank = profile.Lines((FireSpeechChannel)channel);
                if (bank == null || bank.Length == 0) throw new InvalidOperationException("Empty speech bank.");
                foreach (var line in bank) if (string.IsNullOrWhiteSpace(line) || !lines.Add(line.Trim()))
                    throw new InvalidOperationException("Empty/duplicate speech line: " + line);
            }
        }
        foreach (var resident in owner.Residents) if (!ids.Contains(resident.persistentId))
            throw new InvalidOperationException("Missing speech profile: " + resident.persistentId);
    }
}
