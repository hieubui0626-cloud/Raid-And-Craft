---
name: visual-check
description: Kiểm tra asset hình ảnh có hợp tone Raid And Craft không. Bắt buộc chạy trước khi bàn giao hoặc mở PR có model, texture, material, VFX, scene, ánh sáng, icon hay UI mới hoặc sửa.
---

# visual-check

Chuẩn: `Docs/Visual/visual_style.md`. Ngưỡng số: `standards.json` cạnh file này.

## 1. Trước khi làm

1. Đọc `Docs/Visual/visual_style.md` và xem các ảnh trong `Docs/Visual/Ref/`.
2. Asset mới phải có concept đã được user duyệt. Chưa có thì hỏi, không tự dựng.

## 2. Đo và render

Lệnh dưới dùng `python` khi đã `pip install bpy`. Trên máy có Blender, thay `python X` bằng `blender -b -P X --`.
Model Player để so nằm trong Git LFS: `git lfs pull --include "Assets/Raid And Craft/in-game Activities/Unit/Player/Model/DarkFantasy/Player_DarkFantasy_Model.fbx"`.

**Model, vũ khí, đạo cụ** (`--tex` là đường dẫn bỏ phần `_BaseColor.png`; thêm `TÊN=đường_dẫn` cho từng material):

```
python .claude/skills/visual-check/scripts/visual_check.py model Boss.fbx --type boss --height 3 --tex Cloth=Tex/Boss_Cloth --tex Tex/Boss_Body --out <thư mục tạm>
```

`--type`: creep, elite, boss, player, weapon, prop. `elite` là model quái thường ở cỡ lớn hơn, cùng ngân sách với `creep`. Kết quả: `report.md`, `sheet.png` (asset cạnh Player: sáng trung tính, sáng đêm mưa, góc camera game).

**Scene, ánh sáng, VFX, UI**: cần ảnh chụp trong game. Không tự chụp được thì xin user một ảnh Game view.

```
python .claude/skills/visual-check/scripts/visual_check.py shot moi.png --ref Docs/Visual/Ref/<ảnh cùng loại>.png --out <thư mục tạm>
```

Chưa có ảnh chuẩn cùng loại thì nói rõ là chưa so được, không tự chọn ảnh khác thay.

## 3. Nhìn ảnh và chấm

Mở `sheet.png` xem thật rồi chấm từng mục ĐẠT hoặc LỆCH, kèm một câu lý do chỉ vào chỗ cụ thể trong ảnh:

1. Đứng cạnh Player có giống cùng một game không?
2. Chất liệu có thật không, hay bóng nhựa, hoạt hình, vẽ viền?
3. Ở góc camera game còn nhận ra hình dáng và phần quan trọng không?
4. Có chỗ nào quá sáng hoặc quá rực so với xung quanh không?
5. Đúng phong cách không (đồ nhân tạo Đông Á, không hoạ tiết văn hoá có thật trên quái, không trùng ý tưởng boss khác)?
6. Có lỗi hiển thị không (đường nối UV, lỗ, vết bẩn, texture vỡ)?

Có mục LỆCH, kể cả số đo, thì sửa rồi chạy lại từ bước 2. Sau 3 vòng vẫn lệch thì dừng và báo user.
Không sửa `standards.json` để cho qua. Nếu nghĩ ngưỡng sai, nói với user và để user quyết.

## 4. Ghi phiếu check

GitHub báo lỗi khi PR có file visual mà thiếu phiếu, hoặc file đã đổi sau khi check. Phiếu chỉ có chữ và số, không có ảnh.
Chạy `visual_check.py` trên đúng file nằm trong `Assets/`, rồi:

```
python .claude/skills/visual-check/scripts/visual_record.py write --name Unit_Enemy_X --out <thư mục tạm> --covers <file visual khác thuộc cùng asset, ví dụ .mat> --review "ĐẠT: lý do mục 1" --review "ĐẠT: lý do mục 2" ... (đủ 6)
```

Commit phiếu `Docs/Visual/Checks/<name>.json` cùng asset. Thử trước khi push: `visual_record.py check --base origin/main`.
Sửa asset thì check và ghi phiếu lại. Chỉ dùng `--user-exception "lý do"` cho mục LỆCH khi user đã đồng ý.
Chỉ user được quyết định bỏ qua cả bước này, bằng dòng `Visual-check: bỏ qua - <lý do>` trong mô tả PR.

## 5. Bàn giao

- Gửi user `sheet.png`, bảng số đo và bảng chấm 6 mục. Ghi rõ mục nào là đo, mục nào là Claude nhận xét.
- Nói rõ: render Blender chỉ mô phỏng gần đúng ánh sáng Unity (không có sương, mưa, post). User cần xem lại trong Unity.
- Chờ user duyệt ảnh rồi mới merge.
- Repo public: không commit `sheet.png` hoặc ảnh boss chưa công bố.
