# Sơ tán ba người dân bằng shared PPO policy

## Phạm vi

Ba Agent dùng chung model PPO đã huấn luyện của PR #75. Đây là **multi-NPC inference với shared policy**, không phải Multi-Agent Reinforcement Learning hay collaborative training. Không thay observation (39 floats), action (một branch 9 lựa chọn), neural network, reward huấn luyện hoặc checkpoint. Python không cần thiết khi chơi bản build.

Các tài liệu `RESULTS.md`, CSV benchmark một NPC và kết quả 96/100 PPO so với 73/100 waypoint là **minh chứng lịch sử của phiên bản một NPC**. Không dùng chúng làm tỷ lệ thành công của nhóm ba người. Kết quả mới nằm trong `evidence/group/`.

## Kiến trúc

```mermaid
flowchart TD
    P[Player nhìn đúng NPC và nhấn E] --> I[FireRescueInteractable với persistent ID]
    I --> C[Một FireIncidentController]
    C --> R[Danh sách resident cấu hình trong Inspector]
    R --> A1[Adapter + Agent + Motor 01]
    R --> A2[Adapter + Agent + Motor 02]
    R --> A3[Adapter + Agent + Motor 03]
    M[FireEvacuation.onnx dùng chung] --> A1
    M --> A2
    M --> A3
    A1 --> S[Safe Slot riêng; kiểm tra đến nơi thực tế]
    A2 --> S
    A3 --> S
    S --> C
    C --> H[HUD: số người an toàn / tổng số]
    C --> B[SaveBatch kết quả + xu + niềm tin một lần]
```

`FireIncidentController.Residents.cs` quản lý danh sách mở rộng qua Inspector; mỗi entry có ID, adapter, spawn anchor và Safe Slot riêng. Không tạo ba bộ đếm thời gian hay ba nguồn thưởng.

Mỗi Agent có safeZone, observation buffer, action, tick quyết định và trạng thái riêng. Model inference được ML-Agents dùng chung; quan sát và hành động không phải biến static dùng chung. `DecisionCount` phục vụ kiểm chứng mạng thực sự ra quyết định. NPC chỉ bắt đầu sau `TryBeginResidentRescue(id)`; E của người này không kích hoạt người khác. Controller cũ di chuyển theo waypoint không chạy khi danh sách resident được cấu hình.

### NPC và vị trí

| Người dân | Tài nguyên | Xuất phát (world) | Safe Slot (world) |
|---|---|---|---|
| Bé gái áo hồng | Giữ nguyên RescueNPC và Animator hiện có | (-49, 0, -22) | (-44, 0, -17) |
| Người phụ nữ | Model của `dan_lang_chi_ao_do`, ChiDiChoAvatar / ChiDiCho_NPC.controller | (-50, 0, -23.2) | (-44, 0, -15.4) |
| Người đàn ông | Model của `dan_lang_chu_ao_nau`, DanOngTrungNienAvatar / DanOngTrungNien_NPC.controller | (-45, 0, -27) | (-42.4, 0, -17) |

Hai prefab mới chứa **bản sao phần hình ảnh/Animator** trong `Assets/Project/AI/FireEvacuation/Residents/`. Không sao chép NPCController, hội thoại, nhiệm vụ, wandering hay NavMeshAgent; không sửa NPC nguồn. Các capsule cao theo head bone thực tế (phụ nữ khoảng 1.607m, đàn ông 1.752m), bán kính 0.27m; bé gái giữ capsule cũ 1.3m/0.25m. Không đổi model/rig/skin weights.

Setup đo mặt đất bằng raycast, kiểm tra capsule/vùng cháy và kiểm tra connectivity trước khi lưu scene. Connectivity chỉ là kiểm tra vị trí cấu hình; không cung cấp đường cho PPO. Vị trí phụ nữ ban đầu gần công trình gây kẹt trong smoke thật đã được loại bỏ và chuyển về phía sân thông thoáng. Không tăng thời gian để che lỗi đường thoát này.

### Tránh nhau

Motor kiểm tra capsule sweep, overlap ở đích và khoảng cách đến capsule của các motor khác, kể cả người đang chờ E hoặc đã an toàn. Danh sách peer được đăng ký/huỷ theo OnEnable/OnDisable. Khoảng cách peer dùng Transform hiện tại để tránh một physics tick cũ cho phép hai người cùng tiến vào một chỗ. Không Rigidbody đẩy người chơi.

16 ray vật cản nhận thêm footprint peer trong cùng observation layout cũ. Local Safety Mask loại bước va chạm, xuyên lửa hoặc qua peer; nó không đọc đích, không tính đường và không chọn hướng thay neural network. Giữ hành động chờ khi mọi hướng đều bị chặn. Ba Safe Slot cách nhau ít nhất 1.4m; NPC đã an toàn dừng tại slot riêng thay vì dồn vào một tâm.

Fallback A* chỉ kích hoạt khi thiếu/lỗi model hoặc quá 10 giây không tiến thêm 0.5m. Mode/UsedFallback/lý do ghi riêng từng người. Fallback dùng cùng motor và vùng lửa sống; không có đường hợp lệ thì `Waiting`, không teleport và không tự ghi nhận cứu thành công. Debug mặc định tắt, bảng tổng hợp ba hàng ở góc dưới bên trái và kéo được, tránh HUD HP/Stamina góc trên.

Bản sửa vòng lặp bổ sung điều kiện: không cải thiện khoảng cách tới Safe Slot ít nhất
0.25m trong 20 giây **và** quay lại một vị trí cách dưới 0.75m, từng ghé ít nhất 6 giây
trước. Lưu tối đa 32 mẫu, mỗi giây một mẫu, không cấp phát trong Update. Đi đường vòng
xa đích nhưng chưa quay lại vùng cũ không kích hoạt điều kiện này. Pause không tích
thời gian; lịch sử ngắn hạn được tạo lại sau load, còn Mode/UsedFallback vẫn lưu như cũ.
`loopRecoverySeconds` chỉnh được trong Inspector. Đây là recovery có ghi nhãn, không
phải hành vi nhường đường được PPO học. Bước fallback được giới hạn tới node hiện tại
để không đi quá rồi quay ngược liên tục khi frame dài/timeScale cao.

## Trạng thái, kết quả và save

Mỗi người đi qua `WaitingForRescue → Evacuating → Safe`; khi hết giờ người chưa an toàn chuyển `Affected`. Mode AI (`Idle`, `PPO`, `Fallback`, `Waiting`) độc lập với trạng thái nhiệm vụ. Chỉ controller kiểm tra việc đến đúng Safe Slot và không nằm trong lửa rồi mới ghi nhận Safe, đúng một lần.

Thành công yêu cầu tất cả Safe và không còn điểm cháy, trước khi hết giờ. Phần thưởng chung giữ +30 xu và hai nguồn +10 niềm tin (tối đa +20 theo giới hạn hiện có); không nhân với số người. Lỗi ghi SaveBatch không áp dụng kết quả hoặc tiền/niềm tin runtime; có thể thử lại.

| Hết giờ | Niềm tin | Xu |
|---|---:|---:|
| Tất cả an toàn, vẫn còn lửa | -5 | 0 |
| 2/3 người an toàn | -8 | 0 |
| 1/3 người an toàn | -12 | 0 |
| Không ai an toàn | -15 | 0 |

Với số lượng cấu hình khác ba, hai ngưỡng phạt từng phần dùng tỷ lệ >=2/3 và >0. So sánh bằng số nguyên để không sai ngưỡng 2/3 do làm tròn float.

`fire_incident.json` schema v2 bổ sung `residents[]` và `configuredDuration`; giữ các trường v1. Mỗi record lưu persistentId, state, position, rotation, startedEvacuation, reachedSafety, mode, usedFallback, fallbackReason, safeSlotId và elapsedSeconds. Không lưu neural network. Vị trí Safe Slot được lấy từ layout scene theo ID ổn định. Thời gian đã dùng của từng người được cộng tiếp sau load.

ID scene: `residential.fire.resident.01/02/03`; Safe Slot ID: `residential.fire.safe.01/02/03`. Không dùng GetInstanceID làm ID lưu. Validate từ chối reference/ID/slot trùng, pose không hữu hạn, trạng thái không hợp lệ. Record không còn trong danh sách scene được giữ khi lưu lại thay vì tự xoá dữ liệu cũ.

### Migration v1

- Active: pose, rescueMoving/npcRescued và fallback cũ ánh xạ NPC01. Hai người mới chờ E ở spawn đã cấu hình; nếu trùng vị trí NPC đã lưu thì tìm vị trí trống gần anchor cho **người mới**, không dịch chuyển người đã lưu. Giữ remainingTime và ngân sách cũ 120 giây để không làm lệch mốc lan lửa. Không tự tặng thêm thời gian.
- Completed: giữ kết quả và rewardClaimed; cả ba được hiển thị an toàn tại slot. Không mở lại sự cố, không phát thưởng.
- Failed: giữ kết quả cuối; NPC01 Safe nếu v1 đã cứu, những người còn lại Affected. Không phạt lại.
- NotStarted/không có save: cả ba ẩn và chờ sự cố mới. New Game dùng cơ chế xoá/reset hiện có, lần load scene tiếp theo khôi phục đủ ba spawn ban đầu.
- Nước vẫn là trạng thái runtime theo thiết kế cũ: sau load lấy lại nước ở giếng. Không thay Inventory, Quest hay SaveSystem chung.

## Tự động cấu hình và kiểm thử

Scene gameplay: `Assets/Project/Scenes/03_ResidentialArea/03_ResidentialArea.unity`.

Menu `Tools → TetIsHome → Fire Evacuation`:

- **Configure Three Residents**: idempotent, tái sử dụng host/prefab/anchor/slot sẵn có và lưu Scene 03; từ chối chạy nếu scene đang có chỉnh sửa chưa lưu.
- **Validate Three Residents**: kiểm tra model dùng chung, InferenceOnly, 39/9, ID/slot riêng, movement owner, Missing Script và cấu hình xô nước cũ.
- **Create Group Evaluation Scene**: tạo scene thử riêng, không thêm vào danh sách scene gameplay.
- **Build Group Evaluation Player**: build Windows64 Development, không commit build.

Các lệnh tự động phải có `--fire-evacuation-training` để SaveSystem được chuyển sang profile thử riêng theo PID trước bootstrap. Không xóa save thật. Khi môi trường Burst cache không ổn định có thể thêm `--burst-disable-compilation`; không đổi Project Settings để né lỗi đó.

```powershell
# Chạy từ repository root, dùng Unity đúng phiên bản; log/test/build vào ML/logs hoặc ML/builds (ignored).
Unity.exe -batchmode --burst-disable-compilation --fire-evacuation-training -projectPath <repo>/TetIsHome -executeMethod FireGroupGameplaySmoke.Run -logFile <repo>/ML/logs/group-smoke.log
Unity.exe -batchmode --burst-disable-compilation --fire-evacuation-training -projectPath <repo>/TetIsHome -executeMethod FireMultiNpcSetup.BuildEvaluation -quit -logFile <repo>/ML/logs/group-build.log
python ML/evaluate_group.py --player ML/builds/group/FireGroupEvaluation.exe --groups 100 --seed 40001
# Đánh giá cả cơ chế recovery gameplay, xuất riêng với PPO-only:
python ML/evaluate_group.py --player ML/builds/group/FireGroupEvaluation.exe --groups 100 --seed 40001 --recovery --csv ML/logs/recovery-100.csv --output docs/ai-fire-evacuation/evidence/recovery
```

Native gameplay smoke sử dụng API tương tác runtime trong Editor Play Mode, không giả lập phím vật lý. Bao gồm E riêng, chờ trước E, quyết định PPO độc lập, pause, reload giữa lúc hai người chạy/một người chờ, đến Safe Slot, nước và SaveBatch thưởng một lần, New Game, ép inference fault, đường bị chắn kín và khôi phục fallback. Walkthrough bổ sung dùng CharacterController của Player đi đến từng mục tiêu ở walkSpeed thật, gọi interaction và PlayerWaterBucket để chạy động tác/particle/tác động nước; path tìm bởi test chỉ dành cho Player thử nghiệm, không dành cho Agent.

## Benchmark nhóm

Scene riêng `AI_Evaluation_FireRescueGroup` dùng ba model Player NPC thực tế và cùng ONNX; không chạy controller sự cố, Quest, Inventory, xu hay niềm tin. Seed 40001–40100, mỗi nhóm ba người, deadline 120 giây, tốc độ benchmark 2.2m/s (gameplay 1.5m/s), timeScale 20 để tăng tốc mô phỏng.

Bảy nhóm kịch bản luân phiên: randomized, narrow_passage, head_on, waiting_peer, growing_fire, player_block (capsule đứng chắn 10 giây), staggered (kích hoạt cách 3 giây). Mỗi layout kiểm tra connectivity cho từng cặp start/slot; lửa lan chỉ được chấp nhận nếu đường vẫn tồn tại cho cả ba start/slot ban đầu. Kịch bản đối đầu có một người đi ngược đến vùng xuất phát của hai người còn lại, dùng để stress tránh nhau; gameplay cả ba có slot chung một khu.

PPO-only benchmark **không bật fallback**. Vì vậy cột fallback_used=0 là cấu hình bài đo, không chứng minh fallback không bao giờ xảy ra trong gameplay. `decisions` xác nhận inference thực tế. `blocked_steps` là bước motor từ chối, không phải số contact vật lý; `stuck_periods` là khoảng đứng gần như yên 10 giây, không phát hiện mọi vòng lặp. Thất bại đi vòng nhưng không tới đích vẫn tính thất bại timeout. CSV, summary và biểu đồ xuất từ số liệu thật bằng `ML/evaluate_group.py`.

Xem các chỉ số cuối cùng tại [group-summary.json](evidence/group/group-summary.json) và [biểu đồ](evidence/group/group-results.png). Không suy rộng bài đo synthetic thành tỷ lệ thành công toàn bộ Scene 03 hoặc trải nghiệm của người chơi thật.

Chế độ `--evacuation-group-recovery true` chạy **chính FireEvacuationController** của
gameplay, không sao chép thuật toán fallback vào evaluator. Entry point độc lập bị
giới hạn trong scene đánh giá + profile ML; không IncidentController, thưởng hoặc
ghi tiến trình gameplay. Kết quả nằm ở `evidence/recovery/`; mỗi hàng lưu fallback_used,
summary phân biệt toàn hệ thống và PPO-only trong lượt chạy đó. Inference hiện dùng
sampling (`DeterministicInference=false`); seed/layout/deadline được giữ, nhưng khi
recovery đổi số lần yêu cầu quyết định, chuỗi hành động không còn đối chứng bit-for-bit.

## Demo trong Unity

1. Mở đúng project chứa branch này bằng Unity 6000.3.6f1, mở Scene 03, đợi compile.
2. Chạy **Validate Three Residents** trước Play. Ba người đang ẩn trước khi sự cố bắt đầu là đúng.
3. Bấm Play, dùng shortcut test **Start Fire For Testing** hiện có (phải ở Play Mode) hoặc chơi đến ban ngày 29 Tết. Shortcut không chỉnh đồng hồ/save bên ngoài cơ chế sự cố.
4. Tiến gần và nhìn từng người, nhấn E. Hãy kích hoạt tiếp người thứ hai và ba khi người trước đang đi. Kiểm tra HUD 0/3 → 1/3 → 2/3 → 3/3.
5. Nếu trình diễn debug, bật `debugAI` trên adapter chính FireIncident trong Play Mode: bảng ba người xuất hiện dưới bên trái. Không Apply/Save việc bật debug vào scene.
6. Đến giếng nhấn F, đến điểm cháy nhấn F tạt nước. Cứu đủ nhưng còn lửa vẫn chưa thắng; tắt hết lửa nhưng còn người chờ cũng chưa thắng.
7. Thử pause, chuyển scene/Continue giữa lúc một người chờ và hai người chạy. Không NPC nào reset về spawn hay tự được cứu. Kết thúc chỉ thưởng chung một lần.
8. Demo benchmark dùng file CSV/biểu đồ kèm seed và model hash; phân biệt model một NPC lịch sử với kết quả nhóm mới, và phân biệt PPO/fallback trên bảng debug.

## Giới hạn

Policy hiện tại không được huấn luyện phối hợp nhiều người; tránh nhau là quan sát vật cản + safety mask, không có giao tiếp hay ưu tiên nhóm đã học. Ngõ cụt, đường hẹp bị chặn lâu và thay đổi topology mạnh vẫn có thể timeout hoặc dùng fallback. Không cam kết tỷ lệ 100%. Chưa có diễn hoạt riêng cho nạn nhân bị ảnh hưởng; state được lưu, hình ảnh giữ rig/animation sẵn có. Cần kiểm thử người chơi thật để đánh giá cảm giác thao tác và độ khó, kể cả khi walkthrough tự động hoàn thành trong ngân sách.
