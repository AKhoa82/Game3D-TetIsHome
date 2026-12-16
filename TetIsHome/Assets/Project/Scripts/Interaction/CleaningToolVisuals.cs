using UnityEngine;

/// <summary>Existing meshes/materials, prepared with their grip at the prefab origin.</summary>
public sealed class CleaningToolVisuals : ScriptableObject
{
    public GameObject broom;
    public GameObject cloth;
    public float broomGripHeight = 1f;
    public GameObject For(string itemId) => itemId == "broom" ? broom : itemId == "cleaning_cloth" ? cloth : null;
}
