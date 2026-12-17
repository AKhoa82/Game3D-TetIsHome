# Thoại nổi trên đầu người dân cần cứu

Scene `03_ResidentialArea` đã gắn một `FireResidentSpeech` trên `FireIncident`.
Không cần kéo thả thêm reference. Dùng font TMP đang có trong HUD sự cố cháy.

## Hành vi

- Ba người có tổng cộng **126 câu riêng**, lời xưng hô phù hợp từng người.
- Chờ cứu: kêu cứu; đang sơ tán: báo đang đi; fallback chờ đường: nhờ mở lối;
  an toàn: cảm ơn tối đa hai câu rồi im lặng.
- Mỗi câu hiện 4.5 giây, lịch câu kế tiếp khoảng 6.5–8.5 giây. Tối đa hai hộp cùng
  lúc; nếu chúng che nhau thì chờ lượt, nên khoảng nghỉ có thể dài hơn.
- Không dùng lại câu đã nói trong cùng một lần chạy sự cố, kể cả khi đổi trạng thái.
  Bộ câu được xáo một lần, có lịch sử chung giữa các NPC. Hết câu thì không lặp vòng.
- Chỉ hiện khi có cháy; người ngoài màn hình, xa hơn 26m hoặc bị vật cản che thì ẩn.
  Menu/pause tạm dừng và ẩn thoại. Kết thúc sự cố có tối đa 6 giây lời cảm ơn rồi dọn UI.
- Hộp bám bone Head, cập nhật sau camera/pose; màu nâu đỏ, viền vàng, chữ kem và
  tên người nói. Không có Collider, GraphicRaycaster hoặc graphic nhận raycast.

Đây là lớp trình bày: không bắt đầu cứu người, không sửa policy/observation/action,
Animator, Inventory, Quest, tiền, niềm tin hay SaveSystem. Dùng `System.Random` riêng,
không lấy số ngẫu nhiên từ Unity để tránh làm thay đổi lịch cháy/policy sampling.
Lịch sử câu không ghi vào save: khi reload scene/Continue, bộ thoại khởi tạo lại;
tiến độ và mode sơ tán vẫn do hệ thống cứu người hiện có khôi phục.

## Tệp

- `Scripts/FireIncident/FireResidentSpeech.cs`: UI runtime, vị trí đầu, khoảng cách,
  che khuất, pause, lịch nói và chuyển câu theo state.
- `Scripts/FireIncident/FireResidentSpeechCatalog.cs`: profile riêng theo persistent ID,
  câu thoại và deck chống lặp.
- `Editor/FireResidentSpeechSetup.cs`: cấu hình idempotent và validate, chỉ lưu Scene 03.
- `Editor/FireResidentSpeechEditModeTests.cs`: kiểm thử bộ câu, chống lặp và RNG isolation.
- Scene 03: chỉ thêm component thoại và reference component trên FireIncident.
  Không thêm/xóa/di chuyển model, không sửa prefab gốc.

Trong Play Mode, UI sinh dưới:

```text
FireIncident
└── FireResidentSpeechUI
    ├── Speech_residential.fire.resident.01
    ├── Speech_residential.fire.resident.02
    └── Speech_residential.fire.resident.03
        ├── Background
        ├── Pointer
        ├── SpeakerName
        └── SpeechText
```

Mỗi hộp có cùng bốn thành phần con. UI chỉ được tạo một lần, tái sử dụng khi đổi câu.
Kiểm tra che khuất bằng buffer raycast tái sử dụng mỗi 0.25 giây, không tìm camera/bone
hay tạo text object mới mỗi frame. Tất cả đối tượng runtime được dọn khi unload scene.

## Kiểm tra đã chạy

- Unity 6000.3.6f1 biên dịch thành công.
- **5/5 EditMode tests pass**: câu/ID riêng, không tái dùng khi hết bộ, lịch sử chung,
  reset phiên, bộ rỗng và không tiêu thụ Unity RNG.
- Play Mode trên Scene 03 thật: ba người nói trong lúc chờ mà không tự kích hoạt AI;
  bốn nhóm thoại Waiting/Evacuating/Blocked/Safe được quan sát, không câu trùng hay tràn chữ;
  pause ẩn/dừng lịch, UI không bắt raycast, dọn khi kết thúc: PASS.
- Trạng thái bị chặn được tạo bằng vùng nguy hiểm **chỉ trong test**; sau đó gỡ đi,
  NPC tiếp tục đến nơi an toàn. Không lưu vật thể fixture vào scene.
- Dùng API cứu người/nước trong Play Mode, không giả lập phím vật lý. Dữ liệu lưu
  được chuyển sang profile ML riêng theo PID trước bootstrap, không xóa save thật.
- Unity validate lại scene: đủ ba agent/reference, không Missing Script, reference xô
  nước và component thoại hợp lệ. Chưa chạy lại toàn bộ game/Windows build cho thay đổi UI này.

Minh chứng nằm trong [evidence/speech](evidence/speech/): kết quả Play Mode và ảnh
chờ cứu/đang sơ tán đã xem trực quan. Ảnh render từ camera kiểm thử trên scene/rig thực;
Canvas tạm đổi sang Screen Space Camera để chụp vì ScreenCapture không xuất file trong
batchmode, sau đó trả về Overlay. Không thay camera/Canvas đã lưu trong scene.

## Mở và thử

1. Mở Scene 03, đợi Unity compile, bấm Play.
2. Với lượt chơi chưa kết thúc sự cố: chọn **Tools → TetIsHome → Fire Incident →
   Start Incident (Play Mode Only)** hoặc chơi đến sự cố ngày 29 Tết. Save đã hoàn
   thành sự cố sẽ không tự mở lại để nói thoại.
3. Đến gần người dân, hướng camera nhìn họ. Nhấn E cứu riêng từng người; quan sát
   câu đổi khi bắt đầu đi/đến nơi an toàn. F lấy và tạt nước vẫn như cũ.
4. Mở Inventory/Pause để xem thoại ẩn, đóng menu để tiếp tục.
5. Chỉnh câu và thời gian trên component `FireResidentSpeech` khi tắt Play:
   `profiles`, `lineDuration`, `lineInterval`, `maxDistance`, `maxSimultaneous`, `headOffset`.
6. Menu **Tools → TetIsHome → Fire Evacuation → Validate Rescue Speech** kiểm tra
   reference và câu/ID trùng. **Configure Rescue Speech** chạy lại không tạo component trùng,
   không ghi đè các profile đã chỉnh.
