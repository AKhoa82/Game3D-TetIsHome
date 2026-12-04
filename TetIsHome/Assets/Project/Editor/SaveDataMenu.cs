using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Menu TetIsHome > Du lieu luu: xoa save de test lai tu dau, mo thu muc save.</summary>
public static class SaveDataMenu
{
    [MenuItem("TetIsHome/Dữ liệu lưu/Xóa toàn bộ dữ liệu lưu")]
    private static void DeleteAll()
    {
        if (!EditorUtility.DisplayDialog("Xóa dữ liệu lưu",
                "Xóa toàn bộ file lưu trong:\n" + SaveSystem.SaveFolder, "Xóa", "Hủy"))
            return;

        if (Application.isPlaying)
        {
            InventoryManager.Instance.DeleteSave();
            QuestManager.Instance.DeleteSave();
            VillageTrustManager.Instance.ResetToStart();
        }

        SaveSystem.DeleteAll();
        Debug.Log("Đã xóa dữ liệu lưu: " + SaveSystem.SaveFolder);
    }

    [MenuItem("TetIsHome/Dữ liệu lưu/Mở thư mục lưu")]
    private static void OpenFolder()
    {
        Directory.CreateDirectory(SaveSystem.SaveFolder);
        EditorUtility.RevealInFinder(SaveSystem.SaveFolder);
    }
}
