using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CrimsonReliquary.Logic;
using CrimsonReliquary.Logic.Strategies;
using Origo.Core.Abstractions.Entity;
using Xunit;

namespace CrimsonReliquary.Logic.Tests;

[Collection("Match3Host")]
public sealed class UnifiedTalentAndXpTests
{
    [Fact]
    public void TalentCatalog_HasExact14ThemesAnd148ValidConciseNodes()
    {
        Assert.Equal(14, TalentCatalog.AllThemes.Count);
        Assert.Equal(8, TalentCatalog.AllThemes.Count(static t => t.Category == ThemeCategory.Core));
        Assert.Equal(6, TalentCatalog.AllThemes.Count(static t => t.Category == ThemeCategory.Support));
        Assert.Equal(148, TalentCatalog.AllNodes.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var theme in TalentCatalog.AllThemes)
        {
            var nodes = TalentCatalog.GetNodesInTheme(theme.Id);
            var expected = theme.Category == ThemeCategory.Core ? 14 : 6;
            Assert.Equal(expected, nodes.Count);
        }

        foreach (var node in TalentCatalog.AllNodes)
        {
            Assert.True(ids.Add(node.Id), $"Duplicate talent ID '{node.Id}'.");
            Assert.NotNull(TalentCatalog.FindTheme(node.ThemeId));
            Assert.False(string.IsNullOrWhiteSpace(node.NameEn));
            Assert.False(string.IsNullOrWhiteSpace(node.NameZh));
            Assert.True(node.DescEn.Length <= 52, $"Node '{node.Id}' EN desc too long ({node.DescEn.Length} chars) for 3D shop plaque: {node.DescEn}");
            Assert.True(node.DescZh.Length <= 28, $"Node '{node.Id}' ZH desc too long ({node.DescZh.Length} chars) for 3D shop plaque: {node.DescZh}");

            if (node.PrerequisiteId is not null)
            {
                var prereq = TalentCatalog.FindNode(node.PrerequisiteId);
                Assert.NotNull(prereq);
                Assert.Equal(node.ThemeId, prereq!.ThemeId);
                Assert.Equal(node.LineId, prereq.LineId);
                Assert.Equal(node.Tier - 1, prereq.Tier);
            }
        }
    }

    [Fact]
    public void ThemeBanTable_Bans3Core2SupportProtectsStarterClassAndFiltersPools()
    {
        foreach (var cls in StarterClassCatalog.All)
        {
            var rng = new Random(1234 + cls.Id.Length);
            var bans = TalentCatalog.GenerateThemeBans(cls.HomeThemeId, max => rng.Next(max), rerollsRemaining: 1, prepOpen: true);

            Assert.Equal(9, bans.ActiveThemes.Length);
            Assert.Equal(5, bans.BannedThemes.Length);
            Assert.True(bans.IsThemeActive(cls.HomeThemeId), $"Starter class '{cls.Id}' home theme '{cls.HomeThemeId}' must NEVER be banned!");
            Assert.False(bans.IsThemeBanned(cls.HomeThemeId));

            var bannedCore = bans.BannedThemes.Count(id => TalentCatalog.FindTheme(id)!.Category == ThemeCategory.Core);
            var bannedSupport = bans.BannedThemes.Count(id => TalentCatalog.FindTheme(id)!.Category == ThemeCategory.Support);
            Assert.Equal(3, bannedCore);
            Assert.Equal(2, bannedSupport);

            var activeNodeCount = TalentCatalog.AllNodes.Count(n => bans.IsThemeActive(n.ThemeId));
            Assert.Equal(94, activeNodeCount);

            // Drafts & Named Talent Page Shop must NEVER offer nodes from banned themes!
            for (var trial = 0; trial < 40; trial++)
            {
                var draft = TalentCatalog.GenerateDraftChoices([cls.StarterTalentId], [], trial, max => rng.Next(max), choiceCount: 4, bans: bans);
                foreach (var id in draft)
                {
                    var node = TalentCatalog.FindNode(id)!;
                    Assert.True(bans.IsThemeActive(node.ThemeId), $"Banned theme '{node.ThemeId}' leaked into draft via '{id}'.");
                }

                var shop = TalentCatalog.RollShopTalentOffers([], [cls.StarterTalentId], [], bans, 5, 5, 1f, max => rng.Next(max));
                var talentPages = shop.Where(static o => o.Kind == ShopOfferKind.TalentPage).ToList();
                Assert.InRange(talentPages.Count, 6, 9);
                Assert.DoesNotContain(shop, static o => o.Kind == ShopOfferKind.SanctumHeal);
                foreach (var offer in talentPages)
                {
                    var node = TalentCatalog.FindNode(offer.ItemId)!;
                    Assert.True(bans.IsThemeActive(node.ThemeId), $"Banned theme '{node.ThemeId}' leaked into shop via '{offer.ItemId}'.");
                }

                // When Sanctum is injured (3/5), 1-2 heal-only potions must spawn mixed into the shelf!
                var injuredShop = TalentCatalog.RollShopTalentOffers([], [cls.StarterTalentId], [], bans, 3, 5, 1f, max => rng.Next(max));
                var healCount = injuredShop.Count(static o => o.Kind == ShopOfferKind.SanctumHeal);
                Assert.InRange(healCount, 1, 2);
            }
        }
    }

    [Fact]
    public void BuildProjection_UnifiesWeaponsEvolutionsAndCathedralMercenaries()
    {
        var lv1 = TalentCatalog.EvaluateBuild(["t_cb_1"]);
        var cb1 = Assert.Single(lv1.Weapons);
        Assert.Equal("silver_crossbow", cb1.Id);
        Assert.Equal(1, cb1.Level);
        Assert.False(cb1.Evolved);
        Assert.Empty(lv1.Mercenaries);

        // Maxing Silver Crossbow Lv.1..5 auto-evolves it without needing a separate accessory slot!
        var lv5 = TalentCatalog.EvaluateBuild(["t_cb_1", "t_cb_2", "t_cb_3", "t_cb_4", "t_cb_5"]);
        var cb5 = Assert.Single(lv5.Weapons);
        Assert.Equal(5, cb5.Level);
        Assert.True(cb5.Evolved);

        // Cathedral Vanguard line Lv.1..5 progressively deploys 1 -> 2 -> 4 mercenaries and promotes them to 2★ -> 3★!
        Assert.Single(TalentCatalog.EvaluateBuild(["t_vg_1"]).Mercenaries);
        Assert.Equal(2, TalentCatalog.EvaluateBuild(["t_vg_1", "t_vg_2"]).Mercenaries.Count);
        var fullSquad = TalentCatalog.EvaluateBuild(["t_vg_1", "t_vg_2", "t_vg_3"]).Mercenaries;
        Assert.Equal(4, fullSquad.Count);
        Assert.All(fullSquad, static m => Assert.Equal(1, m.Star));

        var veteranSquad = TalentCatalog.EvaluateBuild(["t_vg_1", "t_vg_2", "t_vg_3", "t_vg_4"]).Mercenaries;
        Assert.All(veteranSquad, static m => Assert.Equal(2, m.Star));

        var crusadeSquad = TalentCatalog.EvaluateBuild(["t_vg_1", "t_vg_2", "t_vg_3", "t_vg_4", "t_vg_5"]).Mercenaries;
        Assert.All(crusadeSquad, static m => Assert.Equal(3, m.Star));

        // New Core Themes: Plague Censer & Cathedral Requiem Bell evolve cleanly at Lv.5
        var plague = TalentCatalog.EvaluateBuild(["t_pc_1", "t_pc_2", "t_pc_3", "t_pc_4", "t_pc_5", "t_tr_1", "t_tr_5"]);
        var censer = Assert.Single(plague.Weapons);
        Assert.Equal("plague_censer", censer.Id);
        Assert.Equal(5, censer.Level);
        Assert.True(censer.Evolved);
        Assert.True(plague.Stats.SlowedBonusDamage > 0.50f);

        var choir = TalentCatalog.EvaluateBuild(["t_rb_1", "t_rb_2", "t_rb_3", "t_rb_4", "t_rb_5", "t_se_5"]);
        var bell = Assert.Single(choir.Weapons);
        Assert.Equal("requiem_bell", bell.Id);
        Assert.Equal(5, bell.Level);
        Assert.True(bell.Evolved);
        Assert.True(choir.Stats.PhantomVolleyEvery3);

        // New Support Themes: Blood Alchemy & Astral Cartography projections
        var support = TalentCatalog.EvaluateBuild(["t_ba_1", "t_ba_2", "t_ba_3", "p_ba_martyr", "t_ac_1", "t_ac_2", "t_ac_3"]);
        Assert.Equal(3, support.Stats.BonusSanctumMaxHp);
        Assert.True(support.Stats.LowHpDamageBonus > 0.25f);
        Assert.True(support.Stats.InjuredWeaponDamageBonus > 0.25f);
        Assert.Equal(24, support.Stats.LevelUpGoldBonus);
    }

    [Fact]
    public void PhysicalDrops_SpawnMagnetAbsorbTriggerLevelUpDraftAndSaveLoadRoundTrip()
    {
        var fs = new SafeInMemoryFileSystem();
        ThemeBanState savedBans;
        int savedLevel;
        int savedXp;
        string boughtId;

        using (var host = Match3SessionIntegrationTests.CreateMatch3Host(includeBattle: true, fs: fs))
        {
            var session = host.Runtime.SessionManager.ForegroundSession!;
            var board = session.FindByName(Match3Keys.BoardEntityName)!;
            var battle = session.FindByName(Match3Keys.BattleEntityName)!;

            // 1st Run on fresh save skips Pre-Run Ban screen with curated fixed themes & opens Level 1 draft directly
            battle.InvokeStrategy(Match3Keys.BattleOpenPrepActive);
            var firstRunBans = battle.GetData(Match3Keys.BattleThemeBansKey);
            Assert.False(firstRunBans.PrepOpen);
            Assert.Equal(9, firstRunBans.ActiveThemes.Length);
            Assert.Equal(5, firstRunBans.BannedThemes.Length);
            Assert.True(firstRunBans.IsThemeActive("silver_order"));
            Assert.Equal(3, battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items.Length);

            // 2nd Run opens Pre-Run Prep & Ban Table Reroll flow normally
            battle.InvokeStrategy(Match3Keys.BattleOpenPrepActive);
            var initialBans = battle.GetData(Match3Keys.BattleThemeBansKey);
            Assert.True(initialBans.PrepOpen);
            Assert.Equal(1, initialBans.RerollsRemaining);
            Assert.True(BoardStateHelper.IsDraftPending(battle));

            var rerollRes = battle.InvokeStrategy(Match3Keys.BattlePrepRerollBansActive);
            Assert.Equal("ok", rerollRes?.ToString());
            var rerolledBans = battle.GetData(Match3Keys.BattleThemeBansKey);
            Assert.Equal(0, rerolledBans.RerollsRemaining);
            Assert.True(rerolledBans.IsThemeActive("silver_order"));

            // Second reroll must fail
            var reroll2 = battle.InvokeStrategy(Match3Keys.BattlePrepRerollBansActive);
            Assert.Contains("no_ban_rerolls_left", reroll2?.ToString() ?? string.Empty);

            // Confirm Prep -> closes Prep & opens Level 1 starting draft
            battle.InvokeStrategy(Match3Keys.BattlePrepConfirmActive);
            Assert.False(battle.GetData(Match3Keys.BattleThemeBansKey).PrepOpen);
            var openingChoices = battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items;
            Assert.Equal(3, openingChoices.Length);
            battle.InvokeStrategy(Match3Keys.AugmentPickActive, JsonSerializer.Serialize(new AugmentPickRequest(openingChoices[0])));
            Assert.Empty(battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items);

            // Kill 4 Elites -> spawns XP crystals (4x20 = 80 XP >= 72 XP Lv.1->2!) + Gold coins!
            var elite1 = new BattleEnemyState { Id = 501, Kind = BattleEnemyKind.Golem, Hp = 10, MaxHp = 10, PosX = 2.5f, PosY = 0f, Speed = 0f, IsElite = true };
            var elite2 = new BattleEnemyState { Id = 502, Kind = BattleEnemyKind.Banshee, Hp = 10, MaxHp = 10, PosX = -2.5f, PosY = 0f, Speed = 0f, IsElite = true };
            var elite3 = new BattleEnemyState { Id = 504, Kind = BattleEnemyKind.Golem, Hp = 10, MaxHp = 10, PosX = 0f, PosY = 2.5f, Speed = 0f, IsElite = true };
            var elite4 = new BattleEnemyState { Id = 505, Kind = BattleEnemyKind.Banshee, Hp = 10, MaxHp = 10, PosX = 0f, PosY = -2.5f, Speed = 0f, IsElite = true };
            var anchor = new BattleEnemyState { Id = 503, Kind = BattleEnemyKind.Golem, Hp = 99999, MaxHp = 99999, PosX = 5.8f, PosY = 0f, Speed = 0f, IsElite = true };
            elite1.SyncDistance();
            elite2.SyncDistance();
            elite3.SyncDistance();
            elite4.SyncDistance();
            anchor.SyncDistance();
            battle.SetData(Match3Keys.BattleEnemiesJson, BattleRules.SerializeEnemies([elite1, elite2, elite3, elite4, anchor]));
            var goldBefore = battle.GetData<int>(Match3Keys.BattleGold);

            // Dispatch a board score increment to slay all 4 weak Elites
            board.SetData(Match3Keys.BoardCombo, 1);
            board.SetData(Match3Keys.BoardLastClearCount, 4);
            board.SetData(Match3Keys.BoardLastClearedColors, "0,4,0,0,0");
            board.SetData(Match3Keys.BoardScore, board.GetData<int>(Match3Keys.BoardScore) + 450);
            host.DriveFrame(0.05);

            // Drops should exist on the plaza right after kill (during scatter burst)
            var dropsAfterKill = BattleRules.DeserializeDrops(battle.GetData<string>(Match3Keys.BattleDropsJson));
            Assert.True(dropsAfterKill.Count >= 4, $"Expected >= 4 XP+Gold drops from 2 Elites, got {dropsAfterKill.Count}.");

            // Drive simulation frames so drops scatter and magnetically fly into Sanctum (0,0) -> triggers Level 2 Draft!
            for (var f = 0; f < 30; f++)
                host.DriveFrame(0.08);

            Assert.True(battle.GetData<int>(Match3Keys.BattleLevel) >= 2, "Magnetized XP crystals must trigger Level 2!");
            Assert.True(battle.GetData<int>(Match3Keys.BattleGold) > goldBefore, "Magnetized Gold coins must increment BattleGold!");
            Assert.True(battle.GetData<int>(Match3Keys.BattleXpPickupSeq) > 0);
            Assert.True(battle.GetData<int>(Match3Keys.BattleGoldPickupSeq) > 0);
            Assert.True(battle.GetData<int>(Match3Keys.BattleLevelUpSeq) > 0);
            Assert.NotEmpty(battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items);

            // Verify Named Talent Page Shop purchase grants the exact talent immediately
            var pending = battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items;
            battle.InvokeStrategy(Match3Keys.AugmentPickActive, JsonSerializer.Serialize(new AugmentPickRequest(pending[0])));
            battle.SetData(Match3Keys.BattleGold, 500);
            battle.SetData(Match3Keys.BattleShopOpen, true);
            battle.SetData(Match3Keys.BattleShopFreeRerolls, 1);
            battle.InvokeStrategy(Match3Keys.ShopRerollActive);

            var offers = battle.GetData(Match3Keys.BattleShopOffersKey).Items;
            var pageIdx = -1;
            for (var i = 0; i < offers.Length; i++)
            {
                if (offers[i].Kind == ShopOfferKind.TalentPage)
                {
                    pageIdx = i;
                    break;
                }
            }
            Assert.True(pageIdx >= 0, "Black Market Shop must stock Named Talent Pages.");
            boughtId = offers[pageIdx].ItemId;
            var buyRes = battle.InvokeStrategy(Match3Keys.ShopBuyActive, JsonSerializer.Serialize(new ShopBuyRequest(pageIdx)));
            Assert.Equal("\"ok\"", buyRes?.ToString());
            Assert.Contains(boughtId, battle.GetData(Match3Keys.AugmentsOwnedKey).Items);

            // Verify cold-reload Save/Load round-trip of ThemeBanState, XP, Level, and Named Talent Page offers!
            savedBans = battle.GetData(Match3Keys.BattleThemeBansKey);
            savedLevel = battle.GetData<int>(Match3Keys.BattleLevel);
            savedXp = battle.GetData<int>(Match3Keys.BattleXp);
            host.Context.Persistence.Save.RequestSaveGame("talent_xp_slot");
            host.DriveFrame(0.016);
        }

        using (var reloaded = Match3SessionIntegrationTests.CreateMatch3Host(includeBattle: true, fs: fs))
        {
            reloaded.Context.Persistence.Save.RequestLoadGame("talent_xp_slot");
            reloaded.DriveFrame(0.016);

            var reloadedBattle = reloaded.Runtime.SessionManager.ForegroundSession!.FindByName(Match3Keys.BattleEntityName)!;
            Assert.Equal(savedBans, reloadedBattle.GetData(Match3Keys.BattleThemeBansKey));
            Assert.Equal(savedLevel, reloadedBattle.GetData<int>(Match3Keys.BattleLevel));
            Assert.Equal(savedXp, reloadedBattle.GetData<int>(Match3Keys.BattleXp));
            Assert.Contains(boughtId, reloadedBattle.GetData(Match3Keys.AugmentsOwnedKey).Items);
        }
    }

    [Fact]
    public void TalentCardBadges_AlwaysShowOneBasedLevelFraction_WithoutThemeSuffix()
    {
        foreach (var node in TalentCatalog.AllNodes)
        {
            Assert.True(node.DisplayTier >= 1 && node.DisplayTier <= node.DisplayMaxTier,
                $"Node '{node.Id}' has invalid display tier ({node.DisplayTier}/{node.DisplayMaxTier}).");
            Assert.Equal($"({node.DisplayTier}/{node.DisplayMaxTier})", node.TierBadgeZh);
            Assert.Equal($"({node.DisplayTier}/{node.DisplayMaxTier})", node.TierBadgeEn);
            Assert.DoesNotContain("主题", node.TierBadgeZh, StringComparison.Ordinal);
            Assert.DoesNotContain("Theme", node.TierBadgeEn, StringComparison.OrdinalIgnoreCase);

            var aug = AugmentCatalog.Find(node.Id);
            Assert.NotNull(aug);
            Assert.NotNull(aug!.ChainBadge);
            Assert.EndsWith($" ({node.DisplayTier}/{node.DisplayMaxTier})", aug.ChainBadge, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RollShopTalentOffers_PacksItemsContiguouslyLeftToRightTopToBottom()
    {
        var rng = new Random(90210);
        var bans = TalentCatalog.GenerateThemeBans("silver_order", n => rng.Next(n), rerollsRemaining: 1, prepOpen: false);
        var offers = TalentCatalog.RollShopTalentOffers(
            previousOffers: [],
            ownedIds: ["t_cb_1"],
            activeSkills: [],
            bans: bans,
            sanctumHp: 3,
            maxSanctumHp: 5,
            priceMultiplier: 1.0f,
            nextInt: n => rng.Next(n));

        Assert.True(offers.Length >= 6);
        for (var i = 0; i < offers.Length; i++)
        {
            Assert.Equal(i, offers[i].SlotIndex);
        }
    }

    [Fact]
    public void ProgressiveAscensionUnlock_AndFirstVictoryOrreryIntro_WorkAsExpected()
    {
        Assert.Equal(0, Match3Balance.MaxUnlockedAscension(-1));
        Assert.Equal(1, Match3Balance.MaxUnlockedAscension(0));
        Assert.Equal(2, Match3Balance.MaxUnlockedAscension(1));
        Assert.Equal(5, Match3Balance.MaxUnlockedAscension(4));
        Assert.Equal(5, Match3Balance.MaxUnlockedAscension(5));

        using var host = BalanceRegressionTests.CreateBattleHost("progressive-unlock-orrery");
        var session = host.Runtime.SessionManager.ForegroundSession!;
        var battle = session.FindByName(Match3Keys.BattleEntityName)!;
        battle.InvokeStrategy(Match3Keys.BattleResetActive);
        battle.SetData(Match3Keys.AugmentsPendingChoicesKey, StringIdList.Empty);

        // Verify cumulative gold & XP tracking on BattleTotalGoldEarned / BattleTotalXpEarned via real magnetic drop pickup
        var initialGold = battle.GetData<int>(Match3Keys.BattleTotalGoldEarned);
        var drops = new List<BattleDropItem>
        {
            new() { Id = 1, Kind = BattleDropKind.Gold, Value = 15, PosX = 0.05f, PosY = 0f, Age = 0.6f, Magnetized = true },
            new() { Id = 2, Kind = BattleDropKind.XpElite, Value = 90, PosX = -0.05f, PosY = 0f, Age = 0.6f, Magnetized = true }
        };
        battle.SetData(Match3Keys.BattleDropsJson, BattleRules.SerializeDrops(drops));
        for (var i = 0; i < 6; i++)
            host.DriveFrame(0.1);
        Assert.Equal(initialGold + 15, battle.GetData<int>(Match3Keys.BattleTotalGoldEarned));
        Assert.Equal(90, battle.GetData<int>(Match3Keys.BattleTotalXpEarned));

        // Simulate clearing Stage 9 (Boss defeated & quota met) on a brand-new save -> sets SystemOrreryIntroPendingKey!
        battle.SetData(Match3Keys.BattleStage, Match3Keys.BattleCampaignMaxStage);
        battle.SetData(Match3Keys.BattleStageBossSpawned, true);
        battle.SetData(Match3Keys.BattleStageQuota, 10);
        battle.SetData(Match3Keys.BattleStageSpawned, 10);
        battle.SetData(Match3Keys.BattleStageKills, 10);
        battle.SetData(Match3Keys.BattleEnemiesJson, "[]");
        battle.SetData(Match3Keys.BattleDropsJson, "[]");
        battle.SetData(Match3Keys.AugmentsPendingChoicesKey, StringIdList.Empty);
        battle.SetData(Match3Keys.BattlePendingLevelUps, 0);
        host.DriveFrame(0.1);

        Assert.True(battle.GetData<bool>(Match3Keys.BattleVictory));
        Assert.True(host.Context.State.SystemBlackboard.TryGet<int>(Match3Keys.SystemHighestClearedAscensionKey, out var clearedAsc));
        Assert.Equal(0, clearedAsc);
        Assert.True(host.Context.State.SystemBlackboard.TryGet<bool>(Match3Keys.SystemOrreryIntroPendingKey, out var pendingIntro) && pendingIntro);

        // Clearing the flag and winning a second run must NOT re-trigger the first-time black-hole intro!
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemOrreryIntroPendingKey, false);
        battle.InvokeStrategy(Match3Keys.BattleResetActive);
        battle.SetData(Match3Keys.AugmentsPendingChoicesKey, StringIdList.Empty);
        battle.SetData(Match3Keys.BattleStage, Match3Keys.BattleCampaignMaxStage);
        battle.SetData(Match3Keys.BattleStageBossSpawned, true);
        battle.SetData(Match3Keys.BattleStageQuota, 10);
        battle.SetData(Match3Keys.BattleStageSpawned, 10);
        battle.SetData(Match3Keys.BattleStageKills, 10);
        battle.SetData(Match3Keys.BattleEnemiesJson, "[]");
        battle.SetData(Match3Keys.BattleDropsJson, "[]");
        host.DriveFrame(0.1);

        Assert.True(battle.GetData<bool>(Match3Keys.BattleVictory));
        Assert.True(host.Context.State.SystemBlackboard.TryGet<bool>(Match3Keys.SystemOrreryIntroPendingKey, out var pendingIntroAfter) && !pendingIntroAfter);
    }
}
