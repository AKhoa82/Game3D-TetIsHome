# Kịch bản demo trước giảng viên (3–5 phút)

1. Mở project `TetIsHome` bằng Unity **6000.3.6f1**, chờ package/import xong.
   Scene chính: `Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity`.
   Dùng profile test hoặc sao lưu thư mục Saves trước khi thử sự cố: menu khởi
   động sự cố trong Play Mode sử dụng tiến trình hiện tại, không tự cách ly save.
2. Chọn `FireIncident`, bật `debugAI` trên `FireEvacuationController` tạm thời.
   Không lưu thay đổi debug vào scene. Có thể chạy menu Validate Integration
   trong `Tools → TetIsHome → Fire Evacuation` trước khi Play.
3. Play, dùng `Tools → TetIsHome → Fire Incident → Start Incident (Play Mode Only)`.
   Chỉ đây là shortcut demo; game bình thường vẫn kích hoạt ngẫu nhiên ban ngày 29 Tết.
4. Chỉ NPC đứng yên dù đang cháy. Đến gần và hướng vào NPC, nhấn **E**.
   Chỉ rõ chế độ **PPO**, tia cảm biến, hướng di chuyển và vùng lửa. Không dùng
   Light/Heavy Attack để kích hoạt, không có reward huấn luyện hiển thị như xu.
5. NPC đi đến vùng an toàn thì HUD mới ghi đã cứu. Nhấn Pause/Resume để chứng
   minh AI dừng theo gameplay. Có thể minh họa Continue giữa lúc sơ tán trên
   profile test: NPC tiếp tục tại vị trí đã lưu, không trở về spawn.
6. Đến giếng nhấn **F** lấy nước, hướng vào lửa nhấn **F** tạt nước. Vùng đã dập
   không còn bị cảm biến coi là cháy. Hoàn tất nhận +30 xu/+20 trust đúng một lần.
7. Mở `evidence/comparison.png`: waypoint 73%, PPO 96%, cùng 100 seed và thời hạn.
   Giải thích mask chỉ loại hành động va chạm cục bộ, PPO chọn đường; fallback
   không tính vào 96%. Nêu hạn chế còn 4 lượt thất bại và proxy 2D.
8. Mở TensorBoard theo README để trình bày reward/success/length thật. Model
   ONNX chạy nội bộ Unity; tắt Python/TensorBoard vẫn chơi được.

## Demo so sánh có thể tái lập

Chạy `ML/evaluate.py` với evaluation player đã build theo README. Script chạy
waypoint rồi PPO trên seeds 30001–30100, xuất CSV và biểu đồ. Không đổi scene
gameplay sang waypoint chỉ để trình diễn. Training scene không có trong build
settings của luồng chơi chính.

Thử chắn đường hoặc tháo model chỉ trên bản sao scene/test profile. Khi fallback
kích hoạt phải nói rõ đó là dự phòng, không trình bày như quyết định PPO. Nếu mọi
đường đều có lửa, NPC chờ mở đường, không tự báo cứu thành công.
