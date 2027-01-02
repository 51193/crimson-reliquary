using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using CrimsonReliquary.Logic;
using CrimsonReliquary.Logic.Strategies;
using Godot;
using Origo.Core;
using Origo.Core.Abstractions.Entity;

namespace CrimsonReliquary;

/// <summary>
///     In-game 5-tab Debug Showcase Room for live visual &amp; functional inspection across
///     Desktop and WebAssembly/WebGL2. Open via URL <c>?debug=1</c>, CLI <c>--debug-room</c>,
///     env <c>CRIMSON_RELIQUARY_DEBUG_ROOM=1</c>, or hotkey <c>F9</c>.
/// </summary>
public partial class DebugShowcaseController : CanvasLayer
{
    private readonly Match3Entry _entry;
    private Control _root = null!;
    private bool _visible;
    private string _lang = Match3Loc.DefaultLanguage;
    private int _activeTab;
    private readonly Button[] _tabButtons = new Button[5];
    private readonly Control[] _tabPages = new Control[5];
    private Button _langToggleBtn = null!;
    private Label _statusLabel = null!;

    public DebugShowcaseController(Match3Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entry = entry;
        Layer = 40;
    }

    public override void _Ready()
    {
        var theme = GothicUiTheme.CreateTheme();
        _root = new Control
        {
            Name = "DebugShowcaseRoot",
            Theme = theme,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        BuildUi();

        if (ShouldAutoOpenDebugRoom())
            SetOpen(true);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.F9)
        {
            SetOpen(!_visible);
            GetViewport().SetInputAsHandled();
        }
    }

    private static bool ShouldAutoOpenDebugRoom()
    {
        if (!string.IsNullOrWhiteSpace(OS.GetEnvironment("CRIMSON_RELIQUARY_DEBUG_ROOM")))
            return true;

        foreach (var arg in OS.GetCmdlineArgs())
        {
            if (string.Equals(arg, "--debug-room", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        if (OS.HasFeature("web"))
        {
            try
            {
                var search = JavaScriptBridge.Eval("window.location.search || ''").AsString();
                if (!string.IsNullOrEmpty(search) && search.Contains("debug=1", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch
            {
                // Ignore if running outside a browser window context.
            }
        }

        return false;
    }

    private void SetOpen(bool open)
    {
        _visible = open;
        _root.Visible = open;
        if (open)
            SelectTab(_activeTab);
    }

    private void BuildUi()
    {
        var bg = new ColorRect { Color = new Color(0.035f, 0.025f, 0.048f, 0.96f) };
        bg.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(bg);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 18);
        margin.AddThemeConstantOverride("margin_right", 18);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        _root.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        // Header bar
        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(header);

        var title = new Label
        {
            Text = "CRIMSON RELIQUARY · DEBUG SHOWCASE ROOM (F9 / ?debug=1)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        GothicUiTheme.StyleGildedTitle(title, 20, GothicUiTheme.BrightGold);
        header.AddChild(title);

        var previewSettlementBtn = new Button { Text = "Preview Settlement", CustomMinimumSize = new Vector2(150, 30) };
        GothicUiTheme.ApplyGhostSecondaryButton(previewSettlementBtn, GothicUiTheme.BrightGold);
        previewSettlementBtn.Pressed += PreviewSettlementScreen;
        header.AddChild(previewSettlementBtn);

        var previewRiftBtn = new Button { Text = "Orrery Rift FX", CustomMinimumSize = new Vector2(124, 30) };
        GothicUiTheme.ApplyGhostSecondaryButton(previewRiftBtn, new Color(0.98f, 0.56f, 0.62f));
        previewRiftBtn.Pressed += PreviewOrreryRiftCinematic;
        header.AddChild(previewRiftBtn);

        _langToggleBtn = new Button { Text = "Lang: EN / 中文", CustomMinimumSize = new Vector2(130, 30) };
        GothicUiTheme.ApplyGhostSecondaryButton(_langToggleBtn, GothicUiTheme.BrightGold);
        _langToggleBtn.Pressed += ToggleLanguage;
        header.AddChild(_langToggleBtn);

        var closeBtn = new Button { Text = "Close (F9)", CustomMinimumSize = new Vector2(105, 30) };
        GothicUiTheme.ApplyCrimsonPrimaryButton(closeBtn);
        closeBtn.Pressed += () => SetOpen(false);
        header.AddChild(closeBtn);

        // Tabs row
        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(tabRow);

        string[] tabNames =
        [
            "1. UI & Buttons Wall",
            "2. Shop Overflow Stress",
            "3. HD Hero, Mercs & Shield",
            "4. 3D Gems & Live Actions",
            "5. Catalog & Talent Matrix"
        ];
        for (var i = 0; i < tabNames.Length; i++)
        {
            var idx = i;
            var btn = new Button
            {
                Text = tabNames[i],
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 32)
            };
            GothicUiTheme.ApplyGhostSecondaryButton(btn, GothicUiTheme.BurnishedGold);
            btn.Pressed += () => SelectTab(idx);
            tabRow.AddChild(btn);
            _tabButtons[i] = btn;
        }

        vbox.AddChild(new HSeparator());

        // Tab content host
        var contentHost = new PanelContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        contentHost.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.038f, 0.068f, 0.96f),
            GothicUiTheme.AntiqueBronze,
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 0));
        vbox.AddChild(contentHost);

        var contentMargin = new MarginContainer();
        contentMargin.AddThemeConstantOverride("margin_left", 14);
        contentMargin.AddThemeConstantOverride("margin_right", 14);
        contentMargin.AddThemeConstantOverride("margin_top", 12);
        contentMargin.AddThemeConstantOverride("margin_bottom", 12);
        contentHost.AddChild(contentMargin);

        _tabPages[0] = BuildUiWallTab();
        _tabPages[1] = BuildShopOverflowTab();
        _tabPages[2] = BuildCharactersTab();
        _tabPages[3] = BuildGemsAndLiveLabTab();
        _tabPages[4] = BuildCatalogTab();

        foreach (var page in _tabPages)
        {
            page.Visible = false;
            contentMargin.AddChild(page);
        }

        _statusLabel = new Label
        {
            Text = $"Renderer: {RenderingServer.GetVideoAdapterName()} | Web: {OS.HasFeature("web")} | Font: {Match3Loc.GetUiFont().GetFontName()}"
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        _statusLabel.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        vbox.AddChild(_statusLabel);
    }

    private void SelectTab(int index)
    {
        _activeTab = Math.Clamp(index, 0, _tabPages.Length - 1);
        for (var i = 0; i < _tabPages.Length; i++)
        {
            _tabPages[i].Visible = i == _activeTab;
            _tabButtons[i].AddThemeColorOverride("font_color", i == _activeTab ? GothicUiTheme.BrightGold : GothicUiTheme.ParchmentIvory);
        }
    }

    private void ToggleLanguage()
    {
        _lang = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal) ? Match3Loc.LangZh : Match3Loc.LangEn;
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemLangKey, _lang);
        _statusLabel.Text = $"Switched language to {_lang.ToUpperInvariant()} (CJK+Latin bundled font verified)";
    }

    private static ScrollContainer BuildUiWallTab()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(box);

        var note = new Label
        {
            Text = "Verify ALL button styles render crisp text immediately on frame 1 (ZERO white-box / invisible-text glitches on WebGL2) in both EN & 中文:"
        };
        note.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
        box.AddChild(note);

        // Row 1: Ghost secondary buttons (Main menu / toolbar style)
        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 8);
        box.AddChild(row1);
        string[] sampleLabels = ["SFX / 音效", "Mute / 静音", "Build / 构筑", "Saves / 存档", "Full / 全屏", "Pause / 暂停", "Daily / 每日挑战", "Disabled / 禁用"];
        for (var i = 0; i < sampleLabels.Length; i++)
        {
            var b = new Button { Text = sampleLabels[i], CustomMinimumSize = new Vector2(118, 32), Disabled = i == sampleLabels.Length - 1 };
            GothicUiTheme.ApplyGhostSecondaryButton(b, GothicUiTheme.BurnishedGold);
            row1.AddChild(b);
        }

        // Row 2: Crimson CTA + Tier buttons
        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 10);
        box.AddChild(row2);

        var cta = new Button { Text = "Crimson Primary / 猩红主按钮", CustomMinimumSize = new Vector2(220, 38) };
        GothicUiTheme.ApplyCrimsonPrimaryButton(cta);
        row2.AddChild(cta);

        var silver = new Button { Text = "Silver Tier / 白银", CustomMinimumSize = new Vector2(160, 38) };
        GothicUiTheme.ApplyTierPrimaryButton(silver, AugmentRarity.Silver);
        row2.AddChild(silver);

        var gold = new Button { Text = "Gold Tier / 黄金", CustomMinimumSize = new Vector2(160, 38) };
        GothicUiTheme.ApplyTierPrimaryButton(gold, AugmentRarity.Gold);
        row2.AddChild(gold);

        var prism = new Button { Text = "Prismatic / 棱彩", CustomMinimumSize = new Vector2(160, 38) };
        GothicUiTheme.ApplyTierPrimaryButton(prism, AugmentRarity.Prismatic);
        row2.AddChild(prism);

        // Row 3: Active skill states
        var row3 = new HBoxContainer();
        row3.AddThemeConstantOverride("separation", 10);
        box.AddChild(row3);

        var skReady = new Button { Text = "[Q] Ready / 就绪", CustomMinimumSize = new Vector2(160, 36) };
        GothicUiTheme.ApplySkillSlotButton(skReady, ready: true, aiming: false);
        row3.AddChild(skReady);

        var skAim = new Button { Text = "[W] Aiming / 瞄准中", CustomMinimumSize = new Vector2(160, 36) };
        GothicUiTheme.ApplySkillSlotButton(skAim, ready: true, aiming: true);
        row3.AddChild(skAim);

        var skCd = new Button { Text = "[E] Cooldown 4.2s", CustomMinimumSize = new Vector2(160, 36) };
        GothicUiTheme.ApplySkillSlotButton(skCd, ready: false, aiming: false);
        row3.AddChild(skCd);

        // Typography & CJK / Serif test block
        var serifTest = new Label { Text = "Gothic Display Serif: CRIMSON RELIQUARY · 猩红圣匣 · A0–A5 · ★ ✦ ▶ ◀" };
        GothicUiTheme.StyleGildedTitle(serifTest, 24, GothicUiTheme.BrightGold);
        box.AddChild(serifTest);

        var bodyTest = new Label
        {
            Text = "Bundled CJK+Latin Sans Body: Click or drag gems to fire volleys! 点击或拖拽相邻宝石三消，击杀魔物并守卫白色圣坛结界。",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        bodyTest.AddThemeFontSizeOverride("font_size", 15);
        box.AddChild(bodyTest);

        return scroll;
    }

    private static ScrollContainer BuildShopOverflowTab()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        scroll.AddChild(grid);

        // Stress-test the longest Named Talent Pages from TalentCatalog alongside Supply items!
        var longestTalents = TalentCatalog.AllNodes
            .OrderByDescending(static n => n.DescEn.Length)
            .Take(12)
            .ToList();

        foreach (var node in longestTalents)
        {
            var theme = TalentCatalog.FindTheme(node.ThemeId);
            var border = theme is not null ? Color.FromHtml(theme.AccentHex) : GothicUiTheme.BrightGold;
            var card = new PanelContainer { CustomMinimumSize = new Vector2(360, 128) };
            card.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                new Color(0.11f, 0.065f, 0.055f, 0.96f),
                border,
                borderWidth: 2,
                cornerRadius: 4,
                shadowSize: 0));
            grid.AddChild(card);

            var m = new MarginContainer();
            m.AddThemeConstantOverride("margin_left", 10);
            m.AddThemeConstantOverride("margin_right", 10);
            m.AddThemeConstantOverride("margin_top", 8);
            m.AddThemeConstantOverride("margin_bottom", 8);
            card.AddChild(m);

            var vb = new VBoxContainer();
            vb.AddThemeConstantOverride("separation", 4);
            m.AddChild(vb);

            var price = TalentCatalog.ComputeTalentPageCost(node, 1f);
            var t = new Label { Text = $"{node.NameEn} [{node.TierBadgeEn}] / {node.NameZh} ({price}g)", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            t.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
            t.AddThemeFontSizeOverride("font_size", 13);
            vb.AddChild(t);

            var dEn = new Label { Text = $"EN ({node.DescEn.Length}): {node.DescEn}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            dEn.AddThemeFontSizeOverride("font_size", 12);
            vb.AddChild(dEn);

            var dZh = new Label { Text = $"ZH ({node.DescZh.Length}): {node.DescZh}", AutowrapMode = TextServer.AutowrapMode.WordSmart };
            dZh.AddThemeFontSizeOverride("font_size", 12);
            dZh.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
            vb.AddChild(dZh);
        }

        return scroll;
    }

    private static ScrollContainer BuildCharactersTab()
    {
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(box);

        var grid = new GridContainer { Columns = 5, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        box.AddChild(grid);

        (string File, string Label)[] sprites =
        [
            ("hero_hunter.png", "Hero Idle (512px HD)"),
            ("hero_hunter_action.png", "Hero Firing (512px HD)"),
            ("merc_crossbow.png", "Arbalest Idle"),
            ("merc_crossbow_action.png", "Arbalest Action"),
            ("merc_nun.png", "Exorcist Nun Idle"),
            ("merc_nun_action.png", "Exorcist Nun Cast"),
            ("merc_paladin.png", "Paladin Idle"),
            ("merc_paladin_action.png", "Paladin Smash"),
            ("merc_whip.png", "Whip Hunter Idle"),
            ("merc_whip_action.png", "Whip Hunter Attack"),
            ("enemy_bat.png", "Bat-Fiend"),
            ("enemy_noble.png", "Vampire Noble"),
            ("enemy_gargoyle.png", "Blood Gargoyle"),
            ("enemy_banshee.png", "Hex Banshee"),
            ("boss_dracula.png", "Lord Dracula")
        ];

        foreach (var (file, label) in sprites)
        {
            var card = new PanelContainer { CustomMinimumSize = new Vector2(180, 198) };
            card.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                new Color(0.08f, 0.06f, 0.11f, 0.96f),
                GothicUiTheme.AntiqueBronze,
                borderWidth: 1,
                cornerRadius: 4,
                shadowSize: 0));
            grid.AddChild(card);

            var vb = new VBoxContainer();
            vb.AddThemeConstantOverride("separation", 4);
            card.AddChild(vb);

            var tex = GothicCharacterFactory.LoadSpriteTexture(file);
            var tr = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(156, 156)
            };
            vb.AddChild(tr);

            var lbl = new Label { Text = label, HorizontalAlignment = HorizontalAlignment.Center };
            lbl.AddThemeFontSizeOverride("font_size", 12);
            lbl.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
            vb.AddChild(lbl);
        }

        // Loading Key Art preview strip
        var keyTex = GothicCharacterFactory.LoadSpriteTexture("loading_keyart.jpg");
        if (keyTex is not null)
        {
            var keyLbl = new Label { Text = "Narrative Loading Key Art (16:9):" };
            keyLbl.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
            box.AddChild(keyLbl);

            box.AddChild(new TextureRect
            {
                Texture = keyTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(640, 260)
            });
        }

        return scroll;
    }

    private VBoxContainer BuildGemsAndLiveLabTab()
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 12);

        var gemRow = new HBoxContainer();
        gemRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(gemRow);

        string[] gemFiles =
        [
            "res://Assets/Gems/gem_ruby.png",
            "res://Assets/Gems/gem_sapphire.png",
            "res://Assets/Gems/gem_emerald.png",
            "res://Assets/Gems/gem_topaz.png",
            "res://Assets/Gems/gem_amethyst.png",
            "res://Assets/Gems/badge_line_h.png",
            "res://Assets/Gems/badge_line_v.png",
            "res://Assets/Gems/badge_bomb.png",
            "res://Assets/Gems/special_color_bomb.png",
            "res://Assets/Gems/overlay_curse.png"
        ];
        foreach (var path in gemFiles)
        {
            var tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
            gemRow.AddChild(new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(78, 78)
            });
        }

        var actRow = new GridContainer { Columns = 4 };
        actRow.AddThemeConstantOverride("h_separation", 8);
        actRow.AddThemeConstantOverride("v_separation", 8);
        box.AddChild(actRow);

        AddDebugAction(actRow, "Start Run & Close Debug", () =>
        {
            var session = _entry.Runtime.SessionManager.ForegroundSession;
            session?.FindByName(Match3Keys.BattleEntityName)?.InvokeStrategy(Match3Keys.BattleStartActive);
            SetOpen(false);
        });
        AddDebugAction(actRow, "Spawn ColorBomb + Bomb", () =>
        {
            var board = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BoardEntityName);
            board?.InvokeStrategy(Match3Keys.BoardSpawnSpecialActive, JsonSerializer.Serialize(new SpawnSpecialRequest(3, 3, "ColorBomb")));
            board?.InvokeStrategy(Match3Keys.BoardSpawnSpecialActive, JsonSerializer.Serialize(new SpawnSpecialRequest(3, 4, "Bomb3x3")));
            _statusLabel.Text = "Spawned ColorBomb(3,3) + Bomb3x3(3,4) on active board.";
        });
        AddDebugAction(actRow, "Trigger Boss Ritual Row 3", () =>
        {
            var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
            if (battle is not null)
            {
                battle.SetData(Match3Keys.BattleBossRitualRow, 3);
                battle.SetData(Match3Keys.BattleBossRitualTimer, 5.5f);
                battle.SetData(Match3Keys.BattleBossRitualDuration, 5.5f);
                _statusLabel.Text = "Activated Boss Blood Ritual on Row 3 (close F9 to inspect!).";
            }
        });
        AddDebugAction(actRow, "Open 3D Black Market Shop", () =>
        {
            var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
            if (battle is not null)
            {
                battle.SetData(Match3Keys.BattleStarted, true);
                battle.SetData(Match3Keys.BattleGold, 150);
                battle.SetData(Match3Keys.BattleShopOpen, true);
                battle.SetData(Match3Keys.BattleShopFreeRerolls, 1);
                battle.InvokeStrategy(Match3Keys.ShopRerollActive);
                SetOpen(false);
            }
        });
        AddDebugAction(actRow, "Flash Sanctum Shield Hit", () =>
        {
            var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
            if (battle is not null)
            {
                var seq = battle.TryGetData<int>(Match3Keys.BattleSanctumHitSeq, out var s) ? s : 0;
                battle.SetData(Match3Keys.BattleSanctumHitSeq, seq + 1);
                SetOpen(false);
            }
        });
        AddDebugAction(actRow, "Spawn XP & Gold Burst", () =>
        {
            var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
            if (battle is not null)
            {
                battle.SetData(Match3Keys.BattleStarted, true);
                var drops = BattleRules.DeserializeDrops(battle.TryGetData<string>(Match3Keys.BattleDropsJson, out var dj) ? dj : null);
                var nextId = battle.TryGetData<int>(Match3Keys.BattleNextDropId, out var nid) ? Math.Max(1, nid) : 1;
                var rng = new Random(42);
                BattleRules.SpawnDropsForKill(drops, ref nextId, BattleEnemyKind.Boss, 2.8f, 1.4f, max => rng.Next(max));
                BattleRules.SpawnDropsForKill(drops, ref nextId, BattleEnemyKind.Golem, -2.8f, -1.6f, max => rng.Next(max));
                BattleRules.SpawnDropsForKill(drops, ref nextId, BattleEnemyKind.Orc, 2.4f, -2.0f, max => rng.Next(max));
                battle.SetData(Match3Keys.BattleDropsJson, BattleRules.SerializeDrops(drops));
                battle.SetData(Match3Keys.BattleNextDropId, nextId);
                SetOpen(false);
            }
        });
        AddDebugAction(actRow, "Open Pre-Run Ban Board", () =>
        {
            var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
            battle?.InvokeStrategy(Match3Keys.BattleOpenPrepActive);
            SetOpen(false);
        });

        return box;
    }

    private static RichTextLabel BuildCatalogTab()
    {
        var rtb = new RichTextLabel
        {
            BbcodeEnabled = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rtb.AddThemeFontSizeOverride("normal_font_size", 13);

        var sb = new System.Text.StringBuilder();
        sb.Append("[color=#f4ca6e][b]STARTER CLASSES[/b][/color]\n");
        foreach (var c in StarterClassCatalog.All)
            sb.Append("• ").Append(c.NameEn).Append(" / ").Append(c.NameZh).Append(" — ").Append(c.DescEn).Append('\n');

        sb.Append("\n[color=#f4ca6e][b]UNIFIED TALENT THEMES & NODES (").Append(TalentCatalog.AllThemes.Count).Append(" Themes / ").Append(TalentCatalog.AllNodes.Count).Append(" Nodes)[/b][/color]\n");
        foreach (var theme in TalentCatalog.AllThemes)
        {
            var catTag = theme.Category == ThemeCategory.Core ? "CORE" : "SUPPORT";
            sb.Append("\n[color=").Append(theme.AccentHex).Append("][b][").Append(catTag).Append("] ").Append(theme.NameEn).Append(" / ").Append(theme.NameZh).Append("[/b][/color] — ").Append(theme.SummaryEn).Append('\n');
            foreach (var node in TalentCatalog.GetNodesInTheme(theme.Id))
                sb.Append("  • [").Append(node.TierBadgeEn).Append(" | ").Append(node.Rarity).Append("] ").Append(node.NameEn).Append(" / ").Append(node.NameZh).Append(" — ").Append(node.DescEn).Append('\n');
        }

        rtb.Text = sb.ToString();
        return rtb;
    }

    private void PreviewSettlementScreen()
    {
        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var board = session?.FindByName(Match3Keys.BoardEntityName);
        var hud = session?.FindByName(Match3Keys.HudEntityName);
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        if (board is null || battle is null)
            return;

        battle.SetData(Match3Keys.BattleStarted, true);
        battle.SetData(Match3Keys.BattleGameOver, false);
        battle.SetData(Match3Keys.BattleVictory, true);
        battle.SetData(Match3Keys.BattleStage, Match3Keys.BattleCampaignMaxStage);
        battle.SetData(Match3Keys.BattleKills, 742);
        battle.SetData(Match3Keys.BattleTotalGoldEarned, 824);
        battle.SetData(Match3Keys.BattleGold, 168);
        battle.SetData(Match3Keys.BattleTotalXpEarned, 3480);
        battle.SetData(Match3Keys.BattleLevel, 14);
        battle.SetData(Match3Keys.BattleAscension, 0);
        battle.SetData(Match3Keys.AugmentsOwnedKey, new StringIdList([
            "t_cb_1", "t_cb_2", "t_cb_3", "t_cb_4", "t_cb_5",
            "t_cs_1", "t_cs_2", "t_cs_3", "t_cs_4",
            "t_vg_1", "t_vg_2", "t_vg_3",
            "t_ag_1", "t_ag_2",
            "t_lg_1",
            "p_so_quiver", "p_gm_topaz", "p_cc_crit"
        ]));
        board.SetData(Match3Keys.BoardScore, 48650);
        board.SetData(Match3Keys.BoardBestCombo, 11);
        hud?.SetData(Match3Keys.HudObservedScore, 48650);
        hud?.SetData(Match3Keys.HudBestCombo, 11);
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemHighestClearedAscensionKey, 0);
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemOrreryIntroPendingKey, true);
        SetOpen(false);
    }

    private void PreviewOrreryRiftCinematic()
    {
        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleReturnMenuActive);
        DiegeticMainMenuController.DebugTriggerOrreryIntro = true;
        SetOpen(false);
    }

    private static void AddDebugAction(Container parent, string text, Action onPressed)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(150, 34) };
        GothicUiTheme.ApplyGhostSecondaryButton(b, GothicUiTheme.BrightGold);
        b.Pressed += onPressed;
        parent.AddChild(b);
    }
}
