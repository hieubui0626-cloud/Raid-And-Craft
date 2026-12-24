# Devlog - Raid And Craft

Ghi chú tiến độ theo ngày. Mới nhất ở trên.

## 2026-12-17 -> 2026-12-24 - Môi trường, scene W_0-1 đêm mưa, trại Base_1-1, model nhân vật, đổi tên vũ khí

PR: #34, #36, #37, #38, #39, #40, #41, #42, #43, #44 (đã merge). Thêm các commit user tự đẩy lên main (animation, UI kit, model Player mới, Base_1-1).

### Đã xong
**M3 - Dữ liệu W_1-1 Farming (PR 34)**
- `Map_Profile_W_1-1_Farming` (10 quái / 1.2s / 25 kill), Director Farming Beast + Golem, rơi đồ theo Rules, thưởng Rank x1 -> x3. Phần hình ảnh map chưa làm.

**Bộ công cụ môi trường (PR 36, 37)**
- Shader `RAC/Env/Lit_Moss` (rêu phủ mặt hướng lên) và `RAC/Env/Foliage_Wind` (lá có gió, ánh xuyên lá), chạy được với SRP Batcher và GPU Resident Drawer.
- `Env_Global_Settings` (preset Wolcen / Immortal, phím F10), `Env_Perf_HUD`, `Env_Test_Camera`, Megascans Importer, Env Test Scene Builder, menu Apply GTX 1660 Render Settings.
- Env Manager (user): hệ Look (preset ánh sáng + post), bụi mù, đuốc, gói môi trường nhiệt đới, scene Env_Demo.
- User test: placeholder preset Immortal đạt 284 FPS, 112 batches, 18k tris.

**Scene W_0-1 (PR 39, 43, 44)**
- v5 "Forest Outskirts -> Encampment" (PR 39): kit môi trường tự dựng trong Blender (vách đá, cầu, rào, cổng trại, tháp canh, lều, miếu, bia mộ...), terrain 5 lớp texture, tool `RAC/Environment/W_0-1 Builder`.
- v6.1 "đường rừng đêm mưa" (PR 43, thay v5): terrain 140×90 m, suối 11 m chỉ qua được bằng cầu ghép thân gỗ, đồi + dốc lên, vết bánh xe. Model tự nhiên CC0, mưa, ma trơi, đom đóm, preset `Look_Night_Rain_Cold`. Tool `RAC/Environment/W_0-1 v6.1 (đêm mưa)` tạo 2 scene: `W_0-1_v61_Full` và `W_0-1_v61_Terrain`. `W_0-1.unity` gốc không đổi.
- User (commit 1806c54): mặt đất ướt, vũng nước, shader `River_Flow`, tia mưa bắn; Base_1-1 = trại trên đồi với 3 NPC.
- PR 44: sửa sông bị trong suốt, nhãn Gate bị to theo scale, chữ EXP (trắng đậm trên nền hổ phách), lỗi compile `Volumetric_Water` và `Env_Foliage_Wind`.

**UI và điều khiển (PR 38, 40)**
- `Player_Stats_UI` có chế độ tab giống Stash (mỗi Layer View một tab).
- Tuỳ chọn Anchor On Skill Hold (mặc định tắt): giữ phím skill có Allow Movement quá 0.18 s thì tạm đi kiểu Cursor Anchor, thả phím về như cũ.

**Vũ khí (PR 41, 42)**
- Crossbow -> Arquebus (súng hoả mai), Scepter -> Cudgel (1H và 2H). Chỉ đổi tên, giữ chỉ số; asset giữ GUID, itemId đổi theo tên mới.
- User thêm animation pack One_Hand / Two_Hand / Bow, animation súng, và thay model Player mới.

**Model nhân vật (Blender, ngoài repo)**
- Player: retopo sạch v3 -> v5 (~7k tris, toàn quad), texture làm lại; rig có control (52 xương `mixamorig:*`, khớp Avatar Humanoid).
- Boss Tiger Ghoul: bỏ chân thừa bằng mirror, low-poly v2 ~11.8k tris, rig Generic 78 xương.
- Enemy SkullCat: bỏ chân thừa, decimate 11.6k tris, bake lại normal, rig Generic. User test: dùng được.
- Texture hướng realist dark fantasy cho SkullCat, Player, Tiger Ghoul.

**Khác**
- PSD wireframe toàn bộ UI để gửi gia công (22 màn hình), chờ user gửi ảnh để chỉnh vị trí.
- Pitch deck 16 slide.

### Quyết định đã chốt
- GPU tối thiểu GTX 1660: tối đa 600k tris, 1000 batches, 30 FPS (nhắm 60). Hướng hình ảnh giống Wolcen, tham khảo Diablo Immortal để tiết kiệm.
- Làm scene: Claude lo terrain + layout + điểm gameplay; user tự đặt môi trường/props. Vẫn giữ bước kiểm kê có / thiếu.
- Camera game nghiêng 45°, nhìn về phía bắc, nên không đặt vách hay cây to ngay phía nam đường đi.
- Chỉ giữ model tự nhiên từ gói CC0; đồ nhân tạo và nhận diện vũ khí theo phong cách Á Đông.
- Enemy thường / elite: sửa lỗi generator, decimate, bake lại normal, rig Generic tự động, texture 2K. Player và boss showcase thì retopo quad sạch.

### Đang cân nhắc (chưa chốt)
- Demo sớm khoảng 5 scene trong 4-6 tháng, hay đi thẳng Early Access. Claude khuyên: 3 scene hoàn chỉnh + 2 biến thể, demo trước, EA sau (mốc Steam Next Fest 06/2027).
- Không chuyển save demo sang bản chính.

### Việc tiếp theo
- W_0-1: chọn vũ khí khởi đầu (NPC trinh sát cho chọn), dựng đoàn xe bị tấn công, NPC, prefab Tiger Ghoul (đang dùng tạm Boss_Beast), thêm scene mới vào Build Settings / World Map.
- Animation cho Tiger Ghoul, đưa Player mới vào Unity (Scale Factor ~1.6).
- Model / icon / âm thanh cho Arquebus và Cudgel.
- M3 hình ảnh W_1-1, M4 NPC Base, M5 boss showcase, M6 tutorial / Settings / build / video.

## 2026-12-08 -> 2026-12-17 - Atlas, Material_Family, Magic Circuit, QoL, dọn dẹp, cân bằng, vertical slice M2-M3

PR: #16, #18, #19, #20, #21, #22, #23, #24, #25, #26, #27, #28, #30, #31, #32, #33 (đã merge). #34 đang mở. #17, #29 đóng không merge.

### Đã xong
**S7 - Atlas (PR 16, 18)**
- Điểm Atlas = Instance Complete + lần đầu hạ boss mỗi cặp Scene × family. Chưa có ô socket.
- Atlas mở từ nút trên World Map (bỏ phím N). Relic Grid cố định kích thước (bỏ bonus cột/hàng từ Atlas). Panel preview World Map luôn hiện.
- Hoàn tất nâng cấp Scene S1-S7.

**Skill và di chuyển khi kênh skill (PR 19, 20, 25, 26)**
- Arc Lightning Chain; chuột trái và phải đều là di chuyển (không còn đánh thường bằng chuột).
- Channeling có Allow Movement: click đặt điểm đến cố định, thân quay theo cursor (`Destination_Ramp`).
- `Cursor_Anchor`: neo = vị trí chuột lúc bấm, đi theo độ lệch chuột so với neo, mặt luôn nhìn cursor (đi lùi được). Dead Zone 15px, Max Radius 120px, Recenter 0.
- Di chuyển thường: giữ chuột = anchor, tap = pathfind. Là TUỲ CHỌN người chơi (`Player_Controller.CursorAnchorMove`, PlayerPrefs); mặc định Click To Move.

**Material_Family (PR 21)**
- Dữ liệu Armor/Jewelry + công cụ sinh `Craft_Catalog`. Pool affix tách theo family; Elemental Dust có thêm kháng nguyên tố. User test OK.

**Magic Circuit (PR 22)**
- Magic Circuit là nguồn skill DUY NHẤT của Player, qua Skill Rune (`Skill_Rune_Data`). Node = ô chứa Rune từ Inventory + bảng tổng chỉ số.
- Layout v2: 225 node, 16 Great node mỗi node đúng 1 dây vào; zone tô màu, chỉ tăng `Circuit_Zone.affectedStats`.
- 15 Rune chỉ số + Skill Rune Dual Strike / Arc Lightning. Debug F7 (+10 điểm) / F8 (rune).

**QoL Q1-Q6 (PR 23, 24)**
- Q1 bảng xác nhận xoá, Q2 trùng skill trên hotbar, Q3 Block = giảm 30% + stat (trần 75%, đòn bị chặn không gây ailment), Q4 hệ Ailment mới (7 loại), Q5 Atlas nhiều cấp.
- Q6 Stash dùng chung tài khoản (`account.json`), Stash đặc biệt theo tab (Material theo family × tier, Influ/Skill dạng lưới), mở qua NPC.
- Craft/Forge mở từ Player bằng N, chỉ ở Town hoặc Safe_Zone; craft trực tiếp từ Stash (Ctrl + click); Deposit All.

**Dọn dẹp (PR 27, 28)**
- Menu Create gom về `RAC/<feature>/`, phím tắt gom vào `Game_Keys.cs`, Esc qua `UI_Escape`, debug F7-F12 chỉ ở Editor/Dev build.
- Xoá item làm tay cũ, trỏ lại sang item sinh tự động. Gỡ Logs/, *.csproj, *.sln khỏi git.
- Nhân vật mới có Skill_Rune_Default_Attack lắp sẵn ở node Core, gán ô Q.

**Tiêu chuẩn cân bằng (PR 30, 31)**
- `Balance_Standard` SO + `Balance_Math` + cửa sổ `RAC/Balance/Balance Standard Preview`.
- Weight Map vũ khí (v4, 13 loại): trục Physical↔Magic × xa↔cận; Action Speed 1.2 ở góc -> 1.8 ở giữa; 2H ×1.7. Kiểu tấn công Melee / Hybrid / Ranged.
- Bước 2a: ghi vũ khí vào `Craft_Catalog` (6 `Weapon_Kind` mới, sát thương phụ cho vũ khí lai). Chuẩn hoá `Weapon_Data`.
- Áp chuẩn đặt tên: `Equip_Weapon_{Kind}_{1H|2H}`, `Mat_{Family}_T{n}`...; enum `Weapon_Family` -> `Weapon_Class`.

**Vertical slice M2 - Animation (PR 32)**
- Hướng lai: clip nền + Blend Tree 2D locomotion, layer action cho skill. `Unit_Animation_Set` SO + editor (Upper Body Mask / Build Controller / Setup Selected Unit), `Unit_Locomotion_Animator`, trigger `Skill_Start`.
- Death / Hit_React / Stun (`Unit_Reaction_Animator`). Bộ animation One_Hand cơ bản đủ (làm trong Blender).

**Vertical slice A5 - Cảm giác đánh (PR 33)**
- Hit-stop (animator.speed), `Camera_Shake`, hit flash, âm thanh, ô VFX hit spark, vignette máu thấp (`Combat_Feedback_Config`).
- Thử nghiệm Arc Sweep (tắt mặc định), đường quét XY / Mirror / Alternate A-B theo từng dòng Action.
- Đạn bay parabol tốc độ (`projectileSpeedFalloff` 1.6, cùng tốc độ trung bình). User test: gameplay mượt.

### Quyết định đã chốt
- Mục tiêu 2027: vertical slice 3 scene để gọi vốn nhỏ: W_0-1 Boss Rush, Base_1-1 (NPC, Craft, Atlas, Magic Circuit), W_1-1 Farming. Ngừng thêm hệ thống mới. Thứ tự M1-M6.
- Tiêu chuẩn cân bằng "đủ dùng", bước 2b (affix, đường cong quái, Penetration) hoãn sau slice.
- Quy trình làm scene: user gửi mô tả + concept -> Claude kiểm kê có / thiếu -> user duyệt -> bổ sung. Mục tiêu PC, URP, tối thiểu 30 FPS.
- Kiếm tiền lâu dài (chỉ ý tưởng): skin craft được, dòng roll thuần trang trí, không NFT.

### Đang làm
- PR 34 (M3): dữ liệu W_1-1 Farming (profile 10 / 1.2s / 25 kill, family Beast + Golem, rơi đồ theo Rules). Chờ test Unity.
- Blockout W_0-1 từ mask (rừng, suối, cầu gỗ) trong `/mnt/project-files/scene-W_0-1/`.
- Pitch deck 16 slide (nội dung tiếng Việt, còn chỗ [ĐIỀN]).

### Việc tiếp theo
- M3: hình ảnh W_1-1 khi có mô tả + concept.
- M4: NPC cho Base_1-1. M5: boss showcase. M6: tutorial, Settings (gồm tuỳ chọn Cursor Anchor), build, video.
- Để sau: chọn 1 trong 3 phần thưởng khi lên Rank, combo Dual_02/03, Dodge, map Armor/Jewelry.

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
