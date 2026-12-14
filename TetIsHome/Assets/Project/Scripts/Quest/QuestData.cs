using System;
using System.Collections.Generic;
using UnityEngine;

public enum ObjectiveType
{
    /// <summary>Co du so luong vat pham trong tui (tu dem theo InventoryManager).</summary>
    Collect,
    /// <summary>Noi chuyen voi NPC co QuestTarget.targetId tuong ung.</summary>
    Talk,
    /// <summary>Tuong tac voi mot vat (cay mai, noi banh, cua...).</summary>
    Interact,
    /// <summary>Di den mot vung (QuestZone, targetId = zoneId) hoac vao mot map (targetId = ten Scene).</summary>
    Reach,
    /// <summary>Ha guc / duoi Enemy: "chuot" tu dem chuot trong nha ba, Enemy khac gan QuestTarget.</summary>
    Defeat,
    /// <summary>Su kien tu dinh nghia, vd mini-game xong: QuestManager.Instance.Report(Custom, "xin_chu").</summary>
    Custom
}

[Serializable]
public class QuestObjective
{
    public ObjectiveType type = ObjectiveType.Collect;
    [Tooltip("Collect: id vat pham. Talk/Interact/Defeat: targetId cua QuestTarget. Reach: zoneId cua QuestZone. Custom: ten su kien.")]
    public string targetId;
    [Min(1)] public int amount = 1;
    [Tooltip("Dong chu hien tren Quest Tracker, vd: Thu thập lá dong")]
    public string description;
    [Tooltip("Chi cho Collect: lay vat pham ra khoi tui khi hoan thanh nhiem vu")]
    public bool consumeItems;
}

[Serializable]
public class ItemReward
{
    public string itemId;
    [Min(1)] public int amount = 1;
}

/// <summary>
/// Du lieu mot nhiem vu. Tao bang: chuot phai > Create > TetIsHome > Quest Data.
/// Dat trong Assets/Project/Resources/Quests de QuestDatabase tu tim thay.
/// </summary>
[CreateAssetMenu(fileName = "Quest_", menuName = "TetIsHome/Quest Data")]
public class QuestData : ScriptableObject
{
    [Header("Thong tin")]
    public string id;
    public string title;
    [TextArea(2, 4)] public string description;
    [Tooltip("Nguoi giao nhiem vu, vd: Bà")]
    public string giverName;
    [Tooltip("Thu tu trong danh sach nhiem vu (nho truoc). Cung la thu tu tu nhan nhiem vu.")]
    public int order;

    [Header("Muc tieu")]
    [Tooltip("Bat = lam lan luot tung muc tieu. Tat = lam song song.")]
    public bool sequential = true;
    public List<QuestObjective> objectives = new List<QuestObjective>();

    [Tooltip("Muc tieu cuoi la tuong tac tra nhiem vu, chi mo khi cac muc tieu truoc da xong.")]
    public bool requiresTurnIn;
    [Tooltip("Scene duoc phep tra nhiem vu (de trong = bat ky scene nao).")]
    public string turnInScene;

    [Header("Tu nhan nhiem vu")]
    [Tooltip("Tu nhan khi Player vao map choi (khong can nguoi giao)")]
    public bool autoStart;
    [Tooltip("Chi tu nhan sau khi quest nay hoan thanh (de trong = khong can)")]
    public string requiredQuestId;
    [Tooltip("Chi tu nhan tu ngay nay tro di (28, 29, 30). 0 = ngay nao cung duoc. " +
             "Viec cua ngay sau khong hien ra som, moi ngay co viec moi.")]
    public int availableFromDay;
    [Tooltip("Nhiem vu phu: khong nam trong moc ngay, giao thua chua xong khong bi that bai / tru Niem Tin, " +
             "khong chan viec tua nhanh toi 23:59.")]
    public bool optional;

    [Header("Khi nhan nhiem vu")]
    [Tooltip("Vat pham duoc dua khi nhan nhiem vu, vd: ba dua bao li xi")]
    public List<ItemReward> itemsOnStart = new List<ItemReward>();

    [Header("Phan thuong")]
    [Min(0)] public int coinReward;
    public List<ItemReward> itemRewards = new List<ItemReward>();
    [Tooltip("Diem Niem Tin Cua Lang khi hoan thanh")]
    public int trustReward;

    [Header("That bai")]
    [Tooltip("Diem Niem Tin bi tru khi that bai (so duong)")]
    [Min(0)] public int trustPenalty;

    [Header("Chuoi nhiem vu")]
    [Tooltip("Tu dong nhan nhiem vu nay khi hoan thanh (de trong = khong)")]
    public string nextQuestId;

    public string Title => string.IsNullOrEmpty(title) ? id : title;
}
