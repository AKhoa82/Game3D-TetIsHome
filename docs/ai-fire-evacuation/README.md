# Sơ tán người dân khi cháy bằng PPO

## Bản nâng cấp ba NPC

Scene 03 đã có ba người dân dùng shared PPO policy, tương tác E và Save/Load riêng.
Xem [MULTI_NPC.md](MULTI_NPC.md) và [MULTI_NPC_RESULTS.md](MULTI_NPC_RESULTS.md).
Benchmark PPO-only giữ **283/300 NPC**, **84/100 nhóm cứu đủ ba**. Bản sửa phát hiện
vòng lặp với recovery gameplay đạt **297/300 NPC**, **98/100 nhóm**, gồm 30 NPC dùng
fallback; đối đầu 14/14 nhóm và hành lang hẹp 15/15 nhóm. Không gọi 98% là kết quả
PPO thuần; model không được huấn luyện lại. Không dùng kết quả một NPC bên dưới
để mô tả tỷ lệ thành công của nhóm.

## Trạng thái nghiệm thu

PPO đã huấn luyện thật và đạt **96/100** episode held-out, so với waypoint **73/100**.
Model đã chạy trên scene 03 trong Play Mode, xác minh pause, khôi phục vị trí,
phần thưởng một lần và New Game. Chi tiết, hạn chế và regression có sẵn xem
[RESULTS.md](RESULTS.md), [DEMO.md](DEMO.md) và các tệp trong `evidence/`.
Không diễn giải việc C# biên dịch thành công thành bằng chứng PPO đạt mục tiêu.
Không tính một lượt sơ tán dùng fallback là PPO thành công.

## Công nghệ và lý do lựa chọn

Unity **6000.3.6f1**, URP **17.3.0**, ML-Agents **4.0.0 (Release 23)**;
Python **3.10.12**, trainer/mlagents-envs **1.1.0**, PyTorch **2.2.2+cu121**.
Inference **2.4.1** được khóa trong `Packages/packages-lock.json`.
PPO học một policy neural network từ tương tác và reward; khác với waypoint cố định,
policy nhận lại quan sát khi vật cản hoặc lửa thay đổi. Không bảo đảm tối ưu toàn cục;
navigation xa, ngõ cụt dài và chuyển miền từ mô phỏng sang địa hình thật vẫn cần đánh giá.

Nguồn chính thức đã đối chiếu:

- [Release 23 package.json: Unity 6000.0+, inference 2.2.1+](https://github.com/Unity-Technologies/ml-agents/blob/release_23/com.unity.ml-agents/package.json).
- [Trainer Release 23: Python 3.10.1–3.10.12 và dependencies](https://github.com/Unity-Technologies/ml-agents/blob/release_23/ml-agents/setup.py).
- [Tài liệu cài đặt ML-Agents 4.0](https://docs.unity.cn/Packages/com.unity.ml-agents%404.0/manual/Installation.html).

## Kiến trúc và ranh giới trách nhiệm

```mermaid
flowchart TD
    E[Người chơi nhấn E] --> I[FireIncidentController.TryBeginRescue]
    I --> A[FireEvacuationController]
    A --> P[PPO inference ONNX]
    P --> O[39 observations / action space theo model]
    O --> M[Capsule sweep motor]
    M --> S{Đã vào Safe Zone thực tế?}
    S -->|Có| C[Incident kiểm tra và ghi nhận cứu NPC đúng một lần]
    S -->|Chưa| P
    P -->|Lỗi inference hoặc kẹt 10 giây| F[Fallback được ghi nhãn riêng]
    F --> G{Có tuyến tránh lửa / vật cản?}
    G -->|Có| M
    G -->|Không| W[Dừng chờ lửa được dập]
    C --> R[Logic kết quả / xu / trust / SaveBatch cũ]
```

- `FireIncidentController` giữ quyền quản lý ngày cháy, thời gian, lan lửa,
  nước, kết quả, tiền, trust và giao dịch lưu. Adapter không tự gọi SaveSystem.
- `FireEvacuationAgent`: observations, policy actions, episode/reward chỉ trong training.
- `FireEvacuationMotor`: collision capsule sweep, giới hạn độ dốc/bước cao,
  kiểm tra mặt đất và xoay người. Không có thuật toán tìm đường trong chế độ PPO.
- `FireTrainingEnvironment`: seed, randomization, connectivity rejection, metrics.
- `FireHazardZone`: footprint lửa, dùng trạng thái `IsBurning` trong gameplay.
- `FireSafeZone`: kiểm tra khoảng cách ngang và độ cao; không có trigger tự thưởng.
- `FireEvacuationController`: bắt đầu sau E, pause, chống hai movement owner,
  fallback, thông báo kết quả cho Incident.
- `FireEvacuationDiagnostics`: debug tắt mặc định và bắt lỗi inference.

## Observation space (39 floats)

Các trục X/Z theo world-space, Y chỉ dùng cho ground check; hai chế độ dùng cùng mã.

| Index | Nội dung | Chuẩn hóa |
|---|---|---|
| 0–1 | Hướng đến đích trên XZ | vector đơn vị |
| 2 | Khoảng cách đích | clamp(distance / 40, 0, 1) |
| 3–4 | Vận tốc XZ | chia motor.speed |
| 5–6 | Hướng mặt XZ | vector đơn vị |
| 7–38 | 16 ray 360°, mỗi ray 2 giá trị: vật cản và lửa | distance / 8m |

Ray vật cản dùng Physics và bỏ collider của chính Agent; lửa dùng giao tia/footprint
để nhận cả trigger lửa. Không cung cấp waypoint tiếp theo, đường BFS, hay đường NavMesh
cho mạng. BFS chỉ kiểm tra scenario có đường hợp lệ; A* fallback được ghi nhãn riêng.

## Action space và motor

Agent hỗ trợ hai dạng để đánh giá thực nghiệm: hai continuous actions `[-1, 1]`
(hướng/tốc độ X/Z, clamp tổng độ dài về 1), hoặc một discrete branch 9 lựa chọn
(đứng yên và tám hướng cách nhau 45°). Model được chọn và action space được ghi
trong `RESULTS.md`; công cụ đọc output ONNX để gán đúng Behavior Parameters.
Tốc độ training/benchmark 2.2m/s; gameplay dùng lại `rescueMoveSpeed` hiện có (1.5m/s).
Quyết định mỗi 4 physics tick (0.08s ở timestep 0.02s), yêu cầu lại sớm khi bước bị chặn.
Xoay theo vận tốc tối đa 360°/s.
Không teleport, không chỉnh scale/rig, không tự hướng Agent theo đường tìm sẵn.

Policy rời rạc triển khai có **local action mask**: capsule sweep, kiểm tra overlap
ở đích và giao đoạn di chuyển với footprint lửa loại bước không hợp lệ. Mask không
đọc vị trí đích và không tìm đường. Khi còn bước hợp lệ, policy phải chọn một trong
tám hướng; khi mọi hướng bị chặn, hành động chờ được giữ lại. Test kiểm tra đổi vị trí
đích không thay đổi mask. Đây là PPO có ràng buộc an toàn, cần trình bày rõ khi báo cáo;
tỷ lệ không vào lửa có đóng góp của ràng buộc vật lý, không chỉ của neural network.

## Reward function

| Điều kiện | Reward |
|---|---:|
| Đến vùng an toàn không ở trong lửa | +1, kết thúc episode |
| Vào vùng cháy | -1, kết thúc episode |
| Hết thời hạn | -1, kết thúc episode (35s training; 120s evaluation/gameplay) |
| Tiến bộ khoảng cách | 0.2 × (distance trước − distance sau) |
| Mỗi physics tick | -0.001 |
| Physics tick bị vật cản chặn | -0.005 |

Potential-difference giúp đi tới/lùi không tích lũy phần thưởng khoảng cách.
Phạt va chạm nhỏ theo tick để không phạt lặp -0.05 quá mạnh trong các tick giữ cùng action.
Reward huấn luyện không liên quan đến xu hay niềm tin.

## Môi trường huấn luyện

Scene: `Assets/Project/AI/FireEvacuation/AI_Training_FireRescue.unity`.
8 arena độc lập 26×26m, phân cách 40m. Có tường/hàng rào bao, hai nhà,
ba vật cản ngẫu nhiên, ba vùng lửa và nhiều tuyến đi vòng.
Mỗi episode thứ tư dùng proxy collider của khu vực cháy thật: đo từ scene 03,
rasterize footprint 0.5m, gộp ô liền thành box; giữ tương quan NPC/đích/waypoint/lửa.
Proxy là xấp xỉ bảo thủ của va chạm, **không phải bản sao đầy đủ terrain hay mesh nhà**.
Trong các episode còn lại, spawn/đích/vật cản/số lượng và bán kính lửa thay đổi.
Lửa có thể tăng bán kính sau 5–15s; thay đổi bị từ chối nếu khóa toàn bộ tuyến.

Khoảng cách đích tăng từ gần đến xa trong 100 episode đầu; geometry tăng độ khó trong
150 episode đầu mỗi arena. Tập evaluation
luôn dùng độ khó đầy đủ. Connectivity check không đưa đáp án cho policy.

SaveSystem dùng `MLTrainingSaves/<process-id>` khi mở đúng scene training hoặc chạy
`--fire-evacuation-training`; SaveFolder gameplay vẫn là `Saves`.
Các bootstrap gameplay bị disable trong training để đồng hồ/quest/UI không điều khiển mô phỏng.
Không dùng scene training để thao tác New Game/Continue thật.

## PPO và hyperparameters

PPO là actor–critic on-policy: actor tạo phân phối 9 hành động từ observation,
critic ước lượng giá trị trạng thái. Sau khi thu buffer rollout, trainer tính
advantage bằng GAE, cập nhật trên các minibatch qua nhiều epoch. Clipped objective
giới hạn tỷ số xác suất `r = pi_new(a|s) / pi_old(a|s)` quanh `[1-epsilon, 1+epsilon]`
để tránh một lần cập nhật làm policy đổi quá mạnh. Value loss huấn luyện critic;
entropy bonus khuyến khích khám phá. Gamma điều chỉnh giá trị reward tương lai,
lambda cân bằng bias/variance của advantage. Đây là reward từ tương tác môi trường,
không phải học giám sát theo đường đi do BFS/NavMesh cung cấp.

`ML/config/FireEvacuation.yaml` là cấu hình pretraining.
Hai hidden layers ×128, learning rate 3e-4 giảm tuyến tính, batch 1024,
buffer 10240, 3 epochs, gamma .995, lambda .95, epsilon .2, entropy beta .003,
horizon 128, tối đa 500000 decision steps; checkpoint mỗi 50000 steps,
summary mỗi 10000. Giữ ba checkpoint gần nhất, có thể resume.

`ML/config/FireEvacuationSafety.yaml` fine-tune với action mask, learning rate 1e-4,
tối đa 150000 steps; giữ các thông số PPO/network khác. Fine-tune bắt đầu ở episode
offset 160 để dùng độ khó đầy đủ. Số bước thực chạy và lineage model ghi trong `RESULTS.md`.

## Tái tạo

1. Dùng Python 3.10.12, tạo `ML/.venv` rồi cài `ML/requirements-lock.txt`
   với `--extra-index-url https://download.pytorch.org/whl/cu121` cho bản CUDA đã chạy.
   Máy không có CUDA có thể cài `ML/requirements.txt` (CPU).
   `requirements.txt` ghi các dependency trực tiếp; lock ghi toàn bộ phiên bản đã cài.
2. Mở Unity 6000.3.6f1, chờ resolve package.
3. Menu `Tools → TetIsHome → Fire Evacuation → Create Training Assets` chỉ khi muốn
   tái tạo setup từ scene 03; menu từ chối chạy nếu scene mở chưa lưu.
4. `Build Unmasked Pretraining Player`: build riêng vào `ML/builds/FireTraining.exe`,
   không thêm scene training vào danh sách build gameplay.
5. Tại root repository:

```powershell
ML/.venv/Scripts/python.exe ML/check_save_isolation.py capture
./ML/train.ps1 -RunId reproduce-pretrain -Device cpu
# Sau gián đoạn:
./ML/train.ps1 -RunId reproduce-pretrain -Device cpu -Resume
ML/.venv/Scripts/tensorboard.exe --logdir ML/results --port 6006
ML/.venv/Scripts/python.exe ML/check_save_isolation.py verify
```

Sau pretraining hoàn tất, chọn `Build Safety Training Player` rồi chạy:

```powershell
./ML/train.ps1 -RunId reproduce-safety -Device cpu -InitializeFrom reproduce-pretrain -EpisodeOffset 160 -Config ML/config/FireEvacuationSafety.yaml
```

Huấn luyện có ngẫu nhiên; tái tạo quy trình không đồng nghĩa trọng số trùng từng bit.
Các checkpoint cục bộ nằm dưới `ML/results/`, không commit venv/cache/build/checkpoint.
Nếu chuyển checkpoint CUDA sang CPU, dùng `torch.load(..., map_location='cpu')` và
`torch.save` vào bản sao trước khi initialize/resume. `-Device cpu` ẩn CUDA cho tiến trình
để tránh lỗi default device của trainer Release 23.

Sau training, kiểm tra ONNX bằng `onnx.checker`, sao chép model thật vào
`Assets/Project/AI/FireEvacuation/FireEvacuation.onnx`. `PrepareEvaluationBuild`
import model, gán vào prefab Agent training và build lại (menu `Prepare Evaluation Player`).

```powershell
ML/.venv/Scripts/python.exe ML/evaluate.py
```

Python launcher gọi **Unity player thật** cho cả waypoint và PPO, seeds 30001–30100,
cùng motor, geometry, tốc độ, thời hạn và hazard schedule. Waypoint baseline đi qua
điểm trung gian cố định rồi đích như cơ chế cũ, không có planner né vật cản.
Baseline cũng chịu va chạm/footprint lửa như PPO; cơ chế `MoveTowards` cũ không kiểm tra
collider nên không được tính việc xuyên vật thể là sơ tán hợp lệ. Validation/tuning dùng
seeds 10001–10100 và 20001–20100, không dùng để tính kết quả test cuối.
PPO dùng inference của Unity, không dùng Python để tính action trong evaluation.
Inference lấy mẫu policy với seed Academy cố định; mỗi phương pháp có giới hạn 120s.
CSV ghi toàn bộ 100 episode mỗi phương pháp, JSON và biểu đồ được tính từ CSV,
không có số liệu điền tay. Collision rate là tỷ lệ episode có motor bị chặn;
`collision_steps` đếm physics tick, không phải số cặp contact duy nhất.

## Save/Load và tương thích

Schema fire incident giữ version 1, thêm các trường tùy chọn `evacuationMode`,
`evacuationUsedFallback`, `evacuationFallbackReason`. Save cũ thiếu trường vẫn đọc được.
Vị trí/quaternion/thời gian/lửa/trạng thái đã cứu vẫn do snapshot Incident cũ ghi.
Load khởi tạo policy tại pose đã lưu, `OnEpisodeBegin` không reset transform gameplay.
Không lưu neural network hoặc replay buffer vào save.
Chỉ có một Safe Zone cấu hình từ `npcSafe`; không cần persist lựa chọn đích động.
Nếu lượt đang dùng fallback, Continue giữ phân loại fallback thay vì đổi tên thành PPO.

## Demo và kiểm thử trực tiếp

1. Mở scene 03, Play. Dùng menu `Tools → TetIsHome → Fire Incident → Start Incident (Play Mode Only)`
   nếu cần demo nhanh. Menu này sử dụng save hiện tại: hãy dùng bản sao tiến trình/test profile.
2. NPC phải đứng yên trước tương tác. Hướng vào NPC, nhấn **E**.
3. Kiểm tra console mode PPO, nhìn đường đi, quay người và animation. Không thấy log fallback
   không đồng nghĩa đã đến đích; phải xác nhận HUD đã cứu khi NPC thực sự ở vùng an toàn.
4. Bật `debugAI` trên adapter ở FireIncident nếu cần trình diễn ray, vùng và mode;
   tắt lại sau demo. Tạo vật cản thử trên bản sao scene, không lưu lên scene thật.
5. Pause: NPC phải dừng. Resume: tiếp tục cùng vị trí.
6. Vẫn lấy nước/tạt nước bằng F; khi dập tắt lửa, sensor phải hết đánh dấu vùng đó.
7. Save/Continue giữa lúc sơ tán: NPC không quay lại spawn, không cần E lần hai.
8. Hoàn tất cả cứu người và dập lửa: kiểm tra +30 xu/+20 trust đúng một lần.
   Hết giờ: -5 nếu đã cứu nhưng còn lửa, -15 nếu chưa cứu.
9. Kiểm tra New Game, các quest khác, Combat, Shop trên profile test riêng.

Khi thiếu model/lỗi inference/kẹt 10s: log rõ fallback; planner chỉ đi trên ground,
không cắt qua footprint lửa, nếu không có tuyến thì chờ người chơi dập lửa.

## Giới hạn cần trình bày trung thực

- Chính sách phản ứng cục bộ không có bộ nhớ bản đồ; có thể kẹt trong ngõ cụt dài.
- Footprint proxy là xấp xỉ, không mô phỏng đầy đủ collider mảnh/terrain cao độ;
  đã có smoke trên scene thật, vẫn cần duyệt trực quan các tình huống gameplay khác.
- Mạng không học hoạt ảnh. Sử dụng Animator `Speed` hiện tại; kiểm tra trượt chân trực quan.
- 100 episode held-out là benchmark mô phỏng; không thay thế kiểm thử tất cả gameplay/Save/Load.
- Các số liệu và phần chưa chạy được ghi ở `RESULTS.md`, không suy đoán từ mục tiêu 90%.
