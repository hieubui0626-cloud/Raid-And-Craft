using System.Collections.Generic;

/// <summary>
/// Ảnh chụp những gì đang nằm trong bàn Craft/Forge: Blueprint, món trang bị (Forge), các nguyên liệu và số lượng.
/// Craft_Filter chỉ đọc lớp này nên kiểm tra được mà không cần Unity/lưới thật.
/// Conflict = true khi bàn có vật phẩm lạ (không phải Blueprint/nguyên liệu/trang bị), hai Blueprint khác nhau hoặc hai món trang bị:
/// khi đó không có kết quả nào.
/// </summary>
public sealed class Craft_Inputs
{
    public Blueprint_Item_Data Blueprint { get; private set; }
    public Item_Instance Equipment { get; private set; }
    public bool Conflict { get; private set; }
    public List<Material_Stack> Materials { get; } = new List<Material_Stack>();

    public bool IsEmpty => Blueprint == null && Equipment == null && Materials.Count == 0 && !Conflict;

    public void SetBlueprint(Blueprint_Item_Data blueprint)
    {
        if (blueprint == null) return;

        if (Blueprint != null && Blueprint != blueprint) Conflict = true;
        else Blueprint = blueprint;
    }

    public void SetEquipment(Item_Instance equipment)
    {
        if (equipment == null) return;

        if (Equipment != null && Equipment != equipment) Conflict = true;
        else Equipment = equipment;
    }

    /// <summary>Thêm nguyên liệu; cùng loại thì cộng dồn.</summary>
    public void AddMaterial(Material_Item_Data material, int count)
    {
        if (material == null || count <= 0) return;

        for (int i = 0; i < Materials.Count; i++)
        {
            if (Materials[i].material == material)
            {
                Materials[i] = new Material_Stack(material, Materials[i].count + count);
                return;
            }
        }

        Materials.Add(new Material_Stack(material, count));
    }

    public void MarkConflict()
    {
        Conflict = true;
    }

    /// <summary>Dựng từ các chỗ đang có trong lưới bàn (Grid_Item_Container.GetPlacement).</summary>
    public static Craft_Inputs From(IEnumerable<Grid_Placement> placements)
    {
        var inputs = new Craft_Inputs();

        foreach (Grid_Placement p in placements)
        {
            if (p.IsEmpty) continue;

            if (p.Instance != null) inputs.SetEquipment(p.Instance);
            else if (p.Item is Blueprint_Item_Data blueprint) inputs.SetBlueprint(blueprint);
            else if (p.Item is Material_Item_Data material) inputs.AddMaterial(material, p.Count);
            else inputs.MarkConflict();
        }

        return inputs;
    }

    /// <summary>Dựng từ một kho lưới (bàn Craft/Forge là một Grid_Item_Container).</summary>
    public static Craft_Inputs From(Grid_Item_Container container)
    {
        var list = new List<Grid_Placement>();
        for (int i = 0; i < container.PlacementCount; i++) list.Add(container.GetPlacement(i));
        return From(list);
    }
}
