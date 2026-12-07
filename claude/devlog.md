# Devlog - Raid And Craft

Ghi chú tiến độ theo ngày. Mới nhất ở trên.

## 2026-12-05 -> 2026-12-07 - Scene system S1 rework, S3-S6

PR: #9, #10, #11, #12, #13, #14 (đã merge vào main)

### Đã xong
**Rework modifier (PR 9)**
- Modifier cộng dồn không giới hạn (`Max Stacks` 0 = vô hạn), mọi hệ số cộng (additive). Giá trị chốt lúc bốc, nhân theo bậc Rank (`rankTiers` của database), trọng số bốc giảm theo stack (`stackWeightDecay`).
- `Kind`: Difficulty / Reward / Mixed. Lên Rank bốc 1 khó + 1 thưởng (Mixed không bốc theo Rank).
- Dòng thưởng có trần theo Scene (`Max Reward Multiplier`, `Max Tier Offset`); HUD hiện `MAX`, modifier thưởng đã chạm trần không được bốc nữa.
- HUD Tab tách 2 cụm khó (đỏ) / thưởng (vàng), bảng chỉ mở rộng xuống dưới.

**S3 - Vòng Farming (PR 10)**
- Hunting -> đủ Kill Quota -> pha Boss (creep dừng, boss xuất hiện sau `Boss Spawn Delay`) -> hạ boss -> lên Rank (level + `Levels Per Rank`, bốc modifier, family mới, kill về 0). Hạ boss đầu tiên = node Complete. Gate Farming mở từ đầu.
- `Farming_HUD` dọc bên phải (RANK / family / Kills hoặc BOSS / túi lượt; Boss Rush hiện `Boss x / N`), hook UnityEvent `onRankUp`, `onBossSpawned` cho VFX.
- `Boss_Health_Bar_UI`: tên + thanh máu + số HP của boss.

**S4 - Túi lượt, lưu lượt, Continue / Reset (PR 10, 11, 12)**
- `Run_Loot_Bag`: đồ và Coin của Rank đang dở nằm trong túi; chốt vào Inventory khi lên Rank (dư ở lại túi) và khi rời Scene / về Menu / thoát game (dư bị mất, có thông báo). Chết = mất túi. Đồ của Rank đã xong nhặt vào thẳng Inventory.
- Lưu lượt (Rank, family, modifier không phải Starting) trong `Scene_State_Entry`; vào lại Scene thì nối tiếp, kill về 0. Chết vẫn Continue được.
- World Map: chọn node còn lượt dở hiện panel Continue / Reset (Reset = `freshStart`).
- Sửa lỗi: nạp save mặc trang bị lại đúng ô đã lưu (Shield / vũ khí một tay ở OffHand không còn bị tháo khi chuyển Scene).

**S5 - Boss đặc trưng (PR 13)**
- `Boss_Signature`: tên + danh hiệu, chỉ số cộng theo Rank, phase theo % máu (Enrage, gọi lính, thêm skill, Announce, UnityEvent).
- Thanh máu boss: danh hiệu, vạch mốc phase, ô `Announce Text`.
- Loot đặc trưng (`Signature Loot`) tăng theo Rank; boss đầu tiên của mỗi family trong mỗi Scene chắc chắn rơi 1 món (`Boss_First_Kill_Store`, có lưu save).

**S6 - Relic Grid (PR 14)**
- `Relic_Item_Data` (công dụng `Relic`) chứa modifier; tooltip hiện dòng khó / thưởng.
- `Relic_Grid` trên PlayerPrefab: lưới chung mọi node, mặc định 4x3 (chỉnh được), chỉ nhận relic, có lưu save.
- Mở map ở Gate hiện Relic Panel; Ctrl + click chuyển relic giữa Inventory và lưới.
- Vào lượt mới ở Instance (lần đầu hoặc Reset) dùng hết relic, modifier vào Scene với nguồn Relic; Continue giữ relic. Lượt có relic được lưu từ Rank 1.

### Quyết định đã chốt
- Phase boss trước mắt chỉ Enrage + gọi lính.
- Rơi chắc chắn tính một lần cho mỗi cặp Scene + family.
- Relic Grid dùng chung cho mọi node; nằm trên PlayerPrefab vì cần lưu save.
- Inventory đầy khi rời Scene: đồ dư trong túi lượt bị mất (có thông báo).

### Việc tiếp theo
- S7 Atlas (bản đồ kiểu Magic Circuit cho World Map, nâng Relic Grid): chưa gửi thiết kế.
- Sau khi xong nâng cấp Scene: tinh chỉnh và đưa thiết kế Material_Family mới vào project.
- Chọn "1 trong 3 phần thưởng" khi lên Rank (để sau).

## 2026-12-04 - Scene system S1-S2

Commit: `71b95fb` (Scene system S1-S2: modifier database, modifier HUD, enemy family spawn director)

### Đã xong
**S1 - Scene modifier**
- `Scene_Rule_Modifier`: `modifierId`, bốc theo Rank (`Weight`, `Min Rank`, `Exclusion Group`, `Max Stacks`), tách phần khó / phần thưởng. Tích `Rollable By Rank` mà thiếu một trong hai phần thì Console cảnh báo.
- `Basic_Scene_Rule_Modifier`: chỉ số quái (`enemyStatModifiers`), hệ số `maxAlive` / `killQuota` / `spawnInterval`, thêm family quái, số family trộn.
- `Scene_Modifier_Database`: tra theo id, báo trùng id, bốc theo Rank có trọng số và luật loại trừ.
- `Scene_Info`: modifier có nguồn (`Starting`, `Relic`, `Rank`, `Other`); `RollRankModifier`, `ClearSource`, `SetModifiers(list, source)`.
- `Enemy_Scene_Level`: áp chỉ số modifier lên quái mới rồi hồi đầy. Quái đã có giữ chỉ số cũ.
- Đã test: +50% Max Health cho 150 -> 225 HP trên quái mới.

**HUD modifier**
- `Scene_Modifier_HUD`: giữ Tab để hiện bảng ở mép phải, rộng theo dòng dài nhất; liệt kê modifier (đỏ = khó, vàng = thưởng) và phần Tổng.

**S2 - Enemy Family và Spawn Director**
- `Enemy_Family`: creep + boss (có `Min Rank`). `Enemy_Family_Database` tra theo id.
- `Enemy_Pool`: lớp trộn family của Rank hiện tại (family đầu là family chính, boss lấy từ đây trước).
- `Encounter_Profile`: chỉ còn nhịp spawn (Max Alive, Interval, Kill Quota, khoảng cách Player), dùng chung nhiều Scene.
- `Scene_Spawn_Director`: chế độ `BossRush` / `Farming`, danh sách family, `Families Per Rank`, tránh lặp family. Farming spawn dần có giới hạn sống cùng lúc, đếm kill.
- `Enemy_Spawn_Point`: thêm `Role` (`Fixed` = như cũ, `Creep`, `Boss` lấy từ family). Farming chỉ dùng làm điểm neo.
- `Enemy_AI.AlwaysHunt` cho creep Farming.
- Asset: 5 family (Arcane, Beast, Golem, Inferno, Void) + boss prefab.

### Quyết định đã chốt
- Mỗi Rank một family; có tuỳ chọn trộn và tránh lặp family của Rank trước.
- Boss lấy từ family đang chơi theo `Min Rank`; không boss nào đủ Rank thì lấy boss có `Min Rank` thấp nhất.
- Lên Rank: quái family cũ vẫn sống, chỉ quái mới thuộc family mới.
- Family không quy định đồ rơi (vẫn do `Scene_Rules`).
- Boss Rush cũng dùng family; modifier có thể thêm family đặc biệt (mở rộng cho World Map).

### Lưu ý
- `Scene_Info` không gán Rules thì mọi modifier bị bỏ qua (`Values` = null). Director log cảnh báo, HUD hiện dòng đỏ.
- Vào lại Scene Boss Rush đang dở sẽ bốc lại family: S4 phải lưu family của lượt theo id.
- Lỗi `NoSubscription` trong Console đến từ package Unity AI Assistant, không liên quan code game.

### Tiếp theo
- **S3 - Vòng Farming**: đủ kill -> gọi boss (dừng spawn creep) -> hạ boss -> lên Rank, bốc family mới + modifier, reset kill; HUD kill / Rank.
- Sau đó: S4 lưu lượt, Continue / Reset, `Run_Loot_Bag`.
