using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tính năng Nói chuyện của NPC (gắn cùng Npc_Manager): hiện lần lượt các câu thoại trên bảng tương tác,
/// nút "Tiếp" sang câu sau, câu cuối có "Quay lại" (về bảng chọn) và "Đóng".
/// Bản tối giản làm mẫu; sau này thay bằng hệ hội thoại có nhánh/quest mà không đụng tới Npc_Manager.
/// </summary>
[DisallowMultipleComponent]
public class Npc_Talk : Npc_Feature
{
    [Header("Hội thoại")]
    [SerializeField, TextArea(2, 5)] private List<string> lines = new List<string> { "Xin chào, lữ khách." };

    protected override string DefaultLabel => "Nói chuyện";

    public override bool IsAvailable(World_Item_Picker interactor) => lines.Count > 0;

    public override void Open(World_Item_Picker interactor)
    {
        ShowLine(interactor, 0);
    }

    private void ShowLine(World_Item_Picker interactor, int index)
    {
        if (interactor == null || index < 0 || index >= lines.Count) return;

        var options = new List<Npc_Interaction_UI.Option>();
        if (index < lines.Count - 1)
        {
            options.Add(new Npc_Interaction_UI.Option("Tiếp", () => ShowLine(interactor, index + 1)));
        }
        else
        {
            options.Add(new Npc_Interaction_UI.Option("Quay lại", () => Npc.ShowMenu(interactor)));
            options.Add(new Npc_Interaction_UI.Option("Đóng", Npc_Interaction_UI.Instance.Close));
        }

        Npc_Interaction_UI.Instance.Show(Npc, interactor, lines[index], options);
    }
}
