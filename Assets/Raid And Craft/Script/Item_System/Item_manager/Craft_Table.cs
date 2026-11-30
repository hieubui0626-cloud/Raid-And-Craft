/// <summary>
/// Bàn Craft/Forge của NPC: một kho lưới riêng (kế thừa Grid_Item_Container như Stash). Gắn lên object, chỉnh Width/Height.
/// Craft_Inputs.From(bàn) đọc nội dung bàn; Craft_Service thực thi trên bàn. Nên có hai bàn (Craft, Forge) để luật lọc không lẫn.
/// </summary>
public class Craft_Table : Grid_Item_Container
{
}
