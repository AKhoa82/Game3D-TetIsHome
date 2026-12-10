using UnityEngine;

/// <summary>Each officer gives their own short greeting while on duty at the gate.</summary>
public sealed class MarketPoliceInteractable : Interactable
{
    [SerializeField, Range(1, 2)] private int officerNumber = 1;

    public override KeyCode InteractionKey => KeyCode.E;

    public void Configure(int number)
    {
        officerNumber = Mathf.Clamp(number, 1, 2);
    }

    public override string GetPrompt() => "Trò chuyện với công an";

    public override void Interact(GameObject player)
    {
        string line = officerNumber == 1
            ? "Cháu đi chợ nhớ giữ an toàn và để ý tư trang nhé."
            : "Nếu thấy ai gây rối hay đòi tiền bảo kê, cháu báo cho chúng tôi ngay.";
        DialogueUI.Play(new[] { new GuideLine("Công an", line) });
    }
}
