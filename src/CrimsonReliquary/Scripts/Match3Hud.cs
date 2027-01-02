using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Godot;
using Origo.Core.Abstractions.Entity;
using Origo.Core.Save.Meta;
using CrimsonReliquary.Logic;
using CrimsonReliquary.Logic.Strategies;

namespace CrimsonReliquary;

/// <summary>
///     Bilingual (ZH/EN) gameplay HUD and 3D-backed Main Menu overlay.
///     Persists language preference in Origo's <c>SystemBlackboard</c>, drives
///     the Hextech 3-choose-1 augment draft modal, active skill bar (Q/W/E),
///     compact Save/Load controls, and Game Over screen.
/// </summary>
public partial class Match3Hud : CanvasLayer
{
    private static readonly string[] _manualSlots = ["slot_1", "slot_2", "slot_3"];
    private static readonly string[] _skillHotkeys = ["Q", "W", "E"];

    private readonly Match3Entry _entry;
    private readonly Match3InputController _input;

    private Control _hudRoot = null!;
    private Control _inGameGroup = null!;
    private RichTextLabel _topStatsLabel = null!;
    private Label _xpLevelLabel = null!;
    private ProgressBar _xpProgressBar = null!;
    private Label _xpValueLabel = null!;
    private PanelContainer _targetingPanel = null!;
    private Label _targetingBanner = null!;
    private Button _newRunBtn = null!;
    private Button _autoSaveBtn = null!;
    private Button _slotsToggleBtn = null!;
    private Button _buildBtn = null!;
    private Button _pauseBtn = null!;
    private Button _muteBtn = null!;
    private Control _buildOverlay = null!;
    private Label _buildTitleLabel = null!;
    private Label _buildLegendLabel = null!;
    private RichTextLabel _buildLeftLabel = null!;
    private RichTextLabel _buildRightLabel = null!;
    private Button _buildCloseBtn = null!;
    private bool _buildCodexOpen;
    private PanelContainer _ritualBannerPanel = null!;
    private Label _ritualBannerLabel = null!;
    private ProgressBar _ritualBannerBar = null!;
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private float _toastTimer;
    private PanelContainer _comboCalloutPanel = null!;
    private Label _comboCalloutLabel = null!;
    private float _comboCalloutTimer;
    private int _lastShownCombo;
    private int _lastRitualOutcomeSeq;
    private int _lastFeatSeq;
    private Label _volMasterLabel = null!;
    private Label _volSfxLabel = null!;
    private Label _volBgmLabel = null!;
    private HSlider _volMasterSlider = null!;
    private HSlider _volSfxSlider = null!;
    private HSlider _volBgmSlider = null!;
    private Button _fullscreenBtn = null!;
    private Button _pauseBgmBtn = null!;
    private Button _menuBtn = null!;
    private PanelContainer _savePanel = null!;
    private Control _slotsDivider = null!;
    private VBoxContainer _slotsBox = null!;
    private bool _slotsExpanded;
    private PanelContainer _skillBarPanel = null!;
    private HBoxContainer _skillBarBox = null!;
    private RichTextLabel _synergyBarLabel = null!;

    // Augment Draft modal (with per-slot independent rerolls)
    private ColorRect _draftOverlay = null!;
    private Label _draftHeaderLabel = null!;
    private Label _draftSubtitleLabel = null!;
    private HBoxContainer _draftCardsBox = null!;

    // Pre-Run Theme Ban Preparation modal (AAA Gothic Grimoire War-Table: 5 Core + 4 Support vs 5 Wax-Sealed)
    private ColorRect _prepOverlay = null!;
    private Label _prepTitleLabel = null!;
    private Label _prepSubLabel = null!;
    private Label _prepActiveCoreTitle = null!;
    private Label _prepActiveSupportTitle = null!;
    private Label _prepBannedTitle = null!;
    private GridContainer _prepActiveCoreBox = null!;
    private GridContainer _prepActiveSupportBox = null!;
    private GridContainer _prepBannedBox = null!;
    private VBoxContainer _prepInspectorBox = null!;
    private Button _prepRerollBtn = null!;
    private Button _prepBeginBtn = null!;
    private string _selectedPrepThemeId = "silver_order";
    private string _renderedPrepKey = string.Empty;

    // Blood-Moon Black Market Shop HUD strips (framing the open 3D wooden organizer box!)
    private Control _shopOverlay = null!;
    private PanelContainer _shopBottomPanel = null!;
    private Label _shopTitleLabel = null!;
    private Label _shopGoldLabel = null!;
    private Label _shopRewardLabel = null!;
    private HBoxContainer _shopEvolveBox = null!;
    private RichTextLabel _shopLoadoutLabel = null!;
    private HBoxContainer _shopMercsBox = null!;
    private Button _shopRerollBtn = null!;
    private Button _shopNextBtn = null!;

    // Unified AAA Full-Screen Victory / Defeat Settlement Screen
    private ColorRect _settlementOverlay = null!;
    private PanelContainer _settlementOuterFrame = null!;
    private PanelContainer _settlementInnerFrame = null!;
    private Label _settlementTitleLabel = null!;
    private Label _settlementSubLabel = null!;
    private PanelContainer _settlementUnlockPanel = null!;
    private Label _settlementUnlockLabel = null!;
    private Label _settlementTalentsHeader = null!;
    private VBoxContainer _settlementLinesBox = null!;
    private Label _settlementStatsHeader = null!;
    private Label _settlementScoreCaption = null!;
    private Label _settlementScoreValue = null!;
    private GridContainer _settlementStatsGrid = null!;
    private Button _settlementMenuBtn = null!;
    private Button _settlementCopyBtn = null!;
    private string _renderedSettlementKey = string.Empty;
    private float _settlementAnimTime;
    private int _settlementTargetScore;
    private int _settlementLastTickStep;
    private bool _settlementFinishChimePlayed;
    private bool _settlementWasOpen;
    private static readonly Texture2D?[] _numeralTextures = new Texture2D?[6];

    // Stage 1 non-intrusive onboarding banner
    private PanelContainer _onboardingPanel = null!;
    private Label _onboardingLabel = null!;
    private Button _onboardingDismissBtn = null!;
    private bool _onboardingDismissed;
    private string _lastRunReportText = string.Empty;
    private float _copyFeedbackTimer;

    // Mid-battle Pause overlay
    private ColorRect _pauseOverlay = null!;
    private Label _pauseTitleLabel = null!;
    private Label _pauseSubLabel = null!;
    private Button _pauseResumeBtn = null!;
    private Button _pauseMenuBtn = null!;
    private string _lang = Match3Loc.DefaultLanguage;
    private DraftRenderKey? _renderedDraftKey;
    private ShopRenderKey? _renderedShopKey;

    private sealed record DraftRenderKey(
        string Lang,
        StringIdList Pending,
        string SlotRerollsJson,
        int SharedRerollsLeft,
        bool IsSharedRerollMode);

    private sealed record ShopRenderKey(
        string Lang,
        int Gold,
        int SanctumHp,
        int SanctumMaxHp,
        ShopOfferList Offers,
        OwnedWeaponList Weapons,
        StringIdList Accessories,
        string MercsJson,
        int RerollCost,
        int FreeRerolls,
        StageRewardSummary? Reward);
    private string _renderedSkillsKey = string.Empty;
    private bool _closingShopBox;

    /// <summary>Creates the HUD bound to <paramref name="entry" /> and <paramref name="input" />.</summary>
    public Match3Hud(Match3Entry entry, Match3InputController input)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(input);
        _entry = entry;
        _input = input;
    }

    /// <inheritdoc />
    /// <inheritdoc />
    public override void _Ready()
    {
        SyncLanguagePreference();

        _hudRoot = new Control
        {
            Name = "HudRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = GothicUiTheme.CreateTheme()
        };
        _hudRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(_hudRoot);

        _inGameGroup = new Control
        {
            Name = "InGameHud",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _inGameGroup.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hudRoot.AddChild(_inGameGroup);

        BuildTopBar(_inGameGroup);
        BuildSavePanel(_inGameGroup);
        BuildActiveSkillBar(_inGameGroup);
        BuildMercSynergyBar(_inGameGroup);
        BuildTargetingBanner(_inGameGroup);
        BuildOnboardingBanner(_inGameGroup);
        BuildBossRitualBanner(_inGameGroup);
        BuildToastAndComboCallout(_inGameGroup);
        BuildShopOverlay(_hudRoot);
        BuildPrepOverlay(_hudRoot);
        BuildDraftOverlay(_hudRoot);
        BuildCodexOverlay(_hudRoot);
        BuildSettlementOverlay(_hudRoot);
        BuildPauseOverlay(_hudRoot);

        ApplyLocalizedStaticLabels();

        Match3InputController.BuildCodexToggleRequested += OnToggleBuildCodex;
        _entry.Context.Persistence.Save.SaveCompleted += OnPersistenceChanged;
        _entry.Context.Persistence.Save.LoadCompleted += OnPersistenceChanged;
        _entry.Runtime.SessionManager.ForegroundSessionChanged += OnForegroundSessionChanged;
        RefreshSlotList();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Match3InputController.BuildCodexToggleRequested -= OnToggleBuildCodex;
        _entry.Context.Persistence.Save.SaveCompleted -= OnPersistenceChanged;
        _entry.Context.Persistence.Save.LoadCompleted -= OnPersistenceChanged;
        _entry.Runtime.SessionManager.ForegroundSessionChanged -= OnForegroundSessionChanged;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_entry.Context.Persistence.Lifecycle.IsBootstrapCompleted)
            return;

        UpdateStatsAndModals();
    }

    private void OnPersistenceChanged(string _) => RefreshSlotList();

    private void OnForegroundSessionChanged(Origo.Core.Abstractions.Lifecycle.ISessionRun? _) => RefreshSlotList();

    private void SyncLanguagePreference()
    {
        var sysBb = _entry.Context.State.SystemBlackboard;
        var nextLang = sysBb.TryGet<string>(Match3Keys.SystemLangKey, out var savedLang) && savedLang is not null &&
            (string.Equals(savedLang, Match3Loc.LangEn, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(savedLang, Match3Loc.LangZh, StringComparison.OrdinalIgnoreCase))
            ? savedLang.ToLowerInvariant()
            : Match3Loc.DefaultLanguage;

        if (!string.Equals(nextLang, _lang, StringComparison.Ordinal))
        {
            _lang = nextLang;
            _renderedDraftKey = null;
            _renderedShopKey = null;
            _renderedSkillsKey = string.Empty;
            if (_newRunBtn is not null)
            {
                ApplyLocalizedStaticLabels();
                RefreshSlotList();
            }
        }
    }

    private void BuildTopBar(Control root)
    {
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            GrowHorizontal = Control.GrowDirection.End,
            GrowVertical = Control.GrowDirection.End
        };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        panel.OffsetLeft = 18;
        panel.OffsetTop = 10;
        panel.OffsetRight = 18;
        panel.OffsetBottom = 86;
        panel.CustomMinimumSize = new Vector2(0, 76);
        panel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.055f, 0.048f, 0.080f, 0.92f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        root.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 7);
        margin.AddThemeConstantOverride("margin_bottom", 9);
        panel.AddChild(margin);

        var topVbox = new VBoxContainer();
        topVbox.AddThemeConstantOverride("separation", 3);
        margin.AddChild(topVbox);

        _topStatsLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _topStatsLabel.AddThemeFontSizeOverride("normal_font_size", 15);
        _topStatsLabel.AddThemeFontSizeOverride("bold_font_size", 15);
        _topStatsLabel.AddThemeColorOverride("default_color", GothicUiTheme.ParchmentIvory);
        topVbox.AddChild(_topStatsLabel);

        var xpRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        xpRow.AddThemeConstantOverride("separation", 8);
        topVbox.AddChild(xpRow);

        _xpLevelLabel = new Label { Text = "Lv.1", MouseFilter = Control.MouseFilterEnum.Ignore };
        _xpLevelLabel.AddThemeFontSizeOverride("font_size", 13);
        _xpLevelLabel.AddThemeColorOverride("font_color", new Color(0.42f, 0.92f, 1.0f));
        xpRow.AddChild(_xpLevelLabel);

        _xpProgressBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 38,
            Value = 0,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(210, 11),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        var xpBg = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.09f, 0.14f, 0.92f),
            BorderColor = new Color(0.32f, 0.56f, 0.68f, 0.85f),
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3, CornerRadiusBottomLeft = 3, CornerRadiusBottomRight = 3
        };
        var xpFill = new StyleBoxFlat
        {
            BgColor = new Color(0.26f, 0.84f, 0.98f, 0.96f),
            CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2
        };
        _xpProgressBar.AddThemeStyleboxOverride("background", xpBg);
        _xpProgressBar.AddThemeStyleboxOverride("fill", xpFill);
        xpRow.AddChild(_xpProgressBar);

        _xpValueLabel = new Label { Text = "0/38 XP", MouseFilter = Control.MouseFilterEnum.Ignore };
        _xpValueLabel.AddThemeFontSizeOverride("font_size", 12);
        _xpValueLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.90f, 0.98f));
        xpRow.AddChild(_xpValueLabel);
    }

    private void BuildSavePanel(Control root)
    {
        _savePanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            GrowHorizontal = Control.GrowDirection.Begin,
            GrowVertical = Control.GrowDirection.End
        };
        _savePanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _savePanel.OffsetLeft = -18;
        _savePanel.OffsetTop = 10;
        _savePanel.OffsetRight = -18;
        _savePanel.OffsetBottom = 50;
        _savePanel.CustomMinimumSize = new Vector2(0, 40);
        _savePanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.048f, 0.082f, 0.90f),
            GothicUiTheme.AntiqueBronze,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        root.AddChild(_savePanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 4);
        margin.AddThemeConstantOverride("margin_bottom", 4);
        _savePanel.AddChild(margin);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        margin.AddChild(box);

        var actionRow = new HBoxContainer();
        actionRow.AddThemeConstantOverride("separation", 5);
        box.AddChild(actionRow);

        // Sleek 4-button commercial utility strip (Archives | Audio | Fullscreen | Pause) — New Run, Quick Save & Main Menu live safely inside the dropdown & Pause Menu!
        _buildBtn = AddToolbarButton(actionRow, string.Empty, OnToggleBuildCodex);
        _slotsToggleBtn = AddToolbarButton(actionRow, string.Empty, OnToggleSlotsPressed);
        _muteBtn = AddToolbarButton(actionRow, string.Empty, OnToggleMutePressed);
        _fullscreenBtn = AddToolbarButton(actionRow, string.Empty, OnToggleFullscreenPressed);
        _pauseBtn = AddToolbarButton(actionRow, string.Empty, OnTogglePausePressed);

        _slotsDivider = new HSeparator { Visible = false };
        box.AddChild(_slotsDivider);

        _slotsBox = new VBoxContainer { Visible = false };
        _slotsBox.AddThemeConstantOverride("separation", 5);
        box.AddChild(_slotsBox);

        _autoSaveBtn = AddButton(_slotsBox, string.Empty, OnAutoSavePressed);
        _autoSaveBtn.Visible = false;
    }

    private void OnToggleSlotsPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        _slotsExpanded = !_slotsExpanded;
        _slotsDivider.Visible = _slotsExpanded;
        _slotsBox.Visible = _slotsExpanded;
        _savePanel.OffsetBottom = _slotsExpanded ? 268 : 50;
        _slotsToggleBtn.Text = Match3Loc.FormatForPlatform($"{Match3Loc.Tr(_lang, "hud.slots")} {(_slotsExpanded ? "▴" : "▾")}");
    }

    private void OnToggleMutePressed()
    {
        Match3AudioManager.IsMuted = !Match3AudioManager.IsMuted;
        _muteBtn.Text = Match3Loc.Tr(_lang, Match3AudioManager.IsMuted ? "hud.sfx_off" : "hud.sfx_on");
        if (!Match3AudioManager.IsMuted)
            Match3AudioManager.Play(Match3Sfx.UiClick);
    }

    private void OnToggleFullscreenPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        var isFull = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(isFull ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        RefreshFullscreenButtonLabel();
    }

    private void OnToggleBgmPressed()
    {
        Match3AudioManager.IsBgmMuted = !Match3AudioManager.IsBgmMuted;
        _pauseBgmBtn.Text = Match3Loc.Tr(_lang, Match3AudioManager.IsBgmMuted ? "pause.bgm_off" : "pause.bgm_on");
        Match3AudioManager.Play(Match3Sfx.UiClick);
    }

    private void RefreshFullscreenButtonLabel()
    {
        var isFull = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        _fullscreenBtn.Text = Match3Loc.Tr(_lang, isFull ? "hud.windowed" : "hud.fullscreen");
    }

    /// <inheritdoc />
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 })
        {
            OnToggleFullscreenPressed();
            GetViewport().SetInputAsHandled();
        }
    }

    private void BuildActiveSkillBar(Control root)
    {
        _skillBarPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            GrowHorizontal = Control.GrowDirection.End,
            GrowVertical = Control.GrowDirection.Begin
        };
        _skillBarPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _skillBarPanel.OffsetLeft = 18;
        _skillBarPanel.OffsetTop = -50;
        _skillBarPanel.OffsetRight = 18;
        _skillBarPanel.OffsetBottom = -10;
        _skillBarPanel.CustomMinimumSize = new Vector2(0, 40);
        _skillBarPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.048f, 0.082f, 0.88f),
            GothicUiTheme.AntiqueBronze,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        root.AddChild(_skillBarPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        _skillBarPanel.AddChild(margin);

        _skillBarBox = new HBoxContainer();
        _skillBarBox.AddThemeConstantOverride("separation", 8);
        margin.AddChild(_skillBarBox);
    }

    private void BuildMercSynergyBar(Control root)
    {
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            GrowHorizontal = Control.GrowDirection.Begin
        };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        panel.OffsetLeft = -18;
        panel.OffsetTop = -50;
        panel.OffsetRight = -18;
        panel.OffsetBottom = -10;
        panel.CustomMinimumSize = new Vector2(0, 40);
        panel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.048f, 0.082f, 0.88f),
            GothicUiTheme.AntiqueBronze,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        root.AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 9);
        margin.AddThemeConstantOverride("margin_bottom", 9);
        panel.AddChild(margin);

        _synergyBarLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.Off,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _synergyBarLabel.AddThemeFontSizeOverride("normal_font_size", 14);
        _synergyBarLabel.AddThemeFontSizeOverride("bold_font_size", 14);
        _synergyBarLabel.AddThemeColorOverride("default_color", GothicUiTheme.ParchmentIvory);
        margin.AddChild(_synergyBarLabel);
        // Mercenaries are now unified inside the Cathedral Vanguard talent line — hide legacy mercenary counter bar!
        panel.Visible = false;
    }

    private void BuildTargetingBanner(Control root)
    {
        _targetingPanel = new PanelContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _targetingPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _targetingPanel.OffsetLeft = 20;
        _targetingPanel.OffsetRight = 680;
        _targetingPanel.OffsetTop = -62;
        _targetingPanel.OffsetBottom = -14;
        _targetingPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.05f, 0.14f, 0.22f, 0.94f),
            new Color(0.42f, 0.92f, 1.0f),
            borderWidth: 2,
            cornerRadius: 3,
            shadowSize: 10,
            shadowColor: new Color(0.20f, 0.65f, 0.95f, 0.35f)));
        root.AddChild(_targetingPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        _targetingPanel.AddChild(margin);

        _targetingBanner = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _targetingBanner.AddThemeFontSizeOverride("font_size", 17);
        _targetingBanner.AddThemeColorOverride("font_color", new Color(0.75f, 0.97f, 1.0f));
        margin.AddChild(_targetingBanner);
    }

    private void BuildShopOverlay(Control root)
    {
        // Unobstructed pass-through container so the player interacts directly with the 3D beveled plaques inside the open box!
        _shopOverlay = new Control
        {
            Name = "BlackMarketShopOverlay",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _shopOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_shopOverlay);

        // 1. Ultra-Slim Top Header Ribbon clearing ALL 4 cabinet brass corner hinges cleanly!
        var topPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        topPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        topPanel.OffsetLeft = 110;
        topPanel.OffsetRight = -110;
        topPanel.OffsetTop = 6;
        topPanel.OffsetBottom = 48;
        topPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.032f, 0.054f, 0.90f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        _shopOverlay.AddChild(topPanel);

        var topMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        topMargin.AddThemeConstantOverride("margin_left", 18);
        topMargin.AddThemeConstantOverride("margin_right", 18);
        topMargin.AddThemeConstantOverride("margin_top", 4);
        topMargin.AddThemeConstantOverride("margin_bottom", 4);
        topPanel.AddChild(topMargin);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 18);
        topMargin.AddChild(headerRow);

        _shopTitleLabel = new Label { VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        GothicUiTheme.StyleGildedTitle(_shopTitleLabel, 20, GothicUiTheme.BrightGold);
        headerRow.AddChild(_shopTitleLabel);

        _shopRewardLabel = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _shopRewardLabel.AddThemeFontSizeOverride("font_size", 14);
        _shopRewardLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.84f, 0.72f));
        headerRow.AddChild(_shopRewardLabel);

        _shopGoldLabel = new Label { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        GothicUiTheme.StyleGildedTitle(_shopGoldLabel, 20, new Color(1.0f, 0.84f, 0.30f));
        headerRow.AddChild(_shopGoldLabel);

        // 2. Sleek Compact Gothic Bottom Command Strip (42% slimmer, leaves open 3D cabinet drawers & door bases proudly visible!)
        _shopBottomPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
            GrowVertical = Control.GrowDirection.Begin
        };
        _shopBottomPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        _shopBottomPanel.OffsetLeft = 160;
        _shopBottomPanel.OffsetRight = -160;
        _shopBottomPanel.OffsetTop = -112;
        _shopBottomPanel.OffsetBottom = -10;
        _shopBottomPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.044f, 0.028f, 0.048f, 0.90f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 12));
        _shopOverlay.AddChild(_shopBottomPanel);

        var botMargin = new MarginContainer();
        botMargin.AddThemeConstantOverride("margin_left", 20);
        botMargin.AddThemeConstantOverride("margin_right", 20);
        botMargin.AddThemeConstantOverride("margin_top", 10);
        botMargin.AddThemeConstantOverride("margin_bottom", 10);
        _shopBottomPanel.AddChild(botMargin);

        var botBox = new VBoxContainer();
        botBox.AddThemeConstantOverride("separation", 10);
        botMargin.AddChild(botBox);

        var infoRow = new HBoxContainer();
        infoRow.AddThemeConstantOverride("separation", 16);
        botBox.AddChild(infoRow);

        _shopLoadoutLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        _shopLoadoutLabel.AddThemeFontSizeOverride("normal_font_size", 14);
        _shopLoadoutLabel.AddThemeFontSizeOverride("bold_font_size", 14);
        infoRow.AddChild(_shopLoadoutLabel);

        _shopMercsBox = new HBoxContainer();
        _shopMercsBox.AddThemeConstantOverride("separation", 8);
        infoRow.AddChild(_shopMercsBox);

        // Unified Action Row: Reroll (left) — Centered Blood-Moon Forge CTA (fills center naturally!) — Next Stage (right)
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation", 16);
        botBox.AddChild(footer);

        _shopRerollBtn = new Button { CustomMinimumSize = new Vector2(205, 36) };
        _shopRerollBtn.AddThemeFontOverride("font", Match3Loc.GetDisplaySerifFont());
        GothicUiTheme.ApplyGhostSecondaryButton(_shopRerollBtn, GothicUiTheme.BurnishedGold);
        _shopRerollBtn.Pressed += OnShopRerollPressed;
        footer.AddChild(_shopRerollBtn);

        _shopEvolveBox = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        _shopEvolveBox.AddThemeConstantOverride("separation", 10);
        footer.AddChild(_shopEvolveBox);

        _shopNextBtn = new Button { CustomMinimumSize = new Vector2(220, 36) };
        GothicUiTheme.ApplyCrimsonPrimaryButton(_shopNextBtn);
        _shopNextBtn.Pressed += OnShopNextStagePressed;
        footer.AddChild(_shopNextBtn);
    }

    private void BuildPrepOverlay(Control root)
    {
        _prepOverlay = new ColorRect
        {
            Name = "PreRunThemeBanOverlay",
            Color = new Color(0.014f, 0.009f, 0.022f, 0.72f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _prepOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_prepOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _prepOverlay.AddChild(center);

        // Outer bound leather-walnut & burnished-gold Grimoire Folio frame
        var outerFrame = new PanelContainer { CustomMinimumSize = new Vector2(1188, 692) };
        outerFrame.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.092f, 0.038f, 0.044f, 0.98f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 8,
            shadowSize: 34,
            shadowColor: new Color(0f, 0f, 0f, 0.90f)));
        center.AddChild(outerFrame);

        var outerPad = new MarginContainer();
        outerPad.AddThemeConstantOverride("margin_left", 7);
        outerPad.AddThemeConstantOverride("margin_right", 7);
        outerPad.AddThemeConstantOverride("margin_top", 7);
        outerPad.AddThemeConstantOverride("margin_bottom", 7);
        outerFrame.AddChild(outerPad);

        var innerFolio = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        innerFolio.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.044f, 0.026f, 0.048f, 0.98f),
            new Color(0.66f, 0.49f, 0.25f, 0.78f),
            borderWidth: 1,
            cornerRadius: 5,
            shadowSize: 0));
        outerPad.AddChild(innerFolio);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 22);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        innerFolio.AddChild(margin);

        var rootBox = new VBoxContainer();
        rootBox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(rootBox);

        // Ceremonial Grimoire Crest Header
        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 3);
        rootBox.AddChild(headerBox);

        var titleBand = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        titleBand.AddThemeConstantOverride("separation", 14);
        headerBox.AddChild(titleBand);

        var flL = new Label { Text = Match3Loc.FormatForPlatform("✦ ───") };
        flL.AddThemeFontSizeOverride("font_size", 13);
        flL.AddThemeColorOverride("font_color", new Color(0.84f, 0.66f, 0.34f, 0.85f));
        titleBand.AddChild(flL);

        _prepTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_prepTitleLabel, 25, GothicUiTheme.BrightGold);
        titleBand.AddChild(_prepTitleLabel);

        var flR = new Label { Text = Match3Loc.FormatForPlatform("─── ✦") };
        flR.AddThemeFontSizeOverride("font_size", 13);
        flR.AddThemeColorOverride("font_color", new Color(0.84f, 0.66f, 0.34f, 0.85f));
        titleBand.AddChild(flR);

        _prepSubLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _prepSubLabel.AddThemeFontSizeOverride("font_size", 13);
        _prepSubLabel.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        headerBox.AddChild(_prepSubLabel);

        rootBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.76f, 0.58f, 0.28f, 0.48f)
        });

        // Two-Page Open Grimoire Spread (Left Illustrated Relic Cards | Center Spine | Right Illuminated Inspector)
        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", 12);
        rootBox.AddChild(columns);

        var leftCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.62f };
        leftCol.AddThemeConstantOverride("separation", 7);
        columns.AddChild(leftCol);

        _prepActiveCoreTitle = new Label();
        _prepActiveCoreTitle.AddThemeFontSizeOverride("font_size", 13);
        _prepActiveCoreTitle.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
        leftCol.AddChild(_prepActiveCoreTitle);

        _prepActiveCoreBox = new GridContainer { Columns = 3 };
        _prepActiveCoreBox.AddThemeConstantOverride("h_separation", 8);
        _prepActiveCoreBox.AddThemeConstantOverride("v_separation", 8);
        leftCol.AddChild(_prepActiveCoreBox);

        _prepActiveSupportTitle = new Label();
        _prepActiveSupportTitle.AddThemeFontSizeOverride("font_size", 13);
        _prepActiveSupportTitle.AddThemeColorOverride("font_color", new Color(0.68f, 0.88f, 0.98f));
        leftCol.AddChild(_prepActiveSupportTitle);

        _prepActiveSupportBox = new GridContainer { Columns = 2 };
        _prepActiveSupportBox.AddThemeConstantOverride("h_separation", 8);
        _prepActiveSupportBox.AddThemeConstantOverride("v_separation", 7);
        leftCol.AddChild(_prepActiveSupportBox);

        leftCol.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.68f, 0.24f, 0.26f, 0.42f)
        });

        _prepBannedTitle = new Label();
        _prepBannedTitle.AddThemeFontSizeOverride("font_size", 13);
        _prepBannedTitle.AddThemeColorOverride("font_color", new Color(0.92f, 0.42f, 0.44f));
        leftCol.AddChild(_prepBannedTitle);

        _prepBannedBox = new GridContainer { Columns = 3 };
        _prepBannedBox.AddThemeConstantOverride("h_separation", 8);
        _prepBannedBox.AddThemeConstantOverride("v_separation", 7);
        leftCol.AddChild(_prepBannedBox);

        // Sculpted Book-Spine Gutter separating Left War-Table Cards from Right Illuminated Folio
        var spine = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(12, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        spine.AddThemeConstantOverride("separation", 10);
        columns.AddChild(spine);
        spine.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.72f, 0.54f, 0.26f, 0.46f)
        });
        var spineStar = new Label { Text = Match3Loc.FormatForPlatform("✦"), HorizontalAlignment = HorizontalAlignment.Center };
        spineStar.AddThemeFontSizeOverride("font_size", 12);
        spineStar.AddThemeColorOverride("font_color", GothicUiTheme.BurnishedGold);
        spine.AddChild(spineStar);
        spine.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.72f, 0.54f, 0.26f, 0.46f)
        });

        // Right Folio: Structured Illuminated Grimoire Theme Inspector
        var detailPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.0f
        };
        detailPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.032f, 0.020f, 0.042f, 0.96f),
            new Color(0.58f, 0.44f, 0.24f, 0.72f),
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 0));
        columns.AddChild(detailPanel);

        var detailMargin = new MarginContainer();
        detailMargin.AddThemeConstantOverride("margin_left", 14);
        detailMargin.AddThemeConstantOverride("margin_right", 12);
        detailMargin.AddThemeConstantOverride("margin_top", 12);
        detailMargin.AddThemeConstantOverride("margin_bottom", 10);
        detailPanel.AddChild(detailMargin);

        var detailScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        detailMargin.AddChild(detailScroll);

        _prepInspectorBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _prepInspectorBox.AddThemeConstantOverride("separation", 8);
        detailScroll.AddChild(_prepInspectorBox);

        rootBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.76f, 0.58f, 0.28f, 0.38f)
        });

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 24);
        rootBox.AddChild(footer);

        _prepRerollBtn = new Button { CustomMinimumSize = new Vector2(248, 40) };
        GothicUiTheme.ApplyGhostSecondaryButton(_prepRerollBtn, GothicUiTheme.BurnishedGold);
        _prepRerollBtn.Pressed += OnPrepRerollPressed;
        footer.AddChild(_prepRerollBtn);

        _prepBeginBtn = new Button { CustomMinimumSize = new Vector2(268, 42) };
        GothicUiTheme.ApplyCrimsonPrimaryButton(_prepBeginBtn);
        _prepBeginBtn.Pressed += OnPrepBeginPressed;
        footer.AddChild(_prepBeginBtn);
    }

    private void RebuildPrepBoard(ThemeBanState bans, string homeThemeId, bool isDaily)
    {
        var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);
        _prepTitleLabel.Text = Match3Loc.Tr(_lang, "prep.title");
        _prepSubLabel.Text = Match3Loc.Tr(_lang, "prep.sub");
        _prepActiveCoreTitle.Text = Match3Loc.Tr(_lang, "prep.active_core");
        _prepActiveSupportTitle.Text = Match3Loc.Tr(_lang, "prep.active_support");
        _prepBannedTitle.Text = Match3Loc.Tr(_lang, "prep.banned");
        _prepBeginBtn.Text = Match3Loc.Tr(_lang, "prep.begin");

        if (isDaily)
        {
            _prepRerollBtn.Text = Match3Loc.Tr(_lang, "prep.daily_locked");
            _prepRerollBtn.Disabled = true;
        }
        else if (bans.RerollsRemaining > 0)
        {
            _prepRerollBtn.Text = Match3Loc.Tr(_lang, "prep.reroll");
            _prepRerollBtn.Disabled = false;
        }
        else
        {
            _prepRerollBtn.Text = Match3Loc.Tr(_lang, "prep.reroll_done");
            _prepRerollBtn.Disabled = true;
        }

        foreach (var c in _prepActiveCoreBox.GetChildren()) c.QueueFree();
        foreach (var c in _prepActiveSupportBox.GetChildren()) c.QueueFree();
        foreach (var c in _prepBannedBox.GetChildren()) c.QueueFree();
        foreach (var c in _prepInspectorBox.GetChildren()) c.QueueFree();

        foreach (var theme in TalentCatalog.AllThemes)
        {
            var isBanned = bans.IsThemeBanned(theme.Id);
            var isHome = string.Equals(theme.Id, homeThemeId, StringComparison.Ordinal);
            var isSelected = string.Equals(theme.Id, _selectedPrepThemeId, StringComparison.Ordinal);
            var card = BuildPrepThemeMedallionCard(theme, isEn, isBanned, isHome, isSelected);
            if (isBanned)
                _prepBannedBox.AddChild(card);
            else if (theme.Category == ThemeCategory.Core)
                _prepActiveCoreBox.AddChild(card);
            else
                _prepActiveSupportBox.AddChild(card);
        }

        BuildPrepThemeInspector(bans, homeThemeId, isEn);
    }

    private Button BuildPrepThemeMedallionCard(
        TalentThemeDefinition theme,
        bool isEn,
        bool isBanned,
        bool isHome,
        bool isSelected)
    {
        var accent = Color.FromHtml(theme.AccentHex);
        var bgCol = isSelected
            ? (isBanned ? new Color(0.24f, 0.058f, 0.082f, 0.98f) : new Color(0.145f, 0.088f, 0.165f, 0.98f))
            : (isBanned ? new Color(0.105f, 0.028f, 0.044f, 0.92f) : new Color(0.068f, 0.046f, 0.088f, 0.94f));
        var borderCol = isSelected
            ? GothicUiTheme.BrightGold
            : (isBanned ? new Color(0.62f, 0.18f, 0.22f, 0.80f) : accent.Darkened(0.18f));

        var normStyle = GothicUiTheme.CreatePanelBox(bgCol, borderCol, borderWidth: isSelected ? 2 : 1, cornerRadius: 5, shadowSize: isSelected ? 8 : 3);
        normStyle.BorderWidthLeft = isSelected ? 3 : 3;
        normStyle.BorderColor = isSelected ? GothicUiTheme.BrightGold : (isBanned ? new Color(0.72f, 0.18f, 0.22f, 0.88f) : accent);
        var hovStyle = (StyleBoxFlat)normStyle.Duplicate();
        hovStyle.BgColor = bgCol.Lightened(0.08f);
        hovStyle.BorderColor = GothicUiTheme.BrightGold;

        var cardHeight = isBanned ? 50 : (theme.Category == ThemeCategory.Core ? 66 : 54);
        var btn = new Button
        {
            Text = string.Empty,
            CustomMinimumSize = new Vector2(0, cardHeight),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        btn.AddThemeStyleboxOverride("normal", normStyle);
        btn.AddThemeStyleboxOverride("hover", hovStyle);
        btn.AddThemeStyleboxOverride("pressed", normStyle);
        btn.AddThemeStyleboxOverride("focus", hovStyle);

        var capturedId = theme.Id;
        btn.Pressed += () =>
        {
            _selectedPrepThemeId = capturedId;
            _renderedPrepKey = string.Empty;
            Match3AudioManager.Play(Match3Sfx.UiClick, 1.06f);
        };

        var pad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        pad.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        pad.AddThemeConstantOverride("margin_left", 9);
        pad.AddThemeConstantOverride("margin_right", 9);
        pad.AddThemeConstantOverride("margin_top", 5);
        pad.AddThemeConstantOverride("margin_bottom", 5);
        btn.AddChild(pad);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 9);
        pad.AddChild(row);

        var iconPx = isBanned ? 28 : (theme.Category == ThemeCategory.Core ? 42 : 34);
        var iconTex = GothicCharacterFactory.LoadSpriteTexture(theme.IconKey);
        if (iconTex is not null)
        {
            var iconRect = new TextureRect
            {
                Texture = iconTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(iconPx, iconPx),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Modulate = isBanned ? new Color(0.56f, 0.40f, 0.44f, 0.72f) : Colors.White,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            row.AddChild(iconRect);
        }

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        textCol.AddThemeConstantOverride("separation", 1);
        row.AddChild(textCol);

        var topLine = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        topLine.AddThemeConstantOverride("separation", 5);
        textCol.AddChild(topLine);

        var nameLbl = new Label
        {
            Text = isEn ? theme.NameEn : theme.NameZh,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        nameLbl.AddThemeFontSizeOverride("font_size", isBanned ? 12 : 13);
        nameLbl.AddThemeColorOverride("font_color", isSelected
            ? GothicUiTheme.BrightGold
            : (isBanned ? new Color(0.76f, 0.52f, 0.56f) : GothicUiTheme.ParchmentIvory));
        topLine.AddChild(nameLbl);

        if (isHome && !isBanned)
        {
            var homeBadge = new Label
            {
                Text = isEn ? "★ HOME" : "★ 本命",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            homeBadge.AddThemeFontSizeOverride("font_size", 11);
            homeBadge.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
            topLine.AddChild(homeBadge);
        }
        else if (isBanned)
        {
            var sealBadge = new Label
            {
                Text = isEn ? "✕ SEALED" : "✕ 封印",
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            sealBadge.AddThemeFontSizeOverride("font_size", 11);
            sealBadge.AddThemeColorOverride("font_color", new Color(0.95f, 0.34f, 0.38f));
            topLine.AddChild(sealBadge);
        }

        if (!isBanned)
        {
            var sumLbl = new Label
            {
                Text = isEn ? theme.SummaryEn : theme.SummaryZh,
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            sumLbl.AddThemeFontSizeOverride("font_size", 11);
            sumLbl.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
            textCol.AddChild(sumLbl);
        }

        return btn;
    }

    private void BuildPrepThemeInspector(ThemeBanState bans, string homeThemeId, bool isEn)
    {
        var selected = TalentCatalog.FindTheme(_selectedPrepThemeId) ?? TalentCatalog.AllThemes[0];
        var accent = Color.FromHtml(selected.AccentHex);
        var isBanned = bans.IsThemeBanned(selected.Id);
        var isHome = string.Equals(selected.Id, homeThemeId, StringComparison.Ordinal);

        // 1. Illuminated Theme Header with 52×52 Relic Medallion
        var hdrRow = new HBoxContainer();
        hdrRow.AddThemeConstantOverride("separation", 12);
        _prepInspectorBox.AddChild(hdrRow);

        var iconTex = GothicCharacterFactory.LoadSpriteTexture(selected.IconKey);
        if (iconTex is not null)
        {
            hdrRow.AddChild(new TextureRect
            {
                Texture = iconTex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(52, 52),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                Modulate = isBanned ? new Color(0.62f, 0.44f, 0.48f, 0.85f) : Colors.White
            });
        }

        var hdrText = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        hdrText.AddThemeConstantOverride("separation", 2);
        hdrRow.AddChild(hdrText);

        var titleRow = new HBoxContainer();
        titleRow.AddThemeConstantOverride("separation", 8);
        hdrText.AddChild(titleRow);

        var selTitle = new Label { Text = isEn ? selected.NameEn : selected.NameZh };
        GothicUiTheme.StyleGildedTitle(selTitle, 19, isBanned ? new Color(0.92f, 0.48f, 0.50f) : accent);
        titleRow.AddChild(selTitle);

        var statusLbl = new Label
        {
            Text = isBanned
                ? (isEn ? "✕ WAX-SEALED" : "✕ 本局血蜡封印")
                : (isHome ? (isEn ? "★ CLASS HOME" : "★ 职业本命") : (isEn ? "✓ ACTIVE" : "✓ 本局激活")),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
        };
        statusLbl.AddThemeFontSizeOverride("font_size", 11);
        statusLbl.AddThemeColorOverride("font_color", isBanned
            ? new Color(0.98f, 0.36f, 0.40f)
            : (isHome ? GothicUiTheme.BrightGold : new Color(0.48f, 0.90f, 0.64f)));
        titleRow.AddChild(statusLbl);

        var selSub = new Label { Text = isEn ? selected.SummaryEn : selected.SummaryZh, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        selSub.AddThemeFontSizeOverride("font_size", 12);
        selSub.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        hdrText.AddChild(selSub);

        _prepInspectorBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(accent.R, accent.G, accent.B, 0.35f)
        });

        // 2. Structured Tiered Progression Line Sub-Cards (Lv.1 -> Lv.5 / Lv.3)
        var themeNodes = TalentCatalog.GetNodesInTheme(selected.Id);
        var lineGroups = themeNodes.Where(static n => !n.IsStandalone).GroupBy(static n => n.LineId!);
        foreach (var grp in lineGroups)
        {
            var ordered = grp.OrderBy(static n => n.Tier).ToList();
            var lineCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            lineCard.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                new Color(0.056f, 0.036f, 0.072f, 0.92f),
                new Color(0.62f, 0.48f, 0.26f, 0.45f),
                borderWidth: 1,
                cornerRadius: 4,
                shadowSize: 0));
            _prepInspectorBox.AddChild(lineCard);

            var lm = new MarginContainer();
            lm.AddThemeConstantOverride("margin_left", 10);
            lm.AddThemeConstantOverride("margin_right", 10);
            lm.AddThemeConstantOverride("margin_top", 6);
            lm.AddThemeConstantOverride("margin_bottom", 7);
            lineCard.AddChild(lm);

            var lbox = new VBoxContainer();
            lbox.AddThemeConstantOverride("separation", 3);
            lm.AddChild(lbox);

            var lineHdr = new Label
            {
                Text = isEn
                    ? $"{ordered[0].NameEn}  ·  Lv.1 → Lv.{ordered.Count}"
                    : $"{ordered[0].NameZh}  ·  1 → {ordered.Count} 阶递进"
            };
            lineHdr.AddThemeFontSizeOverride("font_size", 12);
            lineHdr.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
            lbox.AddChild(lineHdr);

            foreach (var n in ordered)
            {
                var stepRow = new HBoxContainer();
                stepRow.AddThemeConstantOverride("separation", 6);
                lbox.AddChild(stepRow);

                var tierCol = n.Rarity == AugmentRarity.Prismatic
                    ? new Color(0.92f, 0.58f, 1.0f)
                    : (n.Rarity == AugmentRarity.Gold ? GothicUiTheme.BrightGold : new Color(0.82f, 0.84f, 0.92f));
                var badge = new Label { Text = $"Lv.{n.Tier}", CustomMinimumSize = new Vector2(30, 0) };
                badge.AddThemeFontSizeOverride("font_size", 11);
                badge.AddThemeColorOverride("font_color", tierCol);
                stepRow.AddChild(badge);

                var desc = new Label
                {
                    Text = isEn ? $"{n.NameEn} — {n.DescEn}" : $"{n.NameZh}：{n.DescZh}",
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                desc.AddThemeFontSizeOverride("font_size", 11);
                desc.AddThemeColorOverride("font_color", n.Tier == ordered.Count ? tierCol : GothicUiTheme.ParchmentIvory);
                stepRow.AddChild(desc);
            }
        }

        // 3. Standalone Perks Card
        var perks = themeNodes.Where(static n => n.IsStandalone).ToList();
        if (perks.Count > 0)
        {
            var perkCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            perkCard.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                new Color(0.048f, 0.034f, 0.066f, 0.90f),
                new Color(0.42f, 0.62f, 0.78f, 0.40f),
                borderWidth: 1,
                cornerRadius: 4,
                shadowSize: 0));
            _prepInspectorBox.AddChild(perkCard);

            var pm = new MarginContainer();
            pm.AddThemeConstantOverride("margin_left", 10);
            pm.AddThemeConstantOverride("margin_right", 10);
            pm.AddThemeConstantOverride("margin_top", 6);
            pm.AddThemeConstantOverride("margin_bottom", 7);
            perkCard.AddChild(pm);

            var pbox = new VBoxContainer();
            pbox.AddThemeConstantOverride("separation", 3);
            pm.AddChild(pbox);

            var pHdr = new Label { Text = isEn ? "◆ Unique Perks (1/1)" : "◆ 专属专长 (1/1)" };
            pHdr.AddThemeFontSizeOverride("font_size", 12);
            pHdr.AddThemeColorOverride("font_color", new Color(0.62f, 0.88f, 1.0f));
            pbox.AddChild(pHdr);

            foreach (var p in perks)
            {
                var pCol = p.Rarity == AugmentRarity.Prismatic
                    ? new Color(0.92f, 0.58f, 1.0f)
                    : (p.Rarity == AugmentRarity.Gold ? GothicUiTheme.BrightGold : GothicUiTheme.ParchmentIvory);
                var pl = new Label
                {
                    Text = isEn ? $"• {p.NameEn}: {p.DescEn}" : $"• {p.NameZh}：{p.DescZh}",
                    AutowrapMode = TextServer.AutowrapMode.WordSmart
                };
                pl.AddThemeFontSizeOverride("font_size", 11);
                pl.AddThemeColorOverride("font_color", pCol);
                pbox.AddChild(pl);
            }
        }
    }

    private void OnPrepRerollPressed()
    {
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        if (battle is null)
            return;
        battle.InvokeStrategy(Match3Keys.BattlePrepRerollBansActive);
        Match3AudioManager.Play(Match3Sfx.BanReroll, 1.0f);
    }

    private void OnPrepBeginPressed()
    {
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        if (battle is null)
            return;
        battle.InvokeStrategy(Match3Keys.BattlePrepConfirmActive);
        Match3AudioManager.Play(Match3Sfx.BoxOpen, 1.05f);
    }

    private void BuildDraftOverlay(Control root)
    {
        _draftOverlay = new ColorRect
        {
            Name = "AugmentDraftOverlay",
            Color = new Color(0.025f, 0.020f, 0.050f, 0.86f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _draftOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_draftOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _draftOverlay.AddChild(center);

        var wrapper = new VBoxContainer();
        wrapper.AddThemeConstantOverride("separation", 48);
        center.AddChild(wrapper);

        var headerCenter = new CenterContainer();
        wrapper.AddChild(headerCenter);

        // Ornate Gothic wrought-brass & obsidian-damask cathedral escutcheon framing the Draft Header cleanly on Desktop & WebGL2!
        var headerBanner = new PanelContainer { CustomMinimumSize = new Vector2(660, 108) };
        headerBanner.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.058f, 0.034f, 0.072f, 0.96f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 6,
            shadowSize: 16));
        headerCenter.AddChild(headerBanner);

        var headerMargin = new MarginContainer();
        headerMargin.AddThemeConstantOverride("margin_left", 32);
        headerMargin.AddThemeConstantOverride("margin_right", 32);
        headerMargin.AddThemeConstantOverride("margin_top", 12);
        headerMargin.AddThemeConstantOverride("margin_bottom", 12);
        headerBanner.AddChild(headerMargin);

        var headerBlock = new VBoxContainer();
        headerBlock.AddThemeConstantOverride("separation", 2);
        headerMargin.AddChild(headerBlock);

        _draftHeaderLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_draftHeaderLabel, 28, GothicUiTheme.BrightGold);
        headerBlock.AddChild(_draftHeaderLabel);

        _draftSubtitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _draftSubtitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _draftSubtitleLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.86f, 0.74f));
        headerBlock.AddChild(_draftSubtitleLabel);

        _draftCardsBox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _draftCardsBox.AddThemeConstantOverride("separation", 24);
        wrapper.AddChild(_draftCardsBox);
    }

    private void BuildSettlementOverlay(Control root)
    {
        _settlementOverlay = new ColorRect
        {
            Name = "SettlementOverlay",
            Color = new Color(0.010f, 0.005f, 0.014f, 0.90f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _settlementOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_settlementOverlay);

        var screenMargin = new MarginContainer();
        screenMargin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        screenMargin.AddThemeConstantOverride("margin_left", 44);
        screenMargin.AddThemeConstantOverride("margin_right", 44);
        screenMargin.AddThemeConstantOverride("margin_top", 26);
        screenMargin.AddThemeConstantOverride("margin_bottom", 26);
        _settlementOverlay.AddChild(screenMargin);

        _settlementOuterFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _settlementOuterFrame.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.095f, 0.038f, 0.042f, 0.99f),
            new Color(0.92f, 0.72f, 0.36f, 0.98f),
            borderWidth: 2,
            cornerRadius: 10,
            shadowSize: 40,
            shadowColor: new Color(0.0f, 0.0f, 0.0f, 0.92f)));
        screenMargin.AddChild(_settlementOuterFrame);

        var outerPad = new MarginContainer();
        outerPad.AddThemeConstantOverride("margin_left", 8);
        outerPad.AddThemeConstantOverride("margin_right", 8);
        outerPad.AddThemeConstantOverride("margin_top", 8);
        outerPad.AddThemeConstantOverride("margin_bottom", 8);
        _settlementOuterFrame.AddChild(outerPad);

        _settlementInnerFrame = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _settlementInnerFrame.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.045f, 0.022f, 0.032f, 0.98f),
            new Color(0.68f, 0.50f, 0.26f, 0.86f),
            borderWidth: 1,
            cornerRadius: 6));
        outerPad.AddChild(_settlementInnerFrame);

        var innerMargin = new MarginContainer();
        innerMargin.AddThemeConstantOverride("margin_left", 30);
        innerMargin.AddThemeConstantOverride("margin_right", 30);
        innerMargin.AddThemeConstantOverride("margin_top", 20);
        innerMargin.AddThemeConstantOverride("margin_bottom", 20);
        _settlementInnerFrame.AddChild(innerMargin);

        var rootVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rootVBox.AddThemeConstantOverride("separation", 12);
        innerMargin.AddChild(rootVBox);

        // ── Header Band ───────────────────────────────────────────────────
        var headerVBox = new VBoxContainer();
        headerVBox.AddThemeConstantOverride("separation", 4);
        rootVBox.AddChild(headerVBox);

        var titleRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        titleRow.AddThemeConstantOverride("separation", 16);
        headerVBox.AddChild(titleRow);

        var flL = new Label { Text = Match3Loc.FormatForPlatform("❖ ───") };
        flL.AddThemeFontSizeOverride("font_size", 16);
        flL.AddThemeColorOverride("font_color", new Color(0.86f, 0.68f, 0.34f, 0.85f));
        titleRow.AddChild(flL);

        _settlementTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_settlementTitleLabel, 34, GothicUiTheme.BrightGold);
        titleRow.AddChild(_settlementTitleLabel);

        var flR = new Label { Text = Match3Loc.FormatForPlatform("─── ❖") };
        flR.AddThemeFontSizeOverride("font_size", 16);
        flR.AddThemeColorOverride("font_color", new Color(0.86f, 0.68f, 0.34f, 0.85f));
        titleRow.AddChild(flR);

        _settlementSubLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _settlementSubLabel.AddThemeFontSizeOverride("font_size", 14);
        _settlementSubLabel.AddThemeColorOverride("font_color", new Color(0.86f, 0.80f, 0.70f));
        headerVBox.AddChild(_settlementSubLabel);

        _settlementUnlockPanel = new PanelContainer
        {
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
        };
        _settlementUnlockPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.24f, 0.068f, 0.092f, 0.96f),
            new Color(1.0f, 0.84f, 0.38f, 0.98f),
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 12,
            shadowColor: new Color(0.95f, 0.62f, 0.18f, 0.35f)));
        headerVBox.AddChild(_settlementUnlockPanel);

        var unlockPad = new MarginContainer();
        unlockPad.AddThemeConstantOverride("margin_left", 18);
        unlockPad.AddThemeConstantOverride("margin_right", 18);
        unlockPad.AddThemeConstantOverride("margin_top", 5);
        unlockPad.AddThemeConstantOverride("margin_bottom", 5);
        _settlementUnlockPanel.AddChild(unlockPad);

        _settlementUnlockLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_settlementUnlockLabel, 14, GothicUiTheme.BrightGold);
        unlockPad.AddChild(_settlementUnlockLabel);

        rootVBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.82f, 0.64f, 0.32f, 0.45f)
        });

        // ── Two-Column Body: Left Talent Lineage | Right Chronicle & Rolling Score ──
        var splitBody = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        splitBody.AddThemeConstantOverride("separation", 22);
        rootVBox.AddChild(splitBody);

        // LEFT COLUMN: Acquired Talent Lines (1 line per row with Theme Icon + Connector Bar + Calligraphic Numerals)
        var leftPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 1.28f
        };
        leftPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.032f, 0.018f, 0.028f, 0.90f),
            new Color(0.56f, 0.42f, 0.22f, 0.65f),
            borderWidth: 1,
            cornerRadius: 6));
        splitBody.AddChild(leftPanel);

        var leftMargin = new MarginContainer();
        leftMargin.AddThemeConstantOverride("margin_left", 18);
        leftMargin.AddThemeConstantOverride("margin_right", 18);
        leftMargin.AddThemeConstantOverride("margin_top", 14);
        leftMargin.AddThemeConstantOverride("margin_bottom", 14);
        leftPanel.AddChild(leftMargin);

        var leftVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        leftVBox.AddThemeConstantOverride("separation", 10);
        leftMargin.AddChild(leftVBox);

        _settlementTalentsHeader = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_settlementTalentsHeader, 17, GothicUiTheme.BurnishedGold);
        leftVBox.AddChild(_settlementTalentsHeader);

        var linesScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        leftVBox.AddChild(linesScroll);

        _settlementLinesBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _settlementLinesBox.AddThemeConstantOverride("separation", 8);
        linesScroll.AddChild(_settlementLinesBox);

        // RIGHT COLUMN: Animated Rolling Score Medallion + 2x4 Run Statistics Grid
        var rightPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = 0.92f
        };
        rightPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.032f, 0.018f, 0.028f, 0.90f),
            new Color(0.56f, 0.42f, 0.22f, 0.65f),
            borderWidth: 1,
            cornerRadius: 6));
        splitBody.AddChild(rightPanel);

        var rightMargin = new MarginContainer();
        rightMargin.AddThemeConstantOverride("margin_left", 18);
        rightMargin.AddThemeConstantOverride("margin_right", 18);
        rightMargin.AddThemeConstantOverride("margin_top", 14);
        rightMargin.AddThemeConstantOverride("margin_bottom", 14);
        rightPanel.AddChild(rightMargin);

        var rightVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rightVBox.AddThemeConstantOverride("separation", 12);
        rightMargin.AddChild(rightVBox);

        _settlementStatsHeader = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_settlementStatsHeader, 17, GothicUiTheme.BurnishedGold);
        rightVBox.AddChild(_settlementStatsHeader);

        // Hero Animated Rolling Score Pedestal
        var scorePedestal = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        scorePedestal.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.115f, 0.038f, 0.052f, 0.96f),
            new Color(0.96f, 0.78f, 0.36f, 0.94f),
            borderWidth: 2,
            cornerRadius: 8,
            shadowSize: 16,
            shadowColor: new Color(0.75f, 0.48f, 0.12f, 0.28f)));
        rightVBox.AddChild(scorePedestal);

        var scorePad = new MarginContainer();
        scorePad.AddThemeConstantOverride("margin_left", 16);
        scorePad.AddThemeConstantOverride("margin_right", 16);
        scorePad.AddThemeConstantOverride("margin_top", 10);
        scorePad.AddThemeConstantOverride("margin_bottom", 10);
        scorePedestal.AddChild(scorePad);

        var scoreVBox = new VBoxContainer();
        scoreVBox.AddThemeConstantOverride("separation", 2);
        scorePad.AddChild(scoreVBox);

        _settlementScoreCaption = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _settlementScoreCaption.AddThemeFontSizeOverride("font_size", 12);
        _settlementScoreCaption.AddThemeColorOverride("font_color", new Color(0.86f, 0.76f, 0.56f));
        scoreVBox.AddChild(_settlementScoreCaption);

        _settlementScoreValue = new Label
        {
            Text = "0",
            HorizontalAlignment = HorizontalAlignment.Center,
            PivotOffset = new Vector2(180, 26)
        };
        GothicUiTheme.StyleGildedTitle(_settlementScoreValue, 44, GothicUiTheme.BrightGold);
        scoreVBox.AddChild(_settlementScoreValue);

        // 2x4 Run Statistics Grid (Kills, Total Gold, Total XP, Final Level, Best Combo, Stage, Ascension, Talents)
        _settlementStatsGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _settlementStatsGrid.AddThemeConstantOverride("h_separation", 10);
        _settlementStatsGrid.AddThemeConstantOverride("v_separation", 10);
        rightVBox.AddChild(_settlementStatsGrid);

        // ── Footer Action Row (Return to Main Menu + Copy Report — NO Play Again!) ──
        rootVBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.82f, 0.64f, 0.32f, 0.40f)
        });

        var footerRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footerRow.AddThemeConstantOverride("separation", 16);
        rootVBox.AddChild(footerRow);

        _settlementMenuBtn = new Button
        {
            CustomMinimumSize = new Vector2(260, 44)
        };
        GothicUiTheme.ApplyCrimsonPrimaryButton(_settlementMenuBtn);
        _settlementMenuBtn.Pressed += () =>
        {
            Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.96f);
            OnReturnToMenuPressed();
        };
        footerRow.AddChild(_settlementMenuBtn);

        _settlementCopyBtn = new Button
        {
            CustomMinimumSize = new Vector2(168, 44)
        };
        GothicUiTheme.ApplyGhostSecondaryButton(_settlementCopyBtn, new Color(0.90f, 0.76f, 0.46f));
        _settlementCopyBtn.Pressed += OnCopyBuildSummaryPressed;
        footerRow.AddChild(_settlementCopyBtn);
    }

    private static Texture2D? LoadNumeralTexture(int tier)
    {
        if (tier < 1 || tier > 5)
            return null;
        if (_numeralTextures[tier] is not null && GodotObject.IsInstanceValid(_numeralTextures[tier]))
            return _numeralTextures[tier];
        _numeralTextures[tier] = GothicCharacterFactory.LoadSpriteTexture($"numeral_{tier}.png");
        return _numeralTextures[tier];
    }

    private void RebuildSettlementContent(
        Origo.Core.Abstractions.Entity.ISndEntity? battle,
        int score,
        int kills,
        int stage,
        int bestCombo,
        int battleLevel,
        bool isVictory)
    {
        var owned = battle is not null && battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedList) && !ownedList.Items.IsDefault
            ? ownedList.Items
            : [];
        var ascension = battle is not null ? Match3Balance.ClampAscension(EntityDataReader.ReadInt(battle, Match3Keys.BattleAscension, 0)) : 0;
        var totalGoldEarned = battle is not null
            ? Math.Max(EntityDataReader.ReadInt(battle, Match3Keys.BattleGold, 0), EntityDataReader.ReadInt(battle, Match3Keys.BattleTotalGoldEarned, 0))
            : 0;
        var totalXpEarned = battle is not null
            ? Math.Max(EntityDataReader.ReadInt(battle, Match3Keys.BattleXp, 0), EntityDataReader.ReadInt(battle, Match3Keys.BattleTotalXpEarned, 0))
            : 0;

        _ = BuildRunSummary(battle, score, kills, stage, owned.Length, bestCombo, isVictory);

        var sysBb = _entry.Context.State.SystemBlackboard;
        var orreryIntroPending = sysBb.TryGet<bool>(Match3Keys.SystemOrreryIntroPendingKey, out var oip) && oip;
        var key = $"{_lang}|{isVictory}|{score}|{kills}|{stage}|{totalGoldEarned}|{totalXpEarned}|{battleLevel}|{bestCombo}|{ascension}|{owned.Length}|{orreryIntroPending}";
        if (string.Equals(key, _renderedSettlementKey, StringComparison.Ordinal))
            return;
        _renderedSettlementKey = key;

        _settlementTargetScore = Math.Max(0, score);
        var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);

        // Theme colors for Victory (radiant burnished gold) vs Defeat (deep arterial crimson)
        var titleCol = isVictory ? GothicUiTheme.BrightGold : new Color(0.96f, 0.34f, 0.36f);
        GothicUiTheme.StyleGildedTitle(_settlementTitleLabel, 34, titleCol);
        _settlementTitleLabel.Text = Match3Loc.Tr(_lang, isVictory ? "settlement.victory_title" : "settlement.defeat_title");
        _settlementSubLabel.Text = Match3Loc.Tr(_lang, isVictory ? "settlement.victory_sub" : "settlement.defeat_sub");
        _settlementTalentsHeader.Text = Match3Loc.FormatForPlatform(Match3Loc.Tr(_lang, "settlement.talents_header"));
        _settlementStatsHeader.Text = Match3Loc.FormatForPlatform(Match3Loc.Tr(_lang, "settlement.stats_header"));
        _settlementScoreCaption.Text = Match3Loc.Tr(_lang, "settlement.score_label");
        _settlementMenuBtn.Text = Match3Loc.Tr(_lang, "settlement.return_menu");
        if (_copyFeedbackTimer <= 0f)
            _settlementCopyBtn.Text = Match3Loc.Tr(_lang, "summary.copy");

        // Unlock callout pill on Victory
        if (isVictory && orreryIntroPending)
        {
            _settlementUnlockPanel.Visible = true;
            _settlementUnlockLabel.Text = Match3Loc.FormatForPlatform(Match3Loc.Tr(_lang, "settlement.unlocked_orrery"));
        }
        else if (isVictory && ascension < Match3Keys.MaxAscensionLevel)
        {
            _settlementUnlockPanel.Visible = true;
            _settlementUnlockLabel.Text = Match3Loc.FormatForPlatform(string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, "settlement.unlocked_asc"),
                ascension + 1));
        }
        else
        {
            _settlementUnlockPanel.Visible = false;
        }

        // ── LEFT COLUMN: One Tiered Talent Line Per Row with Calligraphic Numerals 1..5 ──
        foreach (var child in _settlementLinesBox.GetChildren())
            child.QueueFree();

        var ownedSet = new HashSet<string>(owned, StringComparer.Ordinal);
        var acquiredLines = new List<(string LineId, string ThemeId, string NameEn, string NameZh, int ReachedTier, int MaxTier)>();
        foreach (var group in TalentCatalog.AllNodes.Where(static n => !n.IsStandalone).GroupBy(static n => n.LineId!, StringComparer.Ordinal))
        {
            var reached = 0;
            TalentNodeDefinition? bestOwned = null;
            TalentNodeDefinition? tier1 = null;
            var maxTier = 0;
            foreach (var node in group)
            {
                if (node.MaxTier > maxTier) maxTier = node.MaxTier;
                if (node.Tier == 1) tier1 = node;
                if (ownedSet.Contains(node.Id) && node.Tier > reached)
                {
                    reached = node.Tier;
                    bestOwned = node;
                }
            }

            if (reached > 0 && (bestOwned ?? tier1) is { } rep)
            {
                var baseNode = tier1 ?? rep;
                var cleanEn = TrimTrailingRomanOne(baseNode.NameEn);
                var cleanZh = TrimTrailingRomanOne(baseNode.NameZh);
                acquiredLines.Add((group.Key, rep.ThemeId, cleanEn, cleanZh, reached, Math.Max(1, maxTier)));
            }
        }

        acquiredLines.Sort((a, b) =>
        {
            var cmp = b.ReachedTier.CompareTo(a.ReachedTier);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.LineId, b.LineId);
        });

        if (acquiredLines.Count == 0)
        {
            var emptyLbl = new Label
            {
                Text = Match3Loc.Tr(_lang, "settlement.no_talents"),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            emptyLbl.AddThemeFontSizeOverride("font_size", 14);
            emptyLbl.AddThemeColorOverride("font_color", new Color(0.62f, 0.56f, 0.50f));
            _settlementLinesBox.AddChild(emptyLbl);
        }
        else
        {
            foreach (var (_, themeId, lineNameEn, lineNameZh, reached, maxTier) in acquiredLines)
            {
                var rowPanel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                var maxed = reached >= maxTier;
                rowPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                    maxed ? new Color(0.118f, 0.068f, 0.044f, 0.94f) : new Color(0.062f, 0.036f, 0.048f, 0.90f),
                    maxed ? new Color(0.94f, 0.76f, 0.34f, 0.90f) : new Color(0.52f, 0.38f, 0.24f, 0.65f),
                    borderWidth: 1,
                    cornerRadius: 6));
                _settlementLinesBox.AddChild(rowPanel);

                var rowMargin = new MarginContainer();
                rowMargin.AddThemeConstantOverride("margin_left", 12);
                rowMargin.AddThemeConstantOverride("margin_right", 14);
                rowMargin.AddThemeConstantOverride("margin_top", 7);
                rowMargin.AddThemeConstantOverride("margin_bottom", 7);
                rowPanel.AddChild(rowMargin);

                var hbox = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin };
                hbox.AddThemeConstantOverride("separation", 10);
                rowMargin.AddChild(hbox);

                // Theme emblem icon
                var emblemTex = GothicCharacterFactory.LoadSpriteTexture(ResolveThemeEmblemFile(themeId));
                if (emblemTex is not null)
                {
                    var iconRect = new TextureRect
                    {
                        Texture = emblemTex,
                        CustomMinimumSize = new Vector2(34, 34),
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                    };
                    hbox.AddChild(iconRect);
                }

                // Line title + theme subtitle
                var nameCol = new VBoxContainer
                {
                    CustomMinimumSize = new Vector2(142, 0),
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                };
                nameCol.AddThemeConstantOverride("separation", 1);
                hbox.AddChild(nameCol);

                var lineNameLbl = new Label
                {
                    Text = isEn ? lineNameEn : lineNameZh,
                    ClipText = true
                };
                lineNameLbl.AddThemeFontSizeOverride("font_size", 14);
                lineNameLbl.AddThemeColorOverride("font_color", maxed ? GothicUiTheme.BrightGold : GothicUiTheme.ParchmentIvory);
                nameCol.AddChild(lineNameLbl);

                var theme = TalentCatalog.FindTheme(themeId);
                if (theme is not null)
                {
                    var themeSubLbl = new Label
                    {
                        Text = isEn ? theme.NameEn : theme.NameZh,
                        ClipText = true
                    };
                    themeSubLbl.AddThemeFontSizeOverride("font_size", 11);
                    themeSubLbl.AddThemeColorOverride("font_color", new Color(0.68f, 0.60f, 0.50f));
                    nameCol.AddChild(themeSubLbl);
                }

                // Horizontal connector bar linking calligraphic numeral PNGs (1..maxTier)
                var chainRow = new HBoxContainer
                {
                    SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                    Alignment = BoxContainer.AlignmentMode.Begin
                };
                chainRow.AddThemeConstantOverride("separation", 0);
                hbox.AddChild(chainRow);

                var cappedMax = Math.Min(5, maxTier);
                for (var t = 1; t <= cappedMax; t++)
                {
                    var acquired = t <= reached;
                    if (t > 1)
                    {
                        var connector = new ColorRect
                        {
                            CustomMinimumSize = new Vector2(22, 3),
                            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                            Color = acquired
                                ? new Color(0.92f, 0.74f, 0.34f, 0.96f)
                                : new Color(0.32f, 0.25f, 0.20f, 0.55f)
                        };
                        chainRow.AddChild(connector);
                    }

                    var badgeSocket = new PanelContainer
                    {
                        CustomMinimumSize = new Vector2(36, 36),
                        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
                    };
                    badgeSocket.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                        acquired ? new Color(0.18f, 0.068f, 0.062f, 0.96f) : new Color(0.036f, 0.026f, 0.036f, 0.72f),
                        acquired ? new Color(0.96f, 0.78f, 0.36f, 0.96f) : new Color(0.28f, 0.24f, 0.22f, 0.52f),
                        borderWidth: acquired ? 2 : 1,
                        cornerRadius: 6));
                    chainRow.AddChild(badgeSocket);

                    var numCenter = new CenterContainer();
                    numCenter.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                    badgeSocket.AddChild(numCenter);

                    var numTex = LoadNumeralTexture(t);
                    if (numTex is not null)
                    {
                        var numRect = new TextureRect
                        {
                            Texture = numTex,
                            CustomMinimumSize = new Vector2(28, 28),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            Modulate = acquired ? Colors.White : new Color(0.45f, 0.40f, 0.36f, 0.32f)
                        };
                        numCenter.AddChild(numRect);
                    }
                    else
                    {
                        var fallbackLbl = new Label { Text = t.ToString(CultureInfo.InvariantCulture) };
                        fallbackLbl.AddThemeFontSizeOverride("font_size", 16);
                        fallbackLbl.AddThemeColorOverride("font_color", acquired ? GothicUiTheme.BrightGold : new Color(0.45f, 0.42f, 0.40f));
                        numCenter.AddChild(fallbackLbl);
                    }
                }
            }
        }

        // Acquired standalone perks strip beneath the tiered lines
        var standaloneNodes = new List<TalentNodeDefinition>();
        foreach (var id in owned)
        {
            var node = TalentCatalog.FindNode(id);
            if (node is not null && node.IsStandalone)
                standaloneNodes.Add(node);
        }

        if (standaloneNodes.Count > 0)
        {
            _settlementLinesBox.AddChild(new ColorRect
            {
                CustomMinimumSize = new Vector2(0, 1),
                Color = new Color(0.68f, 0.52f, 0.28f, 0.35f)
            });

            var perksTitle = new Label { Text = Match3Loc.Tr(_lang, "settlement.perks_header") };
            perksTitle.AddThemeFontSizeOverride("font_size", 13);
            perksTitle.AddThemeColorOverride("font_color", new Color(0.86f, 0.74f, 0.48f));
            _settlementLinesBox.AddChild(perksTitle);

            var perkFlow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            perkFlow.AddThemeConstantOverride("h_separation", 6);
            perkFlow.AddThemeConstantOverride("v_separation", 6);
            _settlementLinesBox.AddChild(perkFlow);

            foreach (var p in standaloneNodes)
            {
                var pill = new PanelContainer();
                pill.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                    new Color(0.085f, 0.052f, 0.072f, 0.92f),
                    new Color(0.66f, 0.52f, 0.30f, 0.75f),
                    borderWidth: 1,
                    cornerRadius: 4));
                var pm = new MarginContainer();
                pm.AddThemeConstantOverride("margin_left", 8);
                pm.AddThemeConstantOverride("margin_right", 8);
                pm.AddThemeConstantOverride("margin_top", 3);
                pm.AddThemeConstantOverride("margin_bottom", 3);
                pill.AddChild(pm);

                var lbl = new Label { Text = isEn ? p.NameEn : p.NameZh };
                lbl.AddThemeFontSizeOverride("font_size", 12);
                lbl.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
                pm.AddChild(lbl);
                perkFlow.AddChild(pill);
            }
        }

        // ── RIGHT COLUMN: 2x4 Run Statistics Tiles ───────────────────────
        foreach (var child in _settlementStatsGrid.GetChildren())
            child.QueueFree();

        var (chap, sub) = BattleRules.FormatStage(stage);
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_kills"), kills.ToString("N0", CultureInfo.InvariantCulture), new Color(1.0f, 0.54f, 0.52f));
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_gold"), $"{totalGoldEarned:N0}g", GothicUiTheme.BrightGold);
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_xp"), $"{totalXpEarned:N0} XP", new Color(0.56f, 0.86f, 1.0f));
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_level"), $"Lv.{battleLevel}", new Color(0.76f, 0.94f, 0.72f));
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_combo"), $"x{bestCombo}", new Color(1.0f, 0.76f, 0.36f));
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_stage"), $"{chap}-{sub}", GothicUiTheme.ParchmentIvory);
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_ascension"), $"A{ascension}", ascension > 0 ? new Color(0.98f, 0.42f, 0.48f) : new Color(0.82f, 0.88f, 0.98f));
        AddSettlementStatTile(_settlementStatsGrid, Match3Loc.Tr(_lang, "settlement.stat_talents"), owned.Length.ToString(CultureInfo.InvariantCulture), new Color(0.94f, 0.82f, 0.56f));
    }

    private static void AddSettlementStatTile(GridContainer grid, string caption, string value, Color valueColor)
    {
        var tile = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        tile.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.062f, 0.036f, 0.048f, 0.94f),
            new Color(0.48f, 0.36f, 0.22f, 0.68f),
            borderWidth: 1,
            cornerRadius: 6));
        grid.AddChild(tile);

        var pad = new MarginContainer();
        pad.AddThemeConstantOverride("margin_left", 14);
        pad.AddThemeConstantOverride("margin_right", 14);
        pad.AddThemeConstantOverride("margin_top", 8);
        pad.AddThemeConstantOverride("margin_bottom", 8);
        tile.AddChild(pad);

        var vbox = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        vbox.AddThemeConstantOverride("separation", 2);
        pad.AddChild(vbox);

        var capLbl = new Label { Text = caption, HorizontalAlignment = HorizontalAlignment.Center };
        capLbl.AddThemeFontSizeOverride("font_size", 12);
        capLbl.AddThemeColorOverride("font_color", new Color(0.74f, 0.66f, 0.56f));
        vbox.AddChild(capLbl);

        var valLbl = new Label { Text = value, HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(valLbl, 21, valueColor);
        vbox.AddChild(valLbl);
    }

    private void UpdateSettlementRollAnimation(float dt)
    {
        const float rollDuration = 1.55f;
        _settlementAnimTime += dt;
        var u = Math.Clamp(_settlementAnimTime / rollDuration, 0f, 1f);
        var eased = 1f - MathF.Pow(1f - u, 3f);
        var displayed = (int)MathF.Round(_settlementTargetScore * eased);
        _settlementScoreValue.Text = displayed.ToString("N0", CultureInfo.InvariantCulture);

        if (u < 1f && _settlementTargetScore > 0)
        {
            var tickStep = (int)(_settlementAnimTime / 0.085f);
            if (tickStep > _settlementLastTickStep)
            {
                _settlementLastTickStep = tickStep;
                Match3AudioManager.Play(Match3Sfx.XpPickup, 0.92f + u * 0.42f);
            }
            _settlementScoreValue.Scale = Vector2.One;
        }
        else if (!_settlementFinishChimePlayed)
        {
            _settlementFinishChimePlayed = true;
            _settlementScoreValue.Text = _settlementTargetScore.ToString("N0", CultureInfo.InvariantCulture);
            if (_settlementTargetScore > 0)
                Match3AudioManager.Play(Match3Sfx.LevelUp, 1.05f);
        }
        else
        {
            var settleT = _settlementAnimTime - rollDuration;
            var pop = settleT < 0.32f ? 1f + MathF.Sin(settleT / 0.32f * MathF.PI) * 0.08f : 1f;
            _settlementScoreValue.Scale = Vector2.One * pop;
        }
    }

    private static string TrimTrailingRomanOne(string name)
    {
        if (name.EndsWith(" I", StringComparison.Ordinal))
            return name[..^2].TrimEnd();
        return name;
    }

    private static string ResolveThemeEmblemFile(string themeId) => themeId switch
    {
        "silver_order" => "ui_augment_crossbow.png",
        "consecrated_pyre" => "ui_augment_storm.png",
        "crimson_covenant" => "ui_augment_blade.png",
        "tempest_judgement" => "ui_augment_storm.png",
        "cathedral_bastion" => "ui_augment_frost.png",
        "arcane_horology" => "ui_augment_longinus.png",
        "gilded_market" => "ui_augment_chalice.png",
        "tome_of_fate" => "ui_augment_chalice.png",
        "hextech_haste" => "ui_augment_gear.png",
        "relic_smithing" => "ui_augment_blade.png",
        "plague_apotheca" => "ui_augment_chalice.png",
        "spectral_choir" => "ui_augment_longinus.png",
        _ => "ui_augment_gold.png"
    };

    private void BuildOnboardingBanner(Control root)
    {
        _onboardingPanel = new PanelContainer
        {
            Name = "OnboardingBanner",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _onboardingPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _onboardingPanel.OffsetLeft = -360;
        _onboardingPanel.OffsetRight = 360;
        _onboardingPanel.OffsetTop = 58;
        _onboardingPanel.OffsetBottom = 94;
        _onboardingPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.07f, 0.055f, 0.11f, 0.92f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 2,
            cornerRadius: 4,
            shadowSize: 10));
        root.AddChild(_onboardingPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        _onboardingPanel.AddChild(margin);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        margin.AddChild(row);

        _onboardingLabel = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _onboardingLabel.AddThemeFontSizeOverride("font_size", 13);
        _onboardingLabel.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
        row.AddChild(_onboardingLabel);

        _onboardingDismissBtn = AddToolbarButton(row, string.Empty, OnDismissOnboardingPressed);
    }

    private void OnDismissOnboardingPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        _onboardingDismissed = true;
        _onboardingPanel.Visible = false;
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemOnboardingDismissedKey, true);
    }

    private void OnCopyBuildSummaryPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        if (!string.IsNullOrEmpty(_lastRunReportText))
            DisplayServer.ClipboardSet(_lastRunReportText);
        _copyFeedbackTimer = 1.6f;
        var copied = Match3Loc.Tr(_lang, "summary.copied");
        _settlementCopyBtn.Text = copied;
    }

    private void BuildPauseOverlay(Control root)
    {
        _pauseOverlay = new ColorRect
        {
            Name = "PauseOverlay",
            Color = new Color(0.025f, 0.022f, 0.048f, 0.72f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _pauseOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_pauseOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _pauseOverlay.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(430, 210) };
        card.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.06f, 0.052f, 0.095f, 0.96f),
            GothicUiTheme.BurnishedGold,
            borderWidth: 3,
            cornerRadius: 4,
            shadowSize: 20,
            shadowColor: new Color(0.10f, 0.06f, 0.18f, 0.50f)));
        center.AddChild(card);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 30);
        margin.AddThemeConstantOverride("margin_right", 30);
        margin.AddThemeConstantOverride("margin_top", 26);
        margin.AddThemeConstantOverride("margin_bottom", 26);
        card.AddChild(margin);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);
        margin.AddChild(box);

        _pauseTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_pauseTitleLabel, 30, GothicUiTheme.BrightGold);
        box.AddChild(_pauseTitleLabel);

        _pauseSubLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _pauseSubLabel.AddThemeFontSizeOverride("font_size", 14);
        _pauseSubLabel.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        box.AddChild(_pauseSubLabel);

        box.AddChild(new HSeparator());

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", 10);
        box.AddChild(buttons);

        var volGrid = new GridContainer { Columns = 2 };
        volGrid.AddThemeConstantOverride("h_separation", 12);
        volGrid.AddThemeConstantOverride("v_separation", 6);
        box.AddChild(volGrid);
        box.MoveChild(volGrid, box.GetChildCount() - 2);

        (_volMasterLabel, _volMasterSlider) = AddVolumeRow(volGrid, Match3AudioManager.MasterVolume, v =>
        {
            Match3AudioManager.MasterVolume = v;
            _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemMasterVolumeKey, v);
        });
        (_volSfxLabel, _volSfxSlider) = AddVolumeRow(volGrid, Match3AudioManager.SfxVolume, v =>
        {
            Match3AudioManager.SfxVolume = v;
            _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemSfxVolumeKey, v);
        });
        (_volBgmLabel, _volBgmSlider) = AddVolumeRow(volGrid, Match3AudioManager.BgmVolume, v =>
        {
            Match3AudioManager.BgmVolume = v;
            _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemBgmVolumeKey, v);
        });

        _pauseResumeBtn = AddButton(buttons, string.Empty, OnTogglePausePressed);
        GothicUiTheme.ApplyCrimsonPrimaryButton(_pauseResumeBtn);
        _pauseBgmBtn = AddButton(buttons, string.Empty, OnToggleBgmPressed);
        _newRunBtn = AddButton(buttons, string.Empty, OnNewGamePressed);
        _pauseMenuBtn = AddButton(buttons, string.Empty, OnReturnToMenuPressed);
        _menuBtn = _pauseMenuBtn;
    }

    private void ApplyLocalizedStaticLabels()
    {
        _newRunBtn.Text = Match3Loc.Tr(_lang, "hud.new_run");
        _autoSaveBtn.Text = Match3Loc.Tr(_lang, "hud.auto_save");
        _slotsToggleBtn.Text = Match3Loc.FormatForPlatform($"{Match3Loc.Tr(_lang, "hud.slots")} {(_slotsExpanded ? "▴" : "▾")}");
        _buildBtn.Text = Match3Loc.Tr(_lang, "hud.build");
        _pauseBtn.Text = Match3Loc.Tr(_lang, "hud.pause");
        _buildTitleLabel.Text = Match3Loc.Tr(_lang, "build.title");
        _buildLegendLabel.Text = Match3Loc.FormatForPlatform(Match3Loc.Tr(_lang, "build.gem_legend"));
        _buildCloseBtn.Text = Match3Loc.Tr(_lang, "build.close");
        _volMasterLabel.Text = Match3Loc.Tr(_lang, "pause.vol_master");
        _volSfxLabel.Text = Match3Loc.Tr(_lang, "pause.vol_sfx");
        _volBgmLabel.Text = Match3Loc.Tr(_lang, "pause.vol_bgm");
        _muteBtn.Text = Match3Loc.Tr(_lang, Match3AudioManager.IsMuted ? "hud.sfx_off" : "hud.sfx_on");
        _pauseBgmBtn.Text = Match3Loc.Tr(_lang, Match3AudioManager.IsBgmMuted ? "pause.bgm_off" : "pause.bgm_on");
        RefreshFullscreenButtonLabel();
        _menuBtn.Text = Match3Loc.Tr(_lang, "hud.menu");

        _pauseTitleLabel.Text = Match3Loc.Tr(_lang, "pause.title");
        _pauseSubLabel.Text = Match3Loc.Tr(_lang, "pause.sub");
        _pauseResumeBtn.Text = Match3Loc.Tr(_lang, "pause.resume");
        _pauseMenuBtn.Text = Match3Loc.Tr(_lang, "pause.menu");

        _draftHeaderLabel.Text = Match3Loc.Tr(_lang, "draft.header");
        _draftSubtitleLabel.Text = Match3Loc.Tr(_lang, "draft.subtitle");
        _shopTitleLabel.Text = Match3Loc.Tr(_lang, "shop.title");
        _shopNextBtn.Text = Match3Loc.Tr(_lang, "shop.next_stage");
        _settlementMenuBtn.Text = Match3Loc.Tr(_lang, "settlement.return_menu");
        _settlementCopyBtn.Text = Match3Loc.Tr(_lang, "summary.copy");
        _onboardingDismissBtn.Text = Match3Loc.Tr(_lang, "onboard.dismiss");
        _renderedSettlementKey = string.Empty;
    }

    private void UpdateStatsAndModals()
    {
        SyncLanguagePreference();

        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var board = session?.FindByName(Match3Keys.BoardEntityName);
        var hud = session?.FindByName(Match3Keys.HudEntityName);
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        if (session is null || board is null)
            return;

        var started = EntityDataReader.ReadBool(battle, Match3Keys.BattleStarted, true);
        var paused = EntityDataReader.ReadBool(battle, Match3Keys.BattlePaused, false);
        var gameOver = EntityDataReader.ReadBool(battle, Match3Keys.BattleGameOver, false);
        var victory = EntityDataReader.ReadBool(battle, Match3Keys.BattleVictory, false);
        var endless = EntityDataReader.ReadBool(battle, Match3Keys.BattleEndless, false);

        var menuPose = Match3EffectsController.MenuPoseAmount;
        var hudReveal = started ? Mathf.Clamp((1f - menuPose - 0.55f) / 0.45f, 0f, 1f) : 0f;
        _inGameGroup.Visible = hudReveal > 0.02f;
        _inGameGroup.Modulate = new Color(1f, 1f, 1f, hudReveal);

        if (!started)
        {
            _shopOverlay.Visible = false;
            _prepOverlay.Visible = false;
            _draftOverlay.Visible = false;
            _settlementOverlay.Visible = false;
            _settlementWasOpen = false;
            _pauseOverlay.Visible = false;
            return;
        }

        if (Match3EffectsController.MenuPoseAmount < 0.25f)
            DiegeticMainMenuController.HasActiveRun = true;

        var score = EntityDataReader.ReadInt(hud, Match3Keys.HudObservedScore, board.GetData<int>(Match3Keys.BoardScore));
        var combo = EntityDataReader.ReadInt(hud, Match3Keys.HudObservedCombo, board.GetData<int>(Match3Keys.BoardCombo));
        var bestCombo = EntityDataReader.ReadInt(hud, Match3Keys.HudBestCombo, board.GetData<int>(Match3Keys.BoardBestCombo));
        var stage = Math.Max(1, EntityDataReader.ReadInt(battle, Match3Keys.BattleStage, 1));
        var kills = EntityDataReader.ReadInt(battle, Match3Keys.BattleKills, 0);
        var stageKills = EntityDataReader.ReadInt(battle, Match3Keys.BattleStageKills, kills);
        var stageQuota = Math.Max(1, EntityDataReader.ReadInt(battle, Match3Keys.BattleStageQuota, BattleRules.EnemyQuotaForStage(stage)));
        var sanctumHp = EntityDataReader.ReadInt(battle, Match3Keys.BattleSanctumHp, Match3Keys.BattleDefaultSanctumHp);
        var sanctumMaxHp = Math.Max(1, EntityDataReader.ReadInt(battle, Match3Keys.BattleSanctumMaxHp, Match3Keys.BattleDefaultSanctumHp));
        var gold = EntityDataReader.ReadInt(battle, Match3Keys.BattleGold, 0);
        var ownedCount = battle is not null && battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedModel) && !ownedModel.Items.IsDefault
            ? ownedModel.Items.Length
            : 0;
        var enemies = battle is not null
            ? BattleRules.DeserializeEnemies(EntityDataReader.ReadString(battle, Match3Keys.BattleEnemiesJson))
            : [];
        var hasBoss = enemies.Exists(static e => e.IsBoss);

        var (chap, sub) = BattleRules.FormatStage(stage);
        var stageStr = endless
            ? $"{chap}-{sub} ({Match3Loc.Tr(_lang, "hud.endless")})"
            : $"{chap}-{sub}";
        var comboText = combo >= 2
            ? $"  [color=#6e5838]|[/color]  [color=#ffb84d][b]{Match3Loc.Tr(_lang, "hud.combo")} x{combo}[/b][/color]"
            : string.Empty;
        var runAscension = Match3Balance.ClampAscension(EntityDataReader.ReadInt(battle, Match3Keys.BattleAscension, 0));
        var diffTag = runAscension > 0
            ? $" [color=#e84a5f][b]{string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "hud.ascension"), runAscension)}[/b][/color]"
            : string.Empty;
        var bossTag = hasBoss ? $" [color=#ff4d5a][b]{Match3Loc.Tr(_lang, "hud.boss")}[/b][/color]" : string.Empty;
        var shieldColor = sanctumHp <= 2 ? "#ff4d5a" : "#f2d88c";
        var waveProgressText = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal)
            ? $"Wave [color=#f2c97d]{stageKills}/{stageQuota}[/color]"
            : $"波次 [color=#f2c97d]{stageKills}/{stageQuota}[/color]";
        var shieldPips = Match3Loc.FormatForPlatform(new string('◆', Math.Clamp(sanctumHp, 0, sanctumMaxHp)) + new string('◇', Math.Max(0, sanctumMaxHp - sanctumHp)));
        _topStatsLabel.Text =
            $"[color=#b5a88e]{Match3Loc.Tr(_lang, "hud.stage")}[/color] [color=#faf0dc][b]{stageStr}[/b][/color]{diffTag}{bossTag}  [color=#6e5838]·[/color]  [color=#b5a88e]{waveProgressText}[/color]   [color=#6e5838]|[/color]   " +
            $"[color={shieldColor}][b][font_size=17]{Match3Loc.Tr(_lang, "hud.sanctum")} {shieldPips}  {sanctumHp}/{sanctumMaxHp}[/font_size][/b][/color]   [color=#6e5838]|[/color]   " +
            Match3Loc.FormatForPlatform($"[color=#ffe066][b]⚜ {gold}g[/b][/color]") + "   [color=#5c4a32]|[/color]   " +
            $"[color=#9b9284]{Match3Loc.Tr(_lang, "hud.score")} [color=#cfc6b4]{score}[/color]{comboText}[/color]";

        var battleLevel = Math.Max(1, EntityDataReader.ReadInt(battle, Match3Keys.BattleLevel, 1));
        var battleXp = Math.Max(0, EntityDataReader.ReadInt(battle, Match3Keys.BattleXp, 0));
        var battleXpNext = Math.Max(10, EntityDataReader.ReadInt(battle, Match3Keys.BattleXpToNext, BattleRules.XpRequiredForLevel(battleLevel)));
        _xpLevelLabel.Text = $"Lv.{battleLevel}";
        _xpProgressBar.MaxValue = battleXpNext;
        _xpProgressBar.Value = Math.Min(battleXp, battleXpNext);
        _xpValueLabel.Text = $"{battleXp}/{battleXpNext} XP";

        // Pre-Run Theme Ban Board modal
        var banState = battle is not null && battle.TryGetData(Match3Keys.BattleThemeBansKey, out var rawBans)
            ? rawBans
            : ThemeBanState.Empty;
        _prepOverlay.Visible = !gameOver && !victory && banState.PrepOpen && menuPose < 0.08f;
        if (_prepOverlay.Visible && battle is not null)
        {
            var classDef = StarterClassCatalog.Resolve(EntityDataReader.ReadString(battle, Match3Keys.BattleClassId));
            var isDailyRun = !string.IsNullOrEmpty(EntityDataReader.ReadString(battle, Match3Keys.BattleDailyDate));
            var prepKey = $"{_lang}|{classDef.HomeThemeId}|{isDailyRun}|{banState.RerollsRemaining}|{_selectedPrepThemeId}|{string.Join(",", banState.BannedThemes)}";
            if (!string.Equals(prepKey, _renderedPrepKey, StringComparison.Ordinal))
            {
                _renderedPrepKey = prepKey;
                RebuildPrepBoard(banState, classDef.HomeThemeId, isDailyRun);
            }
        }
        else
        {
            _renderedPrepKey = string.Empty;
        }

        if (battle is not null)
        {
            var mercs = ArsenalCatalog.DeserializeMercenaries(EntityDataReader.ReadString(battle, Match3Keys.BattleMercenariesJson));
            if (mercs.Count == 0)
            {
                _synergyBarLabel.Text = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal)
                    ? "[color=#c2b69e]Squad: Hunter (Any Gem)  •  Hire Gothic Mercenaries in the Shop![/color]"
                    : "[color=#c2b69e]圣坛守卫：猎魔人（任意消除驱动） •  通关后可在黑市雇佣宝石联动佣兵[/color]";
            }
            else
            {
                var parts = new List<string>(mercs.Count + 2);
                var hasRedMerc = false;
                foreach (var m in mercs)
                {
                    if (string.Equals(m.Id, "merc_whip", StringComparison.Ordinal))
                        hasRedMerc = true;
                    var mDef = ArsenalCatalog.FindMercenary(m.Id);
                    var (mName, _) = mDef is not null ? Match3Loc.TrArsenal(_lang, mDef.Id, mDef.Name, mDef.Description) : (m.Id, string.Empty);
                    var (colorHex, cutGlyph) = m.Id switch
                    {
                        "merc_whip" => ("#ff4a5c", "■"),
                        "merc_crossbow" => ("#5cc2ff", "●"),
                        "merc_nun" => ("#2ee888", "⬢"),
                        _ => ("#ff9632", "◆")
                    };
                    var starTag = m.Copies == 3 ? "★★+" : $"★{m.Star}";
                    parts.Add($"[color={colorHex}]{cutGlyph}[/color] [color=#f2e8d4]{mName}[/color] [color=#dfb864]{starTag}[/color]");
                }

                if (!hasRedMerc)
                {
                    parts.Add(string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal)
                        ? "[color=#ff4a5c]■[/color] [color=#f2e8d4]Ruby · Hunter[/color]"
                        : "[color=#ff4a5c]■[/color] [color=#f2e8d4]红宝 · 猎人主炮[/color]");
                }

                var boardColors = EntityDataReader.ReadInt(board, Match3Keys.BoardColorCount);
                var burstLabel = boardColors <= 4
                    ? (string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal)
                        ? "[color=#dc96ff]▲[/color] [color=#f2e8d4]Combo x3+ · All Burst[/color]"
                        : "[color=#dc96ff]▲[/color] [color=#f2e8d4]连击 · 全队爆发[/color]")
                    : (string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal)
                        ? "[color=#dc96ff]▲[/color] [color=#f2e8d4]Amethyst · All Burst[/color]"
                        : "[color=#dc96ff]▲[/color] [color=#f2e8d4]紫晶 · 全队爆发[/color]");
                parts.Add(burstLabel);
                _synergyBarLabel.Text = Match3Loc.FormatForPlatform(string.Join("  [color=#6a5534]|[/color]  ", parts));
            }
        }

        if (_input.PendingTargetSkillId is { } targetingId && AugmentCatalog.Find(targetingId) is { } targetDef)
        {
            var (locName, _, _) = Match3Loc.TrAugment(_lang, targetDef);
            _targetingPanel.Visible = true;
            _targetingBanner.Text = string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, "hud.aim_banner"),
                locName);
        }
        else
        {
            _targetingPanel.Visible = false;
        }

        // Hextech Augment Draft (deferred until the zero-black-screen cloth-lift & camera-rise settles!)
        var pendingModel = battle is not null && battle.TryGetData(Match3Keys.AugmentsPendingChoicesKey, out var rawPending)
            ? rawPending
            : StringIdList.Empty;
        var slotRerollsJson = EntityDataReader.ReadString(battle, Match3Keys.AugmentsSlotRerollsJson) ?? "[]";
        var sharedRerollsLeft = EntityDataReader.ReadInt(battle, Match3Keys.AugmentsRerollsLeft, 0);
        var isSharedRerollMode = Match3Balance.GetProfile(runAscension).SharedDraftReroll;
        var pendingList = pendingModel.Items.IsDefault ? [] : pendingModel.Items;
        var slotRerolls = AugmentCatalog.DeserializeIntList(slotRerollsJson);
        _draftOverlay.Visible = !gameOver && !victory && pendingList.Length > 0 && menuPose < 0.08f;
        if (_draftOverlay.Visible)
        {
            var draftKey = new DraftRenderKey(_lang, pendingModel, slotRerollsJson, sharedRerollsLeft, isSharedRerollMode);
            if (!Equals(draftKey, _renderedDraftKey))
            {
                _renderedDraftKey = draftKey;
                RebuildDraftCards(pendingList, slotRerolls, isSharedRerollMode, sharedRerollsLeft);
            }
        }
        else
        {
            _renderedDraftKey = null;
        }

        // Blood-Moon Black Market Shop: physically opens the 3D tabletop game box along the center seam!
        var shopOpen = EntityDataReader.ReadBool(battle, Match3Keys.BattleShopOpen, false);
        var wantShopVisible = !gameOver && !victory && shopOpen && !_draftOverlay.Visible;
        if (!wantShopVisible)
            _closingShopBox = false;

        var targetOpen = wantShopVisible && !_closingShopBox;
        Match3EffectsController.TargetBoxOpen = targetOpen;
        var boxOpen = Match3EffectsController.GameBoxOpenAmount;

        if (_closingShopBox && boxOpen <= 0.005f && !Match3EffectsController.IsBoxAnimating)
        {
            _closingShopBox = false;
            battle?.InvokeStrategy(Match3Keys.ShopNextStageActive);
        }

        // Reveal shop UI smoothly inside the open 3D wooden box once the hinged lids pass 42% open!
        var shopAlpha = wantShopVisible && !_closingShopBox
            ? Mathf.Clamp((boxOpen - 0.42f) / 0.48f, 0f, 1f)
            : 0f;
        _shopOverlay.Visible = shopAlpha > 0.02f;
        _shopOverlay.Modulate = new Color(1f, 1f, 1f, shopAlpha);
        _inGameGroup.Visible = started && hudReveal > 0.02f && shopAlpha <= 0.35f && !_prepOverlay.Visible && !_draftOverlay.Visible && !gameOver && !victory;
        if (wantShopVisible && battle is not null)
        {
            var offersModel = battle.TryGetData(Match3Keys.BattleShopOffersKey, out var rawOffers) ? rawOffers : ShopOfferList.Empty;
            var weaponsModel = battle.TryGetData(Match3Keys.BattleWeaponsKey, out var rawWeapons) ? rawWeapons : OwnedWeaponList.Empty;
            var accModel = battle.TryGetData(Match3Keys.BattleAccessoriesKey, out var rawAcc) ? rawAcc : StringIdList.Empty;
            var mercsJson = EntityDataReader.ReadString(battle, Match3Keys.BattleMercenariesJson) ?? "[]";
            battle.TryGetData(Match3Keys.BattleLastRewardKey, out var reward);
            var rerollCost = EntityDataReader.ReadInt(battle, Match3Keys.BattleShopRerollCost);
            var freeRerolls = EntityDataReader.ReadInt(battle, Match3Keys.BattleShopFreeRerolls);

            var shopKey = new ShopRenderKey(_lang, gold, sanctumHp, sanctumMaxHp, offersModel, weaponsModel, accModel, mercsJson, rerollCost, freeRerolls, reward);
            if (!Equals(shopKey, _renderedShopKey))
            {
                _renderedShopKey = shopKey;
                RebuildShopUi(battle, gold, weaponsModel, accModel, mercsJson, reward, rerollCost, freeRerolls);
            }
        }
        else
        {
            _renderedShopKey = null;
        }

        var skillsJson = EntityDataReader.ReadString(battle, Match3Keys.AugmentsActiveSkillsJson) ?? "[]";
        var skills = AugmentCatalog.DeserializeActiveSkills(skillsJson);
        var autoCast = battle is null
            || !battle.ContainsData(Match3Keys.BattleAutoCastSkills)
            || EntityDataReader.ReadBool(battle, Match3Keys.BattleAutoCastSkills);
        var skillRenderKey = $"{_lang}|{autoCast}|" + string.Join("|", skills.Select(s =>
            $"{s.SkillId}:{MathF.Round(s.CooldownRemaining, 1).ToString(CultureInfo.InvariantCulture)}")) + $"|{_input.PendingTargetSkillId}";
        if (!string.Equals(skillRenderKey, _renderedSkillsKey, StringComparison.Ordinal))
        {
            _renderedSkillsKey = skillRenderKey;
            RebuildActiveSkillBar(skills, autoCast);
        }

        if (_copyFeedbackTimer > 0f)
        {
            _copyFeedbackTimer = MathF.Max(0f, _copyFeedbackTimer - (float)GetProcessDeltaTime());
            if (_copyFeedbackTimer <= 0f)
            {
                var copyLabel = Match3Loc.Tr(_lang, "summary.copy");
                _settlementCopyBtn.Text = copyLabel;
            }
        }

        if (!_onboardingDismissed
            && _entry.Context.State.SystemBlackboard.TryGet<bool>(Match3Keys.SystemOnboardingDismissedKey, out var dismissed)
            && dismissed)
        {
            _onboardingDismissed = true;
        }

        var moves = EntityDataReader.ReadInt(board, Match3Keys.BoardMoves);
        var showOnboarding = !_onboardingDismissed
            && stage == 1
            && moves < 5
            && !gameOver
            && !victory
            && !paused
            && !_draftOverlay.Visible
            && !shopOpen
            && menuPose < 0.08f;
        _onboardingPanel.Visible = showOnboarding;
        if (showOnboarding)
        {
            var tipKey = moves == 0 ? "onboard.step1" : moves < 3 ? "onboard.step2" : "onboard.step3";
            _onboardingLabel.Text = Match3Loc.Tr(_lang, tipKey);
        }

        var showSettlement = gameOver || victory;
        _settlementOverlay.Visible = showSettlement;
        if (showSettlement)
        {
            if (!_settlementWasOpen)
            {
                _settlementWasOpen = true;
                _settlementAnimTime = 0f;
                _settlementLastTickStep = -1;
                _settlementFinishChimePlayed = false;
                _renderedSettlementKey = string.Empty;
            }
            RebuildSettlementContent(battle, score, kills, stage, bestCombo, battleLevel, victory && !gameOver);
            UpdateSettlementRollAnimation((float)GetProcessDeltaTime());
        }
        else
        {
            _settlementWasOpen = false;
        }

        // ── Adaptive BGM Mood ─────────────────────────────────────────
        var ritualRow = EntityDataReader.ReadInt(battle, Match3Keys.BattleBossRitualRow, -1);
        var enemiesList = BattleRules.DeserializeEnemies(EntityDataReader.ReadString(battle, Match3Keys.BattleEnemiesJson));
        var hasLiveBoss = false;
        var minDist = float.MaxValue;
        foreach (var e in enemiesList)
        {
            if (e.IsBoss) hasLiveBoss = true;
            if (e.Distance < minDist) minDist = e.Distance;
        }

        if (menuPose > 0.25f || shopOpen || !started || gameOver || victory)
            Match3AudioManager.SetBgmMood(BgmMood.Study);
        else if (hasLiveBoss || ritualRow >= 0 || minDist < 2.65f)
            Match3AudioManager.SetBgmMood(BgmMood.Boss);
        else
            Match3AudioManager.SetBgmMood(BgmMood.Combat);

        // ── Boss Blood Ritual Banner & Interrupt Feedback ─────────────
        var showRitual = ritualRow >= 0 && started && !gameOver && !victory && !shopOpen && menuPose < 0.08f;
        var wasRitualVisible = _ritualBannerPanel.Visible;
        _ritualBannerPanel.Visible = showRitual;
        if (showRitual && !wasRitualVisible)
            Match3AudioManager.Play(Match3Sfx.RitualWarning, 1.0f);
        if (showRitual)
        {
            var rTimer = MathF.Max(0f, EntityDataReader.ReadFloat(battle, Match3Keys.BattleBossRitualTimer));
            var rDur = MathF.Max(0.1f, EntityDataReader.ReadFloat(battle, Match3Keys.BattleBossRitualDuration, 5.5f));
            _ritualBannerLabel.Text = Match3Loc.FormatForPlatform(string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, "boss.ritual.banner"),
                ritualRow + 1,
                rTimer));
            _ritualBannerBar.Value = Mathf.Clamp(rTimer / rDur * 100f, 0f, 100f);
        }

        var outcomeSeq = EntityDataReader.ReadInt(battle, Match3Keys.BattleBossRitualOutcomeSeq);
        if (outcomeSeq > _lastRitualOutcomeSeq)
        {
            _lastRitualOutcomeSeq = outcomeSeq;
            var outcome = EntityDataReader.ReadInt(battle, Match3Keys.BattleBossRitualOutcome);
            if (outcome == 1)
                ShowToast(Match3Loc.Tr(_lang, "boss.ritual.interrupted"), new Color(1.0f, 0.84f, 0.30f), 3.0f);
            else if (outcome == 2)
                ShowToast(Match3Loc.Tr(_lang, "boss.ritual.failed"), new Color(1.0f, 0.34f, 0.42f), 2.8f);
        }
        else if (outcomeSeq < _lastRitualOutcomeSeq)
        {
            _lastRitualOutcomeSeq = outcomeSeq;
        }

        // ── Feat Unlocked Toast ───────────────────────────────────────
        var featSeq = EntityDataReader.ReadInt(battle, Match3Keys.BattleFeatSeq);
        if (featSeq > _lastFeatSeq)
        {
            _lastFeatSeq = featSeq;
            var featId = EntityDataReader.ReadString(battle, Match3Keys.BattleLastFeatId);
            if (FeatsCatalog.Find(featId) is { } fDef)
            {
                var fName = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal) ? fDef.NameEn : fDef.NameZh;
                ShowToast(string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "feat.unlocked"), fName), GothicUiTheme.BrightGold, 3.8f);
                Match3AudioManager.Play(Match3Sfx.ShopEvolve, 1.08f);
            }
        }
        else if (featSeq < _lastFeatSeq)
        {
            _lastFeatSeq = featSeq;
        }

        if (_toastTimer > 0f)
        {
            _toastTimer = MathF.Max(0f, _toastTimer - (float)GetProcessDeltaTime());
            _toastPanel.Visible = _toastTimer > 0f && menuPose < 0.08f;
            var alpha = _toastTimer < 0.45f ? _toastTimer / 0.45f : 1f;
            _toastPanel.Modulate = new Color(1f, 1f, 1f, alpha);
        }
        else
        {
            _toastPanel.Visible = false;
        }

        // ── Combo Callout Pop ─────────────────────────────────────────
        var liveCombo = EntityDataReader.ReadInt(board, Match3Keys.BoardCombo);
        if (liveCombo >= 3 && liveCombo > _lastShownCombo && menuPose < 0.08f)
        {
            _lastShownCombo = liveCombo;
            var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);
            var tierText = liveCombo >= 7
                ? (isEn ? $"CATACLYSM x{liveCombo}!" : $"天崩连爆 x{liveCombo}!")
                : (liveCombo >= 5
                    ? (isEn ? $"CRIMSON CASCADE x{liveCombo}!" : $"猩红狂潮 x{liveCombo}!")
                    : (isEn ? $"CHAIN x{liveCombo}!" : $"连锁 x{liveCombo}!"));
            _comboCalloutLabel.Text = Match3Loc.FormatForPlatform(tierText);
            _comboCalloutLabel.AddThemeColorOverride("font_color", liveCombo >= 6 ? new Color(1.0f, 0.38f, 0.86f) : GothicUiTheme.BrightGold);
            _comboCalloutTimer = 1.35f;
        }
        else if (liveCombo < 2)
        {
            _lastShownCombo = 0;
        }

        if (_comboCalloutTimer > 0f)
        {
            _comboCalloutTimer = MathF.Max(0f, _comboCalloutTimer - (float)GetProcessDeltaTime());
            _comboCalloutPanel.Visible = _comboCalloutTimer > 0f && menuPose < 0.08f && !shopOpen && !gameOver && !victory;
            var alpha = _comboCalloutTimer < 0.35f ? _comboCalloutTimer / 0.35f : 1f;
            _comboCalloutPanel.Modulate = new Color(1f, 1f, 1f, alpha);
        }
        else
        {
            _comboCalloutPanel.Visible = false;
        }

        if (menuPose > 0.08f || gameOver || victory)
            _buildCodexOpen = false;
        _buildOverlay.Visible = _buildCodexOpen && menuPose < 0.08f;
        if (_buildOverlay.Visible)
            RefreshBuildCodexContent(battle);

        var canPause = !gameOver && !victory && !_draftOverlay.Visible && !shopOpen && menuPose < 0.08f;
        _pauseBtn.Disabled = !canPause;
        _pauseBtn.Text = Match3Loc.Tr(_lang, paused ? "hud.resume" : "hud.pause");
        _pauseOverlay.Visible = paused && canPause;
    }

    private string BuildRunSummary(
        Origo.Core.Abstractions.Entity.ISndEntity? battle,
        int score,
        int kills,
        int stage,
        int ownedCount,
        int bestCombo,
        bool isVictory)
    {
        var baseSummary = string.Format(
            CultureInfo.InvariantCulture,
            Match3Loc.Tr(_lang, "gameover.summary"),
            score, kills, stage, ownedCount, bestCombo);

        var ascension = battle is not null ? EntityDataReader.ReadInt(battle, Match3Keys.BattleAscension) : 0;
        var weapons = battle is not null
            && battle.TryGetData(Match3Keys.BattleWeaponsKey, out var wList)
            && !wList.Items.IsDefault
            ? wList.Items
            : [];
        var weaponText = weapons.Length == 0
            ? Match3Loc.Tr(_lang, "summary.augments_none")
            : string.Join(", ", weapons.Select(w =>
            {
                var def = ArsenalCatalog.FindWeapon(w.Id);
                var name = def is not null
                    ? Match3Loc.TrArsenal(_lang, def.Id, w.Evolved ? def.EvolvedName : def.Name, def.Description, w.Evolved).Name
                    : w.Id;
                return w.Evolved ? $"*{name}*" : $"{name} Lv.{w.Level}";
            }));

        var fullSummary = Match3Loc.FormatForPlatform(
            $"{baseSummary}\nA{ascension} · {Match3Loc.Tr(_lang, "summary.weapons")}: {weaponText}");

        var classDef = StarterClassCatalog.Resolve(EntityDataReader.ReadString(battle, Match3Keys.BattleClassId));
        var dailyDate = EntityDataReader.ReadString(battle, Match3Keys.BattleDailyDate) ?? string.Empty;
        var dailyTag = string.IsNullOrEmpty(dailyDate) ? string.Empty : $" | DAILY {dailyDate}";
        var interrupted = EntityDataReader.ReadInt(battle, Match3Keys.BattleRitualsInterrupted);
        var outcome = isVictory ? "VICTORY" : "DEFEAT";
        _lastRunReportText =
            $"[Crimson Reliquary | {outcome} | {classDef.NameEn} | A{ascension}{dailyTag}]\n" +
            $"Stage {stage} | Score {score} | Kills {kills} | Best Combo x{bestCombo} | Rituals Broken {interrupted} | Augments {ownedCount}\n" +
            $"Weapons: {weaponText}";

        return fullSummary;
    }

    private void RebuildDraftCards(IReadOnlyList<string> choiceIds, List<int> slotRerolls, bool isSharedRerollMode, int sharedRerollsLeft)
    {
        foreach (var child in _draftCardsBox.GetChildren())
            child.QueueFree();

        var cardWidth = choiceIds.Count >= 4 ? 284 : 320;
        const int cardHeight = 450;

        for (var i = 0; i < choiceIds.Count; i++)
        {
            var id = choiceIds[i];
            var def = AugmentCatalog.Find(id);
            if (def is null)
                continue;

            var rerollsForSlot = isSharedRerollMode
                ? sharedRerollsLeft
                : (i < slotRerolls.Count ? slotRerolls[i] : 0);
            var (locName, locDesc, locBadge) = Match3Loc.TrAugment(_lang, def);
            var rarityText = Match3Loc.TrRarity(_lang, def.Rarity);
            var (borderColor, bgColor, _, accentHex, cardFrameFile) = def.Rarity switch
            {
                AugmentRarity.Prismatic => (
                    new Color(0.96f, 0.90f, 1.0f),
                    new Color(0.09f, 0.07f, 0.14f, 0.97f),
                    new Color(0.76f, 0.68f, 0.98f, 0.34f),
                    "#e8a8ff",
                    "ui_card_prismatic.png"),
                AugmentRarity.Gold => (
                    new Color(0.98f, 0.82f, 0.42f),
                    new Color(0.125f, 0.090f, 0.048f, 0.97f),
                    new Color(0.88f, 0.60f, 0.16f, 0.28f),
                    "#7ce8ff",
                    "ui_card_gold.png"),
                _ => (
                    new Color(0.86f, 0.92f, 0.98f),
                    new Color(0.068f, 0.084f, 0.132f, 0.97f),
                    new Color(0.46f, 0.58f, 0.78f, 0.24f),
                    "#8ad4ff",
                    "ui_card_silver.png")
            };
            var emblemFile = ResolveAugmentEmblemFile(def);

            // Deep obsidian shadow under Silver/Gold + contour-hugging chamfered iridescent aura texture ONLY behind mythic Prismatic (ZERO rectangular box-shadow!)
            var glowWrap = new PanelContainer { CustomMinimumSize = new Vector2(cardWidth, cardHeight) };
            glowWrap.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                new Color(0.015f, 0.012f, 0.024f, 0.0f),
                new Color(borderColor.R, borderColor.G, borderColor.B, 0.0f),
                borderWidth: 0,
                cornerRadius: 8,
                shadowSize: def.Rarity == AugmentRarity.Prismatic ? 0 : 22,
                shadowColor: new Color(0.008f, 0.005f, 0.015f, 0.86f)));
            _draftCardsBox.AddChild(glowWrap);

            if (def.Rarity == AugmentRarity.Prismatic)
            {
                var auraTex = GothicCharacterFactory.LoadSpriteTexture("ui_card_prismatic_aura.png");
                if (auraTex is not null)
                {
                    var auraHost = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
                    var auraRect = new TextureRect
                    {
                        Texture = auraTex,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.Scale,
                        Position = new Vector2(-34f, -34f),
                        Size = new Vector2(cardWidth + 68f, cardHeight + 68f),
                        Modulate = new Color(1.0f, 0.88f, 0.78f, 0.76f),
                        MouseFilter = Control.MouseFilterEnum.Ignore
                    };
                    auraHost.AddChild(auraRect);
                    glowWrap.AddChild(auraHost);
                }
            }

            var card = new PanelContainer { CustomMinimumSize = new Vector2(cardWidth, cardHeight) };
            card.AddThemeStyleboxOverride("panel", GothicUiTheme.CreateOrnateTarotCardStyle(
                cardFrameFile, bgColor, borderColor));
            glowWrap.AddChild(card);

            var margin = new MarginContainer();
            margin.AddThemeConstantOverride("margin_left", 28);
            margin.AddThemeConstantOverride("margin_right", 28);
            margin.AddThemeConstantOverride("margin_top", 20);
            margin.AddThemeConstantOverride("margin_bottom", 32);
            card.AddChild(margin);

            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 6);
            margin.AddChild(box);

            var tagText = locBadge is not null ? $"{rarityText} · {locBadge}" : rarityText;
            var rarityLabel = new Label
            {
                Text = tagText,
                HorizontalAlignment = HorizontalAlignment.Center,
                CustomMinimumSize = new Vector2(0, 22)
            };
            rarityLabel.AddThemeFontSizeOverride("font_size", 13);
            rarityLabel.AddThemeColorOverride("font_color", borderColor);
            rarityLabel.AddThemeConstantOverride("outline_size", 4);
            rarityLabel.AddThemeColorOverride("font_outline_color", new Color(0.04f, 0.02f, 0.07f, 0.95f));
            box.AddChild(rarityLabel);

            // Museum-grade circular Gothic Tarot Relic Emblem centered on the radial spotlight.
            var emblemTex = GothicCharacterFactory.LoadSpriteTexture(emblemFile);
            if (emblemTex is not null)
            {
                var emblemCenter = new CenterContainer { CustomMinimumSize = new Vector2(0, 134) };
                var emblemRect = new TextureRect
                {
                    Texture = emblemTex,
                    CustomMinimumSize = new Vector2(128, 128),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                emblemCenter.AddChild(emblemRect);
                box.AddChild(emblemCenter);
            }

            var nameLabel = new Label
            {
                Text = locName,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            };
            GothicUiTheme.StyleGildedTitle(nameLabel, 21, GothicUiTheme.ParchmentIvory);
            box.AddChild(nameLabel);

            // Stat-highlighted BBCode description tucked cleanly above the Tarot frame's lower diamond divider.
            var descWrap = new CenterContainer
            {
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 72)
            };
            var descRich = new RichTextLabel
            {
                BbcodeEnabled = true,
                FitContent = true,
                ScrollActive = false,
                CustomMinimumSize = new Vector2(cardWidth - 52, 0),
                Text = FormatAugmentDescBbcode(locDesc, accentHex),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            descRich.AddThemeFontSizeOverride("normal_font_size", 14);
            descRich.AddThemeFontSizeOverride("bold_font_size", 15);
            descRich.AddThemeColorOverride("default_color", new Color(0.80f, 0.80f, 0.82f));
            descWrap.AddChild(descRich);
            box.AddChild(descWrap);

            // Clear breathing space straddling the ornate diamond rule etched at y=306.
            var dividerGap = new Control { CustomMinimumSize = new Vector2(0, 14) };
            box.AddChild(dividerGap);

            var capturedId = def.Id;
            var pickBtn = new Button
            {
                Text = Match3Loc.Tr(_lang, "draft.select"),
                CustomMinimumSize = new Vector2(0, 40)
            };
            GothicUiTheme.ApplyTierPrimaryButton(pickBtn, def.Rarity);
            pickBtn.Pressed += () => OnAugmentSelected(capturedId);
            box.AddChild(pickBtn);

            // Sleek centered secondary ghost pill cleanly subordinated below the wide hammered-metal primary CTA!
            var capturedSlot = i;
            var slotRerollBtn = new Button
            {
                Text = rerollsForSlot > 0
                    ? string.Format(
                        CultureInfo.InvariantCulture,
                        Match3Loc.Tr(_lang, isSharedRerollMode ? "draft.shared_reroll" : "draft.slot_reroll"),
                        rerollsForSlot)
                    : Match3Loc.Tr(_lang, "draft.slot_used"),
                Disabled = rerollsForSlot <= 0,
                CustomMinimumSize = new Vector2(182, 32),
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
            };
            slotRerollBtn.AddThemeFontSizeOverride("font_size", 14);
            slotRerollBtn.AddThemeConstantOverride("outline_size", 2);
            var rerollAccent = def.Rarity switch
            {
                AugmentRarity.Prismatic => new Color(0.76f, 0.90f, 1.0f),
                AugmentRarity.Gold => new Color(0.96f, 0.82f, 0.44f),
                _ => new Color(0.74f, 0.84f, 0.94f)
            };
            GothicUiTheme.ApplyGhostSecondaryButton(slotRerollBtn, rerollAccent);
            slotRerollBtn.Pressed += () => OnSlotRerollPressed(capturedSlot);
            box.AddChild(slotRerollBtn);
        }
    }

    private static string ResolveAugmentEmblemFile(AugmentDefinition def)
    {
        var node = TalentCatalog.FindNode(def.Id);
        return node?.ThemeId switch
        {
            "silver_order" => "ui_augment_crossbow.png",
            "consecrated_pyre" => "ui_augment_storm.png",
            "crimson_covenant" => "ui_augment_blade.png",
            "tempest_judgement" => "ui_augment_storm.png",
            "cathedral_bastion" => "ui_augment_frost.png",
            "arcane_horology" => "ui_augment_longinus.png",
            "gilded_market" => "ui_augment_chalice.png",
            "tome_of_fate" => "ui_augment_chalice.png",
            "hextech_haste" => "ui_augment_gear.png",
            "relic_smithing" => "ui_augment_blade.png",
            _ => def.Rarity switch
            {
                AugmentRarity.Prismatic => "ui_augment_prismatic.png",
                AugmentRarity.Gold => "ui_augment_gold.png",
                _ => "ui_augment_silver.png"
            }
        };
    }

    private static string FormatAugmentDescBbcode(string rawDesc, string accentHex)
    {
        var escaped = rawDesc
            .Replace("[", "〔", StringComparison.Ordinal)
            .Replace("]", "〕", StringComparison.Ordinal)
            .Replace("≥", "达 ", StringComparison.Ordinal);
        var highlighted = AugmentHighlightRegex().Replace(escaped, m =>
            m.Groups[1].Success
                ? $"[color={accentHex}][b]{m.Value}[/b][/color]"
                : $"[color=#ffbf38][b]{m.Value}[/b][/color]");
        return $"[center]{highlighted}[/center]";
    }

    [GeneratedRegex(@"(【[^】]+】|〔[^〕]+〕|弑神圣光矛|冻结全场敌人|基础伤害|棱彩独有神兵|特殊砖块|彩虹炸弹)|([+-]?\d+(?:\.\d+)?(?:\s*(?:%|秒|次|格|颗|倍|s|x|×))?|x\d+(?:\.\d+)?|Combo\s*[≥>]\s*\d+|连击\s*[≥>]\s*\d+)", RegexOptions.CultureInvariant)]
    private static partial Regex AugmentHighlightRegex();

    private void RebuildShopUi(
        Origo.Core.Abstractions.Entity.ISndEntity battle,
        int gold,
        OwnedWeaponList weaponsModel,
        StringIdList accModel,
        string mercsJson,
        StageRewardSummary? reward,
        int rerollCost,
        int freeRerolls)
    {
        _shopGoldLabel.Text = Match3Loc.FormatForPlatform($"⚜ {gold}g");

        var controlsHint = Match3Loc.Tr(_lang, "shop.controls_hint");
        _shopRewardLabel.Text = reward is not null
            ? Match3Loc.FormatForPlatform($"{string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "shop.reward"), reward.ClearedStage, reward.BaseBounty, reward.ScoreBonus, reward.NoHitBonus, reward.InterestBonus, reward.TotalEarned)}   ◆   {controlsHint}")
            : controlsHint;

        var weapons = weaponsModel.Items.IsDefault ? [] : weaponsModel.Items;
        var accessories = accModel.Items.IsDefault ? [] : accModel.Items;
        var mercs = ArsenalCatalog.DeserializeMercenaries(mercsJson);
        var stats = BoardStateHelper.GetAugmentStats(battle);
        var ascProfile = Match3Balance.GetProfile(EntityDataReader.ReadInt(battle, Match3Keys.BattleAscension));
        var requiredEvolveLevel = stats.WeaponEvolveLevel + ascProfile.WeaponEvolveLevelBonus;

        // 1. Unified Talent Tree auto-evolves weapons at Lv.5 — clear legacy manual evolve & merc-wing strips!
        foreach (var child in _shopEvolveBox.GetChildren())
            child.QueueFree();
        _shopEvolveBox.Visible = true;
        _shopBottomPanel.OffsetTop = -98;

        // 2. Concise Active Talent Build Summary (Weapons + Progressing Lines + Total Talents)
        var ownedTalents = battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var ownedTList) && !ownedTList.Items.IsDefault
            ? ownedTList.Items
            : [];
        var isEnShop = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);
        var weaponTags = weapons.Select(w =>
        {
            var d = ArsenalCatalog.FindWeapon(w.Id);
            if (d is null)
                return w.Id;
            var (n, _) = Match3Loc.TrArsenal(_lang, d.Id, w.Evolved ? d.EvolvedName : d.Name, d.Description, w.Evolved);
            return w.Evolved ? $"[color=#ffd55a][b]❖ {n}[/b][/color]" : $"[color=#ffe394]{n}[/color] [color=#b4aa98]Lv.{w.Level}/5[/color]";
        });
        var talentCountText = isEnShop ? $"({ownedTalents.Length} Talents)" : $"（共 {ownedTalents.Length} 项天赋）";
        _shopLoadoutLabel.Text = Match3Loc.FormatForPlatform(
            $"[color=#dccca6][b]{Match3Loc.Tr(_lang, "shop.roster")} {talentCountText}:[/b][/color]  [color=#faf2e0]{string.Join("  |  ", weaponTags)}[/color]");

        foreach (var child in _shopMercsBox.GetChildren())
            child.QueueFree();
        _shopMercsBox.Visible = false;

        // 4. Footer reroll button
        _shopRerollBtn.Text = freeRerolls > 0
            ? string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "shop.reroll_free"), freeRerolls)
            : string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "shop.reroll"), rerollCost);
        _shopRerollBtn.Disabled = freeRerolls <= 0 && gold < rerollCost;
    }

    private void RebuildActiveSkillBar(List<ActiveSkillSlotState> skills, bool autoCast)
    {
        foreach (var child in _skillBarBox.GetChildren())
            child.QueueFree();

        if (skills.Count == 0)
        {
            _skillBarPanel.OffsetTop = -50;
            // Render 3 sculpted Gothic locked relic sockets rather than a raw text-only debug placeholder!
            for (var s = 0; s < 3; s++)
            {
                var socket = new PanelContainer { CustomMinimumSize = new Vector2(26, 26) };
                socket.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
                    new Color(0.035f, 0.032f, 0.056f, 0.95f),
                    new Color(0.42f, 0.34f, 0.22f, 0.85f),
                    borderWidth: 1,
                    cornerRadius: 3,
                    shadowSize: 0));
                var glyph = new Label
                {
                    Text = Match3Loc.FormatForPlatform("❖"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                glyph.AddThemeFontSizeOverride("font_size", 12);
                glyph.AddThemeColorOverride("font_color", new Color(0.46f, 0.38f, 0.24f, 0.85f));
                socket.AddChild(glyph);
                _skillBarBox.AddChild(socket);
            }

            var hintLbl = new Label
            {
                Text = Match3Loc.Tr(_lang, "hud.skills_hint"),
                VerticalAlignment = VerticalAlignment.Center,
                Modulate = new Color(0.84f, 0.78f, 0.64f)
            };
            hintLbl.AddThemeFontSizeOverride("font_size", 13);
            _skillBarBox.AddChild(hintLbl);
            return;
        }

        _skillBarPanel.OffsetTop = -76;

        // Mouse-only Auto-Cast toggle right on the skill bar (ON by default; Right-Click board also instant-casts!)
        var autoBtn = new Button
        {
            Text = Match3Loc.Tr(_lang, autoCast ? "hud.autocast_on" : "hud.autocast_off"),
            CustomMinimumSize = new Vector2(92, 54)
        };
        if (autoCast)
            GothicUiTheme.ApplyCrimsonPrimaryButton(autoBtn);
        autoBtn.Pressed += OnToggleAutoCastPressed;
        _skillBarBox.AddChild(autoBtn);

        for (var i = 0; i < skills.Count && i < _skillHotkeys.Length; i++)
        {
            var slot = skills[i];
            var def = AugmentCatalog.Find(slot.SkillId);
            var rawName = def is not null ? Match3Loc.TrAugment(_lang, def).Name : slot.SkillId;
            var shortName = rawName
                .Replace("[ACTIVE] ", string.Empty, StringComparison.Ordinal)
                .Replace("【主动】", string.Empty, StringComparison.Ordinal);

            var ready = slot.CooldownRemaining <= 0.05f;
            var aiming = string.Equals(_input.PendingTargetSkillId, slot.SkillId, StringComparison.Ordinal);

            var text = aiming
                ? $"[{_skillHotkeys[i]}] {Match3Loc.Tr(_lang, "hud.aiming")}"
                : (ready
                    ? $"[{_skillHotkeys[i]}] {shortName}\n{Match3Loc.Tr(_lang, "hud.ready")}"
                    : $"[{_skillHotkeys[i]}] {shortName}\n{slot.CooldownRemaining:F1}s");

            var btn = new Button
            {
                Text = text,
                Disabled = !ready,
                CustomMinimumSize = new Vector2(176, 54),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            GothicUiTheme.ApplySkillSlotButton(btn, ready, aiming);

            var capturedIdx = i;
            btn.Pressed += () => _input.TriggerSkillSlot(capturedIdx);
            _skillBarBox.AddChild(btn);
        }
    }

    private void RefreshSlotList()
    {
        foreach (var child in _slotsBox.GetChildren())
            child.QueueFree();

        _autoSaveBtn = AddButton(_slotsBox, Match3Loc.Tr(_lang, "hud.auto_save"), OnAutoSavePressed);

        Dictionary<string, SaveMetaDataEntry> existing;
        try
        {
            existing = _entry.Context.Persistence.Save.ListSavesWithMetaData()
                .ToDictionary(e => e.SaveId, StringComparer.Ordinal);
        }
        catch (InvalidOperationException)
        {
            existing = [];
        }

        foreach (var slot in _manualSlots)
        {
            var hasSave = existing.TryGetValue(slot, out var meta);
            var summary = hasSave && meta is not null
                ? $"{slot}: {Match3Loc.Tr(_lang, "hud.score")} {GetMeta(meta, "match3.score")}"
                : $"{slot}: {Match3Loc.Tr(_lang, "hud.empty")}";

            // In-game compact slot card
            var card = new VBoxContainer();
            card.AddThemeConstantOverride("separation", 2);
            _slotsBox.AddChild(card);
            card.AddChild(new Label { Text = summary });

            var buttons = new HBoxContainer();
            buttons.AddThemeConstantOverride("separation", 4);
            card.AddChild(buttons);

            var capturedSlot = slot;
            AddButton(buttons, Match3Loc.Tr(_lang, "hud.save"), () => RequestSave(capturedSlot));
            var loadBtn = AddButton(buttons, Match3Loc.Tr(_lang, "hud.load"), () => RequestLoad(capturedSlot));
            loadBtn.Disabled = !hasSave;
            var delBtn = AddButton(buttons, Match3Loc.Tr(_lang, "hud.del"), () => RequestDelete(capturedSlot));
            delBtn.Disabled = !hasSave;
        }
    }

    private void OnEnterEndlessPressed()
    {
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleEnterEndlessActive);
    }

    private void OnToggleAutoCastPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleToggleAutoCastActive);
    }

    private void OnTogglePausePressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        _input.CancelTargeting();
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleTogglePauseActive);
    }

    private void OnReturnToMenuPressed()
    {
        _input.CancelTargeting();
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleReturnMenuActive);
        RefreshSlotList();
    }

    private void OnAugmentSelected(string augmentId)
    {
        Match3AudioManager.Play(Match3Sfx.ShopBuy, 1.15f);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.AugmentPickActive, JsonSerializer.Serialize(new AugmentPickRequest(augmentId)));
    }

    private void OnSlotRerollPressed(int slotIndex)
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.AugmentRerollActive, JsonSerializer.Serialize(new AugmentRerollRequest(slotIndex)));
    }

    private void OnShopRerollPressed()
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.ShopRerollActive);
    }

    private void OnShopEvolvePressed(string weaponId)
    {
        Match3AudioManager.Play(Match3Sfx.ShopEvolve);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.ShopEvolveActive, JsonSerializer.Serialize(new ShopEvolveRequest(weaponId)));
    }

    private void OnShopCycleMercWingPressed(int mercIndex)
    {
        Match3AudioManager.Play(Match3Sfx.UiClick);
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.ShopCycleMercWingActive, JsonSerializer.Serialize(new ShopMercWingRequest(mercIndex)));
    }

    private void OnShopNextStagePressed()
    {
        if (_closingShopBox)
            return;
        Match3AudioManager.Play(Match3Sfx.BoxClose);
        _closingShopBox = true;
        Match3EffectsController.TargetBoxOpen = false;
    }

    private void OnNewGamePressed()
    {
        _input.CancelTargeting();
        var board = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BoardEntityName);
        if (board is null)
            return;

        var newSeed = $"run-{Guid.NewGuid().ToString("N")[..10]}";
        board.InvokeStrategy(Match3Keys.BoardResetActive, JsonSerializer.Serialize(new ResetRequest(newSeed)));
    }

    private void OnAutoSavePressed()
    {
        _entry.Context.Persistence.Save.RequestSaveGame(Match3Entry.AutoSaveId);
        RefreshSlotList();
    }

    private void OnContinuePressed()
    {
        _input.CancelTargeting();
        _ = _entry.Context.Persistence.Lifecycle.RequestContinueGame();
    }

    private void RequestSave(string slotId)
    {
        _entry.Context.Persistence.Save.RequestSaveGame(slotId);
        RefreshSlotList();
    }

    private void RequestLoad(string slotId)
    {
        _input.CancelTargeting();
        _entry.Context.Persistence.Save.RequestLoadGame(slotId);
    }

    private void RequestDelete(string slotId)
    {
        try
        {
            _entry.Context.Persistence.Save.DeleteSave(slotId);
        }
        catch (InvalidOperationException)
        {
            // Ignore missing slot race.
        }

        RefreshSlotList();
    }

    private static Button AddToolbarButton(Container parent, string text, Action onPressed)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 28)
        };
        btn.AddThemeFontSizeOverride("font_size", 13);
        btn.AddThemeStyleboxOverride("normal", GothicUiTheme.CreatePanelBox(
            new Color(0.095f, 0.105f, 0.165f, 0.96f),
            new Color(0.46f, 0.37f, 0.23f),
            borderWidth: 1,
            cornerRadius: 3,
            shadowSize: 0));
        var norm = (StyleBoxFlat)btn.GetThemeStylebox("normal");
        norm.ContentMarginLeft = 10;
        norm.ContentMarginRight = 11;
        norm.ContentMarginTop = 3;
        norm.ContentMarginBottom = 3;
        var hov = (StyleBoxFlat)norm.Duplicate();
        hov.BgColor = new Color(0.18f, 0.10f, 0.15f, 0.98f);
        hov.BorderColor = GothicUiTheme.BrightGold;
        var prs = (StyleBoxFlat)norm.Duplicate();
        prs.BgColor = new Color(0.26f, 0.085f, 0.135f, 1.0f);
        prs.BorderColor = GothicUiTheme.BrightGold;
        var foc = (StyleBoxFlat)norm.Duplicate();
        foc.BgColor = new Color(0.11f, 0.105f, 0.175f, 0.98f);
        foc.BorderColor = GothicUiTheme.BurnishedGold;
        var dis = (StyleBoxFlat)norm.Duplicate();
        dis.BgColor = new Color(0.055f, 0.055f, 0.085f, 0.72f);
        dis.BorderColor = new Color(0.26f, 0.25f, 0.30f);
        btn.AddThemeStyleboxOverride("hover", hov);
        btn.AddThemeStyleboxOverride("pressed", prs);
        btn.AddThemeStyleboxOverride("focus", foc);
        btn.AddThemeStyleboxOverride("disabled", dis);
        btn.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
        btn.AddThemeColorOverride("font_hover_color", GothicUiTheme.BrightGold);
        btn.AddThemeColorOverride("font_focus_color", GothicUiTheme.ParchmentIvory);
        btn.AddThemeColorOverride("font_pressed_color", Colors.White);
        btn.AddThemeColorOverride("font_hover_pressed_color", GothicUiTheme.BrightGold);
        btn.AddThemeColorOverride("font_disabled_color", new Color(0.48f, 0.48f, 0.54f));
        btn.AddThemeConstantOverride("outline_size", 0);
        btn.Pressed += () =>
        {
            Match3AudioManager.Play(Match3Sfx.UiClick);
            onPressed();
        };
        parent.AddChild(btn);
        return btn;
    }

    private static Button AddButton(Container parent, string text, Action onPressed)
    {
        var btn = new Button { Text = text, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        btn.Pressed += onPressed;
        parent.AddChild(btn);
        return btn;
    }

    private static readonly Dictionary<int, ImageTexture> _mercGemIcons = [];

    private static ImageTexture CreateMercGemIcon(int shape, Color color)
    {
        if (_mercGemIcons.TryGetValue(shape, out var cached))
            return cached;

        const int sz = 14;
        var img = Image.CreateEmpty(sz, sz, false, Image.Format.Rgba8);
        const float mid = (sz - 1) * 0.5f;
        for (var y = 0; y < sz; y++)
        {
            var ny = (y - mid) / mid;
            for (var x = 0; x < sz; x++)
            {
                var nx = (x - mid) / mid;
                var d = shape switch
                {
                    0 => MathF.Sqrt(nx * nx + ny * ny),
                    1 => MathF.Max(MathF.Abs(nx) * 0.866f + MathF.Abs(ny) * 0.5f, MathF.Abs(ny)),
                    2 => MathF.Abs(nx) + MathF.Abs(ny),
                    _ => MathF.Max(MathF.Abs(nx), MathF.Abs(ny))
                };
                if (d <= 0.92f)
                {
                    var isRim = d > 0.72f;
                    var shine = Math.Clamp(1.0f - MathF.Sqrt((nx + 0.25f) * (nx + 0.25f) + (ny + 0.25f) * (ny + 0.25f)) * 0.50f, 0.75f, 1.18f);
                    var c = isRim
                        ? new Color(color.R * 0.35f, color.G * 0.35f, color.B * 0.35f, Math.Clamp((0.92f - d) / 0.18f, 0f, 1f))
                        : new Color(
                            Math.Clamp(color.R * shine, 0f, 1f),
                            Math.Clamp(color.G * shine, 0f, 1f),
                            Math.Clamp(color.B * shine, 0f, 1f),
                            1f);
                    img.SetPixel(x, y, c);
                }
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _mercGemIcons[shape] = tex;
        return tex;
    }

    private static string GetMeta(SaveMetaDataEntry entry, string key) =>
        entry.MetaData.TryGetValue(key, out var val) ? val : "?";
    private static (Label Label, HSlider Slider) AddVolumeRow(GridContainer grid, float initial, Action<float> onChanged)
    {
        var lbl = new Label { VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(88, 22) };
        lbl.AddThemeFontSizeOverride("font_size", 13);
        lbl.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
        grid.AddChild(lbl);

        var slider = new HSlider
        {
            MinValue = 0.0,
            MaxValue = 1.0,
            Step = 0.05,
            Value = initial,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(210, 22)
        };
        slider.ValueChanged += val => onChanged((float)val);
        grid.AddChild(slider);
        return (lbl, slider);
    }

    private void LoadAudioVolumesFromBlackboard()
    {
        var bb = _entry.Context.State.SystemBlackboard;
        if (bb.TryGet<float>(Match3Keys.SystemMasterVolumeKey, out var vm))
            Match3AudioManager.MasterVolume = vm;
        if (bb.TryGet<float>(Match3Keys.SystemSfxVolumeKey, out var vs))
            Match3AudioManager.SfxVolume = vs;
        if (bb.TryGet<float>(Match3Keys.SystemBgmVolumeKey, out var vb))
            Match3AudioManager.BgmVolume = vb;

        _volMasterSlider.SetValueNoSignal(Match3AudioManager.MasterVolume);
        _volSfxSlider.SetValueNoSignal(Match3AudioManager.SfxVolume);
        _volBgmSlider.SetValueNoSignal(Match3AudioManager.BgmVolume);
    }

    private void OnToggleBuildCodex()
    {
        _buildCodexOpen = !_buildCodexOpen;
        _buildOverlay.Visible = _buildCodexOpen;
    }

    private void ShowToast(string text, Color accent, float duration)
    {
        _toastLabel.Text = Match3Loc.FormatForPlatform(text);
        _toastLabel.AddThemeColorOverride("font_color", accent);
        _toastTimer = duration;
        _toastPanel.Visible = true;
    }

    private void BuildCodexOverlay(Control root)
    {
        _buildOverlay = new ColorRect
        {
            Name = "BuildCodexOverlay",
            Color = new Color(0.015f, 0.010f, 0.022f, 0.84f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _buildOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_buildOverlay);

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _buildOverlay.AddChild(center);

        var card = new PanelContainer { CustomMinimumSize = new Vector2(980, 620) };
        card.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.055f, 0.030f, 0.045f, 0.98f),
            GothicUiTheme.BrightGold,
            borderWidth: 2,
            cornerRadius: 6,
            shadowSize: 28,
            shadowColor: new Color(0f, 0f, 0f, 0.85f)));
        center.AddChild(card);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 18);
        margin.AddThemeConstantOverride("margin_bottom", 18);
        card.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        margin.AddChild(vbox);

        _buildTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_buildTitleLabel, 24, GothicUiTheme.BrightGold);
        vbox.AddChild(_buildTitleLabel);

        _buildLegendLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _buildLegendLabel.AddThemeFontSizeOverride("font_size", 13);
        _buildLegendLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.80f, 0.62f));
        vbox.AddChild(_buildLegendLabel);

        vbox.AddChild(new HSeparator());

        var cols = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 18);
        vbox.AddChild(cols);

        _buildLeftLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _buildLeftLabel.AddThemeFontSizeOverride("normal_font_size", 14);
        cols.AddChild(_buildLeftLabel);

        _buildRightLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = false,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _buildRightLabel.AddThemeFontSizeOverride("normal_font_size", 14);
        cols.AddChild(_buildRightLabel);

        _buildCloseBtn = AddButton(vbox, string.Empty, OnToggleBuildCodex);
    }

    private void RefreshBuildCodexContent(Origo.Core.Abstractions.Entity.ISndEntity? battle)
    {
        if (battle is null)
            return;

        var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);
        var owned = battle.TryGetData(Match3Keys.AugmentsOwnedKey, out var oList) && !oList.Items.IsDefault ? oList.Items : [];
        var ownedSet = new HashSet<string>(owned, StringComparer.Ordinal);
        var bans = battle.TryGetData(Match3Keys.BattleThemeBansKey, out var bState) ? bState : ThemeBanState.Empty;
        var level = Math.Max(1, EntityDataReader.ReadInt(battle, Match3Keys.BattleLevel, 1));
        var classDef = StarterClassCatalog.Resolve(EntityDataReader.ReadString(battle, Match3Keys.BattleClassId));
        var dailyMod = DailyRunCatalog.FindModifier(EntityDataReader.ReadString(battle, Match3Keys.BattleDailyModifierId));

        var left = new System.Text.StringBuilder();
        left.Append("[color=#f4ca6e][b]").Append(Match3Loc.Tr(_lang, "build.weapons")).Append("[/b][/color]\n");
        left.Append("[color=#cbb79f]").Append(isEn ? classDef.NameEn : classDef.NameZh)
            .Append(" · Lv.").Append(level).Append(" · ").Append(owned.Length).Append(isEn ? " Talents" : " 项天赋").Append("[/color]\n");
        if (dailyMod is not null)
            left.Append("[color=#ff8a8a]DAILY: ").Append(isEn ? dailyMod.NameEn : dailyMod.NameZh).Append("[/color]\n");
        left.Append('\n');

        foreach (var theme in TalentCatalog.AllThemes)
        {
            if (bans.IsThemeBanned(theme.Id))
                continue;

            var nodes = TalentCatalog.GetNodesInTheme(theme.Id);
            var lines = nodes.Where(static n => !n.IsStandalone).GroupBy(static n => n.LineId!);
            left.Append("[color=").Append(theme.AccentHex).Append("][b]").Append(isEn ? theme.NameEn : theme.NameZh).Append("[/b][/color]\n");
            foreach (var grp in lines)
            {
                var ordered = grp.OrderBy(static n => n.Tier).ToList();
                var ownedTier = TalentCatalog.GetOwnedLineTier(grp.Key, owned);
                var maxTier = ordered.Count;
                var pips = new string('■', ownedTier) + new string('□', Math.Max(0, maxTier - ownedTier));
                var displayNode = ownedTier > 0 ? ordered[ownedTier - 1] : ordered[0];
                var lineName = isEn ? displayNode.NameEn : displayNode.NameZh;
                var col = ownedTier >= maxTier ? "#ff9cf0" : (ownedTier > 0 ? "#f4e6c8" : "#888092");
                var status = ownedTier >= maxTier
                    ? (isEn ? " ★ MAXED" : " ★ 满阶")
                    : $" Lv.{ownedTier}/{maxTier}";
                left.Append("  [color=").Append(col).Append(']').Append(pips).Append("  ").Append(lineName).Append(status).Append("[/color]\n");
            }
        }
        _buildLeftLabel.Text = Match3Loc.FormatForPlatform(left.ToString());

        var right = new System.Text.StringBuilder();
        right.Append("[color=#f4ca6e][b]").Append(Match3Loc.Tr(_lang, "build.relics_mercs")).Append("[/b][/color]\n");
        var ownedPerks = owned
            .Select(TalentCatalog.FindNode)
            .Where(static n => n is not null && n.IsStandalone)
            .ToList();
        if (ownedPerks.Count == 0)
        {
            right.Append("[color=#8e8599]").Append(isEn ? "(No unique perks acquired yet)" : "（尚未获取专属专长）").Append("[/color]\n");
        }
        else
        {
            foreach (var p in ownedPerks)
            {
                if (p is null) continue;
                var col = p.Rarity == AugmentRarity.Prismatic ? "#f08cff" : (p.Rarity == AugmentRarity.Gold ? "#f4ca6e" : "#dcd8e4");
                right.Append("[color=").Append(col).Append("]• ").Append(isEn ? p.NameEn : p.NameZh).Append("[/color] [color=#aba2b2]- ")
                    .Append(isEn ? p.DescEn : p.DescZh).Append("[/color]\n");
            }
        }

        right.Append("\n[color=#ff6870][b]").Append(Match3Loc.Tr(_lang, "build.augments")).Append("[/b][/color]\n");
        foreach (var bannedId in bans.BannedThemes)
        {
            var bt = TalentCatalog.FindTheme(bannedId);
            if (bt is null) continue;
            right.Append("[color=#b5787e]✕ ").Append(isEn ? bt.NameEn : bt.NameZh).Append(" — ")
                .Append(isEn ? bt.SummaryEn : bt.SummaryZh).Append("[/color]\n");
        }
        _buildRightLabel.Text = Match3Loc.FormatForPlatform(right.ToString());
    }

    private void BuildBossRitualBanner(Control root)
    {
        _ritualBannerPanel = new PanelContainer
        {
            Name = "BossRitualBanner",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _ritualBannerPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _ritualBannerPanel.OffsetLeft = -340;
        _ritualBannerPanel.OffsetRight = 340;
        _ritualBannerPanel.OffsetTop = 56;
        _ritualBannerPanel.OffsetBottom = 104;
        _ritualBannerPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.24f, 0.035f, 0.065f, 0.96f),
            new Color(1.0f, 0.36f, 0.40f, 0.98f),
            borderWidth: 2,
            cornerRadius: 6,
            shadowSize: 16,
            shadowColor: new Color(0.85f, 0.12f, 0.18f, 0.55f)));
        root.AddChild(_ritualBannerPanel);

        var m = new MarginContainer();
        m.AddThemeConstantOverride("margin_left", 14);
        m.AddThemeConstantOverride("margin_right", 14);
        m.AddThemeConstantOverride("margin_top", 5);
        m.AddThemeConstantOverride("margin_bottom", 6);
        _ritualBannerPanel.AddChild(m);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        m.AddChild(v);

        _ritualBannerLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _ritualBannerLabel.AddThemeFontSizeOverride("font_size", 14);
        _ritualBannerLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.90f, 0.62f));
        v.AddChild(_ritualBannerLabel);

        _ritualBannerBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 100,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 7)
        };
        v.AddChild(_ritualBannerBar);
    }

    private void BuildToastAndComboCallout(Control root)
    {
        _toastPanel = new PanelContainer
        {
            Name = "FeatToastPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _toastPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _toastPanel.OffsetLeft = -280;
        _toastPanel.OffsetRight = 280;
        _toastPanel.OffsetTop = 108;
        _toastPanel.OffsetBottom = 144;
        _toastPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.085f, 0.045f, 0.065f, 0.95f),
            GothicUiTheme.BrightGold,
            borderWidth: 2,
            cornerRadius: 6,
            shadowSize: 14,
            shadowColor: new Color(0.85f, 0.62f, 0.18f, 0.45f)));
        root.AddChild(_toastPanel);

        var tm = new MarginContainer();
        tm.AddThemeConstantOverride("margin_left", 14);
        tm.AddThemeConstantOverride("margin_right", 14);
        tm.AddThemeConstantOverride("margin_top", 4);
        tm.AddThemeConstantOverride("margin_bottom", 4);
        _toastPanel.AddChild(tm);

        _toastLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _toastLabel.AddThemeFontSizeOverride("font_size", 15);
        tm.AddChild(_toastLabel);

        _comboCalloutPanel = new PanelContainer
        {
            Name = "ComboCalloutPanel",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _comboCalloutPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        _comboCalloutPanel.OffsetLeft = 24;
        _comboCalloutPanel.OffsetTop = 64;
        _comboCalloutPanel.OffsetRight = 320;
        _comboCalloutPanel.OffsetBottom = 104;
        _comboCalloutPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.09f, 0.03f, 0.055f, 0.88f),
            GothicUiTheme.BrightGold,
            borderWidth: 1,
            cornerRadius: 5));
        root.AddChild(_comboCalloutPanel);

        _comboCalloutLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_comboCalloutLabel, 20, GothicUiTheme.BrightGold);
        _comboCalloutPanel.AddChild(_comboCalloutLabel);
    }

}

file static class EntityDataReader
{
    public static bool ReadBool(Origo.Core.Abstractions.Entity.ISndEntity? entity, string key, bool fallback = false) =>
        entity is not null && entity.TryGetData<bool>(key, out var value) ? value : fallback;

    public static float ReadFloat(Origo.Core.Abstractions.Entity.ISndEntity? entity, string key, float fallback = 0f) =>
        entity is not null && entity.TryGetData<float>(key, out var value) ? value : fallback;

    public static int ReadInt(Origo.Core.Abstractions.Entity.ISndEntity? entity, string key, int fallback = 0) =>
        entity is not null && entity.TryGetData<int>(key, out var value) ? value : fallback;

    public static string? ReadString(Origo.Core.Abstractions.Entity.ISndEntity? entity, string key, string? fallback = null) =>
        entity is not null && entity.TryGetData<string>(key, out var value) ? value : fallback;
}
