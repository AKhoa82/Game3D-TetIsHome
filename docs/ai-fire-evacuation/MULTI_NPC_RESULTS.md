# Kết quả thực tế bản ba NPC

## Bản sửa lỗi đi vòng trong hành lang

Log của seed 40003 xác nhận hai người đã đi qua nhau và đến đích. Người thứ ba vẫn
đi vòng phía ngoài đầu tường (x khoảng 3–7m, z khoảng -8m) khi không còn người chắn.
Detector cũ chỉ kiểm tra dịch chuyển 0.5m nên không coi đó là kẹt. Vì vậy chỉ thêm
quy tắc nhường đường không giải quyết đúng lỗi quan sát được.

Đã thêm detector đồng thời kiểm tra không tiến gần đích và lặp lại vị trí; khi đạt
ngưỡng mới chuyển riêng người đó sang fallback an toàn hiện có. Giữ nguyên model,
39/9, collider, layout, seed và deadline. Không gán thành công có fallback cho PPO.
Đồng thời clamp bước fallback tới node để tránh đi quá node trong frame dài.

### 100 nhóm với recovery gameplay sau sửa

| Chỉ số | Kết quả |
|---|---:|
| NPC an toàn toàn hệ thống | 297/300 (99%) |
| Nhóm đủ ba an toàn | 98/100 (98%) |
| Thành công không dùng fallback trong lượt này | 267 NPC; 72 nhóm đủ ba |
| NPC dùng fallback | 30, đều đến nơi an toàn |
| Đối đầu trong hành lang | 42/42 NPC, 14/14 nhóm |
| Hành lang hẹp cùng hướng | 45/45 NPC, 15/15 nhóm |
| Thời gian trung bình khi thành công | 17.09 giây |
| Thời gian thành công lớn nhất | 69.74 giây |
| Bước motor bị từ chối | 18 |
| Khoảng đứng yên 10 giây | 0 |
| Khoảng cách tâm peer nhỏ nhất | 0.5653m |

Ba thất bại còn lại tại seed 40061 (hai người) và 40075 (một người) là vùng nguy hiểm
lớn lên dưới vị trí NPC; không phải timeout/vòng lặp hành lang. Không sửa kịch bản
để tránh các thất bại đó. Chưa cam kết 100% cho mọi tình huống cháy lan.

[CSV recovery](evidence/recovery/group-100.csv), [summary](evidence/recovery/group-summary.json),
[biểu đồ](evidence/recovery/group-results.png). Kết quả PPO-only lịch sử 84/100 nhóm
bên dưới được giữ nguyên. Không diễn giải chênh lệch 84→98 là neural network học tốt
hơn: lượt mới bật recovery và số lần lấy mẫu action thay đổi. Không có huấn luyện mới.
Metadata trước ghi nhầm “deterministic”; đã sửa thành sampling inference đúng với
BehaviorParameters, không đổi raw CSV hay số liệu lịch sử.

Kiểm tra bản sửa: 75/75 EditMode nhóm FireGroup/FireBucket/FireEvacuation pass; luồng
Scene 03 thật gồm Save/Load, pause, ba NPC, HUD, xô nước, thưởng và New Game tiếp tục
PASS. Walkthrough cục bộ mới hoàn thành 106.09 giây. Kết quả regression/build cập nhật
trong `evidence/group/verification.json`; các dòng tests/build phía dưới là lượt nền
trước sửa để giữ lịch sử rõ ràng.

## Phạm vi đã kiểm chứng

- Unity 6000.3.6f1; giữ nguyên ML-Agents 4.0.0 và inference 2.4.1.
- Giữ nguyên ONNX `da7d20d09153e1b9782e70e8b6adaebdcf99816a3663ee3b1697f0230f5ab6b1`, 39 observation / 9 action. **Không huấn luyện lại** trong lần nâng cấp này.
- Scene 03 thật trong Editor Play Mode: ba người chờ E riêng, inference đồng thời, pause, reload mixed waiting/evacuating, ba Safe Slot, HUD không tràn chữ, dập ba điểm cháy, thưởng +30 xu/+20 trust chung một lần, New Game.
- Ép lỗi inference cho một người: fallback chờ trước bốn vật cản kín, không tự cứu; lưu/reload giữ vị trí và fallback; gỡ chặn thì đi đến nơi an toàn. Người khác tiếp tục ở trạng thái chờ E.
- Lượt walkthrough cuối dùng CharacterController thực tế, raycast của PlayerInteraction chọn đúng đối tượng và PlayerWaterBucket chạy động tác/particle/tác động nước. Không giả lập bàn phím vật lý. Xuất phát thử có kiểm tra collider tại chân Player **(-46,0,-22)**, walkSpeed 2.5m/s, cố ý chờ lửa lan đủ ba điểm trước khi lấy nước: hoàn thành sau **105.28 giây game** trong ngân sách 120 giây. Giữ 120 trong scene; không coi đây là kiểm thử độ khó trên người chơi, không bao gồm hành trình từ spawn xa hoặc thời gian đọc hướng dẫn. Cần playtest thủ công để chọn 150/180 nếu trải nghiệm thực tế quá khó.
- Dữ liệu thật: [group-gameplay-smoke.json](evidence/group-gameplay-smoke.json), [verification.json](evidence/group/verification.json).

## Benchmark PPO-only độc lập

Windows Development Player, seed 40001–40100, 100 nhóm × 3 người, deadline 120 giây, tốc độ motor 2.2m/s, inference CPU, shared model. Không fallback, không training reward/xu/Quest/save gameplay. Hành lang rộng 2.0–2.3m, tường lấp tới biên arena nên không thể đi vòng ngoài. Có kiểm tra đường hợp lệ cho từng start/slot cả sau lan lửa; kiểm tra đường không cung cấp hành động cho PPO.

| Chỉ số | Kết quả |
|---|---:|
| NPC an toàn | 283/300 = 94.33% |
| Nhóm cả ba an toàn | 84/100 = 84% |
| Thời gian trung bình của NPC thành công | 17.34 giây |
| Thời gian lớn nhất của NPC thành công | 116.97 giây |
| Bước motor bị từ chối | 13 |
| Lượt bị ảnh hưởng vùng cháy | 1 |
| Khoảng gần như đứng yên 10 giây | 6 |
| Khoảng cách tâm nhỏ nhất giữa hai người | 0.5614m |
| Quyết định policy thực tế | 85,400 |
| Fallback | Tắt trong bài đo, 0 lượt |

Khoảng cách nhỏ nhất vẫn lớn hơn tổng bán kính capsule lớn nhất 0.54m. Các bước bị từ chối không đồng nghĩa contact vật lý; không có bộ đếm contact riêng. Một thất bại vùng cháy xảy ra trong kịch bản vùng nguy hiểm lớn lên; không tuyên bố mọi trường hợp đều tránh được vùng cháy. Timeout khi đi vòng vẫn là thất bại dù không có khoảng đứng yên 10 giây.

| Kịch bản | NPC an toàn | Nhóm đủ ba |
|---|---:|---:|
| Randomized | 44/45 | 14/15 |
| Narrow passage | 42/45 | 12/15 |
| Head-on | 33/42 | 5/14 |
| Waiting peer | 42/42 | 14/14 |
| Growing fire | 41/42 | 13/14 |
| Player block | 42/42 | 14/14 |
| Staggered | 39/42 | 12/14 |

Xem [CSV](evidence/group/group-100.csv), [summary với hash](evidence/group/group-summary.json), [biểu đồ](evidence/group/group-results.png). Đây là arena mô phỏng đại diện, không phải 100 lượt chơi trọn Scene 03.

Thử nghiệm sơ bộ với tường hành lang mỏng cho 93/100 nhóm nhưng NPC có thể đi vòng ngoài, nên **không dùng làm kết quả cuối**. Lượt đánh giá cuối đã siết topology và chạy lại đủ 100 seed. Không bỏ các seed thất bại để tăng tỷ lệ.

## So với phiên bản một NPC

| Phiên bản | PPO | Waypoint | Diễn giải |
|---|---|---|---|
| Một NPC lịch sử PR #75 | 96/100 episode | 73/100 episode | Cùng tập thử của bản một NPC |
| Ba NPC mới | 283/300 NPC; 84/100 nhóm | Không chạy benchmark waypoint nhóm mới | Nhiều cơ thể, bảy kịch bản nhóm; không phải so sánh đối chứng với hàng trước |

Không gọi đây là MARL training. Mỗi người dùng cùng policy đã học nhưng có observation/action/runtime riêng. Không có kết quả huấn luyện mới, TensorBoard mới hoặc checkpoint mới trong phạm vi này.

## Tests và build

| Lượt chạy | Kết quả |
|---|---|
| FireGroup + FireBucket + FireEvacuation EditMode | 72/72 pass |
| FireEvacuation PlayMode, gồm tránh nhau ba motor | 6/6 pass |
| Toàn bộ EditMode | 366/369 pass; 3 lỗi fixture cũ |
| Scene 03 Play Mode smoke + walkthrough | PASS |
| Windows game Development build | Thành công, 1,866,427,808 byte, 52.58s |
| Windows evaluation player thực chạy | Hoàn thành 100 nhóm, CSV đủ 300 hàng |

Ba lỗi regression có sẵn, không sửa ngoài phạm vi:

1. `DogFeedingEditModeTests.SavedSceneHasFiveUniqueFeedingSetupsAndTestPickup`: Scene 05 không có fixture TEST_DogFoodPickUp mà test yêu cầu.
2. `PlayerInteractionEditModeTests.InactivePickupCannotBeCollectedTwice`: test tạo `Interaction test item` thiếu Persistent ID.
3. `PlayerInteractionEditModeTests.PickupHidesObject`: cùng fixture pickup thiếu ID nên pickup đúng quy tắc hiện tại không được thu thập.

Một số lượt Unity báo cảnh báo source generator APP UI CS8785 và TempJob allocation ở teardown/frame dài; không có lỗi C# compile. Không quy toàn bộ cảnh báo đó cho phần AI mới và chưa khẳng định loại bỏ tất cả cảnh báo native. Build game thành công không đồng nghĩa đã chơi bằng bàn phím toàn bộ bản Windows. Chưa đo FPS/performance người chơi thật hoặc regression ending toàn game bằng tay.

## Bảo toàn dữ liệu và trạng thái review

Làm trên worktree riêng từ `origin/main` e2ed7ef, không ghi đè project D:\Game3D-TetIsHome đang có chỉnh sửa. Hash **7 file dirty gốc** và **8 file save thật** đều giữ nguyên sau kiểm thử. Không commit Library/Temp/venv/build/checkpoint/cache. Các stamp Unity tự sinh trên Project Settings/material/font được loại khỏi diff worktree, không sửa dữ liệu gốc của người dùng.

**Giới hạn còn quan trọng:** PPO thuần giữ nguyên từ bài toán một NPC vẫn có thể đi
vòng ở đầu tường. Bản sửa đã xử lý việc bỏ sót vòng lặp bằng recovery có ghi nhãn và
đạt 14/14 nhóm đối đầu trong lượt đánh giá toàn hệ thống, không phải PPO-only 14/14.
Nếu yêu cầu mọi người chỉ dùng PPO thì vẫn cần fine-tuning từ checkpoint thật và đánh
giá lại; không coi recovery là thay thế minh chứng huấn luyện. PR chưa tự merge; vẫn
cần người dùng duyệt cách trình bày PPO/fallback và playtest cân bằng thời gian.
