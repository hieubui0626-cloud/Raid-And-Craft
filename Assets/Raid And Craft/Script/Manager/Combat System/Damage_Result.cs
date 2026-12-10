/// <summary>Kết cục của một đòn đánh khi chạm vào bên nhận.</summary>
public enum Damage_Outcome
{
    /// <summary>Trúng, đã trừ máu (có thể bằng 0 nếu bị giảm hết).</summary>
    Hit = 0,
    /// <summary>Bị né (Accuracy thua Evade).</summary>
    Evaded = 1,
    /// <summary>Bị đỡ (BlockChance): vẫn trừ máu nhưng giảm 30% + BlockDamageReduction (trần 75%). Không gây Ailment.</summary>
    Blocked = 2,
    /// <summary>Bỏ qua: bên nhận đã chết hoặc đòn không có sát thương.</summary>
    Ignored = 3,
}

/// <summary>
/// Kết quả trả về cho bên tấn công/UI: dùng để hiện số sát thương, chữ "Miss/Block", báo hạ gục...
/// Không đổi constructor hiện tại để giữ tương thích với các call-site cũ.
/// </summary>
public readonly struct Damage_Result
{
    public readonly Damage_Outcome outcome;
    public readonly bool isCritical;

    /// <summary>Lượng máu thực sự bị trừ (sau né/đỡ/giảm và sau khi kẹp theo máu còn lại).</summary>
    public readonly float damageDealt;

    /// <summary>Đòn này là đòn kết liễu.</summary>
    public readonly bool wasKilled;

    /// <summary>Breakdown damage theo từng Damage_Type sau mitigation, trước khi kẹp theo HP còn lại.</summary>
    public readonly Damage_Info mitigatedDamage;

    /// <summary>Đòn bị đỡ (vẫn có thể gây sát thương).</summary>
    public bool WasBlocked => outcome == Damage_Outcome.Blocked;

    /// <summary>True khi đòn trúng (kể cả bị đỡ) và làm giảm máu. Dùng để lọc HitTargets / on-hit.</summary>
    public bool WasSuccessfulHit => (outcome == Damage_Outcome.Hit || outcome == Damage_Outcome.Blocked) && damageDealt > 0f;

    /// <summary>Đòn được phép gây Ailment: trúng, có sát thương, KHÔNG bị đỡ và không bị cấm Ailment.</summary>
    public bool CanApplyAilment => outcome == Damage_Outcome.Hit && damageDealt > 0f && !mitigatedDamage.cannotApplyAilments;

    /// <summary>Constructor cũ được giữ để không phá các call-site hiện tại.</summary>
    public Damage_Result(Damage_Outcome outcome, bool isCritical, float damageDealt, bool wasKilled)
        : this(outcome, isCritical, damageDealt, wasKilled, default)
    {
    }

    public Damage_Result(Damage_Outcome outcome, bool isCritical, float damageDealt, bool wasKilled, Damage_Info mitigatedDamage)
    {
        this.outcome = outcome;
        this.isCritical = isCritical;
        this.damageDealt = damageDealt;
        this.wasKilled = wasKilled;
        this.mitigatedDamage = mitigatedDamage;
    }

    public static Damage_Result Ignored => new Damage_Result(Damage_Outcome.Ignored, false, 0f, false);
}
