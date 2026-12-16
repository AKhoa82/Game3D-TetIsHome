using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Ong do cham chu nguoi choi tu viet (nhiem vu "Net chu cuoi nam").
/// - NPCController them lua chon "Con xin tu tay viet" khi ong do dang cho xin chu (co lua chon eventId xin_chu)
///   va model nap duoc (CalligraphyClassifier).
/// - Chon xong, noi xong -> mo CalligraphyPad. Nop -> model doan chu:
///   tu tin >= AcceptConfidence: ong do nhan xet, trao chu (DialogueUI.ApplyChoice: xin_chu + chu_*), net dep (>= 90%) +2 Niem Tin 1 lan.
///   chua doc ra: viet lai; sau MaxAttempts lan thi ong do doan chu gan nhat.
/// - Moi chu nguoi choi viet duoc luu vao thu muc "unlabeled" (du lieu ban giam sat cho tools/calligraphy/train.py).
/// </summary>
public static class CalligraphyJudge
{
    public const string CalligrapherId = "ong_do";
    public const string RequestEvent = "xin_chu";
    public const float AcceptConfidence = 0.6f;
    public const float BeautifulConfidence = 0.9f;
    private const int MaxAttempts = 3;
    private const int BeautyTrust = 2;
    private const string Speaker = "Ông đồ";

    private static bool pendingOpen;
    private static int attempts;
    private static bool hooked;

    /// <summary>Them lua chon tu viet vao danh sach lua chon cua ong do (khong doi danh sach goc).</summary>
    public static List<DialogueChoice> AppendChoice(string npcId, List<DialogueChoice> choices)
    {
        if (npcId != CalligrapherId || choices == null || !choices.Exists(c => c != null && c.eventId == RequestEvent))
            return choices;
        if (!CalligraphyClassifier.Available)
            return choices;

        Hook();
        var result = new List<DialogueChoice>(choices)
        {
            new DialogueChoice("Con xin tự tay viết, ông chấm giúp con", 0, "",
                new GuideLine(Speaker, "Được! Cầm bút lên, viết một chữ con muốn: Phúc, Lộc, An, Bình hay Hiếu. Ông chấm cho."))
            {
                onSelected = () => pendingOpen = true
            }
        };
        return result;
    }

    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        NPCController.AnyTalkFinished += OnTalkFinished;
    }

    private static void OnTalkFinished(NPCController npc, int choice)
    {
        if (!pendingOpen || npc == null || npc.NpcId != CalligrapherId)
            return;
        pendingOpen = false;
        attempts = 0;
        CalligraphyPad.OpenAfterDialogue("Tự tay viết chữ",
            "Giữ chuột trái để viết một chữ: Phúc · Lộc · An · Bình · Hiếu", "Đưa ông chấm (Enter)", Judge,
            () => DialogueUI.Play(new[] { new GuideLine(Speaker, "Không sao, lúc nào muốn viết thì quay lại. Hoặc để ông viết giúp.") }));
    }

    private static bool Judge(float[] input)
    {
        SaveUnlabeled(input);
        float[] probs = CalligraphyClassifier.Classify(input);
        if (probs == null)
        {
            CalligraphyPad.AfterClose(() =>
                DialogueUI.Play(new[] { new GuideLine(Speaker, "Mắt ông kém rồi, không đọc ra. Con nói chữ để ông viết giúp nhé.") }));
            return true;
        }

        int best = 0;
        for (int i = 1; i < probs.Length; i++)
            if (probs[i] > probs[best]) best = i;
        float confidence = probs[best];
        attempts++;

        if (confidence < AcceptConfidence && attempts < MaxAttempts)
        {
            // Bao ro rang ngay tren to giay (khong mo hoi thoai duoc khi bang dang mo)
            CalligraphyPad.SetText("Ông đồ chưa đọc ra chữ",
                "Ông đồ: “Ông nhìn mãi chưa ra… con viết lại, nét to và rõ hơn nhé.”",
                "Viết lại lần " + (attempts + 1) + "/" + MaxAttempts + " · Phúc · Lộc · An · Bình · Hiếu");
            ActionSfx.Play(ActionSound.DialogueOpen);
            return false;
        }

        Accept(best, confidence);
        return true;
    }

    private static void Accept(int index, float confidence)
    {
        string word = CalligraphyLabels.Words[index];
        string comment = Comment(word, confidence);
        var reward = new DialogueChoice("", 0, RequestEvent) { itemId = CalligraphyLabels.ItemIds[index] };
        if (confidence >= BeautifulConfidence)
        {
            reward.trustDelta = BeautyTrust;
            reward.trustKey = "calligraphy:tu_viet";
            reward.trustReason = "Tự tay viết chữ đẹp";
        }

        var lines = new List<GuideLine>
        {
            new GuideLine(Speaker, comment),
            new GuideLine(Speaker, "Ông đóng triện, tặng con chữ " + word + " này mang về treo nhé.")
        };
        CalligraphyPad.AfterClose(() => DialogueUI.Play(lines, null, _ => DialogueUI.ApplyChoice(reward)));
        Debug.Log($"[Calligraphy] Ong do doc: {word} ({confidence:P0}) sau {attempts} lan");
    }

    /// <summary>Loi nhan xet theo do tu tin cua model (public de test).</summary>
    public static string Comment(string word, float confidence)
    {
        if (confidence >= BeautifulConfidence)
            return "Chữ " + word + "! Nét chữ có hồn, ông khen thật lòng đấy.";
        if (confidence >= 0.75f)
            return "Chữ " + word + " phải không? Được đấy, chỉ có nét còn hơi run.";
        if (confidence >= AcceptConfidence)
            return "Ông đoán là chữ " + word + "… nét chữ còn non, nhưng có tâm.";
        return "Ông nhìn mãi mới ra, chắc là chữ " + word + ". Nét chữ nết người, tập thêm nhé con.";
    }

    private static void SaveUnlabeled(float[] input)
    {
        try
        {
#if UNITY_EDITOR
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "tools", "calligraphy", "data", "unlabeled"));
#else
            string folder = Path.Combine(Application.persistentDataPath, "calligraphy_data", "unlabeled");
#endif
            Directory.CreateDirectory(folder);
            var tex = CalligraphyPreprocess.ToTexture(input);
            File.WriteAllBytes(Path.Combine(folder, "play_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Calligraphy] Khong luu duoc mau chua gan nhan: " + e.Message);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        if (hooked)
            NPCController.AnyTalkFinished -= OnTalkFinished;
        hooked = false;
        pendingOpen = false;
        attempts = 0;
    }
}
