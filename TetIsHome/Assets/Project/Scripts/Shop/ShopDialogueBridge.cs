
using System.Collections;
using UnityEngine;

public class ShopDialogueBridge : MonoBehaviour
{
    [Header("Shop Settings")]
    [SerializeField] private ShopNPC shopNPC;

    [SerializeField] private int shopChoiceIndex = 0;

    private Coroutine pendingOpen;

    public void OnDialogueFinished(int choiceIndex)
    {
        if (choiceIndex != shopChoiceIndex)
            return;

        if (shopNPC == null || pendingOpen != null)
            return;

        pendingOpen = StartCoroutine(OpenShop());
    }

    private IEnumerator OpenShop()
    {
        yield return null;

        float timeout = Time.realtimeSinceStartup + 2f;

        while (UIState.BlocksGameplayInput ||
               Time.timeScale <= 0f)
        {
            if (Time.realtimeSinceStartup >= timeout)
            {
                pendingOpen = null;
                yield break;
            }

            yield return null;
        }

        pendingOpen = null;

        var player = FindFirstObjectByType<PlayerMovement>();

        if (player == null)
            yield break;

        shopNPC.Interact(player.gameObject);
    }

    private void OnDisable()
    {
        if (pendingOpen != null)
        {
            StopCoroutine(pendingOpen);
            pendingOpen = null;
        }
    }
}
