using UnityEngine;

/// <summary>Mot cau thoai trong man ket thuc. speaker = PlayerProfile.NameToken thi hien ten nguoi choi.</summary>
public struct EndingLine
{
    public string speaker;
    public string text;

    public EndingLine(string speaker, string text)
    {
        this.speaker = speaker;
        this.text = text;
    }
}

/// <summary>Noi dung chu cua mot ket thuc (lay tu sheet "Kich ban", muc 18-21).</summary>
public class EndingDefinition
{
    public EndingType type;
    public string title;
    /// <summary>Dong nho phia tren tieu de, vd "Kết thúc A".</summary>
    public string label;
    /// <summary>Cac canh hien lan luot.</summary>
    public string[] beats;
    /// <summary>Hoi thoai cuoi (co the rong).</summary>
    public EndingLine[] dialogue;
    /// <summary>Loi ket ("ENDING MESSAGE").</summary>
    public string message;

    public Color skyTop;
    public Color skyBottom;
    public Color accent;
    /// <summary>Hoa mai sang ro (A) hay ua tan (C).</summary>
    public float maiBloom;
    public bool fireworks;
}

/// <summary>Noi dung 3 ket thuc + Credits. Sua chu o day (khong can mo scene).</summary>
public static class EndingContent
{
    public const string GameTitle = "TẾT VỀ – ĐƯỜNG VỀ NHÀ";

    /// <summary>Credits (muc 21): ten game, thanh vien nhom. Khong ghi giang vien (Linh chon).</summary>
    public static readonly string[] TeamMembers = { "Lê Anh Khoa", "Trần Thị Phương Trang", "Đỗ Đặng Diệu Linh" };
    /// <summary>De trong thi khong hien dong "Giảng viên hướng dẫn".</summary>
    public static readonly string[] Lecturers = { };

    private static EndingDefinition a, b, c;

    public static EndingDefinition For(EndingType type)
    {
        switch (type)
        {
            case EndingType.A: return a ?? (a = CreateA());
            case EndingType.B: return b ?? (b = CreateB());
            default: return c ?? (c = CreateC());
        }
    }

    private static EndingDefinition CreateA()
    {
        return new EndingDefinition
        {
            type = EndingType.A,
            label = "Kết thúc A",
            title = "TẾT TRỌN VẸN",
            beats = new[]
            {
                "23:59 – đêm giao thừa.",
                "Người dân tập trung đông đủ ở sân đình.",
                "Cây đa cổ thụ vẫn còn, tán lá che rợp sân đình.",
                "Bánh chưng xanh bày ngay ngắn trên bàn.",
                "Ông đồ treo câu đối đỏ trước cửa đình.",
                "Trẻ em ríu rít nhận lì xì.",
                "Đèn lồng sáng khắp làng.",
                "Pháo hoa rực rỡ chào năm mới."
            },
            dialogue = new[]
            {
                new EndingLine("Đứa trẻ", "Năm sau anh có về nữa không?"),
                new EndingLine(PlayerProfile.NameToken, "Có chứ.")
            },
            message = "Tết không chỉ là ngày đầu tiên\ncủa một năm mới.\n\nTết là lý do để những người xa quê\ntìm đường trở về.",
            skyTop = new Color(0.20f, 0.03f, 0.05f),
            skyBottom = new Color(0.55f, 0.12f, 0.06f),
            accent = new Color(1f, 0.84f, 0.40f),
            maiBloom = 1f,
            fireworks = true
        };
    }

    private static EndingDefinition CreateB()
    {
        return new EndingDefinition
        {
            type = EndingType.B,
            label = "Kết thúc B",
            title = "MỘT MÙA TẾT BÌNH YÊN",
            beats = new[]
            {
                "Làng vẫn tổ chức Tết.",
                "Một số nơi bị hư hại, chưa kịp sửa sang.",
                "Nhưng người dân vẫn sum họp bên nhau.",
                "Cây đa vẫn đứng giữa sân đình, dự án tạm hoãn.",
                "Không khí Tết năm nay đơn giản hơn."
            },
            dialogue = new EndingLine[0],
            message = "Có những thứ không thể giữ nguyên như trước,\nnhưng vẫn có thể bắt đầu lại.",
            skyTop = new Color(0.08f, 0.06f, 0.14f),
            skyBottom = new Color(0.38f, 0.20f, 0.12f),
            accent = new Color(1f, 0.78f, 0.45f),
            maiBloom = 0.7f,
            fireworks = false
        };
    }

    private static EndingDefinition CreateC()
    {
        return new EndingDefinition
        {
            type = EndingType.C,
            label = "Kết thúc C",
            title = "TẾT VẮNG",
            beats = new[]
            {
                "Làng vắng người.",
                "Một số gian hàng đóng cửa sớm.",
                "Quanh gốc cây đa đã cắm cọc mốc dự án.",
                "Đèn không được thắp đầy đủ.",
                "Người dân đón Tết trong im lặng.",
                "Bạn đứng một mình trước gốc cây đa."
            },
            dialogue = new EndingLine[0],
            message = "Có lẽ mình đã trở về quá muộn.",
            skyTop = new Color(0.03f, 0.04f, 0.07f),
            skyBottom = new Color(0.12f, 0.13f, 0.17f),
            accent = new Color(0.78f, 0.80f, 0.86f),
            maiBloom = 0.25f,
            fireworks = false
        };
    }

    /// <summary>Thay {ten} bang ten nguoi choi.</summary>
    public static string Speaker(EndingLine line)
    {
        return line.speaker == PlayerProfile.NameToken ? PlayerProfile.Name : line.speaker;
    }
}
