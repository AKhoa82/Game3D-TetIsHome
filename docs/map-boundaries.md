# Chặn mép map cho Scene 03 và chợ

Đã bổ sung `MapBoundaryWalls` vào `03_ResidentialArea` và `MapCho`. Mỗi nhóm có `West`, `East`, `South`, `North`, mỗi object chỉ có Transform và BoxCollider, không có Renderer, Rigidbody, mesh, material hoặc script runtime mới.

- Cả bốn mặt là collider đặc, bật va chạm với layer Player và chồng nhau tại bốn góc.
- Kích thước tính từ Terrain đã lưu: thành tường dày 1 m ở dải mép 1 m; phía dưới thấp hơn gốc Terrain 3 m, đỉnh cao hơn giới hạn độ cao Terrain 8 m.
- Scene 03: mặt trong tường tại X/Z ±79 m; MapCho: X ±89 m, Z ±69 m. Không di chuyển Terrain, nhà, NPC, Player, portal hoặc spawn.
- `02_House` và `05_Suburban` đã có bốn mặt chặn nên được giữ nguyên.

## Quản lý trong Unity

Chọn `MapBoundaryWalls` trong Hierarchy, bật Gizmos để xem các BoxCollider. Công cụ **Tools → TetIsHome → Map Boundaries → Configure Market And Residential** có thể chạy lại, tái sử dụng đúng bốn tường, không tạo trùng.

Công cụ từ chối thay đổi nếu scene đang có chỉnh sửa chưa lưu, Player/spawn nằm ngoài khung an toàn, hoặc vị trí tiếp cận portal không còn nằm trong Interact Distance. Sao lưu scene trước khi lưu được giữ ngoài Assets trong `ML/.local/map-boundaries/`.

Chạy lại công cụ khi kích thước Terrain thay đổi. Không mở rộng map bằng cách di chuyển nhà/cổng ra ngoài bốn tường mà chưa cập nhật biên.

## Kiểm chứng

- **61/61 EditMode tests pass**, gồm `MapBoundaryEditModeTests`, `PlayerVitalsEditModeTests`, `FireGroupEditModeTests`, `PlayerCombatEditModeTests`. Kiểm tra số lượng collider, va chạm với Player, bốn góc chồng kín, chiều cao, khả năng tiếp cận portal/spawn và chạy lại không đổi landmark hoặc tạo trùng. Đây là bộ test liên quan, không phải toàn bộ test của repository.
- Play Mode trên hai scene thật: **32 lượt CharacterController.Move** thử bốn cạnh và bốn góc tại độ cao nhảy hiện tại và gần đỉnh tường; không thoát ra ngoài, có tiếp xúc va chạm, không có lỗi runtime trong lượt thử. Capsule lấy thông số từ CharacterController của Player; không giả lập bàn phím.
- Kết quả Play Mode: [map-boundary-play.json](map-boundary-play.json).
- Kiểm tra serialized Scene 03: không xóa hoặc đổi ID của object/component cũ. Unity sắp xếp lại một số block và ghi rõ các giá trị mặc định đã có của ba controller sơ tán (routine bật, nghỉ 8 giây, loop recovery 20 giây); không di chuyển NPC hoặc sửa logic AI.

Chưa kiểm thử bằng phím trên bản Windows build; không build game trong lần này. Chỉ thêm tường chặn mép, không thêm cơ chế hồi sinh khi bị teleport ra ngoài hoặc rơi qua lỗ bên trong map.

## Kiểm tra trực tiếp

Mở từng scene, Play, thử đi/chạy/nhảy về các cạnh và góc. Sau đó kiểm tra các cổng đi chợ, về nhà và sang ngoại ô vẫn chuyển scene bình thường. Không cần gán thêm reference trong Inspector.
