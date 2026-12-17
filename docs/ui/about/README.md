# Màn hình Giới thiệu

Mở scene `Assets/Project/Scenes/01_Opening/01_Intro.unity`, bấm Play, bỏ qua intro rồi chọn **Giới thiệu**. Màn hình được dựng bằng code cùng menu hiện có, không cần gán Inspector hay sửa scene.

- Phối đỏ, vàng, kem; dùng font Philosopher và họa tiết hoa mai sẵn có.
- Hiển thị chính xác họ tên và MSSV của Lê Anh Khoa, Trần Thị Phương Trang và Đỗ Đặng Diệu Linh.
- Quay lại bằng nút Quay lại, nút ×, ESC hoặc B trên tay cầm. Trả focus về nút Giới thiệu; khóa tương tác với menu phía sau khi đang mở.
- Nút luôn có ở cả menu có save và chưa có save.

## Kiểm chứng thực tế — Unity 6000.3.6f1

- EditMode: **13/13 pass** (`TitleAboutEditModeTests` và `SettingsEditModeTests`). Chạy lại từ Test Runner → EditMode.
- Play Mode tự động trên scene Intro thật: pass ở cả hai trạng thái có/không có save. Đã kiểm tra mở/đóng, Back, ×, Cancel, focus, chặn các callback phía sau, mở lại không nhân đôi UI và chữ không tràn khung.
- Đã render và xem ảnh ở 1280×720 và 1024×768. Kết quả máy đọc được: [play-smoke-result.json](play-smoke-result.json).
- Bộ smoke tạm thời đã được dọn khỏi Assets sau kiểm thử. Kết quả này không thay thế kiểm thử thao tác chuột, phím và tay cầm thực tế trên máy người chơi; chưa chạy Windows build.
- Smoke dùng thư mục save cô lập với cờ `--fire-evacuation-training`. Hash của 9 file save thật được đối chiếu sau chạy; không thay đổi.
- Không sửa scene, prefab, gameplay, dữ liệu save hay các asset font/model gốc.

## Ảnh thực tế

![Giới thiệu 16:9](about-16x9.png)

![Giới thiệu 4:3](about-4x3.png)

## Kiểm tra thủ công

1. Mở Intro, đến menu và bấm Giới thiệu. Kiểm tra ba tên và MSSV.
2. Bấm Quay lại hoặc ×, mở lại rồi bấm ESC. Menu phải hoạt động bình thường.
3. Dùng bàn phím/tay cầm chuyển lựa chọn và mở/đóng màn hình; focus phải trở về Giới thiệu.
4. Kiểm tra lại Chơi mới, Chơi tiếp, Cài đặt và Xem lại intro sau khi đóng màn hình.
