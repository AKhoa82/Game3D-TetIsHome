using System;
using System.Collections.Generic;

public enum FireSpeechChannel { Waiting, Evacuating, Blocked, Safe }

[Serializable]
public sealed class FireResidentSpeechProfile
{
    public string persistentId;
    public string[] waiting, evacuating, blocked, safe;
    public string[] Lines(FireSpeechChannel channel)
    {
        switch (channel)
        {
            case FireSpeechChannel.Waiting: return waiting;
            case FireSpeechChannel.Evacuating: return evacuating;
            case FireSpeechChannel.Blocked: return blocked;
            default: return safe;
        }
    }
}

/// <summary>Finite shuffled deck. Never recycles a line; shared history prevents cross-NPC duplicates too.</summary>
public sealed class FireSpeechDeck
{
    readonly string[] lines;
    readonly ISet<string> spoken;
    int index;
    public FireSpeechDeck(string[] source, Random random, ISet<string> history)
    {
        spoken = history;
        var valid = new List<string>();
        if (source != null) foreach (string line in source)
            if (!string.IsNullOrWhiteSpace(line)) valid.Add(line.Trim());
        lines = valid.ToArray();
        for (int i = lines.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1); string swap = lines[i]; lines[i] = lines[j]; lines[j] = swap;
        }
    }
    public bool TryNext(out string line)
    {
        while (index < lines.Length)
        {
            line = lines[index++];
            if (spoken.Add(line)) return true;
        }
        line = null; return false;
    }
}

public static class FireResidentSpeechCatalog
{
    public static FireResidentSpeechProfile[] CreateDefaults() => new[]
    {
        new FireResidentSpeechProfile
        {
            persistentId = "residential.fire.resident.01",
            waiting = new[]
            {
                "Anh ơi, cứu em với!", "Có ai nghe thấy em không?", "Khói nhiều quá, em sợ lắm!",
                "Em ở bên này, anh ơi!", "Lửa cháy gần em rồi!", "Anh chỉ đường cho em với!",
                "Em không biết đi lối nào cả!", "Cứu với, em còn ở đây!", "Em muốn ra ngoài, giúp em với!",
                "Mắt em cay quá, anh ơi!", "Đừng để em ở lại một mình!", "Anh nhìn thấy em chưa?",
                "Khói che hết đường rồi!", "Em nghe tiếng lửa rất gần!", "Có đường nào ra sân không anh?",
                "Mọi người ơi, em bị kẹt ở đây!", "Em sẽ đứng đây, anh mau tới nhé!", "Chỗ này nóng quá, em lo lắm!",
                "Anh tới gần đây giúp em đi!", "Em muốn về với mẹ!"
            },
            evacuating = new[]
            {
                "Em chạy ra sân đây!", "Anh nhớ cẩn thận với lửa nhé!", "Em thấy lối ra rồi!",
                "Em sẽ tránh chỗ khói kia!", "Em đang đi, anh đừng lo!", "Ra chỗ thoáng là được rồi!",
                "Em cố thêm một chút nữa!", "Em đi vòng bên này nhé!", "Em sắp tới nơi rồi anh!",
                "Em không quay lại chỗ cháy đâu!", "Chờ em qua đoạn này nhé!", "Em nhớ đường anh chỉ rồi!"
            },
            blocked = new[]
            {
                "Lối này có lửa, em chưa qua được!", "Anh dập chỗ lửa phía trước giúp em!",
                "Em đứng tránh sang đây đã nhé!", "Có gì chắn đường em rồi!", "Em chờ đường bớt nguy hiểm đã!",
                "Khói ở phía trước dày quá!", "Em cần một lối ra khác, anh ơi!", "Em không dám bước qua chỗ đó!"
            },
            safe = new[] { "Em an toàn rồi! Cảm ơn anh!", "Em sẽ đứng đây, anh cứu mọi người nhé!" }
        },
        new FireResidentSpeechProfile
        {
            persistentId = "residential.fire.resident.02",
            waiting = new[]
            {
                "Cháu ơi, giúp cô ra ngoài với!", "Bà con ơi, bên này còn người!", "Khói tràn vào đây rồi!",
                "Cô đang ở cạnh nhà cháy này!", "Cháu xem giúp cô lối nào an toàn!", "Lửa bén sang đây nhanh quá!",
                "Có ai tới giúp chúng tôi không?", "Cô không nhìn rõ đường nữa!", "Mọi người tránh xa mái nhà nhé!",
                "Cháu nghe cô gọi không?", "Cô cần người chỉ đường ra sân!", "Nóng quá, phải ra khỏi đây thôi!",
                "Bên này vẫn còn người mắc kẹt!", "Cháu đến đây một chút được không?", "Coi chừng đám lửa sát vách!",
                "Cô đang chờ ở phía này!", "Đừng đi vào chỗ khói đen đó!", "Ai đó báo giúp mọi người có cháy!",
                "Mau giúp cô qua chỗ nguy hiểm này!", "Cô muốn ra chỗ thoáng, cháu ơi!"
            },
            evacuating = new[]
            {
                "Cô đi ra chỗ an toàn đây!", "Cháu lo dập lửa, cô tự đi được!", "Cô sẽ men theo lối trống này!",
                "Cô nhìn thấy khoảng sân rồi!", "Cô tránh sang phía ít khói nhé!", "Đừng vội, cô đang qua đây!",
                "Cô cố ra khỏi khu nhà này đã!", "Cô đi vòng, không qua chỗ cháy!", "Sắp ra được rồi, cháu ạ!",
                "Cô giữ khoảng cách với ngọn lửa đây!", "Cháu nhớ giữ sức, còn mọi người nữa!", "Cô đang tới chỗ thoáng phía trước!"
            },
            blocked = new[]
            {
                "Cháu ơi, lửa chặn lối cô rồi!", "Cô chờ ở đây, cháu mở giúp lối đi!",
                "Phía trước chưa an toàn để qua!", "Cô phải đợi đoạn này bớt cháy!", "Đường hẹp quá, cô nhường một chút!",
                "Cô chưa qua được vật chắn này!", "Dập giúp cô điểm cháy gần lối ra nhé!", "Cô sẽ tránh khói và đợi ở đây!"
            },
            safe = new[] { "Cô ra ngoài được rồi, cảm ơn cháu!", "Cô không sao, cháu giúp những người khác nhé!" }
        },
        new FireResidentSpeechProfile
        {
            persistentId = "residential.fire.resident.03",
            waiting = new[]
            {
                "Cháu ơi, chú mắc kẹt bên này!", "Có cháy! Mọi người cẩn thận!", "Giúp chú tìm đường ra với!",
                "Lửa gần hàng rào rồi, coi chừng!", "Bên này khói bắt đầu dày lên!", "Ai thấy chú thì lên tiếng với!",
                "Đừng tới sát chỗ đang cháy!", "Cháu chỉ giúp chú đường thoát nhé!", "Chú chưa ra khỏi khu vực này được!",
                "Còn người ở đây, bà con ơi!", "Mái nhà cháy rồi, tránh ra nào!", "Chú cần ra chỗ rộng phía ngoài!",
                "Cháu ơi, nghe tiếng chú không?", "Báo giúp mọi người tránh xa đám cháy!", "Chỗ này bắt đầu nóng lên rồi!",
                "Để ý phía sau hàng rào nữa nhé!", "Chú đang đứng đợi lối ra đây!", "Mau tới giúp chú qua đoạn này!",
                "Khói cuốn sang đây, cháu cẩn thận!", "Chú không muốn đi nhầm vào chỗ lửa!"
            },
            evacuating = new[]
            {
                "Chú sẽ ra sân theo lối này!", "Chú tự đi được, cháu lo phần còn lại!", "Chú đang tránh xa khu nhà cháy!",
                "Mọi người cứ bình tĩnh mà đi!", "Chú thấy chỗ an toàn phía trước rồi!", "Chú nhường đường cho mọi người qua!",
                "Chú đi sát phía thoáng này nhé!", "Không quay lại lấy đồ lúc này đâu!", "Chú đang vòng qua vật cản!",
                "Cố thêm một đoạn là ra sân rồi!", "Cháu nhớ tránh khói khi lấy nước!", "Chú đang rời khỏi chỗ nguy hiểm!"
            },
            blocked = new[]
            {
                "Lửa chặn ngang rồi, chú phải đợi!", "Dọn giúp chú lối an toàn phía trước nhé!",
                "Chú không thể đi xuyên qua chỗ cháy!", "Chú chờ mọi người qua đoạn hẹp đã!", "Chỗ này có vật cản, chú chưa qua được!",
                "Cháu tạt nước phía lối ra giúp chú!", "Chú sẽ đứng xa ngọn lửa một chút!", "Cần mở đường trước khi chú đi tiếp!"
            },
            safe = new[] { "Chú đã tới nơi an toàn, cảm ơn cháu!", "Chú ổn rồi, cháu nhớ giữ an toàn nhé!" }
        }
    };
}
