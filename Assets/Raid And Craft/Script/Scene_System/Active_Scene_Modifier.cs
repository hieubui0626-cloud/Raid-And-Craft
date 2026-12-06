/// <summary>
/// Một modifier đang bật trong Scene: nguồn, số stack và tổng hệ số các stack (Magnitude).
/// Mỗi stack chốt hệ số theo bậc Rank lúc bốc (stack không theo Rank = 1), nên Magnitude = tổng các hệ số đó.
/// Cùng modifier + cùng nguồn = một dòng, cộng dồn stack.
/// </summary>
public class Active_Scene_Modifier
{
    public Scene_Rule_Modifier Modifier { get; }
    public Scene_Modifier_Source Source { get; }
    public int Stacks { get; private set; }
    public float Magnitude { get; private set; }

    public Active_Scene_Modifier(Scene_Rule_Modifier modifier, Scene_Modifier_Source source, int stacks, float magnitude)
    {
        Modifier = modifier;
        Source = source;
        Stacks = stacks;
        Magnitude = magnitude;
    }

    public void AddStack(float scale)
    {
        Stacks++;
        Magnitude += scale;
    }
}
