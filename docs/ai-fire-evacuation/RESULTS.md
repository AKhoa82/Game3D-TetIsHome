# Kết quả thực nghiệm AI sơ tán khi cháy

## Mô hình và dữ liệu thật

Unity 6000.3.6f1, ML-Agents Unity 4.0.0 (Release 23), Inference Engine 2.4.1,
Python 3.10.12, mlagents/mlagents-envs 1.1.0, PyTorch 2.2.2+cu121.
Máy có RTX 3050 Laptop 6 GB; mô hình cuối huấn luyện trên CPU vì mạng nhỏ,
đo thử cho thấy CPU nhanh hơn trong cấu hình này. Không nâng Unity hoặc URP.

Mô hình cuối là `Assets/Project/AI/FireEvacuation/FireEvacuation.onnx`, 96.109 byte,
SHA-256 `da7d20d09153e1b9782e70e8b6adaebdcf99816a3663ee3b1697f0230f5ab6b1`.
ONNX được xuất từ checkpoint PPO thật, đã kiểm tra bằng ONNX checker và Unity inference.

Chuỗi huấn luyện được chọn:

| Giai đoạn | Run | Số bước thực tế | Đặc điểm |
|---|---|---:|---|
| Pretraining | fire-discrete-v2 | 500.118 | 9 hành động rời rạc, chưa có action mask |
| Fine-tuning | fire-final-v1 | 150.057 | Khởi tạo từ pretraining, local safety mask, geometry đầy đủ |
| Tổng chuỗi | | 650.175 | Không tính các thử nghiệm bị loại |

Cửa sổ tổng kết cuối của fine-tuning có SuccessRate 0,90196 và reward trung bình
3,29490. Đây là thống kê cửa sổ training, **không phải** kết quả held-out.
`evidence/model-provenance.json` ghi bước xuất, checksum và scalar thực tế.
Các tệp TensorBoard gốc của hai giai đoạn, CSV scalar và biểu đồ được lưu trong
`evidence/` và `evidence/pretraining/`. Checkpoint đầy đủ giữ cục bộ trong
`ML/results/`; không commit môi trường Python hoặc build.

![Huấn luyện PPO](evidence/training.png)

## So sánh độc lập

100 episode mỗi phương pháp, cùng seed **30001–30100**, cùng môi trường,
motor 2,2 m/s, thời hạn 120 giây, vị trí bắt đầu/đích và lịch thay đổi vùng cháy.
Tập tuning dùng seed 10001 và 20001; không lấy số liệu tuning làm held-out.
Mỗi phương pháp chạy bằng Unity standalone player thật. Không có episode fallback.

| Chỉ số | Waypoint | PPO + local safety mask |
|---|---:|---:|
| Thành công | 73/100 | **96/100** |
| Thất bại | 27 | 4 |
| Episode bị motor chặn ít nhất một lần | 27% | 0% |
| Episode đi vào vùng cháy | 5% | 1% |
| Thời gian trung bình tất cả episode | 35,05 s | 18,75 s |
| Thời gian trung bình các episode thành công | **11,07 s** | 15,72 s |
| Fallback | 0 | 0 |

PPO tăng 23 điểm phần trăm tỷ lệ thành công; **không nhanh hơn waypoint trên
riêng các lượt thành công**. Thời gian trung bình toàn bộ nhóm waypoint cao vì
nhiều lượt hết thời hạn. PPO còn 3 lượt timeout và một lượt gặp hazard.
Hazard có thể phát triển trong khi agent đang ở gần; mask không bảo đảm tuyệt đối.

![So sánh waypoint và PPO](evidence/comparison.png)

`collision_steps` đếm physics tick bị chặn, không phải số lần va chạm độc lập.
Waypoint là tuyến trung gian cố định với cùng ràng buộc collider/vùng cháy;
không coi việc MoveTowards xuyên vật thể của cơ chế cũ là thành công hợp lệ.
Action mask chỉ kiểm tra các bước cục bộ có hợp lệ hay không, không được biết
đường đi hay đích để chọn hành động. Policy PPO thực sự quyết định hướng đi.
Vì có safety mask và capsule motor, không quy toàn bộ khả năng tránh lửa/vật cản
cho neural network. Fallback A* tách riêng, không tham gia benchmark này.

## Lỗi phát hiện trong quá trình phát triển

- Kiểm tra giao tia/vùng cháy trước đây trả về khoảng cách 0 khi vòng tròn nằm
  phía sau và lệch trục: hướng thoát hợp lệ bị chặn nhầm. Sửa kiểm tra nghiệm
  giao đường tròn và sử dụng khoảng cách đoạn thẳng cho kiểm tra bước motor.
- Capsule sweep có thể bỏ sót collider khi bắt đầu chồng lấn: bổ sung kiểm tra
  capsule tại đích; mask nhìn trước theo chu kỳ quyết định, không chỉ một tick.
- Chế độ inference đã chạy đúng ở runtime nhưng Inspector còn HeuristicOnly:
  công cụ setup ghi và kiểm chứng InferenceOnly sau serialize.
- Trainer có lỗi default CUDA device khi chuyển CPU: launcher ẩn CUDA trong
  tiến trình CPU và khôi phục biến môi trường khi kết thúc.
- Burst cache của môi trường máy từng báo EndOfStreamException: dùng tùy chọn
  `--burst-disable-compilation` cho tiến trình kiểm thử/huấn luyện, không sửa
  ProjectSettings để che lỗi.
- Harness Editor từng bị reload assembly trong Play Mode, làm mất trường runtime
  không serialize của HUD/portal. Không sửa các hệ thống đó; dùng lượt chạy ổn định
  và tải scene bằng SceneManager của gameplay để kiểm chứng lại.

## Phạm vi kiểm chứng và giới hạn

**Build Windows x64 toàn bộ các scene gameplay đã thành công**: Development/LZ4,
1.866.233.776 byte (~1,74 GiB), BuildReport ghi 1.945,34 giây. Build đặt cục bộ tại
`ML/builds/game/TetIsHome.exe`, không commit build lên GitHub. Việc build thành công
không được diễn giải thành đã chơi thủ công toàn bộ game.

Unity Test Framework PlayMode: **4/4 đạt**, kiểm tra motor không xuyên tường,
vùng cháy đã tắt không còn chặn bước, gameplay không reset vị trí/chạy trước cứu,
và pause không áp dụng action đã cache. Smoke API trên scene thật cũng đạt với
đúng SHA-256 model cuối. Native scene validation đạt: ONNX, InferenceOnly, 39
observation, action spec, E-gated, 3 hazard, không có Missing Script hoặc movement
owner thứ hai và reference của hệ thống xô/cứu người còn nguyên.

Đo TimerStack trong smoke một NPC: 146 lần CollectObservations, trung bình
0,069 ms/lần; 146 lần action mask, trung bình 0,089 ms/lần. Đây là phép đo Editor
trong smoke tăng tốc, **không phải benchmark FPS toàn game**. Xem `performance.json`.
TensorBoard 2.17.1 đã được chạy và endpoint scalar xác nhận thấy hai run dữ liệu
pretraining/fine-tuning; không cần cài TensorFlow để xem scalar này.

Xem `evidence/test-results.json` và `evidence/gameplay-smoke.json` để biết kết quả
chạy cuối. Smoke chạy Play Mode trên scene 03 thật, gọi API tương đương tương tác;
**không giả lập phím vật lý, không thay thế duyệt hình ảnh animation thủ công**.
Save game thật được đối chiếu SHA-256 trước/sau, không bị xóa hoặc sửa để test.

Lượt regression toàn dự án sau đồng bộ main chạy **341 test: 338 đạt, 3 không đạt**:

- `DogFeedingEditModeTests.SavedSceneHasFiveUniqueFeedingSetupsAndTestPickup`:
  Scene 05 không có object `TEST_DogFoodPickUp` mà test yêu cầu.
- `PlayerInteractionEditModeTests.InactivePickupCannotBeCollectedTwice` và
  `PickupHidesObject`: pickup tạo tạm trong test không có Persistent ID hợp lệ,
  bị WorldState từ chối. Các test này và mã WorldState/PickupItem không đổi so với main.

Sau khi đã ghi XML kết quả, Editor crash ở finalizer CPU Worker của hệ thống xin chữ
được test khởi tạo trong Edit Mode. Harness test bổ sung gọi hàm `Release` hiện có
trên main thread trước domain reload/Editor quit, **chỉ khi chạy với cờ cách ly
`--fire-evacuation-training`**. Không chỉnh sửa classifier hoặc gameplay của Linh.
Lượt chạy cuối giữ đúng kết quả **338/341**, thoát bình thường, không tái diễn
native crash. Có một warning `Persistent allocates 1 individual allocations` khi
teardown toàn suite; chưa xác định nguồn. Warning này không xuất hiện trong log
AI-only, PlayMode AI, smoke scene thật hoặc build đã đối chiếu. Không tự sửa các
hệ thống khác để xử lý một warning chưa định vị. Không trình bày lượt 338/341
này là toàn bộ regression đạt.

Môi trường training có proxy footprint đo từ scene thật nhưng vẫn xấp xỉ 2D;
không phải mọi ngõ ngách và cao độ của scene thật. Policy phản ứng cục bộ không
có trí nhớ bản đồ, có thể cần fallback ở ngõ cụt dài. Benchmark 96% không có nghĩa
mọi tình huống gameplay đều thành công. Cần người dùng duyệt animation/trượt chân,
thao tác E/F, chất lượng hình ảnh và toàn bộ luồng chơi trên bản build.

Không coi log warning của package bên thứ ba là lỗi C# mới; không tự sửa code
của thành viên khác để làm đẹp báo cáo. Những test không chạy hoặc lỗi sẵn có
được ghi riêng trong chứng cứ cuối.

## Tái lập và báo cáo

Quy trình setup, observation/action/reward, cấu hình PPO, lệnh huấn luyện và đánh
giá nằm trong [README](README.md). Demo ngắn nằm trong [DEMO](DEMO.md).
CSV chứa từng episode; biểu đồ được tính từ dữ liệu thật, không điền số minh họa.
TensorBoard có thể mở trực tiếp dữ liệu đã commit:

```powershell
ML/.venv/Scripts/tensorboard.exe --logdir docs/ai-fire-evacuation/evidence --port 6006
```

TensorBoard/Python chỉ phục vụ phát triển và báo cáo, không cần để chơi build.
