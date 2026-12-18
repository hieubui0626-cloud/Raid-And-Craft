# Env Manager

Menu: **RAC/Environment/Env Manager**

| Tab | Việc |
|---|---|
| Tổng quan | Số lượng asset theo category, profile đang dùng, quy trình gợi ý |
| Thư viện | Xem/lọc asset đã đăng ký, sửa category/tag/scale, bật/tắt, quét prefab có sẵn |
| Thêm tài nguyên | Quy trình nhập pack mới: nguồn → phân loại → 5 bước xử lý → kiểm tra |
| Dựng scene | Profile theo scene: vùng, lối đi, vùng cấm, các layer rải; Build/Xoá từng layer |
| Vẽ tay | Cọ trong Scene view: click = đặt, Ctrl+click = xoá |
| Kiểm tra | Ngân sách từng asset (tris, đơn vị, LOD, collider, texture) + thống kê scene |
| Cài đặt | Thư mục, tên shader, ngân sách (asset `Env_Library`) |

## Dữ liệu
- `Assets/Raid And Craft/Visual/Environment/Env_Library.asset` – thư viện + cấu hình chung (một asset).
- `Env_Profile_<scene>.asset` – công thức dựng của từng scene (cạnh file scene).
- Object do tool sinh nằm dưới GameObject gốc `rootName` của profile (mặc định `Env_Generated`):
  một nhóm con cho mỗi layer + nhóm `Painted` cho vẽ tay. **Build/Xoá chỉ đụng vào root này.**
  Object đặt tay nên đặt ngoài root; thêm đường dẫn vào "Avoid Paths" để layer rải tránh chúng.

## Quy trình thêm tài nguyên
1. Chuẩn bị theo quy ước (đơn vị mét, pivot đáy, `SM_*.fbx`, mesh `_LOD0..`, material `M_*`, texture `T_*_BC/_N/_MS`).
2. Tab *Thêm tài nguyên* → chọn thư mục ngoài (copy vào `Packs/<pack>`) hoặc thư mục trong Project.
3. Chọn category/tag/collider → chạy 5 bước (hoặc "Chạy tất cả").
4. "Kiểm tra các asset vừa nhập" → sửa cảnh báo (nhất là kích thước > 15 m = nghi sai đơn vị cm).
5. Asset đã vào Thư viện → dùng được ngay ở Dựng scene / Vẽ tay.

## Ghi chú
- Rải có seed cố định nên Build lại cho cùng kết quả; đổi `seed` để ra bố cục khác.
- `Env_Megascans_Importer` (cũ) vẫn dùng được để nhập thô Megascans; Env Manager dùng quy ước tên `SM_/M_/T_`.
- Importer riêng của pack Tropical: `RAC/Env/Tropical Pack/*` (dựa trên manifest.json).

## Ánh sáng / hậu kỳ (tab "Ánh sáng")
- `Env_Look_Profile` (asset): nắng, ambient trilight, sương, khoảng cách bóng + 1 Volume Profile (tonemapping ACES, bloom, color, vignette...).
- `Env_Look_Director` (component trong scene, object `Env_Look`): áp profile; chạy cả Edit Mode. Mỗi scene một tâm trạng cố định, không chuyển cảnh.
- 3 preset mẫu trong `Assets/Raid And Craft/Visual/Environment/Look/`: Tropical_Day, Overcast_Wet, Ruins_Torch (menu RAC/Environment/Look/Tạo 3 preset mẫu).
- Không dùng chung với preset Wolcen/Immortal của `Env_Global_Settings` trong cùng scene (để trống ô Sun/Volume ở đó).
- Camera phải bật Post Processing. Khoảng cách bóng chỉ đổi khi Play (không làm bẩn URP asset ở Edit Mode).
- Ruins_Torch cần thêm Point Light ấm (đuốc/phép) mới ra đúng chất; preset chỉ lo phần nền.
