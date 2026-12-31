using System;
using System.Collections.Generic;
using System.Globalization;

namespace CrimsonReliquary.Logic;

/// <summary>Deterministic UTC daily challenge configuration with fixed seed and special rule modifier.</summary>
public sealed record DailyModifierDefinition(
    string Id,
    string NameEn,
    string NameZh,
    string DescEn,
    string DescZh,
    int Ascension,
    int? OverrideColorCount = null,
    float EnemySpeedMult = 1.0f,
    float EnemyHpMult = 1.0f,
    float BossHpMult = 1.0f,
    float GoldMult = 1.0f,
    float ShopPriceMult = 1.0f,
    float NaturalSpecialChanceBonus = 0f,
    float CooldownReduction = 0f,
    int BonusStartingGold = 0,
    int StartingHpDelta = 0,
    string? BonusMercId = null);

/// <summary>Resolved Daily Blood-Moon Challenge for a specific UTC date.</summary>
public sealed record DailyRunConfig(
    string DateKey,
    string Seed,
    DailyModifierDefinition Modifier);

/// <summary>Pure deterministic UTC daily run generator requiring zero backend infrastructure.</summary>
public static class DailyRunCatalog
{
    public static readonly IReadOnlyList<DailyModifierDefinition> Modifiers =
    [
        new(
            Id: "prismatic_surge",
            NameEn: "Prismatic Surge",
            NameZh: "棱光狂潮",
            DescEn: "4-Color Cascade Board · Enemies +16% faster",
            DescZh: "4色极速连消棋盘 · 魔物移速 +16%",
            Ascension: 3,
            OverrideColorCount: 4,
            EnemySpeedMult: 1.16f),
        new(
            Id: "gilded_eclipse",
            NameEn: "Gilded Eclipse",
            NameZh: "镀金血蚀",
            DescEn: "+40% Stage Gold · Black Market prices +15%",
            DescZh: "关卡金币 +40% · 黑市售价 +15%",
            Ascension: 3,
            GoldMult: 1.40f,
            ShopPriceMult: 1.15f),
        new(
            Id: "volatile_sky",
            NameEn: "Volatile Sky",
            NameZh: "裂空星坠",
            DescEn: "+10% Natural Special Gems · Boss HP +20%",
            DescZh: "特殊块自然掉落 +10% · 首领生命 +20%",
            Ascension: 4,
            BossHpMult: 1.20f,
            NaturalSpecialChanceBonus: 0.10f),
        new(
            Id: "sanctum_vanguard",
            NameEn: "Sanctum Vanguard",
            NameZh: "圣堂先锋",
            DescEn: "Start with Free Church Arbalest · Enemies +15% HP",
            DescZh: "开局赠送教会重弩手 · 魔物生命 +15%",
            Ascension: 3,
            EnemyHpMult: 1.15f,
            BonusMercId: "merc_crossbow"),
        new(
            Id: "blood_tithe",
            NameEn: "Blood Tithe",
            NameZh: "鲜血什一税",
            DescEn: "Start with +28 Gold · -1 Starting Sanctum HP",
            DescZh: "开局额外 +28 金币 · 初始圣坛护盾 -1",
            Ascension: 4,
            BonusStartingGold: 28,
            StartingHpDelta: -1),
        new(
            Id: "crimson_haste",
            NameEn: "Crimson Haste",
            NameZh: "猩红迅捷",
            DescEn: "Active Skills -30% Cooldown · Enemies +12% faster",
            DescZh: "主动技能冷却 -30% · 魔物移速 +12%",
            Ascension: 3,
            EnemySpeedMult: 1.12f,
            CooldownReduction: 0.30f)
    ];

    public static string TodayUtcKey() => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static DailyRunConfig Resolve(string? dateKey)
    {
        var key = string.IsNullOrWhiteSpace(dateKey) ? TodayUtcKey() : dateKey.Trim();
        var hash = 2166136261u;
        foreach (var ch in key)
        {
            hash ^= ch;
            hash *= 16777619u;
        }

        var mod = Modifiers[(int)(hash % (uint)Modifiers.Count)];
        return new DailyRunConfig(key, $"daily-{key}", mod);
    }

    public static DailyModifierDefinition? FindModifier(string? modifierId)
    {
        if (string.IsNullOrWhiteSpace(modifierId))
            return null;
        foreach (var mod in Modifiers)
        {
            if (string.Equals(mod.Id, modifierId, StringComparison.OrdinalIgnoreCase))
                return mod;
        }

        return null;
    }
}
