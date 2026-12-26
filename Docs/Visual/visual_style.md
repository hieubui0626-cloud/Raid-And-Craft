# Chuẩn visual của Raid And Craft

Bản nháp 2026-12-26. Mỗi mục ghi rõ nguồn:
**[Chốt]** = Kizzul đã quyết, **[Đo]** = đo từ asset thật, **[Đề xuất]** = Claude đề xuất, chưa được duyệt.

Ngưỡng số nằm ở `.claude/skills/visual-check/standards.json`. Sửa số thì sửa ở đó.

## 1. Hướng chung

- [Chốt] Realist dark fantasy: chất liệu thật (lông, da, vải, gỗ), không bóng nhựa, không kiểu hoạt hình.
- [Chốt] Đồ do người làm (vũ khí, nhà, đạo cụ) theo phong cách Đông Á. Đá, cây, địa hình giữ kiểu tự nhiên.
- [Chốt] Mỗi boss có nét riêng, không lặp ý tưởng của boss khác (ví dụ Đại Hùng không lộ xương sọ).
- [Chốt] Không dùng hoạ tiết văn hoá hoặc tín ngưỡng có thật lên quái. Hoạ tiết phải là thiết kế riêng.
- [Chốt] W_0-1: đêm mưa, tông xanh lạnh tối, không lửa hay đuốc. Nguồn sáng là ma trơi, đom đóm và phép.

## 2. Màu và chất liệu của model

[Đo] Player, Tiger Ghoul và SkullCat, texture cũ (bị chê "stylized quá") và texture dark fantasy (Player, Tiger Ghoul được nhận xét "khá ổn"):

| BaseColor | Bản bị chê | Bản dark fantasy | Ngưỡng |
|---|---|---|---|
| Độ sáng trung bình | 0,52 – 0,57 | 0,28 – 0,33 | 0,12 – 0,42 |
| Vùng sáng nhất (p95) | 0,70 – 0,75 | 0,46 – 0,54 | tối đa 0,62 |
| Độ bão hoà trung bình | 0,20 – 0,28 | 0,22 – 0,30 | tối đa 0,55 |
| Diện tích màu rực | 0,1 – 0,4% | 0 – 0,5% | tối đa 2% |

- Độ sáng là số phân biệt rõ nhất. Độ bão hoà và màu rực không tách được hai nhóm, chỉ dùng để chặn ca quá lố.
- Đại Hùng (0,18) và Thiên Lộc (0,20) tối hơn Player, vẫn nằm trong ngưỡng. Hai con này chưa được duyệt texture.
- [Đề xuất] Màu rực chỉ dành cho mắt, phép và điểm phát sáng, đặt trong Emission.
- [Đo] Smoothness trung bình của các bản dark fantasy: 0,15 – 0,35. Chỉ để tham khảo.
- Bắt buộc có đủ BaseColor, Normal, MetallicSmoothness.

## 3. Ngân sách

| Loại | Tris tối đa | Texture | Nguồn |
|---|---|---|---|
| Quái thường | 4.000 | 2K | [Đề xuất] |
| Elite | như quái thường | như quái thường | [Chốt] dùng lại model quái thường |
| Boss | 25.000 | 2K | [Đề xuất] |
| Player | 15.000 | 2K | [Đề xuất] |
| Vũ khí | 3.000 | 2K | [Đề xuất] |
| Đạo cụ | 5.000 | 2K | [Đề xuất] |

[Đo] Đang có: Player 7.324 (gồm 2 vũ khí mẫu), SkullCat 11.590, Tiger Ghoul 11.760, Đại Hùng 13.430, Thiên Lộc 15.258.
SkullCat đang vượt mức quái thường: cần quyết định giảm mesh hay nới mức.

[Chốt] Elite không có model riêng: là quái thường được buff, phóng to hơn và thêm chút hiệu ứng.

## 4. Ánh sáng và camera

- [Đo] Camera game: cao 10 m, lùi 10 m, nghiêng 45°, FOV 35. Asset phải đọc được ở góc này, không chỉ khi nhìn gần.
- [Đo] Look của W_0-1 là `Look_Night_Rain_Cold`: nắng xanh (0,52 / 0,68 / 1), sương 16–58 m, Saturation −18, White Balance −18, ACES.
- [Đo] Player cao 1,70 m. Chiều cao từng boss chưa chốt.

## 5. VFX và UI

- [Đề xuất] VFX: nhân vật phải vẫn đọc được khi hiệu ứng chạy, lõi sáng nhỏ, phần còn lại tối. So bằng ảnh chụp trong game.
- UI chưa có chuẩn: UI trong game hiện là bản tạm. Bổ sung mục này khi có bản UI chính thức.

## 6. Ảnh chuẩn

Danh sách ảnh cần có ở `Docs/Visual/Ref/README.md`.
