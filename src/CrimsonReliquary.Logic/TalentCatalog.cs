using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Origo.Core.Snd.Metadata;

namespace CrimsonReliquary.Logic;

/// <summary>Category classifying whether a Gothic Talent Theme is a 14-node Core theme or a 6-node Support theme.</summary>
public enum ThemeCategory
{
    Core = 0,
    Support = 1
}

/// <summary>Immutable descriptor for one of the 10 Gothic Talent Themes (6 Core + 4 Support).</summary>
public sealed record TalentThemeDefinition(
    string Id,
    ThemeCategory Category,
    string NameEn,
    string NameZh,
    string SummaryEn,
    string SummaryZh,
    string AccentHex,
    string IconKey);

/// <summary>Immutable descriptor for one talent node (either a tiered line step Lv.1..5 or a standalone theme perk).</summary>
public sealed record TalentNodeDefinition(
    string Id,
    string ThemeId,
    string? LineId,
    int Tier,
    int MaxTier,
    AugmentRarity Rarity,
    string NameEn,
    string NameZh,
    string DescEn,
    string DescZh,
    string? PrerequisiteId = null,
    bool IsTimedTrigger = false,
    float TriggerCooldown = 0f)
{
    /// <summary>True when this node is a standalone theme perk rather than part of a tiered upgrade line.</summary>
    public bool IsStandalone => string.IsNullOrEmpty(LineId);

    /// <summary>1-based level displayed on talent cards (1 for single-level standalone perks).</summary>
    public int DisplayTier => IsStandalone ? 1 : Math.Max(1, Tier);

    /// <summary>Total levels displayed on talent cards (1 for single-level standalone perks).</summary>
    public int DisplayMaxTier => IsStandalone ? 1 : Math.Max(1, MaxTier);

    /// <summary>Returns a concise English level-progress badge (e.g. <c>(2/5)</c> or <c>(1/1)</c>).</summary>
    public string TierBadgeEn => $"({DisplayTier}/{DisplayMaxTier})";

    /// <summary>Returns a concise Chinese level-progress badge (e.g. <c>(2/5)</c> or <c>(1/1)</c>).</summary>
    public string TierBadgeZh => $"({DisplayTier}/{DisplayMaxTier})";
}

/// <summary>Immutable, source-generated pre-run Theme Ban table persisted via SND <c>TypedData</c>.</summary>
[SndDataModel("match3.theme_ban_state")]
public sealed partial record ThemeBanState(
    ImmutableArray<string> ActiveThemes,
    ImmutableArray<string> BannedThemes,
    int RerollsRemaining,
    bool PrepOpen)
{
    /// <summary>Shared empty ban state.</summary>
    public static ThemeBanState Empty { get; } = new([], [], 0, false);

    /// <summary>Returns true when <paramref name="themeId" /> is active (not banned) for the current run.</summary>
    public bool IsThemeActive(string themeId)
    {
        if (ActiveThemes.IsDefaultOrEmpty)
            return true;
        for (var i = 0; i < ActiveThemes.Length; i++)
        {
            if (string.Equals(ActiveThemes[i], themeId, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>Returns true when <paramref name="themeId" /> is wax-sealed banned for the current run.</summary>
    public bool IsThemeBanned(string themeId)
    {
        if (BannedThemes.IsDefaultOrEmpty)
            return false;
        for (var i = 0; i < BannedThemes.Length; i++)
        {
            if (string.Equals(BannedThemes[i], themeId, StringComparison.Ordinal))
                return true;
        }
        return false;
    }
}

/// <summary>
///     Deterministic combat/board projection computed purely from owned talent IDs.
///     Unifies Weapons, Super-Weapon Evolutions, Relics, Cathedral Mercenaries, Active Skills,
///     Board Mutations, and Economy modifiers into a single source of truth.
/// </summary>
public sealed record TalentBuildProjection(
    AugmentBuildStats Stats,
    ImmutableArray<OwnedWeaponState> Weapons,
    List<OwnedMercenaryState> Mercenaries);

/// <summary>
///     Authoritative catalog of 14 Gothic Themes (8 Core × 14 nodes + 6 Support × 6 nodes = 148 nodes),
///     deterministic Pre-Run Theme Ban generator (5 Active Core + 4 Active Support = 94 active nodes/run),
///     level-up draft generator, and pure Named Talent Page Black Market Shop generator.
/// </summary>
public static class TalentCatalog
{
    public const int CoreThemesCount = 8;
    public const int SupportThemesCount = 6;
    public const int CoreThemesBannedPerRun = 3;
    public const int SupportThemesBannedPerRun = 2;
    public const int DefaultShopTalentBays = 8;
    public const int ExpandedShopTalentBays = 10;

    private static readonly TalentThemeDefinition[] _themes =
    [
        // ---------------- 8 CORE THEMES (14 nodes each = 112) ----------------
        new("silver_order", ThemeCategory.Core,
            "Silver Order", "银弩圣团",
            "Silver Crossbow & Cathedral Mercenaries", "猎魔银弩与圣堂佣兵团",
            "#78b8e8", "ui_shop_weapon.png"),

        new("consecrated_pyre", ThemeCategory.Core,
            "Consecrated Pyre", "祝圣烈焰",
            "Holy Water AoE & Arcane Demolition", "祝圣圣水与秘法爆破",
            "#44b478", "ui_shop_holywater.png"),

        new("crimson_covenant", ThemeCategory.Core,
            "Crimson Covenant", "猩红血契",
            "Blood Reaver, Chakram & Sanguine Crits", "嗜血镰刀、银轮与血怒暴击",
            "#e65258", "ui_shop_scythe.png"),

        new("tempest_judgement", ThemeCategory.Core,
            "Tempest Judgement", "雷霆神罚",
            "Chain Lightning & Astral Cascades", "雷霆法杖与星穹连消",
            "#f0c44d", "ui_shop_storm.png"),

        new("cathedral_bastion", ThemeCategory.Core,
            "Cathedral Bastion", "圣殿壁垒",
            "Sanctum Hammer, Knockback & Aegis", "圣殿战锤、击退与神盾壁垒",
            "#c8a06e", "ui_shop_anvil.png"),

        new("arcane_horology", ThemeCategory.Core,
            "Arcane Horology", "秘法星仪",
            "Board Expansion, Longinus & Eclipse", "棋盘扩张、朗基努斯与日蚀表",
            "#b478e8", "ui_shop_scroll.png"),

        new("plague_apotheca", ThemeCategory.Core,
            "Plague Apotheca", "瘟疫秘药",
            "Plague Censer, Toxic Blight & Alchemy", "瘟疫香炉、剧毒灼蚀与蚀骨炼金",
            "#46a66a", "ui_shop_holywater.png"),

        new("spectral_choir", ThemeCategory.Core,
            "Spectral Choir", "幽冥唱诗",
            "Requiem Bell, Soul Echo & Resonance", "镇魂丧钟、幽魂回响与圣歌共鸣",
            "#b882f8", "ui_shop_storm.png"),

        // ---------------- 6 SUPPORT THEMES (6 nodes each = 36) ----------------
        new("gilded_market", ThemeCategory.Support,
            "Gilded Market", "镀金黑市",
            "Shop Discounts, Interest & Extra Bays", "黑市折扣、利息与扩充货架",
            "#e8b848", "ui_shop_chalice.png"),

        new("tome_of_fate", ThemeCategory.Support,
            "Tome of Fate", "命运典籍",
            "Draft Rerolls, 4-Choice & XP Wisdom", "天赋刷新、四选一与经验学识",
            "#9890e8", "ui_shop_relic.png"),

        new("hextech_haste", ThemeCategory.Support,
            "Arcane Haste", "秘法迅捷",
            "Cooldown Haste, Conduit & Board Tempo", "冷却缩减、魔导与棋盘加速",
            "#58c8e8", "ui_shop_gear.png"),

        new("relic_smithing", ThemeCategory.Support,
            "Relic Smithing", "圣物锻造",
            "Tempered Weapons, Crit & Runic Power", "圣银锻造、暴击与符文增幅",
            "#e88858", "ui_shop_quiver.png"),

        new("blood_alchemy", ThemeCategory.Support,
            "Blood Alchemy", "鲜血炼金",
            "Sanguine Vessels, Martyr Wrath & Siphon", "圣血圣器、殉道狂怒与生命虹吸",
            "#e8627a", "ui_shop_chalice.png"),

        new("astral_cartography", ThemeCategory.Support,
            "Astral Cartography", "星象测绘",
            "XP Magnet, Level-Up Gold & Star Omens", "磁吸经验、升级赏金与星穹预兆",
            "#68d8f8", "ui_shop_scroll.png")
    ];

    private static readonly TalentNodeDefinition[] _nodes =
    [
        // =========================================================================
        // CORE 1: SILVER ORDER (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Silver Crossbow (Lv.1..5)
        new("t_cb_1", "silver_order", "line_crossbow", 1, 5, AugmentRarity.Silver,
            "Silver Crossbow I", "猎魔银弩 I",
            "Equips Silver Crossbow (twin silver bolts)", "装备猎魔银弩：齐射双发圣银箭"),
        new("t_cb_2", "silver_order", "line_crossbow", 2, 5, AugmentRarity.Silver,
            "Silver Crossbow II", "猎魔银弩 II",
            "Crossbow Lv.2 · +12% weapon damage", "银弩升至2级 · 全武器伤害 +12%",
            PrerequisiteId: "t_cb_1"),
        new("t_cb_3", "silver_order", "line_crossbow", 3, 5, AugmentRarity.Gold,
            "Silver Crossbow III", "猎魔银弩 III",
            "Crossbow Lv.3 · +16% weapon dmg & +8% crit", "银弩升至3级 · 武器伤害 +16% 暴击 +8%",
            PrerequisiteId: "t_cb_2"),
        new("t_cb_4", "silver_order", "line_crossbow", 4, 5, AugmentRarity.Gold,
            "Silver Crossbow IV", "猎魔银弩 IV",
            "Crossbow Lv.4 · +22% weapon damage", "银弩升至4级 · 全武器伤害 +22%",
            PrerequisiteId: "t_cb_3"),
        new("t_cb_5", "silver_order", "line_crossbow", 5, 5, AugmentRarity.Prismatic,
            "Storm Repeater V", "血月暴风连弩 V",
            "EVOLVES Crossbow into piercing storm volley!", "超武进化：贯穿全场的圣银暴风连射！",
            PrerequisiteId: "t_cb_4"),

        // Line B: Cathedral Vanguard Mercenaries (Lv.1..5)
        new("t_vg_1", "silver_order", "line_vanguard", 1, 5, AugmentRarity.Silver,
            "Church Arbalest I", "教会重弩手 I",
            "Deploys Arbalest Merc (Blue gem salvo)", "部署教会重弩手（蓝宝石驱动齐射）"),
        new("t_vg_2", "silver_order", "line_vanguard", 2, 5, AugmentRarity.Silver,
            "Templar Paladin II", "圣殿盾卫 II",
            "Deploys Paladin Merc (Yellow shield bash)", "部署圣殿盾卫（黄宝石击退减速）",
            PrerequisiteId: "t_vg_1"),
        new("t_vg_3", "silver_order", "line_vanguard", 3, 5, AugmentRarity.Gold,
            "Exorcist & Zealot III", "驱魔修女与鞭手 III",
            "Deploys Exorcist Nun & Whip Hunter (Full 4!)", "部署驱魔修女与狂热鞭手（满编4人）",
            PrerequisiteId: "t_vg_2"),
        new("t_vg_4", "silver_order", "line_vanguard", 4, 5, AugmentRarity.Gold,
            "Sanctified Veterans IV", "圣堂老兵 IV",
            "All Mercs promote to 2★ (+70% dmg, +20% spd)", "全佣兵晋升2★（伤害+70%，攻速+20%）",
            PrerequisiteId: "t_vg_3"),
        new("t_vg_5", "silver_order", "line_vanguard", 5, 5, AugmentRarity.Prismatic,
            "Cathedral Crusade V", "圣堂十字军 V",
            "All Mercs ascend to 3★ (+175% dmg, +35% spd)!", "全佣兵晋升3★（伤害+175%，攻速+35%）",
            PrerequisiteId: "t_vg_4"),

        // 4 Standalone Perks: Silver Order
        new("p_so_quiver", "silver_order", null, 0, 0, AugmentRarity.Silver,
            "Piercing Silver Quiver", "穿刺圣银箭袋",
            "+20% weapon damage & +8% crit chance", "全武器伤害 +20% · 暴击率 +8%"),
        new("p_so_precision", "silver_order", null, 0, 0, AugmentRarity.Silver,
            "Vanguard Precision", "先锋鹰眼",
            "+18% crit chance · Crits deal 1.85x damage", "暴击率 +18% · 暴击倍率升至 1.85x"),
        new("p_so_overkill", "silver_order", null, 0, 0, AugmentRarity.Gold,
            "Cleaving Overkill", "溢出穿刺",
            "Excess kill damage spills at +40% power!", "击杀溢出伤害以 +40% 威力传递下个敌人"),
        new("p_so_volley", "silver_order", null, 0, 0, AugmentRarity.Gold,
            "Sanctified Armory", "圣化兵库",
            "Mercenaries gain +40% dmg & +25% attack spd", "全体佣兵伤害 +40% · 攻速 +25%"),

        // =========================================================================
        // CORE 2: CONSECRATED PYRE (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Consecrated Holy Water (Lv.1..5)
        new("t_hw_1", "consecrated_pyre", "line_holywater", 1, 5, AugmentRarity.Silver,
            "Holy Water I", "祝圣圣水 I",
            "Equips Holy Water (2D AoE splash & slow)", "装备祝圣圣水：范围圣焰溅射与减速"),
        new("t_hw_2", "consecrated_pyre", "line_holywater", 2, 5, AugmentRarity.Silver,
            "Holy Water II", "祝圣圣水 II",
            "Holy Water Lv.2 · +14% AoE radius", "圣水升至2级 · 全范围半径 +14%",
            PrerequisiteId: "t_hw_1"),
        new("t_hw_3", "consecrated_pyre", "line_holywater", 3, 5, AugmentRarity.Gold,
            "Holy Water III", "祝圣圣水 III",
            "Holy Water Lv.3 · +20% AoE & +15% dmg", "圣水升至3级 · 范围 +20% 伤害 +15%",
            PrerequisiteId: "t_hw_2"),
        new("t_hw_4", "consecrated_pyre", "line_holywater", 4, 5, AugmentRarity.Gold,
            "Holy Water IV", "祝圣圣水 IV",
            "Holy Water Lv.4 · +22% weapon damage", "圣水升至4级 · 全武器伤害 +22%",
            PrerequisiteId: "t_hw_3"),
        new("t_hw_5", "consecrated_pyre", "line_holywater", 5, 5, AugmentRarity.Prismatic,
            "Infernal Sanctum V", "炼狱圣焰毯 V",
            "EVOLVES Holy Water into burning AoE inferno!", "超武进化：大范围持续灼烧减速炼狱圣焰！",
            PrerequisiteId: "t_hw_4"),

        // Line B: Arcane Demolition (Lv.1..5)
        new("t_dm_1", "consecrated_pyre", "line_demolition", 1, 5, AugmentRarity.Silver,
            "Demolitionist I", "爆破大师 I",
            "Special tiles deal +35% bonus damage", "特殊宝石（直线/炸弹/彩球）伤害 +35%"),
        new("t_dm_2", "consecrated_pyre", "line_demolition", 2, 5, AugmentRarity.Gold,
            "Square Forge II", "方阵爆破 II",
            "2x2 matching squares forge 3x3 Bombs!", "任意2x2同色方阵可直接合成3x3炸弹！",
            PrerequisiteId: "t_dm_1"),
        new("active_pinpoint_bomb", "consecrated_pyre", "line_demolition", 3, 5, AugmentRarity.Gold,
            "Pinpoint Blast III", "定点爆破 III",
            "Every 10s, detonates a random 3x3 board area", "每 10 秒随机引爆棋盘 3×3 区域",
            PrerequisiteId: "t_dm_2", IsTimedTrigger: true, TriggerCooldown: 10f),
        new("t_dm_4", "consecrated_pyre", "line_demolition", 4, 5, AugmentRarity.Gold,
            "Volatile Harvest IV", "易爆收割 IV",
            "Kills have 55% chance to forge a Line special", "击杀魔物有55%概率在棋盘锻造直线块",
            PrerequisiteId: "active_pinpoint_bomb"),
        new("t_dm_5", "consecrated_pyre", "line_demolition", 5, 5, AugmentRarity.Prismatic,
            "Thermobaric Core V", "热压核心 V",
            "Bombs expand to 5x5 blasts & +40% special dmg!", "所有炸弹升级为5x5超大爆破，特块伤害+40%！",
            PrerequisiteId: "t_dm_4"),

        // 4 Standalone Perks: Consecrated Pyre
        new("p_cp_tar", "consecrated_pyre", null, 0, 0, AugmentRarity.Silver,
            "Alchemist's Pitch", "炼金焦油",
            "+24% all AoE radii & slow durations", "所有范围攻击半径与减速时长 +24%"),
        new("p_cp_emerald", "consecrated_pyre", null, 0, 0, AugmentRarity.Gold,
            "Emerald Resonance", "翡翠共鸣",
            "Green clears dye 1 gem to board's top color", "消除绿宝石将1颗宝石染成棋盘主色调"),
        new("p_cp_ember", "consecrated_pyre", null, 0, 0, AugmentRarity.Silver,
            "Sanctified Embers", "祝圣余烬",
            "+24% base Match-3 attack damage", "所有三消基础攻击伤害 +24%"),
        new("active_chaos_shuffle", "consecrated_pyre", null, 0, 0, AugmentRarity.Prismatic,
            "Chaos Reforge", "混沌重铸",
            "Every 16s, shuffles board & forges 3 specials", "每 16 秒自动洗牌并锻造 3 颗特殊宝石",
            IsTimedTrigger: true, TriggerCooldown: 16f),

        // =========================================================================
        // CORE 3: CRIMSON COVENANT (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Vampiric Blood Reaver (Lv.1..5)
        new("t_rv_1", "crimson_covenant", "line_reaver", 1, 5, AugmentRarity.Silver,
            "Blood Reaver I", "嗜血镰刀 I",
            "Equips Blood Reaver (cleaves highest-HP foe)", "装备嗜血镰刀：锁定劈砍最高生命魔物"),
        new("t_rv_2", "crimson_covenant", "line_reaver", 2, 5, AugmentRarity.Silver,
            "Blood Reaver II", "嗜血镰刀 II",
            "Blood Reaver Lv.2 · +14% base attack dmg", "嗜血镰刀2级 · 基础三消伤害 +14%",
            PrerequisiteId: "t_rv_1"),
        new("t_rv_3", "crimson_covenant", "line_reaver", 3, 5, AugmentRarity.Gold,
            "Blood Reaver III", "嗜血镰刀 III",
            "Blood Reaver Lv.3 · +1 Max Sanctum Shield", "嗜血镰刀3级 · 圣坛护盾上限 +1",
            PrerequisiteId: "t_rv_2"),
        new("t_rv_4", "crimson_covenant", "line_reaver", 4, 5, AugmentRarity.Gold,
            "Blood Reaver IV", "嗜血镰刀 IV",
            "Blood Reaver Lv.4 · +22% weapon damage", "嗜血镰刀4级 · 全武器伤害 +22%",
            PrerequisiteId: "t_rv_3"),
        new("t_rv_5", "crimson_covenant", "line_reaver", 5, 5, AugmentRarity.Prismatic,
            "Dracula's Soul Array V", "德古拉魂刃阵 V",
            "EVOLVES Reaver: blood nova & +1 Shield/stage!", "超武进化：嗜血新星且每关回复1点圣坛护盾！",
            PrerequisiteId: "t_rv_4"),

        // Line B: Whirling Silver Chakram (Lv.1..5)
        new("t_ck_1", "crimson_covenant", "line_chakram", 1, 5, AugmentRarity.Silver,
            "Silver Chakram I", "银轮血刃 I",
            "Equips Silver Chakram (360° blade ring)", "装备银轮血刃：环绕圣坛360度切割魔物"),
        new("t_ck_2", "crimson_covenant", "line_chakram", 2, 5, AugmentRarity.Silver,
            "Silver Chakram II", "银轮血刃 II",
            "Chakram Lv.2 · +18% merc & weapon tempo", "银轮2级 · 佣兵与武器节奏 +18%",
            PrerequisiteId: "t_ck_1"),
        new("t_ck_3", "crimson_covenant", "line_chakram", 3, 5, AugmentRarity.Gold,
            "Silver Chakram III", "银轮血刃 III",
            "Chakram Lv.3 · +16% AoE & +14% board speed", "银轮3级 · 范围 +16% 棋盘速度 +14%",
            PrerequisiteId: "t_ck_2"),
        new("t_ck_4", "crimson_covenant", "line_chakram", 4, 5, AugmentRarity.Gold,
            "Silver Chakram IV", "银轮血刃 IV",
            "Chakram Lv.4 · +25% Ruby gem attack bonus", "银轮4级 · 红宝石攻击增伤 +25%",
            PrerequisiteId: "t_ck_3"),
        new("t_ck_5", "crimson_covenant", "line_chakram", 5, 5, AugmentRarity.Prismatic,
            "Twin Scythes V", "永动双镰 V",
            "EVOLVES Chakram into massive crimson scythes!", "超武进化：巨型血银双镰横扫全战场！",
            PrerequisiteId: "t_ck_4"),

        // 4 Standalone Perks: Crimson Covenant
        new("p_cc_ruby", "crimson_covenant", null, 0, 0, AugmentRarity.Silver,
            "Ruby Fury", "红宝石狂怒",
            "Clearing Ruby Red gems grants +45% attack dmg", "消除红宝石时本次攻击伤害 +45%"),
        new("p_cc_chalice", "crimson_covenant", null, 0, 0, AugmentRarity.Gold,
            "Crimson Chalice", "猩红圣杯",
            "+1 Max Sanctum Shield & heals +1 after stages", "圣坛护盾上限 +1 且每关通关回复1点"),
        new("p_cc_crit", "crimson_covenant", null, 0, 0, AugmentRarity.Gold,
            "Sanguine Overload", "猩红超载",
            "+18% crit chance & crit damage rises to 2.15x", "暴击率 +18% · 暴击伤害升至 2.15x"),
        new("p_cc_windfall", "crimson_covenant", null, 0, 0, AugmentRarity.Gold,
            "Blood-Moon Windfall", "血月横财",
            "Immediately gain +45 Gold & +15% weapon dmg", "立刻获得 +45 金币，全武器伤害 +15%"),

        // =========================================================================
        // CORE 4: TEMPEST JUDGEMENT (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Tempest Judgement Staff (Lv.1..5)
        new("t_st_1", "tempest_judgement", "line_storm", 1, 5, AugmentRarity.Silver,
            "Tempest Staff I", "雷霆法杖 I",
            "Equips Tempest Staff (3-foe chain lightning)", "装备雷霆法杖：3目标跳跃链式闪电"),
        new("t_st_2", "tempest_judgement", "line_storm", 2, 5, AugmentRarity.Silver,
            "Tempest Staff II", "雷霆法杖 II",
            "Tempest Staff Lv.2 · +12% crit chance", "雷霆法杖2级 · 暴击率 +12%",
            PrerequisiteId: "t_st_1"),
        new("t_st_3", "tempest_judgement", "line_storm", 3, 5, AugmentRarity.Gold,
            "Tempest Staff III", "雷霆法杖 III",
            "Tempest Staff Lv.3 · +22% special gem dmg", "雷霆法杖3级 · 特殊宝石伤害 +22%",
            PrerequisiteId: "t_st_2"),
        new("t_st_4", "tempest_judgement", "line_storm", 4, 5, AugmentRarity.Gold,
            "Tempest Staff IV", "雷霆法杖 IV",
            "Tempest Staff Lv.4 · +20% weapon damage", "雷霆法杖4级 · 全武器伤害 +20%",
            PrerequisiteId: "t_st_3"),
        new("t_st_5", "tempest_judgement", "line_storm", 5, 5, AugmentRarity.Prismatic,
            "Thunder Prison V", "天罚雷狱 V",
            "EVOLVES Staff: 6-chain lightning + purifies!", "超武进化：6链天雷并自动净化诅咒锁块！",
            PrerequisiteId: "t_st_4"),

        // Line B: Astral Cascade (Lv.1..5)
        new("t_cs_1", "tempest_judgement", "line_cascade", 1, 5, AugmentRarity.Silver,
            "Cascade Mastery I", "连消精通 I",
            "Each combo step x2+ adds +24% attack damage", "连消2段起每段连击额外 +24% 伤害"),
        new("t_cs_2", "tempest_judgement", "line_cascade", 2, 5, AugmentRarity.Gold,
            "Frost Cascade II", "寒霜连消 II",
            "Reaching Combo x3+ freezes all foes for 1.8s!", "达成3连消以上冻结全体敌人 1.8 秒！",
            PrerequisiteId: "t_cs_1"),
        new("t_cs_3", "tempest_judgement", "line_cascade", 3, 5, AugmentRarity.Gold,
            "Perpetual Cascade III", "永动连消 III",
            "Combo x4+ forges 1 random special tile (1/mv)", "达成4连消自动锻造1颗随机特殊宝石",
            PrerequisiteId: "t_cs_2"),
        new("t_cs_4", "tempest_judgement", "line_cascade", 4, 5, AugmentRarity.Prismatic,
            "Chrono Cascade IV", "时空连消 IV",
            "Enemies slow 75% while gems clear or fall!", "消除与下落动画期间魔物移速降低 75%！",
            PrerequisiteId: "t_cs_3"),
        new("t_cs_5", "tempest_judgement", "line_cascade", 5, 5, AugmentRarity.Prismatic,
            "Astral Meteor V", "星穹陨石 V",
            "Every 900 dmg drops an Astral Meteor (140 AoE)", "每累计900伤害召唤全屏140伤星陨！",
            PrerequisiteId: "t_cs_4"),

        // 4 Standalone Perks: Tempest Judgement
        new("p_tj_crest", "tempest_judgement", null, 0, 0, AugmentRarity.Silver,
            "Storm Conductor", "导雷徽章",
            "+14% crit chance & +10% combo step damage", "暴击率 +14% · 连消每段伤害 +10%"),
        new("active_cross_laser", "tempest_judgement", null, 0, 0, AugmentRarity.Prismatic,
            "Orbital Cross", "轨道十字炮",
            "Every 12s, fires a cross laser on a random row/col", "每 12 秒随机发射十字激光清空整行与整列",
            IsTimedTrigger: true, TriggerCooldown: 12f),
        new("p_tj_volatile", "tempest_judgement", null, 0, 0, AugmentRarity.Gold,
            "Volatile Sky", "裂空星坠",
            "Falling gems gain +5.5% natural special rate", "新下落宝石有 5.5% 概率自带特殊效果"),
        new("p_tj_crossbeam", "tempest_judgement", null, 0, 0, AugmentRarity.Gold,
            "Twin Cross Beams", "双生十字光束",
            "Line-H and Line-V tiles fire BOTH row & col!", "横竖直线块同时发射十字全屏激光！"),

        // =========================================================================
        // CORE 5: CATHEDRAL BASTION (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Cathedral War Hammer (Lv.1..5)
        new("t_hm_1", "cathedral_bastion", "line_hammer", 1, 5, AugmentRarity.Silver,
            "War Hammer I", "圣殿战锤 I",
            "Equips War Hammer (360° shockwave & push)", "装备圣殿战锤：360度重锤震荡与强击退"),
        new("t_hm_2", "cathedral_bastion", "line_hammer", 2, 5, AugmentRarity.Silver,
            "War Hammer II", "圣殿战锤 II",
            "War Hammer Lv.2 · +24% knockback force", "战锤升至2级 · 全击退力度 +24%",
            PrerequisiteId: "t_hm_1"),
        new("t_hm_3", "cathedral_bastion", "line_hammer", 3, 5, AugmentRarity.Gold,
            "War Hammer III", "圣殿战锤 III",
            "War Hammer Lv.3 · +20% weapon damage", "战锤升至3级 · 全武器伤害 +20%",
            PrerequisiteId: "t_hm_2"),
        new("t_hm_4", "cathedral_bastion", "line_hammer", 4, 5, AugmentRarity.Gold,
            "War Hammer IV", "圣殿战锤 IV",
            "War Hammer Lv.4 · +22% AoE slam radius", "战锤升至4级 · 全范围半径 +22%",
            PrerequisiteId: "t_hm_3"),
        new("t_hm_5", "cathedral_bastion", "line_hammer", 5, 5, AugmentRarity.Prismatic,
            "Earthshatter Maul V", "碎地圣锤 V",
            "EVOLVES Hammer into cataclysmic shockwave!", "超武进化：碎地冲击波击飞减速整条前线！",
            PrerequisiteId: "t_hm_4"),

        // Line B: Sanctum Aegis (Lv.1..5)
        new("t_ag_1", "cathedral_bastion", "line_aegis", 1, 5, AugmentRarity.Silver,
            "Chilling Aura I", "极寒灵气 I",
            "All approaching enemies move 18% slower", "所有逼近的魔物移速永久降低 18%"),
        new("t_ag_2", "cathedral_bastion", "line_aegis", 2, 5, AugmentRarity.Silver,
            "Concussive Blows II", "震荡重击 II",
            "Hits of 75+ dmg knock front foe back 0.85u", "单次75+伤害将最近敌人击退 0.85 格",
            PrerequisiteId: "t_ag_1"),
        new("active_shockwave", "cathedral_bastion", "line_aegis", 3, 5, AugmentRarity.Gold,
            "Repulsor Wave III", "斥力冲击 III",
            "Every 14s, blasts foes back 3.5u & briefly freezes", "每 14 秒自动击退全场魔物 3.5 格并短暂冻结",
            PrerequisiteId: "t_ag_2", IsTimedTrigger: true, TriggerCooldown: 14f),
        new("t_ag_4", "cathedral_bastion", "line_aegis", 4, 5, AugmentRarity.Gold,
            "Aegis Rebound IV", "圣盾反震 IV",
            "Once/run fatal breach blasts foes & heals +2!", "每局一次濒死反震击飞魔物并回复2护盾！",
            PrerequisiteId: "active_shockwave"),
        new("t_ag_5", "cathedral_bastion", "line_aegis", 5, 5, AugmentRarity.Prismatic,
            "Bastion Immortal V", "不朽圣垒 V",
            "+2 Max Sanctum Shield & foes slowed 14% more!", "圣坛护盾上限 +2 且魔物额外减速 14%！",
            PrerequisiteId: "t_ag_4"),

        // 4 Standalone Perks: Cathedral Bastion
        new("p_cb_anvil", "cathedral_bastion", null, 0, 0, AugmentRarity.Silver,
            "Blessed Iron Anvil", "祝圣铁砧",
            "+32% knockback force on all attacks", "所有攻击击退距离 +32%"),
        new("p_cb_fortify", "cathedral_bastion", null, 0, 0, AugmentRarity.Silver,
            "Consecrated Masonry", "祝圣砌石",
            "+1 Max Sanctum Shield & restores +1 Shield", "圣坛护盾上限 +1 并立刻回复 1 点"),
        new("p_cb_magnet", "cathedral_bastion", null, 0, 0, AugmentRarity.Silver,
            "Sanctum Magnet", "圣坛引力",
            "+60% drop magnet speed & +15% XP gained", "经验与金币磁吸加速 +60% · 经验 +15%"),
        new("active_time_freeze", "cathedral_bastion", null, 0, 0, AugmentRarity.Prismatic,
            "Stasis Field", "静滞力场",
            "Every 18s, freezes foes 5.5s with +40% bonus dmg", "每 18 秒冻结全场 5.5 秒且期间伤害 +40%",
            IsTimedTrigger: true, TriggerCooldown: 18f),

        // =========================================================================
        // CORE 6: ARCANE HOROLOGY (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Spear of Longinus & Prisms (Lv.1..5)
        new("t_lg_1", "arcane_horology", "line_longinus", 1, 5, AugmentRarity.Silver,
            "Reliquary Edge I", "圣匣锋刃 I",
            "All Match-3 attacks deal +25% base damage", "所有三消基础攻击伤害 +25%"),
        new("t_lg_2", "arcane_horology", "line_longinus", 2, 5, AugmentRarity.Gold,
            "Prismatic Lens II", "棱镜聚焦 II",
            "+20% special dmg & +3.5% natural specials", "特块伤害 +20% · 自然特块率 +3.5%",
            PrerequisiteId: "t_lg_1"),
        new("active_prism_forge", "arcane_horology", "line_longinus", 3, 5, AugmentRarity.Gold,
            "Prism Transmute III", "棱彩点化 III",
            "Every 15s, turns a random gem into a Color Bomb", "每 15 秒随机将一颗宝石点化为彩虹炸弹",
            PrerequisiteId: "t_lg_2", IsTimedTrigger: true, TriggerCooldown: 15f),
        new("t_lg_4", "arcane_horology", "line_longinus", 4, 5, AugmentRarity.Prismatic,
            "Prism Forge Core IV", "彩球锻核 IV",
            "Every 5 valid moves forges a free Color Bomb!", "每进行5次有效交换自动锻造1颗彩球！",
            PrerequisiteId: "active_prism_forge"),
        new("t_lg_5", "arcane_horology", "line_longinus", 5, 5, AugmentRarity.Prismatic,
            "Spear of Longinus V", "朗基努斯圣枪 V",
            "GOD RELIC: Every 3 matches fires arena lance!", "神圣遗物：每3次消除射出全屏圣光长枪！",
            PrerequisiteId: "t_lg_4"),

        // Line B: Spatial Horology & Eclipse Watch (Lv.1..5)
        new("t_bd_1", "arcane_horology", "line_board", 1, 5, AugmentRarity.Silver,
            "Quick Hands I", "疾手星仪 I",
            "Gem swap, clear, and fall speed +22%", "宝石交换、消除与下落动画提速 22%"),
        new("t_bd_2", "arcane_horology", "line_board", 2, 5, AugmentRarity.Gold,
            "Grand Board II (9x9)", "宏大棋盘 II (9x9)",
            "Expands the 3D gem board to 9x9!", "将3D三消棋盘永久扩张至 9x9！",
            PrerequisiteId: "t_bd_1"),
        new("t_bd_3", "arcane_horology", "line_board", 3, 5, AugmentRarity.Prismatic,
            "Unbound Hands III", "无拘之手 III",
            "Swap ANY two adjacent gems with no revert!", "任意相邻宝石皆可自由交换无回弹！",
            PrerequisiteId: "t_bd_2"),
        new("t_bd_4", "arcane_horology", "line_board", 4, 5, AugmentRarity.Prismatic,
            "Colossal Board IV (10x10)", "巨构棋盘 IV (10x10)",
            "Expands the 3D gem board to a colossal 10x10!", "将3D三消棋盘扩张至宏伟的 10x10！",
            PrerequisiteId: "t_bd_3"),
        new("t_bd_5", "arcane_horology", "line_board", 5, 5, AugmentRarity.Prismatic,
            "Eclipse Watch V", "血月日蚀怀表 V",
            "GOD RELIC: -18% foe spd & periodic stasis!", "神圣遗物：全场减速18%并周期触发日蚀时停！",
            PrerequisiteId: "t_bd_4"),

        // 4 Standalone Perks: Arcane Horology
        new("p_ah_focus", "arcane_horology", null, 0, 0, AugmentRarity.Prismatic,
            "Prismatic Focus", "棱光聚焦",
            "Reduces gem colors 5→4 for massive chains!", "宝石颜色由5种减为4种，极大提升连消！"),
        new("p_ah_alchemy", "arcane_horology", null, 0, 0, AugmentRarity.Prismatic,
            "Alchemical Prism", "炼金棱镜",
            "Color Bombs turn target gems into cross bombs!", "彩球将同色宝石全部化为十字激光炸弹！"),
        new("p_ah_xp", "arcane_horology", null, 0, 0, AugmentRarity.Gold,
            "Astral Lore", "星界学识",
            "+25% XP earned from all slain enemies", "击杀所有魔物获得的经验值 +25%"),
        new("p_ah_gear", "arcane_horology", null, 0, 0, AugmentRarity.Silver,
            "Clockwork Gear", "圣堂齿轮",
            "+18% merc speed & +15% board animation speed", "佣兵攻速 +18% · 棋盘动画提速 +15%"),

        // =========================================================================
        // SUPPORT 7: GILDED MARKET (6 nodes: 3 + 3)
        // =========================================================================
        new("t_gm_1", "gilded_market", "line_ledger", 1, 3, AugmentRarity.Silver,
            "Gilded Ledger I", "镀金账簿 I",
            "Black Market prices permanently reduced 18%", "黑市商店所有商品售价永久降低 18%"),
        new("t_gm_2", "gilded_market", "line_ledger", 2, 3, AugmentRarity.Gold,
            "Gilded Ledger II", "镀金账簿 II",
            "+1 free shop reroll & interest cap rises +12g!", "商店免费刷新+1，通关利息上限升至12金！",
            PrerequisiteId: "t_gm_1"),
        new("t_gm_3", "gilded_market", "line_ledger", 3, 3, AugmentRarity.Prismatic,
            "Gilded Ledger III", "镀金账簿 III",
            "Black Market expands from 8 to 10 Talent bays!", "黑市货架由8格扩充至10格名牌天赋页！",
            PrerequisiteId: "t_gm_2"),
        new("p_gm_topaz", "gilded_market", null, 0, 0, AugmentRarity.Silver,
            "Topaz Alchemist", "黄玉炼金术",
            "Yellow clears grant +2 bonus Gold (20g/stage)", "消除黄宝石额外+2金币（每关上限20金）"),
        new("p_gm_bounty", "gilded_market", null, 0, 0, AugmentRarity.Silver,
            "Bounty Charter", "赏金特许状",
            "+25% Gold from enemy drops & stage bounties", "敌人金币掉落与通关赏金 +25%"),
        new("p_gm_discount", "gilded_market", null, 0, 0, AugmentRarity.Gold,
            "Merchant Wax Seal", "商贾蜡印",
            "Additional -15% shop prices & instant +20g", "黑市价格再降15%并立刻获得 +20 金币"),

        // =========================================================================
        // SUPPORT 8: TOME OF FATE (6 nodes: 3 + 3)
        // =========================================================================
        new("t_tf_1", "tome_of_fate", "line_fate", 1, 3, AugmentRarity.Silver,
            "Loaded Fate I", "命运灌铅骰 I",
            "+1 independent reroll per Talent draft card!", "每次天赋三选一每张卡槽额外+1次刷新！"),
        new("t_tf_2", "tome_of_fate", "line_fate", 2, 3, AugmentRarity.Gold,
            "Four Fates II", "四相命运典 II",
            "All Talent Drafts show 4 choices instead of 3!", "后续所有升级天赋改为4选1！",
            PrerequisiteId: "t_tf_1"),
        new("t_tf_3", "tome_of_fate", "line_fate", 3, 3, AugmentRarity.Prismatic,
            "Blood-Moon Prophet III", "血月先知 III",
            "Rerolls keep rarity & +2 free shop rerolls!", "刷新绝不降级，且黑市每次+2免费刷新！",
            PrerequisiteId: "t_tf_2"),
        new("p_tf_dice", "tome_of_fate", null, 0, 0, AugmentRarity.Silver,
            "Ivory Fate Dice", "象牙命运骰",
            "+1 independent reroll per Talent draft card", "每次天赋抽取每张卡槽额外+1次刷新"),
        new("p_tf_wisdom", "tome_of_fate", null, 0, 0, AugmentRarity.Silver,
            "Scholar's Tome", "学者秘典",
            "+22% XP gained from all slain enemies", "击杀魔物获得的经验值 +22%"),
        new("p_tf_insight", "tome_of_fate", null, 0, 0, AugmentRarity.Gold,
            "Fated Discovery", "命运启示",
            "Grants +1 immediate Bonus Talent Draft!", "立刻额外触发一次免费升级天赋抽取！"),

        // =========================================================================
        // SUPPORT 9: ARCANE HASTE (6 nodes: 3 + 3)
        // =========================================================================
        new("t_hh_1", "hextech_haste", "line_haste", 1, 3, AugmentRarity.Silver,
            "Arcane Haste I", "秘法迅捷 I",
            "All timed relic cooldowns recover 22% faster", "所有定时遗物冷却恢复提速 22%"),
        new("t_hh_2", "hextech_haste", "line_haste", 2, 3, AugmentRarity.Gold,
            "Sapphire Conduit II", "蓝宝石魔导 II",
            "Each Blue gem cleared cuts relic cooldowns by 0.35s", "每消除1颗蓝宝石减少全部定时冷却 0.35秒",
            PrerequisiteId: "t_hh_1"),
        new("t_hh_3", "hextech_haste", "line_haste", 3, 3, AugmentRarity.Prismatic,
            "Chrono Conduit III", "时空魔导 III",
            "Timed cooldowns -25% faster & +16% board speed!", "定时冷却再减25%且棋盘动画提速16%！",
            PrerequisiteId: "t_hh_2"),
        new("p_hh_surge", "hextech_haste", null, 0, 0, AugmentRarity.Silver,
            "Quickened Pulse", "疾速脉动",
            "Timed cooldowns -18% & +12% base damage", "定时冷却 -18% · 基础三消伤害 +12%"),
        new("p_hh_flow", "hextech_haste", null, 0, 0, AugmentRarity.Silver,
            "Fluid Hands", "行云流水",
            "Gem swap, clear, and fall speed +18%", "棋盘交换、消除与下落速度 +18%"),
        new("p_hh_spark", "hextech_haste", null, 0, 0, AugmentRarity.Gold,
            "Arcane Spark", "秘法火花",
            "Special tiles deal +25% bonus damage", "所有特殊宝石造成额外 +25% 伤害"),

        // =========================================================================
        // SUPPORT 10: RELIC SMITHING (6 nodes: 3 + 3)
        // =========================================================================
        new("t_rs_1", "relic_smithing", "line_smith", 1, 3, AugmentRarity.Silver,
            "Tempered Silver I", "淬火圣银 I",
            "+20% all weapon & hero attack damage", "所有武器与主角攻击伤害 +20%"),
        new("t_rs_2", "relic_smithing", "line_smith", 2, 3, AugmentRarity.Gold,
            "Tempered Silver II", "淬火圣银 II",
            "+22% weapon damage & +15% crit chance", "全武器伤害 +22% · 暴击率 +15%",
            PrerequisiteId: "t_rs_1"),
        new("t_rs_3", "relic_smithing", "line_smith", 3, 3, AugmentRarity.Prismatic,
            "Masterwork Forge III", "宗师锻炉 III",
            "+35% weapon damage & +25% special gem dmg!", "全武器伤害 +35% · 特殊宝石伤害 +25%！",
            PrerequisiteId: "t_rs_2"),
        new("p_rs_edge", "relic_smithing", null, 0, 0, AugmentRarity.Silver,
            "Honed Silver Edge", "精磨银刃",
            "+22% base Match-3 attack damage", "所有三消基础攻击伤害 +22%"),
        new("p_rs_heavy", "relic_smithing", null, 0, 0, AugmentRarity.Silver,
            "Weighted Pommel", "加重锤柄",
            "+22% knockback force & +14% weapon damage", "全击退力度 +22% · 全武器伤害 +14%"),
        new("p_rs_runic", "relic_smithing", null, 0, 0, AugmentRarity.Gold,
            "Runic Etching", "符文蚀刻",
            "+20% AoE radius & +18% mercenary damage", "全范围半径 +20% · 佣兵伤害 +18%"),

        // =========================================================================
        // CORE 7: PLAGUE APOTHECA (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Plague Censer (Lv.1..5)
        new("t_pc_1", "plague_apotheca", "line_plague_censer", 1, 5, AugmentRarity.Silver,
            "Plague Censer I", "瘟疫香炉 I",
            "Equips Plague Censer (toxic blight AoE & DoT)", "装备瘟疫香炉：投掷剧毒疫雾持续灼蚀"),
        new("t_pc_2", "plague_apotheca", "line_plague_censer", 2, 5, AugmentRarity.Silver,
            "Plague Censer II", "瘟疫香炉 II",
            "Censer Lv.2 · +16% AoE & miasma slow", "香炉升至2级 · 范围+16%并附加减速",
            PrerequisiteId: "t_pc_1"),
        new("t_pc_3", "plague_apotheca", "line_plague_censer", 3, 5, AugmentRarity.Gold,
            "Plague Censer III", "瘟疫香炉 III",
            "Censer Lv.3 · +20% weapon dmg & blight DoT", "香炉升至3级 · 全武器伤害 +20%",
            PrerequisiteId: "t_pc_2"),
        new("t_pc_4", "plague_apotheca", "line_plague_censer", 4, 5, AugmentRarity.Gold,
            "Plague Censer IV", "瘟疫香炉 IV",
            "Censer Lv.4 · +24% Emerald gem attack bonus", "香炉升至4级 · 绿宝石攻击增伤 +24%",
            PrerequisiteId: "t_pc_3"),
        new("t_pc_5", "plague_apotheca", "line_plague_censer", 5, 5, AugmentRarity.Prismatic,
            "Blight Cathedral V", "灾疫大圣炉 V",
            "EVOLVES Censer: lethal venom nova spreads DoT!", "超武进化：剧毒新星引爆全群并蔓延疫毒！",
            PrerequisiteId: "t_pc_4"),

        // Line B: Corrosive Alchemy (Lv.1..5)
        new("t_tr_1", "plague_apotheca", "line_transmutation", 1, 5, AugmentRarity.Silver,
            "Venomous Coating I", "淬毒涂层 I",
            "Hits deal +18% bonus dmg to slowed/burning foes", "对减速或灼烧敌人额外造成 +18% 伤害"),
        new("t_tr_2", "plague_apotheca", "line_transmutation", 2, 5, AugmentRarity.Silver,
            "Corrosive Mist II", "蚀骨毒雾 II",
            "Approaching foes move 14% slower & +12% AoE", "魔物移速降低14% · 全范围半径 +12%",
            PrerequisiteId: "t_tr_1"),
        new("t_tr_3", "plague_apotheca", "line_transmutation", 3, 5, AugmentRarity.Gold,
            "Miasma Bloom III", "瘴气绽放 III",
            "Special tiles deal +28% bonus blast damage", "特殊宝石消除额外提升 +28% 爆伤",
            PrerequisiteId: "t_tr_2"),
        new("t_tr_4", "plague_apotheca", "line_transmutation", 4, 5, AugmentRarity.Gold,
            "Alchemical Surge IV", "炼金狂潮 IV",
            "Green clears dye 1 gem & +18% board speed", "绿消染色共鸣 · 棋盘动画提速 18%",
            PrerequisiteId: "t_tr_3"),
        new("t_tr_5", "plague_apotheca", "line_transmutation", 5, 5, AugmentRarity.Prismatic,
            "Philosopher's Blight V", "贤者毒石 V",
            "+35% dmg vs slowed/burning foes & +22% weapon!", "对减速/灼烧+35%伤害，武器伤害+22%！",
            PrerequisiteId: "t_tr_4"),

        // 4 Standalone Perks: Plague Apotheca
        new("p_pa_vial", "plague_apotheca", null, 0, 0, AugmentRarity.Silver,
            "Virulent Vial", "剧毒药瓶",
            "+20% AoE radius & +14% base Match-3 damage", "全范围半径 +20% · 基础三消伤害 +14%"),
        new("p_pa_spores", "plague_apotheca", null, 0, 0, AugmentRarity.Silver,
            "Blighted Spores", "疫病孢子",
            "+25% overflow kill damage & +12% XP gained", "击杀溢出伤害 +25% · 经验获取 +12%"),
        new("p_pa_caustic", "plague_apotheca", null, 0, 0, AugmentRarity.Gold,
            "Caustic Catalyst", "腐蚀触媒",
            "+26% special gem damage & +10% crit chance", "特殊宝石伤害 +26% · 暴击率 +10%"),
        new("p_pa_elixir", "plague_apotheca", null, 0, 0, AugmentRarity.Gold,
            "Apothecary's Tonic", "秘药灵剂",
            "+1 Max Sanctum Shield & heals +1 right now", "圣坛护盾上限 +1 并立刻回复 1 点护盾"),

        // =========================================================================
        // CORE 8: SPECTRAL CHOIR (14 nodes: 5 + 5 + 4)
        // =========================================================================
        // Line A: Cathedral Requiem Bell (Lv.1..5)
        new("t_rb_1", "spectral_choir", "line_requiem_bell", 1, 5, AugmentRarity.Silver,
            "Requiem Bell I", "镇魂丧钟 I",
            "Equips Requiem Bell (resonant arena shockwave)", "装备镇魂丧钟：共鸣声波震荡全场魔物"),
        new("t_rb_2", "spectral_choir", "line_requiem_bell", 2, 5, AugmentRarity.Silver,
            "Requiem Bell II", "镇魂丧钟 II",
            "Bell Lv.2 · +16% combo damage per step", "丧钟升至2级 · 连消每段伤害 +16%",
            PrerequisiteId: "t_rb_1"),
        new("t_rb_3", "spectral_choir", "line_requiem_bell", 3, 5, AugmentRarity.Gold,
            "Requiem Bell III", "镇魂丧钟 III",
            "Bell Lv.3 · +22% knockback & +14% weapon dmg", "丧钟升至3级 · 击退+22% 武器伤害+14%",
            PrerequisiteId: "t_rb_2"),
        new("t_rb_4", "spectral_choir", "line_requiem_bell", 4, 5, AugmentRarity.Gold,
            "Requiem Bell IV", "镇魂丧钟 IV",
            "Bell Lv.4 · +25% Amethyst/4+ match attack dmg", "丧钟升至4级 · 紫宝石攻击威力 +25%",
            PrerequisiteId: "t_rb_3"),
        new("t_rb_5", "spectral_choir", "line_requiem_bell", 5, 5, AugmentRarity.Prismatic,
            "Midnight Toll V", "午夜绝响 V",
            "EVOLVES Bell: double toll shatters & slows all!", "超武进化：双重绝响震碎护盾并减速全场！",
            PrerequisiteId: "t_rb_4"),

        // Line B: Phantom Echo (Lv.1..5)
        new("t_se_1", "spectral_choir", "line_soul_echo", 1, 5, AugmentRarity.Silver,
            "Phantom Echo I", "幽魂回响 I",
            "+16% crit chance · Spectral attack resonance", "暴击率 +16% · 幽魂攻击共鸣强化"),
        new("t_se_2", "spectral_choir", "line_soul_echo", 2, 5, AugmentRarity.Silver,
            "Spectral Cadence II", "幽冥节拍 II",
            "+20% mercenary attack speed & +14% board speed", "佣兵攻速 +20% · 棋盘节奏 +14%",
            PrerequisiteId: "t_se_1"),
        new("t_se_3", "spectral_choir", "line_soul_echo", 3, 5, AugmentRarity.Gold,
            "Choir Crescendo III", "唱诗渐强 III",
            "Combo x3+ adds +1.2s freeze & +16% step dmg", "3连消冻结+1.2秒 · 连消每段+16%伤",
            PrerequisiteId: "t_se_2"),
        new("t_se_4", "spectral_choir", "line_soul_echo", 4, 5, AugmentRarity.Gold,
            "Resonant Ward IV", "共鸣灵障 IV",
            "+1 Max Sanctum Shield & +22% overflow spill", "护盾上限+1 · 击杀溢出伤害 +22%",
            PrerequisiteId: "t_se_3"),
        new("t_se_5", "spectral_choir", "line_soul_echo", 5, 5, AugmentRarity.Prismatic,
            "Wraith Symphony V", "亡灵交响 V",
            "Every 3 matches fires an extra phantom volley!", "每3次消除额外齐射一次全场幽魂冲击！",
            PrerequisiteId: "t_se_4"),

        // 4 Standalone Perks: Spectral Choir
        new("p_sc_chime", "spectral_choir", null, 0, 0, AugmentRarity.Silver,
            "Funeral Chime", "葬礼风铃",
            "+14% crit chance & +20% knockback force", "暴击率 +14% · 全击退力度 +20%"),
        new("p_sc_dirge", "spectral_choir", null, 0, 0, AugmentRarity.Silver,
            "Hollow Dirge", "空灵挽歌",
            "Enemies move 14% slower & +16% base damage", "全魔物移速降低14% · 基础伤害 +16%"),
        new("p_sc_hymn", "spectral_choir", null, 0, 0, AugmentRarity.Gold,
            "Sanctified Hymn", "祝圣圣歌",
            "+25% mercenary damage & +18% special damage", "佣兵伤害 +25% · 特殊宝石伤害 +18%"),
        new("p_sc_vesper", "spectral_choir", null, 0, 0, AugmentRarity.Gold,
            "Vesper Resonance", "晚祷共鸣",
            "Timed cooldowns -20% & +22% weapon damage", "定时冷却 -20% · 全武器伤害 +22%"),

        // =========================================================================
        // SUPPORT 11: BLOOD ALCHEMY (6 nodes: 3 + 3)
        // =========================================================================
        new("t_ba_1", "blood_alchemy", "line_vitality", 1, 3, AugmentRarity.Silver,
            "Sanguine Vessel I", "圣血圣器 I",
            "+1 Max Sanctum Shield & heals +1 Shield", "圣坛护盾上限 +1 并立刻回复 1 点"),
        new("t_ba_2", "blood_alchemy", "line_vitality", 2, 3, AugmentRarity.Gold,
            "Sanguine Vessel II", "圣血圣器 II",
            "+18% base dmg & heals +1 Shield after stages", "基础伤害+18% · 每关通关回复1护盾",
            PrerequisiteId: "t_ba_1"),
        new("t_ba_3", "blood_alchemy", "line_vitality", 3, 3, AugmentRarity.Prismatic,
            "Sanguine Vessel III", "圣血圣器 III",
            "+2 Max Shield & +26% dmg when Shield <= 2!", "护盾上限+2，护盾≤2时全伤害 +26%！",
            PrerequisiteId: "t_ba_2"),
        new("p_ba_tonic", "blood_alchemy", null, 0, 0, AugmentRarity.Silver,
            "Crimson Tonic", "猩红补剂",
            "+1 Max Sanctum Shield & +14% knockback force", "护盾上限 +1 · 全击退力度 +14%"),
        new("p_ba_martyr", "blood_alchemy", null, 0, 0, AugmentRarity.Gold,
            "Martyr's Wrath", "殉道之怒",
            "+30% weapon dmg when Sanctum is below full HP", "圣坛未满血时全武器伤害提升 +30%"),
        new("p_ba_siphon", "blood_alchemy", null, 0, 0, AugmentRarity.Gold,
            "Vital Siphon", "生命虹吸",
            "+18% XP gained & +20% Gold from slain foes", "击杀魔物经验 +18% · 金币掉落 +20%"),

        // =========================================================================
        // SUPPORT 12: ASTRAL CARTOGRAPHY (6 nodes: 3 + 3)
        // =========================================================================
        new("t_ac_1", "astral_cartography", "line_starlight", 1, 3, AugmentRarity.Silver,
            "Astral Compass I", "星穹罗盘 I",
            "+50% drop magnet speed & +18% XP gained", "磁吸速度 +50% · 经验获取 +18%"),
        new("t_ac_2", "astral_cartography", "line_starlight", 2, 3, AugmentRarity.Gold,
            "Astral Compass II", "星穹罗盘 II",
            "Each Level-Up grants +10 bonus Gold!", "每次升级额外获得 +10 金币赏金！",
            PrerequisiteId: "t_ac_1"),
        new("t_ac_3", "astral_cartography", "line_starlight", 3, 3, AugmentRarity.Prismatic,
            "Astral Compass III", "星穹罗盘 III",
            "+32% XP gained & +14 bonus Gold per Level-Up!", "经验+32%，每次升级再获+14金币！",
            PrerequisiteId: "t_ac_2"),
        new("p_ac_comet", "astral_cartography", null, 0, 0, AugmentRarity.Silver,
            "Comet Trail", "彗星尾迹",
            "+45% drop magnet speed & +15% board speed", "磁吸加速 +45% · 棋盘节奏 +15%"),
        new("p_ac_vault", "astral_cartography", null, 0, 0, AugmentRarity.Gold,
            "Starlight Vault", "星光宝库",
            "+20% Gold gained & interest cap rises +10g", "金币获取 +20% · 利息上限升至10金"),
        new("p_ac_omen", "astral_cartography", null, 0, 0, AugmentRarity.Gold,
            "Celestial Omen", "天穹预兆",
            "+4.5% natural special gem spawn rate", "新下落宝石自然特块率 +4.5%")
    ];

    private static readonly Dictionary<string, TalentThemeDefinition> _themeMap =
        _themes.ToDictionary(static t => t.Id, StringComparer.Ordinal);

    private static readonly Dictionary<string, TalentNodeDefinition> _nodeMap =
        _nodes.ToDictionary(static n => n.Id, StringComparer.Ordinal);

    private static readonly Dictionary<string, AugmentDefinition> _augmentViewMap =
        _nodes.ToDictionary(static n => n.Id, ToAugmentView, StringComparer.Ordinal);

    private static readonly AugmentDefinition[] _augmentViews =
        _nodes.Select(ToAugmentView).ToArray();

    /// <summary>All 10 Gothic Talent Themes (6 Core + 4 Support).</summary>
    public static IReadOnlyList<TalentThemeDefinition> AllThemes => _themes;

    /// <summary>All 108 Talent Nodes across the 10 Themes.</summary>
    public static IReadOnlyList<TalentNodeDefinition> AllNodes => _nodes;

    /// <summary>Projected <see cref="AugmentDefinition" /> view for all 108 Talent Nodes.</summary>
    public static IReadOnlyList<AugmentDefinition> AllAsAugments => _augmentViews;

    /// <summary>Looks up a Theme by ID.</summary>
    public static TalentThemeDefinition? FindTheme(string? id) =>
        !string.IsNullOrWhiteSpace(id) && _themeMap.TryGetValue(id, out var t) ? t : null;

    /// <summary>Looks up a Talent Node by ID.</summary>
    public static TalentNodeDefinition? FindNode(string? id) =>
        !string.IsNullOrWhiteSpace(id) && _nodeMap.TryGetValue(id, out var n) ? n : null;

    /// <summary>Looks up a Talent Node projected as an <see cref="AugmentDefinition" />.</summary>
    public static AugmentDefinition? FindAsAugment(string? id) =>
        !string.IsNullOrWhiteSpace(id) && _augmentViewMap.TryGetValue(id, out var a) ? a : null;

    /// <summary>Returns all nodes belonging to <paramref name="themeId" />.</summary>
    public static IReadOnlyList<TalentNodeDefinition> GetNodesInTheme(string themeId) =>
        _nodes.Where(n => string.Equals(n.ThemeId, themeId, StringComparison.Ordinal)).ToArray();

    /// <summary>Returns the highest owned tier (0..MaxTier) for a given progression <paramref name="lineId" />.</summary>
    public static int GetOwnedLineTier(string lineId, IReadOnlyList<string> ownedIds)
    {
        ArgumentNullException.ThrowIfNull(ownedIds);
        var maxTier = 0;
        for (var i = 0; i < ownedIds.Count; i++)
        {
            if (_nodeMap.TryGetValue(ownedIds[i], out var node) &&
                string.Equals(node.LineId, lineId, StringComparison.Ordinal) &&
                node.Tier > maxTier)
            {
                maxTier = node.Tier;
            }
        }
        return maxTier;
    }

    /// <summary>
    ///     Builds a curated, beginner-friendly fixed Theme Ban Table used on the player's
    ///     very first run (skipping the Pre-Run Theme Ban screen so newcomers jump straight
    ///     into Match-3 gameplay). Always keeps 5 intuitive Core themes (protecting
    ///     <paramref name="protectedCoreThemeId" />) and 4 straightforward Support themes active.
    /// </summary>
    public static ThemeBanState CreateFirstRunThemeBans(string protectedCoreThemeId)
    {
        var curatedCore = new List<string>
        {
            "silver_order",
            "consecrated_pyre",
            "crimson_covenant",
            "tempest_judgement",
            "cathedral_bastion"
        };
        if (!string.IsNullOrWhiteSpace(protectedCoreThemeId)
            && FindTheme(protectedCoreThemeId) is { Category: ThemeCategory.Core }
            && !curatedCore.Contains(protectedCoreThemeId, StringComparer.Ordinal))
        {
            curatedCore[^1] = protectedCoreThemeId;
        }

        var curatedSupport = new HashSet<string>(StringComparer.Ordinal)
        {
            "gilded_market",
            "relic_smithing",
            "blood_alchemy",
            "astral_cartography"
        };

        var activeSet = new HashSet<string>(curatedCore, StringComparer.Ordinal);
        activeSet.UnionWith(curatedSupport);

        var active = ImmutableArray.CreateBuilder<string>(activeSet.Count);
        var banned = ImmutableArray.CreateBuilder<string>(_themes.Length - activeSet.Count);
        foreach (var theme in _themes)
        {
            if (activeSet.Contains(theme.Id))
                active.Add(theme.Id);
            else
                banned.Add(theme.Id);
        }

        return new ThemeBanState(active.MoveToImmutable(), banned.MoveToImmutable(), RerollsRemaining: 0, PrepOpen: false);
    }

    /// <summary>
    ///     Deterministically generates a Pre-Run Theme Ban Table:
    ///     bans 3 of 8 Core Themes (never banning <paramref name="protectedCoreThemeId" />)
    ///     and 2 of 6 Support Themes, leaving 5 Active Core + 4 Active Support = 94 active nodes.
    /// </summary>
    public static ThemeBanState GenerateThemeBans(
        string protectedCoreThemeId,
        Func<int, int> nextInt,
        int rerollsRemaining = 1,
        bool prepOpen = false)
    {
        ArgumentNullException.ThrowIfNull(nextInt);

        var bannableCore = _themes
            .Where(t => t.Category == ThemeCategory.Core && !string.Equals(t.Id, protectedCoreThemeId, StringComparison.Ordinal))
            .Select(static t => t.Id)
            .ToList();
        var bannableSupport = _themes
            .Where(t => t.Category == ThemeCategory.Support)
            .Select(static t => t.Id)
            .ToList();

        var bannedSet = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < CoreThemesBannedPerRun && bannableCore.Count > 0; i++)
        {
            var idx = nextInt(bannableCore.Count);
            bannedSet.Add(bannableCore[idx]);
            bannableCore.RemoveAt(idx);
        }

        for (var i = 0; i < SupportThemesBannedPerRun && bannableSupport.Count > 0; i++)
        {
            var idx = nextInt(bannableSupport.Count);
            bannedSet.Add(bannableSupport[idx]);
            bannableSupport.RemoveAt(idx);
        }

        var active = ImmutableArray.CreateBuilder<string>(_themes.Length - bannedSet.Count);
        var banned = ImmutableArray.CreateBuilder<string>(bannedSet.Count);
        foreach (var theme in _themes)
        {
            if (bannedSet.Contains(theme.Id))
                banned.Add(theme.Id);
            else
                active.Add(theme.Id);
        }

        return new ThemeBanState(active.MoveToImmutable(), banned.MoveToImmutable(), rerollsRemaining, prepOpen);
    }

    /// <summary>
    ///     Computes the complete deterministic build projection (stats, weapons + evolutions,
    ///     and deployed Cathedral mercenaries) purely from <paramref name="ownedIds" />.
    /// </summary>
    public static TalentBuildProjection EvaluateBuild(
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<OwnedMercenaryState>? existingMercs = null,
        string? bonusDailyMercId = null)
    {
        ArgumentNullException.ThrowIfNull(ownedIds);
        var stats = new AugmentBuildStats();
        var weaponLevels = new Dictionary<string, int>(StringComparer.Ordinal);
        var evolvedWeapons = new HashSet<string>(StringComparer.Ordinal);
        var vanguardTier = 0;

        foreach (var id in ownedIds)
        {
            switch (id)
            {
                // ---- CORE 1: SILVER ORDER ----
                case "t_cb_1":
                    SetWeaponLevel(weaponLevels, "silver_crossbow", 1);
                    break;
                case "t_cb_2":
                    SetWeaponLevel(weaponLevels, "silver_crossbow", 2);
                    stats.WeaponDamageMultiplier += 0.12f;
                    break;
                case "t_cb_3":
                    SetWeaponLevel(weaponLevels, "silver_crossbow", 3);
                    stats.WeaponDamageMultiplier += 0.16f;
                    stats.CritChance += 0.08f;
                    break;
                case "t_cb_4":
                    SetWeaponLevel(weaponLevels, "silver_crossbow", 4);
                    stats.WeaponDamageMultiplier += 0.22f;
                    break;
                case "t_cb_5":
                    SetWeaponLevel(weaponLevels, "silver_crossbow", 5);
                    evolvedWeapons.Add("silver_crossbow");
                    break;

                case "t_vg_1":
                    vanguardTier = Math.Max(vanguardTier, 1);
                    break;
                case "t_vg_2":
                    vanguardTier = Math.Max(vanguardTier, 2);
                    break;
                case "t_vg_3":
                    vanguardTier = Math.Max(vanguardTier, 3);
                    break;
                case "t_vg_4":
                    vanguardTier = Math.Max(vanguardTier, 4);
                    stats.MercSpeedMultiplier += 0.20f;
                    break;
                case "t_vg_5":
                    vanguardTier = Math.Max(vanguardTier, 5);
                    stats.MercSpeedMultiplier += 0.15f;
                    break;

                case "p_so_quiver":
                    stats.WeaponDamageMultiplier += 0.20f;
                    stats.CritChance += 0.08f;
                    break;
                case "p_so_precision":
                    stats.CritChance += 0.18f;
                    stats.CritMultiplier = MathF.Max(stats.CritMultiplier, 1.85f);
                    break;
                case "p_so_overkill":
                    stats.OverflowMultiplier += 0.40f;
                    break;
                case "p_so_volley":
                    stats.MercDamageMultiplier += 0.40f;
                    stats.MercSpeedMultiplier += 0.25f;
                    break;

                // ---- CORE 2: CONSECRATED PYRE ----
                case "t_hw_1":
                    SetWeaponLevel(weaponLevels, "holy_water", 1);
                    break;
                case "t_hw_2":
                    SetWeaponLevel(weaponLevels, "holy_water", 2);
                    stats.AoeRadiusMultiplier += 0.14f;
                    break;
                case "t_hw_3":
                    SetWeaponLevel(weaponLevels, "holy_water", 3);
                    stats.AoeRadiusMultiplier += 0.20f;
                    stats.WeaponDamageMultiplier += 0.15f;
                    break;
                case "t_hw_4":
                    SetWeaponLevel(weaponLevels, "holy_water", 4);
                    stats.WeaponDamageMultiplier += 0.22f;
                    break;
                case "t_hw_5":
                    SetWeaponLevel(weaponLevels, "holy_water", 5);
                    evolvedWeapons.Add("holy_water");
                    break;

                case "t_dm_1":
                    stats.SpecialDamageMultiplier += 0.35f;
                    break;
                case "t_dm_2":
                    stats.Enable2x2Bomb = true;
                    break;
                case "active_pinpoint_bomb":
                    break;
                case "t_dm_4":
                    stats.KillForgesSpecial = true;
                    break;
                case "t_dm_5":
                    stats.BombRadius = 2;
                    stats.SpecialDamageMultiplier += 0.40f;
                    break;

                case "p_cp_tar":
                    stats.AoeRadiusMultiplier += 0.24f;
                    break;
                case "p_cp_emerald":
                    stats.GreenDyeResonance = true;
                    break;
                case "p_cp_ember":
                    stats.DamageMultiplier += 0.24f;
                    break;
                case "active_chaos_shuffle":
                    break;

                // ---- CORE 3: CRIMSON COVENANT ----
                case "t_rv_1":
                    SetWeaponLevel(weaponLevels, "blood_scythe", 1);
                    break;
                case "t_rv_2":
                    SetWeaponLevel(weaponLevels, "blood_scythe", 2);
                    stats.DamageMultiplier += 0.14f;
                    break;
                case "t_rv_3":
                    SetWeaponLevel(weaponLevels, "blood_scythe", 3);
                    stats.BonusSanctumMaxHp += 1;
                    break;
                case "t_rv_4":
                    SetWeaponLevel(weaponLevels, "blood_scythe", 4);
                    stats.WeaponDamageMultiplier += 0.22f;
                    break;
                case "t_rv_5":
                    SetWeaponLevel(weaponLevels, "blood_scythe", 5);
                    evolvedWeapons.Add("blood_scythe");
                    break;

                case "t_ck_1":
                    SetWeaponLevel(weaponLevels, "whirl_blade", 1);
                    break;
                case "t_ck_2":
                    SetWeaponLevel(weaponLevels, "whirl_blade", 2);
                    stats.MercSpeedMultiplier += 0.18f;
                    break;
                case "t_ck_3":
                    SetWeaponLevel(weaponLevels, "whirl_blade", 3);
                    stats.AoeRadiusMultiplier += 0.16f;
                    stats.AnimSpeedMultiplier *= 1.14f;
                    break;
                case "t_ck_4":
                    SetWeaponLevel(weaponLevels, "whirl_blade", 4);
                    stats.RedBonusDamage += 0.25f;
                    break;
                case "t_ck_5":
                    SetWeaponLevel(weaponLevels, "whirl_blade", 5);
                    evolvedWeapons.Add("whirl_blade");
                    break;

                case "p_cc_ruby":
                    stats.RedBonusDamage += 0.45f;
                    break;
                case "p_cc_chalice":
                    stats.BonusSanctumMaxHp += 1;
                    stats.StageClearHealsSanctum = true;
                    break;
                case "p_cc_crit":
                    stats.CritChance += 0.18f;
                    stats.CritMultiplier = MathF.Max(stats.CritMultiplier, 2.15f);
                    break;
                case "p_cc_windfall":
                    stats.WeaponDamageMultiplier += 0.15f;
                    break;

                // ---- CORE 4: TEMPEST JUDGEMENT ----
                case "t_st_1":
                    SetWeaponLevel(weaponLevels, "storm_staff", 1);
                    break;
                case "t_st_2":
                    SetWeaponLevel(weaponLevels, "storm_staff", 2);
                    stats.CritChance += 0.12f;
                    break;
                case "t_st_3":
                    SetWeaponLevel(weaponLevels, "storm_staff", 3);
                    stats.SpecialDamageMultiplier += 0.22f;
                    break;
                case "t_st_4":
                    SetWeaponLevel(weaponLevels, "storm_staff", 4);
                    stats.WeaponDamageMultiplier += 0.20f;
                    break;
                case "t_st_5":
                    SetWeaponLevel(weaponLevels, "storm_staff", 5);
                    evolvedWeapons.Add("storm_staff");
                    break;

                case "t_cs_1":
                    stats.ComboBonusPerStep += 0.24f;
                    break;
                case "t_cs_2":
                    stats.ComboFreezeSeconds += 1.8f;
                    break;
                case "t_cs_3":
                    stats.Combo4ForgesSpecials = true;
                    break;
                case "t_cs_4":
                    stats.TimeDilation = true;
                    break;
                case "t_cs_5":
                    stats.StarMeteorEnabled = true;
                    break;

                case "p_tj_crest":
                    stats.CritChance += 0.14f;
                    stats.ComboBonusPerStep += 0.10f;
                    break;
                case "active_cross_laser":
                    break;
                case "p_tj_volatile":
                    stats.NaturalSpecialChance += 0.055f;
                    break;
                case "p_tj_crossbeam":
                    stats.CrossLineSpecial = true;
                    break;

                // ---- CORE 5: CATHEDRAL BASTION ----
                case "t_hm_1":
                    SetWeaponLevel(weaponLevels, "sanctum_hammer", 1);
                    break;
                case "t_hm_2":
                    SetWeaponLevel(weaponLevels, "sanctum_hammer", 2);
                    stats.KnockbackMultiplier += 0.24f;
                    break;
                case "t_hm_3":
                    SetWeaponLevel(weaponLevels, "sanctum_hammer", 3);
                    stats.WeaponDamageMultiplier += 0.20f;
                    break;
                case "t_hm_4":
                    SetWeaponLevel(weaponLevels, "sanctum_hammer", 4);
                    stats.AoeRadiusMultiplier += 0.22f;
                    break;
                case "t_hm_5":
                    SetWeaponLevel(weaponLevels, "sanctum_hammer", 5);
                    evolvedWeapons.Add("sanctum_hammer");
                    break;

                case "t_ag_1":
                    stats.EnemySpeedMultiplier *= 0.82f;
                    break;
                case "t_ag_2":
                    stats.HeavyKnockbackThreshold = Math.Min(stats.HeavyKnockbackThreshold, 75);
                    stats.HeavyKnockbackDistance += 0.85f;
                    break;
                case "active_shockwave":
                    break;
                case "t_ag_4":
                    stats.HasLastStand = true;
                    break;
                case "t_ag_5":
                    stats.BonusSanctumMaxHp += 2;
                    stats.EnemySpeedMultiplier *= 0.86f;
                    break;

                case "p_cb_anvil":
                    stats.KnockbackMultiplier += 0.32f;
                    break;
                case "p_cb_fortify":
                    stats.BonusSanctumMaxHp += 1;
                    break;
                case "p_cb_magnet":
                    stats.PickupMagnetMultiplier += 0.60f;
                    stats.XpGainMultiplier += 0.15f;
                    break;
                case "active_time_freeze":
                    break;

                // ---- CORE 6: ARCANE HOROLOGY ----
                case "t_lg_1":
                    stats.DamageMultiplier += 0.25f;
                    break;
                case "t_lg_2":
                    stats.SpecialDamageMultiplier += 0.20f;
                    stats.NaturalSpecialChance += 0.035f;
                    break;
                case "active_prism_forge":
                    break;
                case "t_lg_4":
                    stats.ColorBombEveryNMoves = 5;
                    break;
                case "t_lg_5":
                    stats.HasLonginusSpear = true;
                    SetWeaponLevel(weaponLevels, "longinus_spear", 5);
                    evolvedWeapons.Add("longinus_spear");
                    break;

                case "t_bd_1":
                    stats.AnimSpeedMultiplier *= 1.22f;
                    break;
                case "t_bd_2":
                    stats.TargetBoardSize = Math.Max(stats.TargetBoardSize, 9);
                    break;
                case "t_bd_3":
                    stats.FreeSwap = true;
                    break;
                case "t_bd_4":
                    stats.TargetBoardSize = Math.Max(stats.TargetBoardSize, 10);
                    break;
                case "t_bd_5":
                    stats.HasEclipseWatch = true;
                    stats.EnemySpeedMultiplier *= Match3Balance.EclipseWatchSlowMultiplier;
                    SetWeaponLevel(weaponLevels, "eclipse_watch", 5);
                    evolvedWeapons.Add("eclipse_watch");
                    break;

                case "p_ah_focus":
                    stats.TargetColorCount = 4;
                    break;
                case "p_ah_alchemy":
                    stats.AlchemyColorBomb = true;
                    break;
                case "p_ah_xp":
                    stats.XpGainMultiplier += 0.25f;
                    break;
                case "p_ah_gear":
                    stats.MercSpeedMultiplier += 0.18f;
                    stats.AnimSpeedMultiplier *= 1.15f;
                    break;

                // ---- SUPPORT 7: GILDED MARKET ----
                case "t_gm_1":
                    stats.ShopPriceMultiplier *= 0.82f;
                    break;
                case "t_gm_2":
                    stats.ShopFreeRerolls += 1;
                    stats.InterestCap = Math.Max(stats.InterestCap, 12);
                    break;
                case "t_gm_3":
                    stats.ExtraShopTalentBays = Math.Max(stats.ExtraShopTalentBays, 2);
                    break;
                case "p_gm_topaz":
                    stats.TopazGoldPerClear += Match3Balance.TopazGoldPerLayer;
                    break;
                case "p_gm_bounty":
                    stats.GoldGainMultiplier += 0.25f;
                    break;
                case "p_gm_discount":
                    stats.ShopPriceMultiplier *= 0.85f;
                    break;

                // ---- SUPPORT 8: TOME OF FATE ----
                case "t_tf_1":
                    stats.SlotRerollsPerDraft += 1;
                    break;
                case "t_tf_2":
                    stats.DraftChoiceCount = 4;
                    break;
                case "t_tf_3":
                    stats.PreserveRarityOnReroll = true;
                    stats.ShopFreeRerolls += 2;
                    break;
                case "p_tf_dice":
                    stats.SlotRerollsPerDraft += 1;
                    break;
                case "p_tf_wisdom":
                    stats.XpGainMultiplier += 0.22f;
                    break;
                case "p_tf_insight":
                    break;

                // ---- SUPPORT 9: ARCANE HASTE ----
                case "t_hh_1":
                    stats.CooldownMultiplier *= 0.78f;
                    break;
                case "t_hh_2":
                    stats.BlueCooldownReducePerGem += 0.35f;
                    break;
                case "t_hh_3":
                    stats.CooldownMultiplier *= 0.75f;
                    stats.AnimSpeedMultiplier *= 1.16f;
                    break;
                case "p_hh_surge":
                    stats.CooldownMultiplier *= 0.82f;
                    stats.DamageMultiplier += 0.12f;
                    break;
                case "p_hh_flow":
                    stats.AnimSpeedMultiplier *= 1.18f;
                    break;
                case "p_hh_spark":
                    stats.SpecialDamageMultiplier += 0.25f;
                    break;

                // ---- SUPPORT 10: RELIC SMITHING ----
                case "t_rs_1":
                    stats.DamageMultiplier += 0.20f;
                    stats.WeaponDamageMultiplier += 0.20f;
                    break;
                case "t_rs_2":
                    stats.WeaponDamageMultiplier += 0.22f;
                    stats.CritChance += 0.15f;
                    break;
                case "t_rs_3":
                    stats.WeaponDamageMultiplier += 0.35f;
                    stats.SpecialDamageMultiplier += 0.25f;
                    break;
                case "p_rs_edge":
                    stats.DamageMultiplier += 0.22f;
                    break;
                case "p_rs_heavy":
                    stats.KnockbackMultiplier += 0.22f;
                    stats.WeaponDamageMultiplier += 0.14f;
                    break;
                case "p_rs_runic":
                    stats.AoeRadiusMultiplier += 0.20f;
                    stats.MercDamageMultiplier += 0.18f;
                    break;

                // ---- CORE 7: PLAGUE APOTHECA ----
                case "t_pc_1":
                    SetWeaponLevel(weaponLevels, "plague_censer", 1);
                    break;
                case "t_pc_2":
                    SetWeaponLevel(weaponLevels, "plague_censer", 2);
                    stats.AoeRadiusMultiplier += 0.16f;
                    break;
                case "t_pc_3":
                    SetWeaponLevel(weaponLevels, "plague_censer", 3);
                    stats.WeaponDamageMultiplier += 0.20f;
                    break;
                case "t_pc_4":
                    SetWeaponLevel(weaponLevels, "plague_censer", 4);
                    stats.GreenBonusDamage += 0.24f;
                    break;
                case "t_pc_5":
                    SetWeaponLevel(weaponLevels, "plague_censer", 5);
                    evolvedWeapons.Add("plague_censer");
                    break;

                case "t_tr_1":
                    stats.SlowedBonusDamage += 0.18f;
                    break;
                case "t_tr_2":
                    stats.EnemySpeedMultiplier *= 0.86f;
                    stats.AoeRadiusMultiplier += 0.12f;
                    break;
                case "t_tr_3":
                    stats.SpecialDamageMultiplier += 0.28f;
                    break;
                case "t_tr_4":
                    stats.GreenDyeResonance = true;
                    stats.AnimSpeedMultiplier *= 1.18f;
                    break;
                case "t_tr_5":
                    stats.SlowedBonusDamage += 0.35f;
                    stats.WeaponDamageMultiplier += 0.22f;
                    break;

                case "p_pa_vial":
                    stats.AoeRadiusMultiplier += 0.20f;
                    stats.DamageMultiplier += 0.14f;
                    break;
                case "p_pa_spores":
                    stats.OverflowMultiplier += 0.25f;
                    stats.XpGainMultiplier += 0.12f;
                    break;
                case "p_pa_caustic":
                    stats.SpecialDamageMultiplier += 0.26f;
                    stats.CritChance += 0.10f;
                    break;
                case "p_pa_elixir":
                    stats.BonusSanctumMaxHp += 1;
                    break;

                // ---- CORE 8: SPECTRAL CHOIR ----
                case "t_rb_1":
                    SetWeaponLevel(weaponLevels, "requiem_bell", 1);
                    break;
                case "t_rb_2":
                    SetWeaponLevel(weaponLevels, "requiem_bell", 2);
                    stats.ComboBonusPerStep += 0.16f;
                    break;
                case "t_rb_3":
                    SetWeaponLevel(weaponLevels, "requiem_bell", 3);
                    stats.KnockbackMultiplier += 0.22f;
                    stats.WeaponDamageMultiplier += 0.14f;
                    break;
                case "t_rb_4":
                    SetWeaponLevel(weaponLevels, "requiem_bell", 4);
                    stats.AmethystBonusDamage += 0.25f;
                    break;
                case "t_rb_5":
                    SetWeaponLevel(weaponLevels, "requiem_bell", 5);
                    evolvedWeapons.Add("requiem_bell");
                    break;

                case "t_se_1":
                    stats.CritChance += 0.16f;
                    break;
                case "t_se_2":
                    stats.MercSpeedMultiplier += 0.20f;
                    stats.AnimSpeedMultiplier *= 1.14f;
                    break;
                case "t_se_3":
                    stats.ComboFreezeSeconds += 1.2f;
                    stats.ComboBonusPerStep += 0.16f;
                    break;
                case "t_se_4":
                    stats.BonusSanctumMaxHp += 1;
                    stats.OverflowMultiplier += 0.22f;
                    break;
                case "t_se_5":
                    stats.PhantomVolleyEvery3 = true;
                    break;

                case "p_sc_chime":
                    stats.CritChance += 0.14f;
                    stats.KnockbackMultiplier += 0.20f;
                    break;
                case "p_sc_dirge":
                    stats.EnemySpeedMultiplier *= 0.86f;
                    stats.DamageMultiplier += 0.16f;
                    break;
                case "p_sc_hymn":
                    stats.MercDamageMultiplier += 0.25f;
                    stats.SpecialDamageMultiplier += 0.18f;
                    break;
                case "p_sc_vesper":
                    stats.CooldownMultiplier *= 0.80f;
                    stats.WeaponDamageMultiplier += 0.22f;
                    break;

                // ---- SUPPORT 11: BLOOD ALCHEMY ----
                case "t_ba_1":
                    stats.BonusSanctumMaxHp += 1;
                    break;
                case "t_ba_2":
                    stats.DamageMultiplier += 0.18f;
                    stats.StageClearHealsSanctum = true;
                    break;
                case "t_ba_3":
                    stats.BonusSanctumMaxHp += 2;
                    stats.LowHpDamageBonus += 0.26f;
                    break;
                case "p_ba_tonic":
                    stats.BonusSanctumMaxHp += 1;
                    stats.KnockbackMultiplier += 0.14f;
                    break;
                case "p_ba_martyr":
                    stats.InjuredWeaponDamageBonus += 0.30f;
                    break;
                case "p_ba_siphon":
                    stats.XpGainMultiplier += 0.18f;
                    stats.GoldGainMultiplier += 0.20f;
                    break;

                // ---- SUPPORT 12: ASTRAL CARTOGRAPHY ----
                case "t_ac_1":
                    stats.PickupMagnetMultiplier += 0.50f;
                    stats.XpGainMultiplier += 0.18f;
                    break;
                case "t_ac_2":
                    stats.LevelUpGoldBonus += 10;
                    break;
                case "t_ac_3":
                    stats.XpGainMultiplier += 0.32f;
                    stats.LevelUpGoldBonus += 14;
                    break;
                case "p_ac_comet":
                    stats.PickupMagnetMultiplier += 0.45f;
                    stats.AnimSpeedMultiplier *= 1.15f;
                    break;
                case "p_ac_vault":
                    stats.GoldGainMultiplier += 0.20f;
                    stats.InterestCap = Math.Max(stats.InterestCap, 10);
                    break;
                case "p_ac_omen":
                    stats.NaturalSpecialChance += 0.045f;
                    break;
            }
        }

        var weaponsBuilder = ImmutableArray.CreateBuilder<OwnedWeaponState>(weaponLevels.Count);
        foreach (var w in ArsenalCatalog.AllWeapons)
        {
            if (weaponLevels.TryGetValue(w.Id, out var lvl))
            {
                weaponsBuilder.Add(new OwnedWeaponState
                {
                    Id = w.Id,
                    Level = lvl,
                    Evolved = evolvedWeapons.Contains(w.Id)
                });
            }
        }

        var mercs = ProjectMercenaries(vanguardTier, existingMercs, bonusDailyMercId);
        return new TalentBuildProjection(stats, weaponsBuilder.ToImmutable(), mercs);
    }

    /// <summary>Generates up to <paramref name="choiceCount" /> eligible Talent choices honoring Ban Table &amp; prerequisites.</summary>
    public static List<string> GenerateDraftChoices(
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<ActiveSkillSlotState> activeSkills,
        int draftNumber,
        Func<int, int> nextInt,
        int choiceCount = 3,
        AugmentRarity? minRarity = null,
        ThemeBanState? bans = null)
    {
        ArgumentNullException.ThrowIfNull(ownedIds);
        ArgumentNullException.ThrowIfNull(activeSkills);
        ArgumentNullException.ThrowIfNull(nextInt);

        var targetCount = Math.Clamp(choiceCount, 1, 4);
        var ownedSet = new HashSet<string>(ownedIds, StringComparer.Ordinal);

        var eligible = CollectEligibleNodes(ownedSet, excluded: null, minRarity, bans);
        if (eligible.Count <= targetCount)
            return eligible.Select(static d => d.Id).ToList();

        var pool = new List<(TalentNodeDefinition Def, int Weight)>(eligible.Count);
        foreach (var def in eligible)
            pool.Add((def, ComputeDraftWeight(def, draftNumber, ownedSet)));

        var chosen = new List<string>(targetCount);
        while (chosen.Count < targetCount && pool.Count > 0)
        {
            var pickedIndex = PickWeightedIndex(pool, nextInt);
            chosen.Add(pool[pickedIndex].Def.Id);
            pool.RemoveAt(pickedIndex);
        }

        return chosen;
    }

    /// <summary>Rolls a single replacement talent for an independent card slot reroll.</summary>
    public static string? RollReplacementChoice(
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<ActiveSkillSlotState> activeSkills,
        IReadOnlyList<string> currentChoices,
        int draftNumber,
        AugmentRarity? minRarity,
        Func<int, int> nextInt,
        ThemeBanState? bans = null)
    {
        ArgumentNullException.ThrowIfNull(ownedIds);
        ArgumentNullException.ThrowIfNull(activeSkills);
        ArgumentNullException.ThrowIfNull(currentChoices);
        ArgumentNullException.ThrowIfNull(nextInt);

        var ownedSet = new HashSet<string>(ownedIds, StringComparer.Ordinal);
        var excluded = new HashSet<string>(currentChoices, StringComparer.Ordinal);

        var eligible = CollectEligibleNodes(ownedSet, excluded, minRarity, bans);
        if (eligible.Count == 0 && minRarity.HasValue)
            eligible = CollectEligibleNodes(ownedSet, excluded, null, bans);
        if (eligible.Count == 0)
            return null;

        var pool = new List<(TalentNodeDefinition Def, int Weight)>(eligible.Count);
        foreach (var def in eligible)
            pool.Add((def, ComputeDraftWeight(def, draftNumber, ownedSet)));

        return pool[PickWeightedIndex(pool, nextInt)].Def.Id;
    }

    /// <summary>
    ///     Rolls the Black Market Shop across the symmetrical 3×4 (12-bay) reliquary cabinet:
    ///     all items are mixed together with ZERO category separation — pure uniform random selection
    ///     of eligible active-theme talents with randomized stock count (6–9 base, +2 with Gilded Ledger III),
    ///     optional Talent Contract Scroll, and 1–2 heal-only Sanctum Elixirs strictly when injured
    ///     (zero elixirs when Sanctum is at full HP).
    /// </summary>
    public static ImmutableArray<ShopOfferState> RollShopTalentOffers(
        IReadOnlyList<ShopOfferState> previousOffers,
        IReadOnlyList<string> ownedIds,
        IReadOnlyList<ActiveSkillSlotState> activeSkills,
        ThemeBanState? bans,
        int sanctumHp,
        int maxSanctumHp,
        float priceMultiplier,
        Func<int, int> nextInt,
        int scrollsBought = 0,
        bool stageScrollBought = false,
        int extraTalentBays = 0,
        bool sealOneBay = false)
    {
        ArgumentNullException.ThrowIfNull(previousOffers);
        ArgumentNullException.ThrowIfNull(ownedIds);
        ArgumentNullException.ThrowIfNull(activeSkills);
        ArgumentNullException.ThrowIfNull(nextInt);

        var grid = new ShopOfferState?[ArsenalCatalog.ShopShelfTotalSlots];
        var ownedSet = new HashSet<string>(ownedIds, StringComparer.Ordinal);
        var usedTalentIds = new HashSet<string>(StringComparer.Ordinal);
        var hasLockedScroll = false;
        var lockedHealCount = 0;

        // Preserve locked unpurchased bays in their exact physical cubby (drop talents already acquired, or heal potions if Sanctum is now full HP).
        for (var i = 0; i < previousOffers.Count; i++)
        {
            var prev = previousOffers[i];
            if (!prev.Locked || prev.Purchased)
                continue;
            if (prev.Kind == ShopOfferKind.TalentPage && ownedSet.Contains(prev.ItemId))
                continue;
            if (prev.Kind == ShopOfferKind.SanctumHeal && sanctumHp >= maxSanctumHp)
                continue;

            var slotIdx = prev.SlotIndex is >= 0 and < ArsenalCatalog.ShopShelfTotalSlots ? prev.SlotIndex : -1;
            if (slotIdx < 0 || grid[slotIdx] is not null)
                continue;

            grid[slotIdx] = prev with { Purchased = false, Locked = true, WaxSealed = false };
            if (prev.Kind == ShopOfferKind.TalentPage)
                usedTalentIds.Add(prev.ItemId);
            else if (prev.Kind == ShopOfferKind.AugmentScroll)
                hasLockedScroll = true;
            else if (prev.Kind == ShopOfferKind.SanctumHeal)
                lockedHealCount++;
        }

        // Collect all unlocked shelf cubbies in strict left-to-right, top-to-bottom order so stocked goods sit contiguously!
        var openBays = new List<int>(ArsenalCatalog.ShopShelfTotalSlots);
        for (var bay = 0; bay < ArsenalCatalog.ShopShelfTotalSlots; bay++)
        {
            if (grid[bay] is null)
                openBays.Add(bay);
        }

        var pendingItems = new List<ShopOfferState>(openBays.Count);

        // 1. Heal-only Sanctum Elixirs: NEVER spawn at full HP; when injured, mix in 1..2 healing potions!
        var missingHp = Math.Max(0, maxSanctumHp - sanctumHp);
        if (missingHp > 0)
        {
            var desiredHeals = missingHp == 1 ? 1 : (1 + nextInt(2));
            var toAddHeals = Math.Max(0, Math.Min(desiredHeals, missingHp) - lockedHealCount);
            var elixirCost = Math.Max(6, (int)MathF.Round(12f * priceMultiplier));
            for (var h = 0; h < toAddHeals; h++)
            {
                pendingItems.Add(new ShopOfferState
                {
                    Kind = ShopOfferKind.SanctumHeal,
                    ItemId = "sanctum_elixir",
                    Cost = elixirCost,
                    Purchased = false,
                    Locked = false
                });
            }
        }

        // 2. Optional Talent Draft Scroll (60% chance when not yet bought this stage)
        if (!stageScrollBought && !hasLockedScroll && nextInt(100) < 60)
        {
            var scrollCost = Math.Max(8, (int)MathF.Round(Match3Balance.ComputeScrollBaseCost(scrollsBought) * priceMultiplier));
            pendingItems.Add(new ShopOfferState
            {
                Kind = ShopOfferKind.AugmentScroll,
                ItemId = "hextech_scroll",
                Cost = scrollCost,
                Purchased = false,
                Locked = false
            });
        }

        // 3. Pure uniform random eligible active-theme talents with randomized stock count (6..9 base, +2 with Gilded Ledger III)!
        var eligible = CollectEligibleNodes(ownedSet, usedTalentIds, minRarity: null, bans);
        ShuffleUniform(eligible, nextInt);

        var randomTalentCount = 6 + nextInt(4) + Math.Max(0, extraTalentBays);
        var maxTalentRoom = Math.Max(0, openBays.Count - pendingItems.Count);
        var takeTalents = Math.Min(eligible.Count, Math.Min(randomTalentCount, maxTalentRoom));
        for (var t = 0; t < takeTalents; t++)
        {
            var picked = eligible[t];
            pendingItems.Add(new ShopOfferState
            {
                Kind = ShopOfferKind.TalentPage,
                ItemId = picked.Id,
                Cost = ComputeTalentPageCost(picked, priceMultiplier),
                Purchased = false,
                Locked = false
            });
        }

        // Mix all pending items (Talents + Scroll + Healing Potions) uniformly into the shuffled physical cubbies!
        ShuffleUniform(pendingItems, nextInt);
        var placeCount = Math.Min(pendingItems.Count, openBays.Count);
        for (var i = 0; i < placeCount; i++)
        {
            var bay = openBays[i];
            grid[bay] = pendingItems[i] with { SlotIndex = bay };
        }

        var result = new List<ShopOfferState>(ArsenalCatalog.ShopShelfTotalSlots);
        for (var i = 0; i < grid.Length; i++)
        {
            if (grid[i] is { } offer)
                result.Add(offer);
        }

        // A12: Blood-wax seal one random unlocked shelf bay (+4g fee to unseal).
        if (sealOneBay && result.Count > 0)
        {
            var candidates = new List<int>(result.Count);
            for (var i = 0; i < result.Count; i++)
            {
                if (!result[i].Locked && !result[i].Purchased)
                    candidates.Add(i);
            }
            if (candidates.Count > 0)
            {
                var chosenIndex = candidates[nextInt(candidates.Count)];
                result[chosenIndex] = result[chosenIndex] with { WaxSealed = true };
            }
        }

        return [.. result];
    }

    private static void ShuffleUniform<T>(List<T> items, Func<int, int> nextInt)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = nextInt(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    /// <summary>Computes the Gold price for a Named Talent Page in the Black Market Shop.</summary>
    public static int ComputeTalentPageCost(TalentNodeDefinition node, float priceMultiplier)
    {
        ArgumentNullException.ThrowIfNull(node);
        var baseCost = node.Rarity switch
        {
            AugmentRarity.Silver => 24,
            AugmentRarity.Gold => 38,
            _ => 56
        };
        var tierPremium = node.IsStandalone ? 0 : Math.Max(0, node.Tier - 1) * 5;
        return Math.Max(10, (int)MathF.Round((baseCost + tierPremium) * priceMultiplier));
    }

    private static List<TalentNodeDefinition> CollectEligibleNodes(
        HashSet<string> ownedSet,
        HashSet<string>? excluded,
        AugmentRarity? minRarity,
        ThemeBanState? bans)
    {
        var eligible = new List<TalentNodeDefinition>();
        foreach (var node in _nodes)
        {
            if (ownedSet.Contains(node.Id))
                continue;
            if (excluded is not null && excluded.Contains(node.Id))
                continue;
            if (bans is not null && !bans.IsThemeActive(node.ThemeId))
                continue;
            if (node.PrerequisiteId is not null && !ownedSet.Contains(node.PrerequisiteId))
                continue;
            if (minRarity.HasValue && node.Rarity < minRarity.Value)
                continue;

            eligible.Add(node);
        }

        return eligible;
    }

    private static int ComputeDraftWeight(TalentNodeDefinition node, int draftNumber, HashSet<string> ownedSet)
    {
        var lateGame = draftNumber >= 4;
        var baseWeight = node.Rarity switch
        {
            AugmentRarity.Silver => lateGame ? 22 : (draftNumber <= 1 ? 58 : 36),
            AugmentRarity.Gold => lateGame ? 48 : (draftNumber <= 1 ? 34 : 46),
            _ => lateGame ? 64 : (draftNumber <= 1 ? 18 : 34)
        };

        // Strongly favor continuing progression lines the player already invested in!
        if (!node.IsStandalone && node.PrerequisiteId is not null && ownedSet.Contains(node.PrerequisiteId))
            baseWeight = (int)(baseWeight * (node.Tier >= node.MaxTier ? 2.6f : 2.1f));
        else if (!node.IsStandalone && node.Tier == 1)
            baseWeight = (int)(baseWeight * 1.25f);

        return Math.Max(1, baseWeight);
    }

    private static int PickWeightedIndex(List<(TalentNodeDefinition Def, int Weight)> pool, Func<int, int> nextInt)
    {
        var totalWeight = 0;
        foreach (var (_, w) in pool)
            totalWeight += w;

        var roll = nextInt(totalWeight);
        var acc = 0;
        for (var i = 0; i < pool.Count; i++)
        {
            acc += pool[i].Weight;
            if (roll < acc)
                return i;
        }

        return pool.Count - 1;
    }

    private static void SetWeaponLevel(Dictionary<string, int> map, string weaponId, int level)
    {
        if (!map.TryGetValue(weaponId, out var existing) || level > existing)
            map[weaponId] = level;
    }

    private static List<OwnedMercenaryState> ProjectMercenaries(
        int vanguardTier,
        IReadOnlyList<OwnedMercenaryState>? existingMercs,
        string? bonusDailyMercId)
    {
        var timers = new Dictionary<string, float>(StringComparer.Ordinal);
        if (existingMercs is not null)
        {
            foreach (var m in existingMercs)
                timers[m.Id] = m.AttackTimer;
        }

        var ids = new List<string>(4);
        if (vanguardTier >= 1) ids.Add("merc_crossbow");
        if (vanguardTier >= 2) ids.Add("merc_paladin");
        if (vanguardTier >= 3)
        {
            ids.Add("merc_nun");
            ids.Add("merc_whip");
        }

        if (!string.IsNullOrWhiteSpace(bonusDailyMercId) && !ids.Contains(bonusDailyMercId))
            ids.Add(bonusDailyMercId);

        var copies = vanguardTier >= 5 ? 4 : (vanguardTier >= 4 ? 2 : 1);
        var star = ArsenalCatalog.StarForCopies(copies);
        var result = new List<OwnedMercenaryState>(ids.Count);
        for (var i = 0; i < ids.Count; i++)
        {
            var id = ids[i];
            result.Add(new OwnedMercenaryState
            {
                Id = id,
                Copies = copies,
                Star = star,
                WingSlot = 0,
                AttackTimer = timers.TryGetValue(id, out var t) ? t : 0f
            });
        }

        return result;
    }

    private static AugmentDefinition ToAugmentView(TalentNodeDefinition n)
    {
        var theme = _themeMap[n.ThemeId];
        var badge = $"{theme.NameEn.ToUpperInvariant()} {n.TierBadgeEn}";
        return new AugmentDefinition(
            Id: n.Id,
            Name: n.NameEn,
            Description: n.DescEn,
            Rarity: n.Rarity,
            PrerequisiteId: n.PrerequisiteId,
            ChainBadge: badge,
            MaxStacks: 1,
            IsTimedTrigger: n.IsTimedTrigger,
            TriggerCooldown: n.TriggerCooldown);
    }
}
