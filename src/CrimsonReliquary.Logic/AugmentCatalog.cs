using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text.Json;
using Origo.Core.Snd.Metadata;

namespace CrimsonReliquary.Logic;

/// <summary>Immutable, source-generated ordered list of string identifiers persisted via SND <c>TypedData</c>.</summary>
[SndDataModel("match3.string_id_list")]
public sealed partial record StringIdList(ImmutableArray<string> Items)
{
    /// <summary>Shared empty identifier list.</summary>
    public static StringIdList Empty { get; } = new([]);
}

/// <summary>Rarity tier for Gothic Talent cards and Named Talent Pages.</summary>
public enum AugmentRarity
{
    Silver = 0,
    Gold = 1,
    Prismatic = 2
}

/// <summary>Immutable UI/runtime view descriptor for one roguelike talent or active skill.</summary>
public sealed record AugmentDefinition(
    string Id,
    string Name,
    string Description,
    AugmentRarity Rarity,
    string? PrerequisiteId = null,
    string? ChainBadge = null,
    int MaxStacks = 1,
    bool IsActiveSkill = false,
    float ActiveCooldown = 0f,
    bool NeedsBoardTarget = false);

/// <summary>Serializable cooldown state for an equipped active skill slot.</summary>
public sealed class ActiveSkillSlotState
{
    public string SkillId { get; set; } = string.Empty;
    public float CooldownRemaining { get; set; }
    public float MaxCooldown { get; set; }
}

/// <summary>
///     Aggregated pure gameplay modifiers computed deterministically from the
///     player's owned talent list via <see cref="TalentCatalog" />. Never drifts on Save/Load.
/// </summary>
public sealed class AugmentBuildStats
{
    public float DamageMultiplier { get; set; } = 1f;
    public float ComboBonusPerStep { get; set; }
    public float SpecialDamageMultiplier { get; set; } = 1f;
    public float CritChance { get; set; }
    public float CritMultiplier { get; set; } = 1.65f;
    public float OverflowMultiplier { get; set; } = 1f;

    public float EnemySpeedMultiplier { get; set; } = 1f;
    public int HeavyKnockbackThreshold { get; set; } = int.MaxValue;
    public float HeavyKnockbackDistance { get; set; }
    public float ComboFreezeSeconds { get; set; }
    public bool HasLastStand { get; set; }
    public bool TimeDilation { get; set; }

    public float AnimSpeedMultiplier { get; set; } = 1f;
    public float NaturalSpecialChance { get; set; }
    public bool Enable2x2Bomb { get; set; }
    public bool CrossLineSpecial { get; set; }
    public int BombRadius { get; set; } = 1;
    public bool FreeSwap { get; set; }
    public bool AlchemyColorBomb { get; set; }
    public int ColorBombEveryNMoves { get; set; }
    public float CooldownMultiplier { get; set; } = 1f;
    public float RedBonusDamage { get; set; }
    public float GreenBonusDamage { get; set; }
    public float AmethystBonusDamage { get; set; }
    public float SlowedBonusDamage { get; set; }
    public bool PhantomVolleyEvery3 { get; set; }
    public float LowHpDamageBonus { get; set; }
    public float InjuredWeaponDamageBonus { get; set; }
    public int LevelUpGoldBonus { get; set; }
    public float BlueCooldownReducePerGem { get; set; }
    public bool GreenDyeResonance { get; set; }
    public bool KillForgesSpecial { get; set; }
    public bool StarMeteorEnabled { get; set; }
    public bool Combo4ForgesSpecials { get; set; }

    public int TargetBoardSize { get; set; } = Match3Keys.DefaultWidth;
    public int TargetColorCount { get; set; } = Match3Keys.DefaultColorCount;

    // Unified Talent, Economy, Shop, Mercenary, Weapon, XP & Magnet modifiers
    public int DraftChoiceCount { get; set; } = 3;
    public int SlotRerollsPerDraft { get; set; } = 1;
    public bool PreserveRarityOnReroll { get; set; }
    public int ShopFreeRerolls { get; set; }
    public float ShopPriceMultiplier { get; set; } = 1f;
    public int TopazGoldPerClear { get; set; }
    public int InterestCap { get; set; } = 5;
    public int MaxMercenaries { get; set; } = 4;
    public float MercDamageMultiplier { get; set; } = 1f;
    public float MercSpeedMultiplier { get; set; } = 1f;
    public float WeaponDamageMultiplier { get; set; } = 1f;
    public int WeaponEvolveLevel { get; set; } = ArsenalCatalog.DefaultEvolveLevel;
    public bool HasLonginusSpear { get; set; }
    public bool HasEclipseWatch { get; set; }

    public float AoeRadiusMultiplier { get; set; } = 1f;
    public float KnockbackMultiplier { get; set; } = 1f;
    public float XpGainMultiplier { get; set; } = 1f;
    public float GoldGainMultiplier { get; set; } = 1f;
    public float PickupMagnetMultiplier { get; set; } = 1f;
    public int ExtraShopTalentBays { get; set; }
    public bool StageClearHealsSanctum { get; set; }
    public int BonusSanctumMaxHp { get; set; }
}

/// <summary>
///     Shared serialization and lookup facade backed directly by <see cref="TalentCatalog" />
///     (single source of truth for all 10 Themes and 108 Talent Nodes).
/// </summary>
public static class AugmentCatalog
{
    public const int MaxActiveSkillSlots = 3;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>All registered talent definitions projected as <see cref="AugmentDefinition" />.</summary>
    public static IReadOnlyList<AugmentDefinition> All => TalentCatalog.AllAsAugments;

    /// <summary>Looks up a talent definition by ID, or returns null.</summary>
    public static AugmentDefinition? Find(string id) => TalentCatalog.FindAsAugment(id);

    /// <summary>Computes the effective board and combat modifiers from <paramref name="ownedIds" />.</summary>
    public static AugmentBuildStats EvaluateStats(IReadOnlyList<string> ownedIds) =>
        TalentCatalog.EvaluateBuild(ownedIds).Stats;

    /// <summary>Deterministically generates eligible talent draft choices honoring Ban Table &amp; prerequisites.</summary>
    public static List<string> GenerateDraftChoices(
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<ActiveSkillSlotState> activeSkills,
        int draftNumber,
        Func<int, int> nextInt,
        int choiceCount = 3,
        AugmentRarity? minRarity = null,
        ThemeBanState? bans = null) =>
        TalentCatalog.GenerateDraftChoices(ownedIds, activeSkills, draftNumber, nextInt, choiceCount, minRarity, bans);

    /// <summary>Rolls a single weighted replacement talent for an independent card slot reroll.</summary>
    public static string? RollReplacementChoice(
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<ActiveSkillSlotState> activeSkills,
        IReadOnlyList<string> currentChoices,
        int draftNumber,
        AugmentRarity? minRarity,
        Func<int, int> nextInt,
        ThemeBanState? bans = null) =>
        TalentCatalog.RollReplacementChoice(ownedIds, activeSkills, currentChoices, draftNumber, minRarity, nextInt, bans);

    /// <summary>Serializes a list of integers (e.g. per-slot reroll counts) for SND <c>TypedData</c>.</summary>
    public static string SerializeIntList(List<int> list) =>
        JsonSerializer.Serialize(list, _jsonOptions);

    /// <summary>Deserializes a list of integers from SND <c>TypedData</c>.</summary>
    public static List<int> DeserializeIntList(string? json) =>
        string.IsNullOrWhiteSpace(json) ? [] : (JsonSerializer.Deserialize<List<int>>(json, _jsonOptions) ?? []);

    /// <summary>Serializes active skill slots for SND <c>TypedData</c>.</summary>
    public static string SerializeActiveSkills(List<ActiveSkillSlotState> slots) =>
        JsonSerializer.Serialize(slots, _jsonOptions);

    /// <summary>Deserializes active skill slots from SND <c>TypedData</c>.</summary>
    public static List<ActiveSkillSlotState> DeserializeActiveSkills(string? json) =>
        string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<ActiveSkillSlotState>>(json, _jsonOptions) ?? [];
}
