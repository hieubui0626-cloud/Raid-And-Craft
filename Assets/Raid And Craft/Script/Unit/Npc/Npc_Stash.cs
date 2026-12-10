using UnityEngine;

/// <summary>
/// Tính năng Stash của NPC (gắn cùng Npc_Manager): thêm nút "Stash" trên bảng tương tác, bấm thì mở Stash_Panel.
/// Đi xa NPC (tầm tương tác của Npc_Manager + một chút) thì panel tự đóng. Cần Stash_Panel trong Scene (gắn lên Canvas).
/// </summary>
[DisallowMultipleComponent]
public class Npc_Stash : Npc_Feature
{
    protected override string DefaultLabel => "Stash";

    public override void Open(World_Item_Picker interactor)
    {
        if (interactor == null) return;

        Stash_Panel panel = Stash_Panel.Instance;
        if (panel == null)
        {
            Debug.LogWarning($"[{nameof(Npc_Stash)}] Scene chưa có Stash_Panel (gắn lên Canvas, gán Stash Panel).", this);
            return;
        }

        panel.Open(Npc, interactor.transform);
    }
}
