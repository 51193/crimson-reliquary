using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using CrimsonReliquary.Logic;
using CrimsonReliquary.Logic.Strategies;
using Origo.Core.Abstractions.Entity;
using Xunit;

namespace CrimsonReliquary.Logic.Tests;

/// <summary>
///     Headless human-like autoplay telemetry simulator running real full 9-stage campaigns
///     directly on Origo's headless <see cref="Origo.Core.OrigoHost" /> runtime. Models realistic
///     randomized human thinking pauses, imperfect swap selection, Boss Ritual counterplay,
///     XP/Gold magnetic pickup, level-up draft slot rerolls, and Named Talent Page shopping
///     across multiple personas, starter classes, and Blood-Moon Ascensions (A0..A15).
/// </summary>
[Collection("Match3Host")]
public sealed class HumanAutoplaySimulatorTests
{
    private readonly ITestOutputHelper _output;

    public HumanAutoplaySimulatorTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public enum HumanPersona
    {
        NaiveRandom = 0,
        Casual = 1,
        Tactical = 2,
        Hardcore = 3
    }

    public sealed record SimulatedRunMetrics(
        HumanPersona Persona,
        string ClassId,
        int Ascension,
        bool Victory,
        int FinalStage,
        double SimSeconds,
        int TotalMoves,
        int FinalLevel,
        int TalentsOwned,
        int MaxedLines,
        int EvolvedWeapons,
        int TotalGoldEarned,
        int ShopTalentPagesBought,
        int BreachesTaken,
        int RemainingSanctumHp,
        double MeanCascadeDepth,
        int MaxCascadeDepth,
        double? DraculaTtkSeconds);

    [Fact]
    public void HeadlessHumanAutoplay_FullMatrixTelemetryAndBalanceInvariants()
    {
        string[] classes = ["hunter", "reaper", "alchemist"];

        // Run a representative multi-seed matrix of human-like full 9-stage runs across A0..A5!
        var naiveA0 = RunBatch(HumanPersona.NaiveRandom, ascension: 0, classes, seedsPerClass: 10);
        var naiveA5 = RunBatch(HumanPersona.NaiveRandom, ascension: 5, classes, seedsPerClass: 10);
        var tacticalA0 = RunBatch(HumanPersona.Tactical, ascension: 0, classes, seedsPerClass: 4);
        var tacticalA3 = RunBatch(HumanPersona.Tactical, ascension: 3, classes, seedsPerClass: 3);
        var hardcoreA5 = RunBatch(HumanPersona.Hardcore, ascension: 5, classes, seedsPerClass: 4);

        LogCohort("NaiveRnd A0 ", naiveA0);
        LogCohort("NaiveRnd A5 ", naiveA5);
        LogCohort("Tactical A0 ", tacticalA0);
        LogCohort("Tactical A3 ", tacticalA3);
        LogCohort("Hardcore A5 ", hardcoreA5);

        var naiveA0WinRate = naiveA0.Count(static r => r.Victory) / (double)naiveA0.Count;
        var naiveA5WinRate = naiveA5.Count(static r => r.Victory) / (double)naiveA5.Count;
        var tacticalA0WinRate = tacticalA0.Count(static r => r.Victory) / (double)tacticalA0.Count;
        var hcA5WinRate = hardcoreA5.Count(static r => r.Victory) / (double)hardcoreA5.Count;

        // 1. Target Win-Rate Corridor for Random Match-3 + Naive Talent Selection:
        //    - A0: ~60-70% win rate (generous accessible Match-3 corridor: 50%..80%)
        //    - A5: ~10% win rate (demands real strategy, ~0%..23% for naive random play)
        Assert.InRange(naiveA0WinRate, 0.50, 0.80);
        Assert.InRange(naiveA5WinRate, 0.00, 0.25);
        Assert.True(tacticalA0WinRate >= 0.80, $"Tactical A0 win rate too low: {tacticalA0WinRate:P0} (expected >= 80%).");

        // 2. Talent Acquisition & Build Fulfillment (for winning Tactical A0 runs):
        var tacticalA0Wins = tacticalA0.Where(static r => r.Victory).ToList();
        Assert.NotEmpty(tacticalA0Wins);
        var avgTalents = tacticalA0Wins.Average(static r => r.TalentsOwned);
        var avgLevel = tacticalA0Wins.Average(static r => r.FinalLevel);
        var avgMaxedLines = tacticalA0Wins.Average(static r => r.MaxedLines);
        Assert.InRange(avgTalents, 16.0, 52.0);
        Assert.True(avgLevel >= 9.0, $"Avg clear level too low: {avgLevel:F1} (expected >= 9).");
        Assert.True(avgMaxedLines >= 1.0, $"Avg maxed lines too low: {avgMaxedLines:F2} (expected >= 1.0).");

        // 3. Anti-Auto-Cascade Safety:
        var allRuns = naiveA0.Concat(naiveA5).Concat(tacticalA0).Concat(tacticalA3).Concat(hardcoreA5).ToList();
        var overallMeanDepth = allRuns.Average(static r => r.MeanCascadeDepth);
        var overallMaxDepth = allRuns.Max(static r => r.MaxCascadeDepth);
        Assert.True(overallMeanDepth <= 2.8, $"Mean cascade depth {overallMeanDepth:F2} indicates runaway auto-play board!");
        Assert.True(overallMaxDepth <= 24, $"Max cascade depth {overallMaxDepth} exceeded runaway ceiling 24!");

        // 4. High Ascension Challenge & Achievability (Hardcore A5 should be conquerable with strategy!):
        Assert.True(hcA5WinRate >= 0.33, $"Hardcore A5 win rate {hcA5WinRate:P0} too punishing (expected >= 33%).");
    }

    [Fact]
    public void HeadlessHumanAutoplay_NewThemes_PlagueAndSpectralChoir_ClearCampaign()
    {
        // Verify Tactical runs across all 3 starter classes with the expanded 14-theme pool reliably
        // clear the full 9-stage campaign and engage both new Core themes (Plague Apotheca / Spectral Choir).
        string[] classes = ["hunter", "reaper", "alchemist"];
        var runs = RunBatch(HumanPersona.Tactical, ascension: 2, classes, seedsPerClass: 3);
        LogCohort("Tactical A2 ", runs);

        var winRate = runs.Count(static r => r.Victory) / (double)runs.Count;
        Assert.True(winRate >= 0.75, $"Tactical A2 win rate across 14-theme pool too low: {winRate:P0}.");
        Assert.True(runs.Average(static r => r.TalentsOwned) >= 20.0);
        Assert.True(runs.Average(static r => r.MeanCascadeDepth) <= 3.0);
    }

    private static List<SimulatedRunMetrics> RunBatch(
        HumanPersona persona,
        int ascension,
        string[] classes,
        int seedsPerClass)
    {
        var results = new List<SimulatedRunMetrics>(classes.Length * seedsPerClass);
        for (var c = 0; c < classes.Length; c++)
        {
            for (var s = 0; s < seedsPerClass; s++)
            {
                var seed = 5000 + ascension * 100 + c * 17 + s * 7;
                results.Add(SimulateSingleCampaign(persona, classes[c], ascension, seed));
            }
        }
        return results;
    }

    private void LogCohort(string label, List<SimulatedRunMetrics> runs)
    {
        var winRate = runs.Count(static r => r.Victory) * 100.0 / runs.Count;
        var avgStage = runs.Average(static r => r.FinalStage);
        var avgLvl = runs.Average(static r => r.FinalLevel);
        var avgTalents = runs.Average(static r => r.TalentsOwned);
        var avgMaxed = runs.Average(static r => r.MaxedLines);
        var avgEvo = runs.Average(static r => r.EvolvedWeapons);
        var avgGold = runs.Average(static r => r.TotalGoldEarned);
        var avgPages = runs.Average(static r => r.ShopTalentPagesBought);
        var avgBreach = runs.Average(static r => r.BreachesTaken);
        var avgCascade = runs.Average(static r => r.MeanCascadeDepth);
        var maxCascade = runs.Max(static r => r.MaxCascadeDepth);
        var dracList = runs.Where(static r => r.DraculaTtkSeconds.HasValue).Select(static r => r.DraculaTtkSeconds!.Value).ToList();
        var dracTtk = dracList.Count > 0 ? $"{dracList.Average():F1}s" : "n/a";

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "[{0}] Win={1,5:F0}% | Stg={2:F1} | Lv={3:F1} | Talents={4:F1} (Shop={5:F1}, MaxLines={6:F1}, Evo={7:F1}) | Gold={8:F0}g | Breaches={9:F1} | Cascade={10:F2} (max {11}) | DracTTK={12}",
            label, winRate, avgStage, avgLvl, avgTalents, avgPages, avgMaxed, avgEvo, avgGold, avgBreach, avgCascade, maxCascade, dracTtk));
    }

    public static SimulatedRunMetrics SimulateSingleCampaign(
        HumanPersona persona,
        string classId,
        int ascension,
        int seed)
    {
        using var host = BalanceRegressionTests.CreateBattleHost($"sim-{persona}-{classId}-a{ascension}-{seed}");
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemStarterClassKey, classId);
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemAscensionKey, ascension);
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemDailyModeKey, false);
        host.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemFirstRunPrepSkippedKey, true);

        var session = host.Runtime.SessionManager.ForegroundSession!;
        var board = session.FindByName(Match3Keys.BoardEntityName)!;
        var battle = session.FindByName(Match3Keys.BattleEntityName)!;

        // Realistic Pre-Run Prep flow (Hardcore rerolls Ban Table if favorite synergy theme was banned)
        battle.InvokeStrategy(Match3Keys.BattleOpenPrepActive);
        if (persona == HumanPersona.Hardcore)
        {
            var bans = battle.GetData(Match3Keys.BattleThemeBansKey);
            if (bans.IsThemeBanned("tempest_judgement") && bans.RerollsRemaining > 0)
                battle.InvokeStrategy(Match3Keys.BattlePrepRerollBansActive);
        }
        battle.InvokeStrategy(Match3Keys.BattlePrepConfirmActive);

        var rng = new Random(seed);
        var (thinkBase, thinkJitter) = persona switch
        {
            HumanPersona.NaiveRandom => (1.55, 0.55),
            HumanPersona.Casual => (1.85, 0.70),
            HumanPersona.Tactical => (1.28, 0.42),
            _ => (0.92, 0.28)
        };

        var totalGoldEarned = battle.GetData<int>(Match3Keys.BattleGold);
        var prevGold = totalGoldEarned;
        var shopPagesBought = 0;
        var breachesTaken = 0;
        var lastSanctumHitSeq = 0;
        var totalMoves = 0;
        var cascadeDepths = new List<int>(256);
        var currentMovePeakCombo = 0;
        var moveInFlight = false;
        double? draculaSpawnTime = null;
        double? draculaTtk = null;

        var nextThinkDelay = SampleHumanThinkTime(rng, thinkBase, thinkJitter);
        var thinkElapsed = 0.0;
        var simTime = 0.0;
        const double dt = 0.1;

        for (var step = 0; step < 18000; step++)
        {
            if (battle.GetData<bool>(Match3Keys.BattleGameOver) || battle.GetData<bool>(Match3Keys.BattleVictory))
                break;

            var hitSeq = battle.TryGetData<int>(Match3Keys.BattleSanctumHitSeq, out var hs) ? hs : 0;
            if (hitSeq > lastSanctumHitSeq)
            {
                breachesTaken += hitSeq - lastSanctumHitSeq;
                lastSanctumHitSeq = hitSeq;
            }

            // 1. Handle Level-Up Talent Drafts with realistic persona prioritization & per-slot rerolls
            var pending = battle.TryGetData(Match3Keys.AugmentsPendingChoicesKey, out var pendingList) && !pendingList.Items.IsDefault
                ? pendingList.Items
                : [];
            if (pending.Length > 0)
            {
                ResolveHumanDraft(battle, persona, rng);
                host.DriveFrame(dt);
                continue;
            }

            // 2. Handle Pure Named Talent Page Black Market Shop
            if (battle.GetData<bool>(Match3Keys.BattleShopOpen))
            {
                var goldNow = battle.GetData<int>(Match3Keys.BattleGold);
                if (goldNow > prevGold)
                    totalGoldEarned += goldNow - prevGold;

                shopPagesBought += RunHumanShopping(battle, persona, rng);
                prevGold = battle.GetData<int>(Match3Keys.BattleGold);

                // Resolve any bonus draft triggered by purchasing a Scroll or Fated Discovery
                while (battle.TryGetData(Match3Keys.AugmentsPendingChoicesKey, out var postShopPending) &&
                       !postShopPending.Items.IsDefaultOrEmpty)
                {
                    ResolveHumanDraft(battle, persona, rng);
                }

                battle.InvokeStrategy(Match3Keys.ShopNextStageActive);
                prevGold = battle.GetData<int>(Match3Keys.BattleGold);
                host.DriveFrame(dt);
                continue;
            }

            // Track gold earned from physical coin pickups & Topaz clears
            var curGold = battle.GetData<int>(Match3Keys.BattleGold);
            if (curGold > prevGold)
                totalGoldEarned += curGold - prevGold;
            prevGold = curGold;

            // Track Stage 9 Dracula Boss TTK
            var stageNow = battle.GetData<int>(Match3Keys.BattleStage);
            if (stageNow == 9 && draculaTtk is null)
            {
                var enemiesNow = BattleRules.DeserializeEnemies(battle.GetData<string>(Match3Keys.BattleEnemiesJson));
                var hasBoss = enemiesNow.Exists(static e => e.IsBoss);
                if (hasBoss && draculaSpawnTime is null)
                    draculaSpawnTime = simTime;
                else if (!hasBoss && draculaSpawnTime is not null)
                    draculaTtk = Math.Max(0.1, simTime - draculaSpawnTime.Value);
            }

            // Track cascade depth per move
            var phase = board.GetData<string>(Match3Keys.BoardPhase);
            if (!string.Equals(phase, Match3Keys.PhaseReady, StringComparison.Ordinal))
            {
                var combo = board.GetData<int>(Match3Keys.BoardCombo);
                if (combo > currentMovePeakCombo)
                    currentMovePeakCombo = combo;
                moveInFlight = true;
            }
            else
            {
                if (moveInFlight)
                {
                    cascadeDepths.Add(Math.Max(1, currentMovePeakCombo));
                    currentMovePeakCombo = 0;
                    moveInFlight = false;
                }

                thinkElapsed += dt;
                if (thinkElapsed >= nextThinkDelay)
                {
                    thinkElapsed = 0.0;
                    nextThinkDelay = SampleHumanThinkTime(rng, thinkBase, thinkJitter);
                    var ritualRow = battle.TryGetData<int>(Match3Keys.BattleBossRitualRow, out var rr) ? rr : -1;
                    if (TryExecuteHumanSwap(board, persona, ritualRow, rng))
                        totalMoves++;
                }
            }

            host.DriveFrame(dt);
            simTime += dt;
        }

        var owned = battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedList) && !ownedList.Items.IsDefault
            ? ownedList.Items
            : [];
        var weapons = battle.TryGetData(Match3Keys.BattleWeaponsKey, out var weaponList) && !weaponList.Items.IsDefault
            ? weaponList.Items
            : [];
        var maxedLines = CountMaxedLines(owned);
        var meanDepth = cascadeDepths.Count > 0 ? cascadeDepths.Average() : 1.0;
        var maxDepth = cascadeDepths.Count > 0 ? cascadeDepths.Max() : 1;

        return new SimulatedRunMetrics(
            Persona: persona,
            ClassId: classId,
            Ascension: ascension,
            Victory: battle.GetData<bool>(Match3Keys.BattleVictory),
            FinalStage: battle.GetData<int>(Match3Keys.BattleStage),
            SimSeconds: simTime,
            TotalMoves: totalMoves,
            FinalLevel: battle.GetData<int>(Match3Keys.BattleLevel),
            TalentsOwned: owned.Length,
            MaxedLines: maxedLines,
            EvolvedWeapons: weapons.Count(static w => w.Evolved),
            TotalGoldEarned: totalGoldEarned,
            ShopTalentPagesBought: shopPagesBought,
            BreachesTaken: breachesTaken,
            RemainingSanctumHp: battle.GetData<int>(Match3Keys.BattleSanctumHp),
            MeanCascadeDepth: meanDepth,
            MaxCascadeDepth: maxDepth,
            DraculaTtkSeconds: draculaTtk);
    }

    private static double SampleHumanThinkTime(Random rng, double mean, double jitter)
    {
        // Triangular distribution around mean ± jitter for realistic human hesitation pauses
        var u = (rng.NextDouble() + rng.NextDouble()) - 1.0;
        return Math.Max(0.45, mean + u * jitter);
    }

    private static void ResolveHumanDraft(ISndEntity battle, HumanPersona persona, Random rng)
    {
        var owned = battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedList) && !ownedList.Items.IsDefault
            ? ownedList.Items
            : [];
        var pending = battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items;
        if (pending.Length == 0)
            return;

        // Tactical & Hardcore humans use independent per-slot rerolls when offered low-synergy picks!
        if (persona is HumanPersona.Tactical or HumanPersona.Hardcore)
        {
            var rerolls = AugmentCatalog.DeserializeIntList(
                battle.TryGetData<string>(Match3Keys.AugmentsSlotRerollsJson, out var rj) ? rj : null);
            var bestScore = pending.Max(id => ScoreTalentChoice(id, owned, persona));
            var threshold = persona == HumanPersona.Hardcore ? 95 : 75;
            if (bestScore < threshold)
            {
                for (var slot = 0; slot < pending.Length && slot < rerolls.Count; slot++)
                {
                    if (rerolls[slot] > 0 && ScoreTalentChoice(pending[slot], owned, persona) < threshold)
                    {
                        battle.InvokeStrategy(Match3Keys.AugmentRerollActive, JsonSerializer.Serialize(new AugmentRerollRequest(slot)));
                        break;
                    }
                }
                pending = battle.GetData(Match3Keys.AugmentsPendingChoicesKey).Items;
            }
        }

        string chosen;
        if (persona == HumanPersona.NaiveRandom)
        {
            // Pure unstrategic player: picks any offered talent completely at random!
            chosen = pending[rng.Next(pending.Length)];
        }
        else if (persona == HumanPersona.Casual)
        {
            // Casual humans pick mostly randomly with slight bias toward shiny Gold/Prismatic cards
            chosen = rng.Next(100) < 45
                ? pending[rng.Next(pending.Length)]
                : pending.OrderByDescending(id => (int)(TalentCatalog.FindNode(id)?.Rarity ?? AugmentRarity.Silver)).First();
        }
        else
        {
            chosen = pending.OrderByDescending(id => ScoreTalentChoice(id, owned, persona)).First();
        }

        battle.InvokeStrategy(Match3Keys.AugmentPickActive, JsonSerializer.Serialize(new AugmentPickRequest(chosen)));
    }

    private static int RunHumanShopping(ISndEntity battle, HumanPersona persona, Random rng)
    {
        var pagesBought = 0;
        var maxRerolls = persona switch
        {
            HumanPersona.NaiveRandom => 0,
            HumanPersona.Casual => 0,
            HumanPersona.Tactical => 1,
            _ => 2
        };

        for (var round = 0; round <= maxRerolls; round++)
        {
            var boughtAny = true;
            while (boughtAny)
            {
                boughtAny = false;
                var offers = battle.GetData(Match3Keys.BattleShopOffersKey).Items;
                var owned = battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedList) && !ownedList.Items.IsDefault
                    ? ownedList.Items
                    : [];
                var gold = battle.GetData<int>(Match3Keys.BattleGold);
                var hp = battle.GetData<int>(Match3Keys.BattleSanctumHp);
                var maxHp = battle.GetData<int>(Match3Keys.BattleSanctumMaxHp);

                var bestIdx = -1;
                var bestScore = 0;
                for (var i = 0; i < offers.Length; i++)
                {
                    var o = offers[i];
                    var cost = o.Cost + (o.WaxSealed ? Match3Balance.WaxSealBreakFee : 0);
                    if (o.Purchased || cost > gold)
                        continue;

                    int score;
                    if (o.Kind == ShopOfferKind.SanctumHeal)
                    {
                        score = hp < maxHp - 1 || (maxHp <= 4 && hp < maxHp) ? 160 : (hp < maxHp ? 65 : 0);
                    }
                    else if (o.Kind == ShopOfferKind.TalentPage)
                    {
                        if (owned.Contains(o.ItemId))
                            continue;
                        score = persona is HumanPersona.Casual or HumanPersona.NaiveRandom
                            ? 50 + rng.Next(30)
                            : ScoreTalentChoice(o.ItemId, owned, persona);
                    }
                    else if (o.Kind == ShopOfferKind.AugmentScroll)
                    {
                        score = persona == HumanPersona.Hardcore ? 70 : 45;
                    }
                    else
                    {
                        score = 0;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIdx = i;
                    }
                }

                if (bestIdx >= 0)
                {
                    var kind = offers[bestIdx].Kind;
                    var res = battle.InvokeStrategy(Match3Keys.ShopBuyActive, JsonSerializer.Serialize(new ShopBuyRequest(bestIdx)));
                    if (string.Equals(res?.ToString(), "\"ok\"", StringComparison.Ordinal))
                    {
                        boughtAny = true;
                        if (kind == ShopOfferKind.TalentPage)
                            pagesBought++;
                        while (battle.TryGetData(Match3Keys.AugmentsPendingChoicesKey, out var dList) && !dList.Items.IsDefaultOrEmpty)
                            ResolveHumanDraft(battle, persona, rng);
                    }
                }
            }

            if (round < maxRerolls)
                battle.InvokeStrategy(Match3Keys.ShopRerollActive);
        }

        return pagesBought;
    }

    private static int ScoreTalentChoice(string id, IReadOnlyList<string> owned, HumanPersona persona)
    {
        var node = TalentCatalog.FindNode(id);
        if (node is null)
            return 0;

        var score = 45 + (int)node.Rarity * 15;
        if (!node.IsStandalone)
        {
            // Heavily reward climbing already-started lines toward Lv.5 Evolutions / 3★ Mercs!
            if (node.PrerequisiteId is not null && owned.Contains(node.PrerequisiteId))
                score += 35 + node.Tier * 14;
            else if (node.Tier == 1)
                score += 18;
            if (node.Tier == node.MaxTier)
                score += 28;
        }
        else if (persona == HumanPersona.Hardcore)
        {
            if (node.Id is "p_ah_focus" or "p_cc_crit" or "p_so_quiver" or "p_so_volley" or "p_tj_crossbeam" or "p_gm_topaz")
                score += 26;
        }

        return score;
    }

    private static bool TryExecuteHumanSwap(ISndEntity board, HumanPersona persona, int ritualRow, Random rng)
    {
        var grid = BoardStateHelper.BuildGrid(board, out var entityMap);
        var w = grid.GetLength(0);
        var h = grid.GetLength(1);
        var augments = BoardStateHelper.GetAugmentStats(board);

        var candidates = new List<(CellPos A, CellPos B, int Priority)>();
        for (var x = 0; x < w; x++)
        {
            for (var y = 0; y < h; y++)
            {
                var posA = new CellPos(x, y);
                if (!entityMap.TryGetValue(posA, out var entA) ||
                    (entA.TryGetData<bool>(Match3Keys.TileLocked, out var lockedA) && lockedA) ||
                    (entA.TryGetData<bool>(Match3Keys.TileBloodstone, out var bloodA) && bloodA))
                    continue;
                if (grid[x, y] is not { } tileA)
                    continue;

                if (x + 1 < w)
                    EvalHumanSwap(grid, entityMap, posA, tileA, new CellPos(x + 1, y), augments, persona, ritualRow, candidates);
                if (y + 1 < h)
                    EvalHumanSwap(grid, entityMap, posA, tileA, new CellPos(x, y + 1), augments, persona, ritualRow, candidates);
            }
        }

        if (candidates.Count == 0)
            return false;

        var chosen = persona switch
        {
            HumanPersona.NaiveRandom => candidates[rng.Next(candidates.Count)],
            HumanPersona.Casual => rng.Next(100) < 55
                ? candidates[rng.Next(candidates.Count)]
                : candidates.OrderByDescending(static c => c.Priority).First(),
            HumanPersona.Tactical => rng.Next(100) < 20
                ? candidates[rng.Next(candidates.Count)]
                : PickTopPriority(candidates, rng),
            _ => PickTopPriority(candidates, rng)
        };

        var res = board.InvokeStrategy(
            Match3Keys.BoardTrySwapActive,
            JsonSerializer.Serialize(new SwapRequest(chosen.A.X, chosen.A.Y, chosen.B.X, chosen.B.Y)));
        return string.Equals(res?.ToString(), "\"ok\"", StringComparison.Ordinal);
    }

    private static void EvalHumanSwap(
        TileCell?[,] grid,
        Dictionary<CellPos, ISndEntity> entityMap,
        CellPos posA,
        TileCell tileA,
        CellPos posB,
        AugmentBuildStats augments,
        HumanPersona persona,
        int ritualRow,
        List<(CellPos A, CellPos B, int Priority)> candidates)
    {
        if (!entityMap.TryGetValue(posB, out var entB) ||
            (entB.TryGetData<bool>(Match3Keys.TileLocked, out var lockedB) && lockedB) ||
            (entB.TryGetData<bool>(Match3Keys.TileBloodstone, out var bloodB) && bloodB))
            return;
        if (grid[posB.X, posB.Y] is not { } tileB)
            return;

        grid[posA.X, posA.Y] = tileB;
        grid[posB.X, posB.Y] = tileA;
        var res = MatchResolver.Resolve(grid, posA, posB, augments: augments);
        grid[posA.X, posA.Y] = tileA;
        grid[posB.X, posB.Y] = tileB;

        if (!res.HasMatches)
            return;

        var prio = 1;
        if (ritualRow >= 0 && persona != HumanPersona.Casual &&
            res.ClearedCells.Any(c => c.Y == ritualRow))
        {
            prio = 10; // Boss Blood Ritual interrupt!
        }
        else if (tileA.Special != SpecialKind.None && tileB.Special != SpecialKind.None)
        {
            prio = 6;
        }
        else if (tileA.Special == SpecialKind.ColorBomb || tileB.Special == SpecialKind.ColorBomb)
        {
            prio = 5;
        }
        else if (res.Spawns.Count > 0)
        {
            prio = 4;
        }
        else if (res.ClearedCells.Count >= 4)
        {
            prio = 2;
        }

        candidates.Add((posA, posB, prio));
    }

    private static (CellPos A, CellPos B, int Priority) PickTopPriority(
        List<(CellPos A, CellPos B, int Priority)> candidates,
        Random rng)
    {
        var maxPrio = candidates.Max(static c => c.Priority);
        var top = candidates.FindAll(c => c.Priority == maxPrio);
        return top[rng.Next(top.Count)];
    }

    private static int CountMaxedLines(IReadOnlyList<string> owned)
    {
        var lineIds = TalentCatalog.AllNodes
            .Where(static n => !n.IsStandalone)
            .Select(static n => (n.LineId!, n.MaxTier))
            .Distinct();
        var maxed = 0;
        foreach (var (lineId, maxTier) in lineIds)
        {
            if (TalentCatalog.GetOwnedLineTier(lineId, owned) >= maxTier)
                maxed++;
        }
        return maxed;
    }
}
