using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Danh sách Ailment dùng trong game (Create -> Raid And Craft -> Ailment Database).
/// Đặt asset tên "Ailment_Database" trong một thư mục Resources để dùng; không có thì mọi Ailment dùng giá trị mặc định trong code.
/// Loại nào không có trong danh sách cũng dùng mặc định.
/// </summary>
[CreateAssetMenu(menuName = "Raid And Craft/Ailment Database", fileName = "Ailment_Database")]
public class Ailment_Database : ScriptableObject
{
    public const string ResourcePath = "Ailment_Database";

    [SerializeField] private List<Ailment_Data> ailments = new List<Ailment_Data>();

    private static Ailment_Data[] active;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => active = null;

    /// <summary>Mọi Ailment, theo thứ tự Ailment_Type.</summary>
    public static IReadOnlyList<Ailment_Data> All
    {
        get
        {
            if (active == null) Build();
            return active;
        }
    }

    public static Ailment_Data Get(Ailment_Type type) => All[(int)type];

    private static void Build()
    {
        var types = (Ailment_Type[])Enum.GetValues(typeof(Ailment_Type));
        active = new Ailment_Data[types.Length];

        var db = Resources.Load<Ailment_Database>(ResourcePath);
        if (db != null)
        {
            foreach (Ailment_Data d in db.ailments)
            {
                if (d == null) continue;
                int i = (int)d.type;
                if (i >= 0 && i < active.Length && active[i] == null) active[i] = d;
            }
        }

        for (int i = 0; i < active.Length; i++)
            if (active[i] == null) active[i] = Ailment_Data.CreateDefault((Ailment_Type)i);
    }
}
