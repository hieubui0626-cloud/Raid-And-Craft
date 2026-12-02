using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nghe Combat_Events và chạy các rule sự kiện (On_Hit, On_Kill...) của mọi Effect_Influ_Data đang mặc.
/// Tự thêm vào nhân vật lần đầu có Influ cần nó (Effect_Influ_Data.Apply gọi Get_Or_Add), không cần gắn tay.
///
/// Chống vòng lặp: bỏ qua đòn có isTriggered (do Influ/skill kích hoạt sinh ra) và đòn DoT.
/// </summary>
[DisallowMultipleComponent]
public sealed class Character_Influ_Handler : MonoBehaviour
{
    private sealed class Active_Entry
    {
        public Effect_Influ_Data Influ;
        public float Roll;
        public object Source;
        public Equipment_Slot Slot;     // ô của món mang Influ: chỉ chạy các khối Action hợp ô này
        public float[] Next_Ready_Time; // theo chỉ số rule
    }

    private readonly List<Active_Entry> entries = new List<Active_Entry>();
    private readonly List<Active_Entry> buffer = new List<Active_Entry>();

    private Character_Stats stats;
    private Skill_Caster caster;
    private int fire_Depth;

    public int Active_Count => entries.Count;

    public static Character_Influ_Handler Get_Or_Add(Character_Stats target)
    {
        var handler = target.GetComponent<Character_Influ_Handler>();
        return handler != null ? handler : target.gameObject.AddComponent<Character_Influ_Handler>();
    }

    private void Awake()
    {
        stats = GetComponent<Character_Stats>();
        caster = GetComponent<Skill_Caster>();
        if (caster == null) caster = GetComponentInChildren<Skill_Caster>();
    }

    private void OnEnable()
    {
        Combat_Events.OnAnyAttackResolved += Handle_Attack;
    }

    private void OnDisable()
    {
        Combat_Events.OnAnyAttackResolved -= Handle_Attack;
    }

    public void Register(Effect_Influ_Data influ, float roll, object source, Equipment_Slot slot = Equipment_Slot.None)
    {
        if (influ == null || source == null) return;

        Unregister(source);
        entries.Add(new Active_Entry
        {
            Influ = influ,
            Roll = roll,
            Source = source,
            Slot = slot,
            Next_Ready_Time = new float[influ.Rules.Count]
        });
    }

    public void Unregister(object source)
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].Source == source) entries.RemoveAt(i);
        }
    }

    private void Handle_Attack(Character_Stats attacker, Character_Stats target, Damage_Result result)
    {
        if (entries.Count == 0 || stats == null || stats.IsDead) return;
        if (!result.WasSuccessfulHit) return;

        Damage_Info info = result.mitigatedDamage;
        if (info.isTriggered || info.isDamageOverTime) return;

        if (attacker == stats && target != stats)
        {
            Fire(Influ_Trigger_Type.On_Hit, target, result);
            if (result.isCritical) Fire(Influ_Trigger_Type.On_Critical, target, result);
            if (result.wasKilled) Fire(Influ_Trigger_Type.On_Kill, target, result);
        }

        if (target == stats)
        {
            Fire(Influ_Trigger_Type.On_Take_Hit, attacker, result);
        }
    }

    private void Fire(Influ_Trigger_Type trigger, Character_Stats other, Damage_Result result)
    {
        var context = new Influ_Event_Context(trigger, stats, caster, other, result);
        float now = Time.time;

        // Chép ra danh sách riêng: action có thể làm đổi trang bị (Register/Unregister) giữa lúc đang duyệt.
        // Lồng nhau (hiếm) thì dùng list mới để không phá vòng lặp bên ngoài.
        List<Active_Entry> snapshot = fire_Depth == 0 ? buffer : new List<Active_Entry>();
        snapshot.Clear();
        snapshot.AddRange(entries);
        fire_Depth++;

        try
        {
            Run_Rules(snapshot, trigger, context, now);
        }
        finally
        {
            fire_Depth--;
            snapshot.Clear();
        }
    }

    private static void Run_Rules(
        List<Active_Entry> snapshot,
        Influ_Trigger_Type trigger,
        in Influ_Event_Context context,
        float now)
    {
        foreach (Active_Entry entry in snapshot)
        {
            IReadOnlyList<Influ_Rule> rules = entry.Influ.Rules;

            for (int r = 0; r < rules.Count && r < entry.Next_Ready_Time.Length; r++)
            {
                Influ_Rule rule = rules[r];
                if (rule == null || rule.trigger != trigger || !rule.Has_Action_For(entry.Slot)) continue;
                if (now < entry.Next_Ready_Time[r]) continue;
                if (rule.chance < 1f && UnityEngine.Random.value >= rule.chance) continue;
                if (!rule.Passes_Conditions(context)) continue;

                entry.Next_Ready_Time[r] = now + rule.internalCooldown;

                foreach (Influ_Action action in rule.actions)
                {
                    if (action == null || !action.Allows_Slot(entry.Slot)) continue;

                    // Một action lỗi không làm hỏng các action/Influ còn lại.
                    try
                    {
                        action.Execute(context, entry.Roll);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e, entry.Influ);
                    }
                }
            }
        }
    }
}
