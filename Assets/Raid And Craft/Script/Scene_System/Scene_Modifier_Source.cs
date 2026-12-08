/// <summary>Modifier đến từ đâu. Dùng để xoá theo nguồn (Reset lượt xoá Rank, giữ Starting) và lưu lượt ở S4.</summary>
public enum Scene_Modifier_Source
{
    Starting = 0, // khai báo sẵn trong Scene_Info
    Relic = 1,    // relic thả vào grid khi mở lượt (S6)
    Rank = 2,     // bốc ngẫu nhiên khi lên Rank (Farming)
    Other = 3,    // code khác thêm lúc chạy
    Atlas = 4,    // node Atlas đã mở (S7), Player_Atlas đặt lại mỗi khi vào Scene / đổi Atlas
}