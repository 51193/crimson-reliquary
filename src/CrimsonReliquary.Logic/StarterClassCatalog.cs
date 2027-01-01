using System;
using System.Collections.Generic;

namespace CrimsonReliquary.Logic;

/// <summary>Playable starting hunter archetype defining opening weapon and passive boon.</summary>
public sealed record StarterClassDefinition(
    string Id,
    string NameEn,
    string NameZh,
    string TitleEn,
    string TitleZh,
    string DescEn,
    string DescZh,
    string StarterWeaponId,
    string HomeThemeId,
    string StarterTalentId,
    float BonusCritChance = 0f,
    int BonusSanctumHp = 0,
    float BonusKnockbackMult = 1.0f,
    float BonusSpecialDamageMult = 1.0f,
    bool StartsWithLineSpecial = false);

/// <summary>Catalog of the 3 playable Gothic hunter classes selectable on the study desk.</summary>
public static class StarterClassCatalog
{
    public const string DefaultClassId = "hunter";

    public static readonly IReadOnlyList<StarterClassDefinition> All =
    [
        new(
            Id: "hunter",
            NameEn: "Silver Hunter",
            NameZh: "银弩游侠",
            TitleEn: "Vanguard Marksman",
            TitleZh: "圣堂斥候",
            DescEn: "Starts with Silver Crossbow · +10% Crit Chance",
            DescZh: "初始武器：猎魔银弩 · +10% 暴击率",
            StarterWeaponId: "silver_crossbow",
            HomeThemeId: "silver_order",
            StarterTalentId: "t_cb_1",
            BonusCritChance: 0.10f),
        new(
            Id: "reaper",
            NameEn: "Crimson Reaper",
            NameZh: "猩红收割者",
            TitleEn: "Blood-Sworn Templar",
            TitleZh: "血誓断罪者",
            DescEn: "Starts with Blood Reaver · +1 Sanctum HP · +18% Knockback",
            DescZh: "初始武器：嗜血镰刀 · +1 圣坛护盾 · +18% 击退",
            StarterWeaponId: "blood_scythe",
            HomeThemeId: "crimson_covenant",
            StarterTalentId: "t_rv_1",
            BonusSanctumHp: 1,
            BonusKnockbackMult: 1.18f),
        new(
            Id: "alchemist",
            NameEn: "Arcane Alchemist",
            NameZh: "秘法炼金师",
            TitleEn: "Reliquary Pyromancer",
            TitleZh: "圣匣秘术师",
            DescEn: "Starts with Holy Water · +18% Special Gem Dmg · 1 Opening Line Gem",
            DescZh: "初始武器：祝圣圣水 · +18% 特殊块伤害 · 开局自带1颗直线特殊块",
            StarterWeaponId: "holy_water",
            HomeThemeId: "consecrated_pyre",
            StarterTalentId: "t_hw_1",
            BonusSpecialDamageMult: 1.18f,
            StartsWithLineSpecial: true)
    ];

    public static StarterClassDefinition Resolve(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (var def in All)
            {
                if (string.Equals(def.Id, id, StringComparison.OrdinalIgnoreCase))
                    return def;
            }
        }

        return All[0];
    }
}
