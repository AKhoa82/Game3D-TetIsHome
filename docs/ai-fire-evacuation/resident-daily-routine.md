# Sinh hoạt của người dân sau cứu hộ

Ba NPC được cứu không còn đứng mãi tại Safe Slot sau sự cố. Hành vi mới chỉ hoạt động với người đã được ghi nhận `Safe`, sau khi `FireIncidentController` đã lưu kết quả cuối cùng thành công.

## Luồng hoạt động

1. Trong lúc cháy: giữ nguyên nhấn E, PPO, fallback và Safe Slot. Người đã an toàn tiếp tục đứng chờ; không tự quay lại khu đang cháy.
2. Khi sự cố kết thúc: nghỉ mặc định **8 giây** tại khu an toàn, để phần thoại cảm ơn hiện có được hiển thị.
3. Sau đó dùng `NPCController`, `Village Walk Map` và cơ chế đi dạo của dân làng: chọn các đoạn đường khác nhau, dừng nghỉ hoặc ghé các điểm có sẵn. Không tạo một hệ thống tìm đường/huấn luyện mới.
4. Ban đêm dùng chính `NPCController.Night`: mặc định **20:00** (tuân theo cấu hình giờ về riêng của scene nếu có). NPC ẩn khi ngoài tầm nhìn hoặc sau tối đa 8 giây; sáng hôm sau hiện lại và tiếp tục sinh hoạt. Đây là cách NPC hiện có mô phỏng về nhà, **chưa có hành trình đi tới một căn nhà cụ thể**.

## Tích hợp

- `FireEvacuationController.Start()` tự thêm một `FireResidentRoutine` vào actor riêng của từng người dân trong nhóm. Không cần kéo thả, thay prefab hoặc lưu lại scene.
- Bật/tắt `Resume Daily Routine`, chỉnh `Routine Rest Seconds` trên từng `FireEvacuationController`. Tối thiểu 6 giây nghỉ cho phần thoại sau sự cố.
- Routine chỉ tạo một `NPCController` cho actor cứu hộ chuyên biệt và đặt `Talkable = false`. Không tạo hội thoại, Quest hoặc tương tác E mới. Nếu gặp NPCController do người thiết kế đã gắn sẵn, routine từ chối ghi đè cấu hình đó.
- AI Agent ngừng chạy khi đã cứu thành công. Khi routine nhận quyền điều khiển, controller sơ tán không ghi đè tham số animation đi bộ của NPCController.
- Pause/menu chặn cập nhật routine và đi dạo. NPC về nhà ban đêm bị loại khỏi peer sensing của motor để không tạo vật cản vô hình.
- Nếu thiếu `Village Walk Map`, NPC đứng nghỉ và vẫn tuân theo lịch ban đêm; log cảnh báo thay vì đi ngẫu nhiên xuyên map.

## Save/Load và reset

Không thay đổi schema save, SaveBatch, kết quả cứu hộ, xu hay niềm tin. `Safe` vẫn là `Safe` trong suốt sinh hoạt sau sự cố; không thể cứu lại để nhận thưởng.

Tương tự phần đi dạo của dân làng hiện có, **không lưu từng bước đi dạo**. Chơi tiếp nạp lại vị trí Safe đã lưu, nghỉ rồi bắt đầu đi dạo theo giờ hiện tại. Ban đêm sẽ về nhà theo lịch. Không cộng lại thưởng.

Chơi mới hủy routine, phục hồi renderer/collider bị ẩn bởi lịch đêm, xóa tuyến đi dạo cũ và reset người dân về trạng thái chờ cứu ban đầu.

## Kiểm tra trong Unity

1. Mở `03_ResidentialArea`, Play và kích hoạt sự cố bằng công cụ thử hiện có.
2. Cứu từng người bằng E. Khi chưa dập hết lửa, người đã an toàn vẫn đứng chờ.
3. Lấy nước và dập hết lửa. Sau khi nhận kết quả, chờ khoảng 8 giây: cả ba bắt đầu đi lại trên đường làng, animation đi bộ hoạt động.
4. Mở menu: các NPC phải dừng; đóng menu thì tiếp tục.
5. Dùng công cụ debug ngày/đêm đặt sau 20:00: người dân về nhà cùng lịch với các NPC khác. Đặt sáng hôm sau: họ hiện lại và tiếp tục sinh hoạt.
6. Chơi tiếp: sự cố vẫn hoàn thành, không nhận thêm xu/niềm tin, NPC khởi động lại sinh hoạt. Chơi mới: chưa có NPC cứu hộ đi dạo trước khi xảy ra cháy.

## Kiểm thử tự động

EditMode: `FireGroupEditModeTests`, `FireResidentSpeechEditModeTests`, `DayNightEditModeTests`. Các test mới kiểm tra điều kiện kích hoạt, không cấp thưởng, không tạo trùng controller, pause, reset và phục hồi renderer/collider bị ẩn ban đêm.

`FireResidentRoutineSmoke.Run` chạy Play Mode trên scene thật với save cô lập, tương tác cứu hộ và tạt nước qua API, thay đổi đồng hồ trong môi trường test. Không mô phỏng phím vật lý; không dùng save thật. Chạy Unity batch với cờ `--fire-evacuation-training` và `-executeMethod FireResidentRoutineSmoke.Run`. Kết quả được xuất vào `ML/logs/resident-routine-play.json`.

### Kết quả thực tế ngày 17/12/2026

- Unity **6000.3.6f1**: không có lỗi C# chặn biên dịch; còn cảnh báo source generator `CS8785` và lỗi kết nối dịch vụ Unity, không chặn các bài kiểm thử. Không phát hiện NullReferenceException hoặc MissingReferenceException trong lần smoke này.
- **59/59 EditMode tests pass** trong ba bộ nêu trên.
- Play Mode trên **scene 03 thật: PASS**. Cả ba sơ tán với quyết định inference thực tế, không dùng fallback trong lần chạy này. Người dân chưa đi dạo khi sự cố còn hoạt động.
- Sau nghỉ, cả ba sử dụng bộ đi dạo riêng trên bản đồ đường làng; quãng đường quan sát trong cửa sổ 25 giây lần lượt khoảng **27,7 m / 23,7 m / 28,1 m**. Đây là kiểm thử tích hợp đơn lẻ, không phải benchmark tỷ lệ thành công hay đánh giá chất lượng animation bằng mắt.
- Pause bằng UI menu: không đổi vị trí. Đặt đồng hồ sau 20:00: cả ba về nhà, renderer/collider ẩn và motor không còn chặn peer. Đặt sáng hôm sau: trở lại sinh hoạt.
- Chơi tiếp: giữ đủ 3 người đã cứu, không lặp thưởng 30 xu / tối đa 20 niềm tin, tự khởi động lại lịch sinh hoạt. Chơi mới: cả ba reset và không xuất hiện đi dạo trước sự cố.
- Kết quả máy đọc được: [resident-routine-play.json](resident-routine-play.json).

Chưa chạy Windows build, chưa kiểm tra bằng phím vật lý hay đánh giá trực quan từng động tác chân/tay. Cơ chế đi dạo và về nhà được tái sử dụng từ NPC hiện có; chưa thêm animation về nhà hoặc căn nhà riêng cho từng người. Không dùng benchmark PPO một NPC làm kết quả cho hành vi sinh hoạt này.
