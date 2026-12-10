using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Toàn bộ dữ liệu một lần lưu (một slot). Chỉ chứa dữ liệu thuần, JsonUtility serialize được.
/// Mở rộng sau này: thêm field mới (quest, world...) và tăng CurrentVersion nếu đổi cấu trúc cũ.
/// Lưu ý JsonUtility: KHÔNG serialize được Dictionary, tuple, và field null của class (luôn thành object rỗng).
/// Vì vậy mọi "khoá -> giá trị" ở đây là List các entry, và "có hay không" dùng cờ bool hoặc chuỗi rỗng.
/// Vật phẩm/skill/Influ luôn lưu bằng id chuỗi (itemId, SkillId, InfluId), tra lại qua các Database khi load.
///
/// Lịch sử phiên bản:
///   1 - vị trí, máu/mana, chỉ số gốc.
///   2 - thêm tiến trình: Inventory, Coin, trang bị, kho skill + ô skill, quick-use, điểm Circuit đã tiêu, Magic Circuit
///       (xem Player_Save_Data.hasProgress; save v1 vẫn nạp được, chỉ không có phần tiến trình).
/// </summary>
[Serializable]
public class Save_Data
{
    public const int CurrentVersion = 2;

    /// <summary>Phiên bản cấu trúc dữ liệu - dùng để migrate save cũ.</summary>
    public int version = CurrentVersion;

    /// <summary>
    /// Số thứ tự lần lưu, tăng dần. Khi có cloud: bản nào revision cao hơn là bản mới hơn
    /// (không dựa vào đồng hồ máy vì có thể lệch giờ).
    /// </summary>
    public long revision;

    /// <summary>Thời điểm lưu (UTC, ISO 8601) - chỉ để hiển thị/gỡ lỗi.</summary>
    public string saveTimeUtc;

    /// <summary>Tên và lớp nhân vật của slot này (hiện ở màn chọn nhân vật). Rỗng = save cũ chưa có tên.</summary>
    public string characterName;
    public string characterClass;

    public Player_Save_Data player = new Player_Save_Data();
}

[Serializable]
public class Player_Save_Data
{
    /// <summary>Vị trí/hướng: CHỈ có nghĩa khi noPosition = false (lúc lưu Player đang ở Scene base).</summary>
    public Vector3 position;
    public float rotationY;

    /// <summary>
    /// Tên Scene "base" gần nhất Player đã ở (Scene_Kind.Base). Mở game lại sẽ nạp Scene này trước, rồi mới áp save.
    /// Rỗng = chưa biết (save cũ): giữ nguyên Scene đang mở.
    /// </summary>
    public string baseSceneName;

    /// <summary>
    /// true khi lúc lưu Player đang ở Scene tạm (Scene_Kind.Instance): không lưu vị trí, nạp lại sẽ đứng ở điểm mặc định của Scene base.
    /// Save cũ không có cờ này (= false) nên vẫn áp vị trí như trước.
    /// </summary>
    public bool noPosition;

    public float currentHealth;
    public float currentMana;

    /// <summary>
    /// Chỉ lưu GIÁ TRỊ GỐC của từng chỉ số (không lưu modifier). Cấp độ (CharacterLevel, MaxCharacterLevel) nằm trong đây.
    /// Modifier từ trang bị / Rune / cấp độ được DỰNG LẠI khi nạp các phần bên dưới, nếu lưu cả modifier sẽ bị cộng đôi.
    /// </summary>
    public List<Stat_Save_Entry> baseStats = new List<Stat_Save_Entry>();

    /// <summary>
    /// true khi bản save có phần tiến trình bên dưới (từ phiên bản 2). Save v1 không có cờ này (= false)
    /// nên khi nạp sẽ GIỮ NGUYÊN Inventory/trang bị/skill hiện có thay vì xoá sạch.
    /// </summary>
    public bool hasProgress;

    public int coins;
    public Inventory_Save inventory = new Inventory_Save();

    /// <summary>Relic Grid (S6): lưu như Inventory. Save cũ không có = lưới trống.</summary>
    public Inventory_Save relicGrid = new Inventory_Save();
    public List<Equipment_Save_Entry> equipment = new List<Equipment_Save_Entry>();

    /// <summary>Skill Player có sẵn, KHÔNG gồm skill do Skill Rune trong Magic Circuit thêm (Magic Circuit tự thêm lại khi nạp).</summary>
    public List<string> baseSkillIds = new List<string>();

    /// <summary>10 ô skill (1-5, Q-W-E-R-T): SkillId, chuỗi rỗng = ô trống hoặc ô đang chứa vật phẩm quick-use.</summary>
    public List<string> skillSlotIds = new List<string>();

    /// <summary>10 ô quick-use: itemId, chuỗi rỗng = không có vật phẩm.</summary>
    public List<string> quickUseItemIds = new List<string>();

    /// <summary>EXP hiện có trong cấp hiện tại (cấp độ nằm trong chỉ số gốc CharacterLevel).</summary>
    public int experience;

    /// <summary>Id các Instance đã Complete trên World Map. Trạng thái Unlocked suy ra từ đây (xem Player_Map_Progress). Save cũ không có field này nên coi như chưa Complete nào.</summary>
    public List<string> completedMapNodes = new List<string>();

    /// <summary>Boss đầu tiên đã hạ của mỗi family trong mỗi Scene ("Scene|FamilyId"). Xem Boss_First_Kill_Store.</summary>
    public List<string> bossFirstKills = new List<string>();

    /// <summary>Id node Atlas đã mở (S7). Điểm Atlas tự tính lại, không lưu.</summary>
    public List<string> atlasUnlocked = new List<string>();

    /// <summary>Cấp của từng node Atlas, cùng thứ tự với atlasUnlocked (Q5). Save cũ không có = mọi node cấp 1.</summary>
    public List<int> atlasLevels = new List<int>();

    /// <summary>Trạng thái các Scene đã vào (quái đã hạ...) để Instance nhớ giữa các lần vào; reset theo quy chế Scene_Rules. Xem Scene_State_Store.</summary>
    public List<Scene_State_Entry> sceneStates = new List<Scene_State_Entry>();

    public int circuitSpentPoints;
    public List<string> circuitUnlockedNodes = new List<string>();
    public List<Circuit_Socket_Save> circuitSockets = new List<Circuit_Socket_Save>();
}

/// <summary>Trạng thái một Scene của nhân vật: Id các điểm spawn đã hạ quái, lúc rời Scene và Scene đã dọn sạch chưa.</summary>
[Serializable]
public class Scene_State_Entry
{
    public string sceneName;

    /// <summary>Lần cuối Player ở Scene này (UTC ticks); 0 = chưa rõ. Dùng tính "rời Scene bao lâu".</summary>
    public long leftUtcTicks;

    /// <summary>Mọi điểm spawn của Scene đều đã bị hạ quái (lúc lưu).</summary>
    public bool cleared;

    public List<string> deadSpawnIds = new List<string>();

    // LƯỢT FARMING ĐANG DỞ (runRank = 0: không có). Kill và túi lượt không lưu: vào lại thì kill về 0, túi đã chốt khi rời Scene.
    /// <summary>Rank đã đạt của lượt Farming (0 = không có lượt).</summary>
    public int runRank;
    /// <summary>FamilyId của Rank hiện tại (tra qua Enemy_Family_Database).</summary>
    public List<string> runFamilyIds = new List<string>();
    /// <summary>Modifier của lượt (nguồn Rank / Relic / Other; Starting dựng lại từ Scene).</summary>
    public List<Run_Modifier_Save> runModifiers = new List<Run_Modifier_Save>();
}

/// <summary>Một dòng modifier của lượt Farming: id (Scene_Modifier_Database), nguồn (Scene_Modifier_Source), số stack, tổng hệ số.</summary>
[Serializable]
public class Run_Modifier_Save
{
    public string modifierId;
    public int source;
    public int stacks;
    public float magnitude;
}

/// <summary>Lưu type dạng số nguyên (giá trị enum không đổi theo quy tắc của Player_Stat_Type) để đổi tên enum không làm hỏng save.</summary>
[Serializable]
public struct Stat_Save_Entry
{
    public int type;
    public float baseValue;

    public Stat_Save_Entry(int type, float baseValue)
    {
        this.type = type;
        this.baseValue = baseValue;
    }
}

// ----------------------------------------------------------------------
// VẬT PHẨM
// ----------------------------------------------------------------------

/// <summary>Một dòng chỉ số của trang bị (Stat_Modifier_Entry). Lưu enum dạng số nguyên.</summary>
[Serializable]
public struct Modifier_Save_Entry
{
    public int stat;
    public int modifierType;
    public float value;
}

/// <summary>Một chỉ số trong một dòng Affix.</summary>
[Serializable]
public class Affix_Component_Save
{
    public int stat;
    public int modifierType;
    public float value;
    public float minRoll;
    public float maxRoll;
}

/// <summary>
/// Một dòng Affix đã roll (có thể nhiều chỉ số). Các field stat/modifierType/value/minRoll/maxRoll là bản save P1 (một chỉ số):
/// chỉ để ĐỌC khi components trống; lần lưu sau ghi vào components.
/// </summary>
[Serializable]
public class Affix_Line_Save
{
    public string affixId;
    public string format;
    public int tier = 1;
    public List<Affix_Component_Save> components = new List<Affix_Component_Save>();

    public int stat;
    public int modifierType;
    public float value;
    public float minRoll;
    public float maxRoll;
}

/// <summary>Một món trang bị cụ thể (Item_Instance): id riêng, loại (itemId), bậc, các dòng chỉ số đã roll, Influ.</summary>
[Serializable]
public class Item_Instance_Save
{
    public string instanceId;
    public string itemId;
    public int tier = 1;
    public List<Modifier_Save_Entry> baseModifiers = new List<Modifier_Save_Entry>();

    /// <summary>Bản save CŨ (trước P1): chỉ có chỉ số affix. Chỉ để ĐỌC; nạp xong chuyển thành affixLines không id, lần lưu sau ghi vào affixLines.</summary>
    public List<Modifier_Save_Entry> affixModifiers = new List<Modifier_Save_Entry>();

    /// <summary>Các dòng Affix (id, chỉ số, khoảng roll, tier).</summary>
    public List<Affix_Line_Save> affixLines = new List<Affix_Line_Save>();

    /// <summary>InfluId, chuỗi rỗng = không có Influ.</summary>
    public string influId;
    public float influRoll = 1f;

    /// <summary>Cụm/biến thể Influ đã roll (Stat_Influ_Data chọn một cụm stat). -1 = không có; save cũ chưa có field này nhận -1.</summary>
    public int influVariantIndex = -1;
}

/// <summary>
/// Một chồng vật phẩm xếp chồng trong lưới. (x, y) là ô trên-trái; (-1, -1) = không có vị trí, tự tìm chỗ trống khi nạp
/// (dùng cho vật phẩm đang cầm trên con trỏ lúc lưu).
/// </summary>
[Serializable]
public struct Stack_Save_Entry
{
    public string itemId;
    public int count;
    public int x;
    public int y;
}

/// <summary>Một món trang bị nằm trong lưới. (x, y) như Stack_Save_Entry.</summary>
[Serializable]
public class Instance_Save_Entry
{
    public int x;
    public int y;
    public Item_Instance_Save item = new Item_Instance_Save();
}

/// <summary>Lưới Inventory: kích thước (để giữ phần mở rộng sau này) và mọi vật phẩm trong đó.</summary>
[Serializable]
public class Inventory_Save
{
    public int columns;
    public int rows;
    public List<Stack_Save_Entry> stacks = new List<Stack_Save_Entry>();
    public List<Instance_Save_Entry> instances = new List<Instance_Save_Entry>();
}

/// <summary>Món đang mặc ở một ô trang bị. slot = số nguyên của Equipment_Slot.</summary>
[Serializable]
public class Equipment_Save_Entry
{
    public int slot;
    public Item_Instance_Save item = new Item_Instance_Save();
}

/// <summary>Vật phẩm đang lắp ở một ô của một node Magic Circuit.</summary>
[Serializable]
public struct Circuit_Socket_Save
{
    public string nodeId;
    public int index;
    public string itemId;
}

/// <summary>
/// Dữ liệu CHUNG cho cả tài khoản (file riêng "account.json", không thuộc slot nhân vật nào): hiện có Stash (Q6a).
/// Xoá/tạo nhân vật không đụng tới file này.
/// </summary>
[Serializable]
public class Account_Save_Data
{
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;
    public long revision;
    public string saveTimeUtc;

    public Inventory_Save stash = new Inventory_Save();

    /// <summary>Kho đặc biệt (Q6b): số lượng theo itemId, theo thứ tự gửi vào.</summary>
    public List<Special_Stash_Save> special = new List<Special_Stash_Save>();
}

[Serializable]
public class Special_Stash_Save
{
    public string itemId;
    public int count;
}
