using UnityEngine;

/// <summary>
/// Tung (nguoi ban cu, san dinh map 03) xuat hien theo cot truyen:
///   - tu 29 Tet, cho toi khi noi chuyen lan dau; noi xong thi "bo di" (an sau vai giay);
///   - dem giao thua quay lai san dinh cho toi khi noi doan cuoi ("Van con.").
/// Nam tren object rieng (StoryDialogues tao khi vao map) vi an NPC bang SetActive(false).
/// </summary>
public class OldFriendPresence : MonoBehaviour
{
    private const float LeaveDelay = 2.5f;

    private NPCController friend;
    private float hideAt = -1f;

    public static void Attach(NPCController npc)
    {
        if (npc == null) return;
        var go = new GameObject("Story - Ban cu (" + npc.name + ")");
        go.AddComponent<OldFriendPresence>().friend = npc;
    }

    /// <summary>Luc nay Tung co nen dung o san dinh khong.</summary>
    public static bool ShouldBeHere()
    {
        var clock = DayNightManager.Instance;
        if (clock.Day < 29) return false;
        if (!StoryState.Has("ban_cu_gap")) return true;
        return clock.IsNewYearsEve && !StoryState.Has("ban_cu_giao_thua");
    }

    private void Start()
    {
        if (friend != null) friend.gameObject.SetActive(ShouldBeHere());
    }

    private void Update()
    {
        if (friend == null) { Destroy(gameObject); return; }
        bool want = ShouldBeHere();
        bool shown = friend.gameObject.activeSelf;

        if (want && !shown)
        {
            friend.gameObject.SetActive(true);
            hideAt = -1f;
        }
        else if (!want && shown)
        {
            // Dang noi chuyen thi doi noi xong, roi moi "bo di"
            if (friend.State == NpcState.Talking || DialogueUI.IsOpen) { hideAt = -1f; return; }
            if (hideAt < 0f) hideAt = Time.time + LeaveDelay;
            else if (Time.time >= hideAt) friend.gameObject.SetActive(false);
        }
    }
}
