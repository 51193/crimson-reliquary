using Origo.Core.Abstractions.Entity;
using Origo.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using CrimsonReliquary.Logic;
using Xunit;

namespace CrimsonReliquary.Logic.Tests;

[Collection("Match3Host")]
public sealed class GameplayExpansionTests
{
    [Fact]
    public void FindHintSwap_PrioritizesBossRitualRowAndSkipsLockedTiles()
    {
        var grid = new TileCell?[5, 5];
        for (var x = 0; x < 5; x++)
            for (var y = 0; y < 5; y++)
                grid[x, y] = new TileCell($"t_{x}_{y}", (x + y * 2) % 5, SpecialKind.None);

        grid[0, 0] = new TileCell("t_0_0", 0, SpecialKind.None);
        grid[1, 0] = new TileCell("t_1_0", 4, SpecialKind.None);
        grid[2, 0] = new TileCell("t_2_0", 0, SpecialKind.None);
        grid[3, 0] = new TileCell("t_3_0", 0, SpecialKind.None);

        grid[0, 3] = new TileCell("t_0_3", 1, SpecialKind.None);
        grid[1, 3] = new TileCell("t_1_3", 3, SpecialKind.None);
        grid[2, 3] = new TileCell("t_2_3", 1, SpecialKind.None);
        grid[3, 3] = new TileCell("t_3_3", 1, SpecialKind.None);

        var hint = GravityAndShuffle.FindHintSwap(grid, priorityRow: 3);
        Assert.NotNull(hint);
        Assert.True(hint.Value.A.Y == 3 || hint.Value.B.Y == 3);

        var lockedHint = GravityAndShuffle.FindHintSwap(grid, priorityRow: 3, isLocked: pos => pos.Y == 3);
        Assert.NotNull(lockedHint);
        Assert.Equal(0, lockedHint.Value.A.Y);
    }

    [Fact]
    public void BossRitualInterrupt_StunsBossDealsBurstAndHaltsAdvance()
    {
        var enemies = new List<BattleEnemyState>
        {
            BattleRules.CreateBoss(id: 99, stage: 3, ascension: 0)
        };
        var initialHp = enemies[0].Hp;
        var initialDist = enemies[0].Distance;
        var dmgLog = new List<BattleDamageEvent>();

        _ = BattleRules.ApplyBossRitualInterrupt(enemies, stunSeconds: 3.2f, hpFraction: 0.10f, damageLog: dmgLog);

        Assert.Single(enemies);
        Assert.True(enemies[0].StunTimer >= 3.1f);
        Assert.True(enemies[0].Hp < initialHp);
        Assert.Single(dmgLog);
        Assert.True(dmgLog[0].IsInterrupt);

        // Stunned boss does not advance toward Sanctum
        _ = BattleRules.AdvanceEnemies(enemies, deltaSeconds: 0.5f, speedMultiplier: 1.0f);
        Assert.Equal(initialDist, enemies[0].Distance, precision: 3);
    }

    [Fact]
    public void StarterClasses_ApplyDistinctWeaponsAndBoonsOnNewRun()
    {
        using var host = Match3SessionIntegrationTests.CreateMatch3Host(includeBattle: true);
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemStarterClassKey, "reaper");
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemDailyModeKey, false);

        var session = host.Runtime.SessionManager.ForegroundSession!;
        var battle = session.FindByName(Match3Keys.BattleEntityName)!;
        battle.InvokeStrategy(Match3Keys.BattleResetActive);
        host.DriveFrame(0.016);

        Assert.Equal("reaper", battle.GetData<string>(Match3Keys.BattleClassId));
        var weapons = battle.GetData(Match3Keys.BattleWeaponsKey).Items;
        Assert.Contains(weapons, static w => w.Id == "blood_scythe");
        Assert.Equal(Match3Balance.GetProfile(0).StartingSanctumHp + 1, battle.GetData<int>(Match3Keys.BattleSanctumMaxHp));

        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemStarterClassKey, "alchemist");
        battle.InvokeStrategy(Match3Keys.BattleResetActive);
        host.DriveFrame(0.016);

        Assert.Equal("alchemist", battle.GetData<string>(Match3Keys.BattleClassId));
        Assert.Contains(battle.GetData(Match3Keys.BattleWeaponsKey).Items, static w => w.Id == "holy_water");
        var specials = session.GetEntities().Count(e =>
            !e.IsPendingKill &&
            e.TryGetData<string>(Match3Keys.TileKind, out var k) && k == "tile" &&
            e.TryGetData<int>(Match3Keys.TileSpecial, out var sp) && sp != (int)SpecialKind.None);
        Assert.True(specials >= 1);
    }

    [Fact]
    public void DailyRunCatalog_IsDeterministicAndAppliesModifierOnStart()
    {
        var d1 = DailyRunCatalog.Resolve("2026-12-31");
        var d2 = DailyRunCatalog.Resolve("2026-12-31");
        Assert.Equal(d1, d2);
        Assert.StartsWith("daily-2026-12-31", d1.Seed, StringComparison.Ordinal);

        using var host = Match3SessionIntegrationTests.CreateMatch3Host(includeBattle: true);
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemDailyModeKey, true);
        var battle = host.Runtime.SessionManager.ForegroundSession!.FindByName(Match3Keys.BattleEntityName)!;
        battle.InvokeStrategy(Match3Keys.BattleResetActive);
        host.DriveFrame(0.016);

        Assert.False(string.IsNullOrEmpty(battle.GetData<string>(Match3Keys.BattleDailyDate)));
        Assert.False(string.IsNullOrEmpty(battle.GetData<string>(Match3Keys.BattleDailyModifierId)));
    }

    [Fact]
    public void FeatsCatalog_RoundTripsUnlockedIdsCleanly()
    {
        var raw = FeatsCatalog.SerializeSet(["ritual_breaker", "first_blood", "ritual_breaker"]);
        var set = FeatsCatalog.DeserializeSet(raw);
        Assert.Equal(2, set.Count);
        Assert.Contains("ritual_breaker", set);
        Assert.Contains("first_blood", set);
    }
}
