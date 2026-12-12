using System.Collections.Generic;
using UnityEngine;

/// <summary>Adds a gift choice without replacing the NPC's existing dialogue/help behaviour.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(NPCController))]
public sealed class LuckyMoneyRecipient : MonoBehaviour
{
    public List<DialogueChoice> AppendChoices(List<DialogueChoice> existing)
    {
        var npc = GetComponent<NPCController>();
        if (!QuestManager.IsLuckyMoneyRecipient(npc.NpcId)) return existing;

        var choices = new List<DialogueChoice>();
        var gift = new DialogueChoice("Anh mừng tuổi em một bao lì xì nhé!");
        gift.onSelected = () =>
        {
            var result = QuestManager.Instance.TryGiveLuckyMoney(npc.NpcId);
            string text;
            switch (result)
            {
                case LuckyMoneyGiftResult.Success:
                    text = npc.NpcId == "be_na" ? "Em cảm ơn anh! Em chúc anh năm mới luôn vui vẻ!" :
                        npc.NpcId == "be_bi" ? "Ôi, lì xì đỏ! Em cảm ơn anh, chúc anh năm mới thật nhiều may mắn!" :
                        "Em cảm ơn anh! Em chúc anh và bà năm mới mạnh khỏe, gói bánh thật ngon!";
                    break;
                case LuckyMoneyGiftResult.AlreadyReceived:
                    text = "Anh đã mừng tuổi em rồi mà! Em cảm ơn anh nhé!"; break;
                case LuckyMoneyGiftResult.MissingEnvelope:
                    text = "Anh chưa có bao lì xì trong túi. Khi nào có anh quay lại nhé!"; break;
                case LuckyMoneyGiftResult.QuestInactive:
                    text = "Anh cứ làm việc bà dặn trước nhé, lát nữa mình mừng tuổi sau!"; break;
                default:
                    text = "Chưa lưu được lần tặng này. Bao lì xì vẫn ở trong túi, anh thử lại nhé!"; break;
            }
            gift.reply = new List<GuideLine> { new GuideLine(npc.DisplayName, text) };
        };
        choices.Add(gift);
        choices.Add(new DialogueChoice("Để lát nữa anh mừng tuổi em nhé.", 0, "",
            new GuideLine(npc.DisplayName, "Dạ, anh cứ làm việc trước nhé!")));
        // Keep Linh's independent help offers and their original one-time reward keys.
        if (existing != null) choices.AddRange(existing);
        return choices;
    }
}
