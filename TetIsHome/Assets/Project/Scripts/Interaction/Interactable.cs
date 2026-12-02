using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public abstract string GetPrompt();

    public abstract void Interact(GameObject player);
}