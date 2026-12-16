# Cầm dụng cụ quét nhà và lau bàn

## Sử dụng

1. Trong `02_House`, nhặt Chổi (`broom`) và Khăn lau (`cleaning_cloth`).
2. Nhấn **I** mở Túi đồ, chọn đúng vật phẩm rồi bấm **Cầm**.
3. Đóng Túi đồ. Dụng cụ hiện trên tay phải khi đứng, đi hoặc chạy.
4. Đến gần và nhìn vết bẩn, nhấn **E**. Cần đứng trên mặt sàn, không đang nhảy,
   né/đỡ/đánh, ngồi chiếu hoặc cầm chiếu/nguyên liệu khác.
5. Quét kéo dài **1,8 giây**, lau **1,6 giây**. Trong lúc thao tác, di chuyển,
   nhảy và combat bị chặn. Pause/menu dừng tiến độ thao tác.
6. Dụng cụ vẫn nằm trong Inventory và vẫn ở trên tay sau khi dọn. Muốn cất:
   mở Túi đồ, chọn vật phẩm đang cầm và bấm **Cất**. Cất giữa chừng hủy thao tác,
   không cộng tiến độ. Chọn cầm dụng cụ khác sẽ đổi dụng cụ.

Phím **B** của chổi combat vẫn hoạt động khi không cầm dụng cụ dọn nhà. Chọn Cầm
trong Inventory sẽ cất chổi combat để không xuất hiện hai model trên cùng tay.
Trong lúc cầm dụng cụ dọn nhà, B/đòn đánh không chuyển thành đánh chuột ngoài ý muốn.
Cất dụng cụ trước khi dùng chổi để chiến đấu.

## Hình ảnh và phạm vi

Tái sử dụng `broom.glb` và `folded_towel.glb`, giữ nguyên mesh/material/texture gốc.
Hai prefab chỉ hiển thị được tạo ở `Assets/Project/Resources/HouseCleaning/`:

- `HeldCleaningBroom.prefab`: dài 1,15 m, điểm nắm cách đầu dưới 1 m.
- `HeldCleaningCloth.prefab`: cạnh dài 0,22 m, độ dày theo tỷ lệ model gốc.
- `CleaningToolVisuals.asset`: giữ reference và thông số grip.

Prefab không chứa PickupItem, WorldState, collider, Rigidbody hoặc script gameplay.
Kích thước thế giới được giữ khi gắn vào xương, tránh nhận scale import của rig.

Chưa có clip quét/lau chuyên dụng trong bộ animation Player. Động tác dùng
Humanoid Hand IK trên rig hiện tại, hint khuỷu tay, chuyển động quét/lau theo thời
gian và nghiêng thân nhẹ. Không dùng clip đánh, không sửa Animator Controller,
Avatar, tỷ lệ xương hoặc PlayerRoot để bù tư thế. Người dùng vẫn cần duyệt cảm giác
chuyển động trong góc nhìn chơi thực tế; đây không phải motion-capture quét/lau.

Lau sử dụng mép mặt bàn có thể với tới; vết bẩn và bố cục bàn giữ nguyên. Bộ bàn
có các collider ghế cùng proxy tương tác nên lựa chọn ưu tiên phần mặt bàn chính.

## Lưu và hủy

Tiến độ chỉ được ghi sau khi thao tác xong bằng `QuestManager.TryCleanHouseSpot`
và SaveBatch hiện có. Không đổi schema save, không thêm SaveSystem. Save thất bại
giữ vết bẩn để thử lại. Không tiêu hao chổi/khăn, không cộng lặp tại cùng điểm.
Trạng thái đang cầm là tạm thời, được dọn khi chết, disable hoặc đổi scene; lần
vào scene sau người chơi chọn Cầm lại. Các điểm đã dọn vẫn theo dữ liệu quest cũ.
Khóa thao tác dọn được kết hợp với khóa combat/movement hiện có, không mở nhầm
khóa của Respawn, ngồi chiếu hoặc hệ thống khác khi cất dụng cụ.

## File

Runtime mới: `PlayerCleaningTools.cs`, `CleaningToolVisuals.cs`.

Chỉnh: `InventoryUI.cs`, `HouseCleaningSpot.cs`, `BroomEquipment.cs`,
`PlayerCombat.cs`, `PlayerMovement.cs`, `SeatedFootIK.cs`.

Editor: `CleaningToolsSetup.cs`, `CleaningToolsEditModeTests.cs`,
`CleaningToolsGameplaySmoke.cs`. Công cụ Prepare Held Tools dùng preview scene,
không lưu scene nhà hay Player prefab. Không cần kéo thả thêm reference.

Backup trước sửa và ảnh kiểm tra nằm ngoài Assets:
`SceneLayoutReview/CleaningTools_20261216/` (không commit).

## Kiểm thử

Kết quả chạy ngày 16/12/2026:

- C# biên dịch thành công, không thấy NullReferenceException trong lượt smoke cuối.
- `CleaningToolsEditModeTests`: **10/10 đạt**.
- `HouseCleaningEditModeTests`: **19/19 đạt**.
- Tổng bộ test liên quan Inventory/Combat/gậy/bẫy/quest/xô nước: **224/226 đạt**.
  Hai test không đạt là `PlayerInteractionEditModeTests.PickupHidesObject` và
  `InactivePickupCannotBeCollectedTwice`, do pickup tạo tạm không có Persistent ID
  (lỗi đã được xác nhận trước thay đổi này).
- Play Mode scene 02 thật: nút Cầm/Cất, đổi dụng cụ, hủy bằng Cất không cộng tiến
  độ, cả 5 điểm dọn, pause, chống spam, không tiêu hao và scene reload: **đạt**.
  Điểm đứng test loại trừ chồng vào collider đồ đạc và chờ CharacterController
  tiếp đất. Ảnh chụp trên mesh Player thật đã được xem; không suy kết quả hình ảnh
  chỉ từ việc compile hoặc test logic đạt.
- 10 file save thật giữ nguyên SHA-256 trước/sau; chỉ ghi profile test riêng.

EditMode: các test mới về loại dụng cụ, reference visual, khóa độc lập, cất/hủy,
không cho dùng sai dụng cụ; chạy kèm test quest dọn nhà, Inventory và Combat.
Hai test PlayerInteraction có sẵn về pickup tạm thiếu Persistent ID đã không đạt
từ trước, được giữ nguyên thay vì sửa WorldState ngoài phạm vi.

Smoke Play Mode mở scene nhà thật, bấm Button trong Inventory bằng API, dọn từng
điểm, kiểm tra pause, chống spam, hủy không ghi tiến độ và tải lại scene.
Smoke dùng `--fire-evacuation-training` để SaveSystem ghi vào profile cách ly theo
PID, không xóa save thật. Không mô tả việc gọi API là đã bấm phím vật lý.

Khi cần tạo lại visual, dùng **Tools → TetIsHome → House Cleaning → Prepare Held Tools**
ngoài Play Mode. Không cần chạy công cụ này mỗi lần chơi.
