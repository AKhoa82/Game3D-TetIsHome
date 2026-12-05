using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public virtual KeyCode InteractionKey => KeyCode.F;

    public abstract string GetPrompt();

    public abstract void Interact(GameObject player);
}
