# Kết quả thực tế bản ba NPC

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

**Giới hạn còn quan trọng:** PPO giữ nguyên từ bài toán một NPC còn thiếu độ vững khi hai người đối đầu trong hành lang bắt buộc (5/14 nhóm). Scene 03 bố trí hiện tại đã qua kiểm thử ba người cùng sơ tán, nhưng chưa thể tuyên bố tối ưu đường hẹp hoàn tất. PR được để **Draft** để review code, cấu hình, save và minh chứng; chưa merge. Bước tiếp theo là thử cơ chế nhường đường cục bộ có giới hạn rồi đo lại đúng bộ seed, hoặc fine-tuning shared policy từ checkpoint thật nếu cần, giữ model cũ làm rollback. Không gán số liệu cải thiện cho giải pháp chưa thực hiện.
