using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace CrimsonReliquary.Logic;

/// <summary>Persistent player milestone / feat unlocked across runs via SystemBlackboard.</summary>
public sealed record FeatDefinition(
    string Id,
    string NameEn,
    string NameZh,
    string DescEn,
    string DescZh,
    string Glyph);

/// <summary>Catalog and serialization helpers for persistent Crimson Reliquary feats.</summary>
public static class FeatsCatalog
{
    public static readonly IReadOnlyList<FeatDefinition> All =
    [
        new("first_blood", "First Cleansing", "初战告捷", "Clear Stage 1", "通过第 1 关", "I"),
        new("combo_5", "Crimson Chain", "猩红连珠", "Trigger a x5 Cascade Combo", "单步达成 x5 连消", "V"),
        new("combo_8", "Cataclysmic Cascade", "天崩连爆", "Trigger a x8 Cascade Combo", "单步达成 x8 连消", "VIII"),
        new("super_weapon", "Relic Forger", "超武锻造", "Evolve your first Super Weapon", "首次合成一把超武", "★"),
        new("triple_evolve", "Arsenal Sovereign", "圣器宗师", "Hold 3 Evolved Super Weapons in one run", "单局同时持有 3 把超武", "★★★"),
        new("ritual_breaker", "Ritual Breaker", "破咒者", "Interrupt a Boss Blood Ritual on the board", "在棋盘上打断一次首领血祭咏唱", "✦"),
        new("flawless_boss", "Untouched Bastion", "金身破敌", "Defeat a Chapter Boss without taking Sanctum damage", "无伤击杀一位章节首领", "◈"),
        new("dawn_victory", "Bringer of Dawn", "黎明破晓", "Conquer Stage 9 and defeat Lord Dracula", "通关第 9 关击败德古拉伯爵", "☀"),
        new("ascension_5", "Blood-Moon Adept", "血月精锐", "Win a run on Ascension A5 or higher", "通关血月进阶 A5 及以上", "A5"),
        new("ascension_15", "Eclipse Sovereign", "血蚀主宰", "Conquer the A15 Final Blood Eclipse", "征服最高难度 A15 血蚀终局", "A15"),
        new("daily_victor", "Daily Oathkeeper", "每日守誓者", "Complete a Daily Blood-Moon Challenge", "通关一次每日血月挑战", "D"),
        new("all_classes", "Master of the Order", "全职猎魔宗师", "Win with all 3 Starter Hunter Classes", "使用全部 3 个初始职业通关", "Ω")
    ];

    public static FeatDefinition? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        foreach (var def in All)
        {
            if (string.Equals(def.Id, id, StringComparison.OrdinalIgnoreCase))
                return def;
        }

        return null;
    }

    public static HashSet<string> DeserializeSet(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return list is null
                ? new HashSet<string>(StringComparer.Ordinal)
                : new HashSet<string>(list.Where(static s => !string.IsNullOrWhiteSpace(s)), StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
    }

    public static string SerializeSet(IEnumerable<string> ids)
    {
        var ordered = ids.Where(static s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static s => s, StringComparer.Ordinal)
            .ToList();
        return JsonSerializer.Serialize(ordered);
    }
}
