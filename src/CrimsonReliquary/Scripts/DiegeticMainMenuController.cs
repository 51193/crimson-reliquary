using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;
using Origo.Core.Abstractions.Lifecycle;
using Origo.Core.Save.Meta;
using Origo.GodotAdapter;
using CrimsonReliquary.Logic;
using CrimsonReliquary.Logic.Strategies;

namespace CrimsonReliquary;

/// <summary>
///     Drives the narrative first-person 3D diegetic Main Menu on the Gothic study desk:
///     ray-picks physical 3D heirlooms (embroidered crimson shroud, Chronicle Grimoire,
///     scroll cradle &amp; 3 fan-out wax-sealed save scrolls, mechanical Blood-Moon Astrolabe,
///     illuminated manuscript &amp; quill, silver resume bolt, brass candle snuffer), animates
///     tactile hover/click reactions, updates room lighting mood, and launches zero-black-screen
///     transitions directly into gameplay.
/// </summary>
public partial class DiegeticMainMenuController : Node
{
    private static readonly string[] _manualSlots = ["slot_1", "slot_2", "slot_3"];

    /// <summary>Optional hook for automated visual audits to force the 3D save scrolls unfurled.</summary>
    public static bool AuditForceScrollsExpanded { get; set; }

    /// <summary>Optional hook for automated visual audits to display the 6-tier Blood Pact Codex.</summary>
    public static bool AuditForceCodexOpen { get; set; }

    /// <summary>Debug showcase hook to trigger the 3D Black-Hole Orrery emergence cinematic immediately.</summary>
    public static bool DebugTriggerOrreryIntro { get; set; }

    /// <summary>Tracks whether a live run has been started in this session (enables Resume silver bolt).</summary>
    public static bool HasActiveRun { get; set; }

    private readonly Match3Entry _entry;
    private readonly Match3InputController _input;

    private ISessionRun? _trackedSession;
    private GothicStudySceneBuilder.DiegeticDeskMenuRig? _rig;
    private Font? _cjkFont;

    // Minimal floating atmospheric title crest + subtle bottom hover whisper + compact Ascension Dock & 15-Tier Codex
    private CanvasLayer _overlayLayer = null!;
    private Control _overlayRoot = null!;
    private PanelContainer _titleCard = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private PanelContainer _whisperPanel = null!;
    private Label _whisperLabel = null!;
    private PanelContainer _classDockPanel = null!;
    private readonly Button[] _classButtons = new Button[3];
    private Button _dailyToggleBtn = null!;
    private Label _classDescLabel = null!;
    private Label _featsBadgeLabel = null!;
    private string _selectedClassId = StarterClassCatalog.DefaultClassId;
    private bool _dailyMode;
    private int _featsCount;
    private PanelContainer _ascDockPanel = null!;
    private Button _ascPrevBtn = null!;
    private Button _ascCodexBtn = null!;
    private Button _ascNextBtn = null!;
    private Control _codexBackdrop = null!;
    private Label _codexTitleLabel = null!;
    private Label _codexSubLabel = null!;
    private Label _codexHighestLabel = null!;
    private Label _codexLeftHeader = null!;
    private Label _codexRightHeader = null!;
    private VBoxContainer _codexLeftCol = null!;
    private VBoxContainer _codexRightCol = null!;
    private Button _codexPrevBtn = null!;
    private Button _codexCloseBtn = null!;
    private Button _codexNextBtn = null!;
    private bool _codexOpen;
    private string _renderedCodexKey = string.Empty;
    private PanelContainer _orreryUnlockBanner = null!;
    private Label _orreryUnlockBannerLabel = null!;
    private float _orreryUnlockBannerTimer;
    private float _orreryIntroTimer = -1f;
    private bool _orreryIntroLanded;
    private Node3D? _blackHoleRig;
    private Node3D? _blackHoleOuterRing;
    private Node3D? _blackHoleInnerRing;
    private OmniLight3D? _portalLight;
    private readonly List<PortalParticle> _portalParticles = [];
    private MeshInstance3D? _landingShockwave;
    private StandardMaterial3D? _landingShockwaveMat;

    private sealed class PortalParticle
    {
        public MeshInstance3D Mesh = null!;
        public StandardMaterial3D Material = null!;
        public float BaseAngle;
        public float BaseRadius;
        public float HeightOffset;
        public float AngularSpeed;
        public float DriftSpeed;
        public float BurstSpeed;
        public float BaseScale;
        public float Phase;
    }

    private string _lang = Match3Loc.DefaultLanguage;
    private int _ascension;
    private int _highestClearedAscension = -1;
    private bool _scrollsExpanded;
    private float _scrollsOpenBlend;
    private string? _hoveredActionId;
    private string? _hoveredScrollSlot;
    private bool _hasAnySave;
    private double _saveRefreshTimer;
    private float _elapsed;
    private float _astrolabeSpinBoost;
    private float _quillDipTimer;
    private float _quitSnuffTimer = -1f;
    private Dictionary<string, SaveMetaDataEntry> _cachedSaves = new(StringComparer.Ordinal);

    /// <summary>Creates the diegetic 3D main menu controller.</summary>
    public DiegeticMainMenuController(Match3Entry entry, Match3InputController input)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(input);
        _entry = entry;
        _input = input;
    }

    /// <inheritdoc />
    public override void _Ready()
    {
        var theme = GothicUiTheme.CreateTheme();
        _cjkFont = theme.DefaultFont;
        SyncPreferencesFromBlackboard();
        BuildAtmosphericOverlay(theme);
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
        CleanupBlackHoleRig();
        _rig = null;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_entry.Context.Persistence.Lifecycle.IsBootstrapCompleted)
            return;

        var dt = (float)Math.Clamp(delta, 0.0, 0.1);
        _elapsed += dt;

        // Handle dramatic candle-snuff beat before exiting cleanly
        if (_quitSnuffTimer >= 0f)
        {
            _quitSnuffTimer += dt;
            if (_quitSnuffTimer >= 0.42f)
            {
                _quitSnuffTimer = -1f;
                GetTree().Quit(0);
            }
        }

        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var board = session?.FindByName(Match3Keys.BoardEntityName);
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        if (session is null || board is null)
            return;

        var stage = board.GetNodeFromSnd<Node3D>("main");
        if (stage is null || !GodotObject.IsInstanceValid(stage))
            return;

        if (!ReferenceEquals(session, _trackedSession))
        {
            _trackedSession = session;
            _rig = null;
            _scrollsExpanded = false;
            _scrollsOpenBlend = 0f;
            _hoveredActionId = null;
            _hoveredScrollSlot = null;
            RefreshSavesCache();
        }

        EnsureMenuPropsBuilt(stage);
        SyncPreferencesFromBlackboard();

        var started = battle is null || (battle.TryGetData<bool>(Match3Keys.BattleStarted, out var isStarted) && isStarted);
        var gameOver = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleGameOver, out var isGameOver) && isGameOver;
        var victory = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleVictory, out var isVictory) && isVictory;
        var menuPose = Match3EffectsController.MenuPoseAmount;
        if (started && menuPose < 0.25f)
            HasActiveRun = true;
        var interactive = !started && menuPose > 0.72f && _quitSnuffTimer < 0f && !_codexOpen && !AuditForceCodexOpen;

        if (!started)
            Match3EffectsController.TargetAscension = _ascension;

        // First-victory Dimensional Rift Orrery Emergence Cinematic trigger (waits until seated desk pose settles cleanly)
        if (!started && menuPose > 0.96f && _rig is not null && _orreryIntroTimer < 0f)
        {
            var sysBb = _entry.Context.State.SystemBlackboard;
            var pendingIntro = sysBb.TryGet<bool>(Match3Keys.SystemOrreryIntroPendingKey, out var pi) && pi;
            if (DebugTriggerOrreryIntro)
            {
                DebugTriggerOrreryIntro = false;
                if (_highestClearedAscension < 0)
                {
                    _highestClearedAscension = 0;
                    sysBb.SetValue(Match3Keys.SystemHighestClearedAscensionKey, 0);
                }
                sysBb.SetValue(Match3Keys.SystemOrreryIntroPendingKey, false);
                StartOrreryBlackHoleIntro();
            }
            else if (pendingIntro && _highestClearedAscension >= 0)
            {
                sysBb.SetValue(Match3Keys.SystemOrreryIntroPendingKey, false);
                StartOrreryBlackHoleIntro();
            }
        }

        if (_orreryUnlockBannerTimer > 0f)
            _orreryUnlockBannerTimer = MathF.Max(0f, _orreryUnlockBannerTimer - dt);

        _saveRefreshTimer += dt;
        if (_saveRefreshTimer >= 0.65 && menuPose > 0.10f)
        {
            _saveRefreshTimer = 0;
            RefreshSavesCache();
        }

        if (interactive)
        {
            if (Match3EffectsController.AuditShroudHoverOverride is { } auditHover)
            {
                var forcedAction = auditHover > 0.5f ? "start" : null;
                if (!string.Equals(_hoveredActionId, forcedAction, StringComparison.Ordinal) || _hoveredScrollSlot is not null)
                {
                    _hoveredActionId = forcedAction;
                    _hoveredScrollSlot = null;
                    UpdateWhisperText();
                }

                Match3EffectsController.ShroudHoverTarget = auditHover;
            }
            else
            {
                var mousePos = GetViewport().GetMousePosition();
                UpdateHoverFromMouse(mousePos, !gameOver && !victory);
            }
        }
        else
        {
            if (_hoveredActionId is not null || _hoveredScrollSlot is not null)
                Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
            _hoveredActionId = null;
            _hoveredScrollSlot = null;
            Match3EffectsController.ShroudHoverTarget = 0f;
            if (started)
            {
                _scrollsExpanded = false;
                _codexOpen = false;
            }
        }

        Update3DMenuArtifacts(menuPose, !gameOver && !victory, dt);
        UpdateAtmosphericOverlay(menuPose);
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_entry.Context.Persistence.Lifecycle.IsBootstrapCompleted || _quitSnuffTimer >= 0f)
            return;

        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        var started = battle is null || (battle.TryGetData<bool>(Match3Keys.BattleStarted, out var isStarted) && isStarted);
        if (started || Match3EffectsController.MenuPoseAmount <= 0.72f)
            return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            if (_codexOpen)
            {
                _codexOpen = false;
                Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.90f);
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_scrollsExpanded)
            {
                _scrollsExpanded = false;
                Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.90f);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (_codexOpen || AuditForceCodexOpen)
            return;

        if (@event is InputEventScreenTouch st && st.Pressed)
        {
            var gOver = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleGameOver, out var isGO) && isGO;
            var gVic = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleVictory, out var isV) && isV;
            UpdateHoverFromMouse(st.Position, !gOver && !gVic);
            if (_hoveredScrollSlot is { } tapSlot)
            {
                HandleScrollClick(tapSlot, false);
                GetViewport().SetInputAsHandled();
            }
            else if (_hoveredActionId is not null)
            {
                HandleArtifactClick(_hoveredActionId);
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (@event is not InputEventMouseButton mb || !mb.Pressed)
            return;

        var gameOver = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleGameOver, out var isGameOver) && isGameOver;
        var victory = battle is not null && battle.TryGetData<bool>(Match3Keys.BattleVictory, out var isVictory) && isVictory;
        UpdateHoverFromMouse(mb.Position, !gameOver && !victory);

        // Mouse wheel over the 3D Eclipse Orrery dial smoothly increments / decrements Ascension A0..A15!
        if ((mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown) &&
            string.Equals(_hoveredActionId, "difficulty", StringComparison.Ordinal))
        {
            StepAscension(mb.ButtonIndex == MouseButton.WheelUp ? 1 : -1, wrap: false);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex != MouseButton.Left && mb.ButtonIndex != MouseButton.Right)
            return;

        if (_hoveredScrollSlot is { } slotId)
        {
            HandleScrollClick(slotId, mb.ButtonIndex == MouseButton.Right);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Right && string.Equals(_hoveredActionId, "difficulty", StringComparison.Ordinal))
        {
            StepAscension(-1, wrap: true);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left && _hoveredActionId is { } actionId)
        {
            HandleArtifactClick(actionId);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (mb.ButtonIndex == MouseButton.Left && _scrollsExpanded)
        {
            _scrollsExpanded = false;
            Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.90f);
            GetViewport().SetInputAsHandled();
        }
    }

    private void EnsureMenuPropsBuilt(Node3D stage)
    {
        if (_rig is not null && GodotObject.IsInstanceValid(_rig.Root))
            return;

        var old = stage.GetNodeOrNull<Node3D>("DiegeticMenuProps");
        if (old is not null && GodotObject.IsInstanceValid(old))
        {
            stage.RemoveChild(old);
            old.QueueFree();
        }

        _rig = GothicStudySceneBuilder.BuildDiegeticMenuProps(stage, _cjkFont);
        RefreshSavesCache();
        RefreshLocalizedLabels();
    }

    private void SyncPreferencesFromBlackboard()
    {
        var sysBb = _entry.Context.State.SystemBlackboard;
        var nextLang = sysBb.TryGet<string>(Match3Keys.SystemLangKey, out var savedLang) && savedLang is not null &&
            (string.Equals(savedLang, Match3Loc.LangEn, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(savedLang, Match3Loc.LangZh, StringComparison.OrdinalIgnoreCase))
            ? savedLang.ToLowerInvariant()
            : Match3Loc.DefaultLanguage;

        var nextCleared = sysBb.TryGet<int>(Match3Keys.SystemHighestClearedAscensionKey, out var savedCleared)
            ? Match3Balance.ClampAscension(savedCleared)
            : -1;
        var maxUnlocked = Match3Balance.MaxUnlockedAscension(nextCleared);
        var hasSavedAsc = sysBb.TryGet<int>(Match3Keys.SystemAscensionKey, out var savedAsc);
        var nextAsc = hasSavedAsc ? Math.Clamp(savedAsc, 0, maxUnlocked) : 0;
        if (hasSavedAsc && savedAsc != nextAsc)
            sysBb.SetValue(Match3Keys.SystemAscensionKey, nextAsc);
        var nextClass = sysBb.TryGet<string>(Match3Keys.SystemStarterClassKey, out var savedClass) && !string.IsNullOrWhiteSpace(savedClass)
            ? StarterClassCatalog.Resolve(savedClass).Id
            : StarterClassCatalog.DefaultClassId;
        var nextDaily = sysBb.TryGet<bool>(Match3Keys.SystemDailyModeKey, out var savedDaily) && savedDaily;
        var nextFeats = FeatsCatalog.DeserializeSet(sysBb.TryGet<string>(Match3Keys.SystemFeatsJsonKey, out var rawFeats) ? rawFeats : null).Count;

        if (!string.Equals(nextLang, _lang, StringComparison.Ordinal) || nextAsc != _ascension || nextCleared != _highestClearedAscension ||
            !string.Equals(nextClass, _selectedClassId, StringComparison.Ordinal) || nextDaily != _dailyMode || nextFeats != _featsCount)
        {
            _lang = nextLang;
            _ascension = nextAsc;
            _highestClearedAscension = nextCleared;
            _selectedClassId = nextClass;
            _dailyMode = nextDaily;
            _featsCount = nextFeats;
            RefreshLocalizedLabels();
        }
    }

    private void BuildAtmosphericOverlay(Theme theme)
    {
        _overlayLayer = new CanvasLayer { Name = "DiegeticMenuOverlayLayer", Layer = 8 };
        AddChild(_overlayLayer);

        _overlayRoot = new Control
        {
            Name = "DiegeticMenuOverlayRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Theme = theme
        };
        _overlayRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlayLayer.AddChild(_overlayRoot);

        // Soft feathered dark-smoke atmospheric gradient strictly behind the top title crest (NO hard box!)
        var titleVignette = new TextureRect
        {
            Texture = CreateTopVignetteTexture(),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleVignette.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        titleVignette.OffsetTop = 0;
        titleVignette.OffsetBottom = 148;
        _overlayRoot.AddChild(titleVignette);

        // Ornate Gothic wrought-brass & obsidian-damask heraldic crest banner — generous bottom inset keeps subtitle 100% clear of the inner gold border!
        _titleCard = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            GrowHorizontal = Control.GrowDirection.Both
        };
        _titleCard.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _titleCard.OffsetLeft = -280;
        _titleCard.OffsetRight = 280;
        _titleCard.OffsetTop = 4;
        _titleCard.OffsetBottom = 86;
        _titleCard.AddThemeStyleboxOverride("panel", GothicUiTheme.CreateOrnateTarotCardStyle(
            "ui_menu_header_banner.png",
            new Color(0.032f, 0.022f, 0.042f, 0.88f),
            new Color(0.84f, 0.68f, 0.36f, 0.90f)));
        _overlayRoot.AddChild(_titleCard);

        var titleMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        titleMargin.AddThemeConstantOverride("margin_left", 40);
        titleMargin.AddThemeConstantOverride("margin_right", 40);
        titleMargin.AddThemeConstantOverride("margin_top", 8);
        titleMargin.AddThemeConstantOverride("margin_bottom", 18);
        _titleCard.AddChild(titleMargin);

        var titleBox = new VBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        titleBox.AddThemeConstantOverride("separation", 1);
        titleMargin.AddChild(titleBox);

        _titleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleGildedTitle(_titleLabel, 26, GothicUiTheme.BrightGold);
        _titleLabel.AddThemeConstantOverride("outline_size", 6);
        _titleLabel.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.02f, 0.05f, 0.96f));
        titleBox.AddChild(_titleLabel);

        _subtitleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _subtitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _subtitleLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.90f, 0.78f, 0.98f));
        _subtitleLabel.AddThemeConstantOverride("outline_size", 4);
        _subtitleLabel.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.02f, 0.05f, 0.95f));
        titleBox.AddChild(_subtitleLabel);

        // Sleek seamless dark-obsidian & antique-gold bottom whisper bar anchored cleanly BETWEEN Left Class Dock & Right Ascension Dock (ZERO overlap at 1280px+!)
        _whisperPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _whisperPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        _whisperPanel.OffsetLeft = 456;
        _whisperPanel.OffsetRight = -320;
        _whisperPanel.OffsetTop = -44;
        _whisperPanel.OffsetBottom = -6;
        _whisperPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.040f, 0.024f, 0.046f, 0.92f),
            new Color(0.82f, 0.65f, 0.35f, 0.88f),
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 12,
            shadowColor: new Color(0.0f, 0.0f, 0.0f, 0.72f)));
        _overlayRoot.AddChild(_whisperPanel);

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        _whisperPanel.AddChild(margin);

        _whisperLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _whisperLabel.AddThemeFontSizeOverride("font_size", 13);
        _whisperLabel.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
        margin.AddChild(_whisperLabel);

        // Top unlock notification banner displayed after the first victory when the 3D Orrery drops from the void rift
        _orreryUnlockBanner = new PanelContainer
        {
            Name = "OrreryUnlockBanner",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            GrowHorizontal = Control.GrowDirection.Both
        };
        _orreryUnlockBanner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        _orreryUnlockBanner.OffsetLeft = -340;
        _orreryUnlockBanner.OffsetRight = 340;
        _orreryUnlockBanner.OffsetTop = 94;
        _orreryUnlockBanner.OffsetBottom = 136;
        _orreryUnlockBanner.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.145f, 0.036f, 0.062f, 0.96f),
            new Color(1.0f, 0.82f, 0.36f, 0.98f),
            borderWidth: 2,
            cornerRadius: 8,
            shadowSize: 18,
            shadowColor: new Color(0.85f, 0.24f, 0.16f, 0.45f)));
        _overlayRoot.AddChild(_orreryUnlockBanner);

        var unlockMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        unlockMargin.AddThemeConstantOverride("margin_left", 18);
        unlockMargin.AddThemeConstantOverride("margin_right", 18);
        unlockMargin.AddThemeConstantOverride("margin_top", 6);
        unlockMargin.AddThemeConstantOverride("margin_bottom", 6);
        _orreryUnlockBanner.AddChild(unlockMargin);

        _orreryUnlockBannerLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        GothicUiTheme.StyleGildedTitle(_orreryUnlockBannerLabel, 15, GothicUiTheme.BrightGold);
        unlockMargin.AddChild(_orreryUnlockBannerLabel);

        // Compact Gothic Eclipse Ascension Quick-Control Dock tucked cleanly in the bottom-right dark floor corner!
        _ascDockPanel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _ascDockPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _ascDockPanel.OffsetLeft = -308;
        _ascDockPanel.OffsetRight = -14;
        _ascDockPanel.OffsetTop = -44;
        _ascDockPanel.OffsetBottom = -6;
        _ascDockPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.042f, 0.022f, 0.046f, 0.94f),
            new Color(0.84f, 0.64f, 0.34f, 0.90f),
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 10,
            shadowColor: new Color(0.0f, 0.0f, 0.0f, 0.65f)));
        _overlayRoot.AddChild(_ascDockPanel);

        var dockMargin = new MarginContainer();
        dockMargin.AddThemeConstantOverride("margin_left", 6);
        dockMargin.AddThemeConstantOverride("margin_right", 6);
        dockMargin.AddThemeConstantOverride("margin_top", 4);
        dockMargin.AddThemeConstantOverride("margin_bottom", 4);
        _ascDockPanel.AddChild(dockMargin);

        var dockRow = new HBoxContainer();
        dockRow.AddThemeConstantOverride("separation", 6);
        dockMargin.AddChild(dockRow);

        _ascPrevBtn = new Button { Text = "◀", CustomMinimumSize = new Vector2(32, 26) };
        GothicUiTheme.ApplyGhostSecondaryButton(_ascPrevBtn, new Color(0.92f, 0.78f, 0.46f));
        _ascPrevBtn.Pressed += () => StepAscension(-1, wrap: true);
        dockRow.AddChild(_ascPrevBtn);

        _ascCodexBtn = new Button
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 26)
        };
        GothicUiTheme.ApplyGhostSecondaryButton(_ascCodexBtn, new Color(1.0f, 0.56f, 0.58f));
        _ascCodexBtn.Pressed += () =>
        {
            _scrollsExpanded = false;
            _codexOpen = !_codexOpen;
            Match3AudioManager.Play(Match3Sfx.PaperRustle, _codexOpen ? 1.06f : 0.90f);
            RebuildCodexRows();
        };
        dockRow.AddChild(_ascCodexBtn);

        _ascNextBtn = new Button { Text = "▶", CustomMinimumSize = new Vector2(32, 26) };
        GothicUiTheme.ApplyGhostSecondaryButton(_ascNextBtn, new Color(0.92f, 0.78f, 0.46f));
        _ascNextBtn.Pressed += () => StepAscension(1, wrap: true);
        dockRow.AddChild(_ascNextBtn);

        BuildShroudCalloutAndClassDock();
        BuildBloodPactCodexOverlay();
        RefreshLocalizedLabels();
    }

    private void BuildBloodPactCodexOverlay()
    {
        _codexBackdrop = new ColorRect
        {
            Name = "BloodPactCodexBackdrop",
            Color = new Color(0.012f, 0.006f, 0.016f, 0.86f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            Visible = false
        };
        _codexBackdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlayRoot.AddChild(_codexBackdrop);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _codexBackdrop.AddChild(center);

        // Two-page open Gothic Blood-Pact Grimoire spread displaying ALL 16 tiers (A00..A07 left, A08..A15 right) with ZERO scroll clipping!
        var outerFrame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(1248, 756)
        };
        outerFrame.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.095f, 0.042f, 0.038f, 0.99f),
            new Color(0.90f, 0.70f, 0.36f, 0.98f),
            borderWidth: 2,
            cornerRadius: 8,
            shadowSize: 36,
            shadowColor: new Color(0.0f, 0.0f, 0.0f, 0.92f)));
        center.AddChild(outerFrame);

        var outerMargin = new MarginContainer();
        outerMargin.AddThemeConstantOverride("margin_left", 8);
        outerMargin.AddThemeConstantOverride("margin_right", 8);
        outerMargin.AddThemeConstantOverride("margin_top", 8);
        outerMargin.AddThemeConstantOverride("margin_bottom", 8);
        outerFrame.AddChild(outerMargin);

        var bookPanel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        bookPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.052f, 0.026f, 0.036f, 0.98f),
            new Color(0.68f, 0.50f, 0.26f, 0.86f),
            borderWidth: 1,
            cornerRadius: 5));
        outerMargin.AddChild(bookPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        bookPanel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        margin.AddChild(vbox);

        // Ornate top grimoire header crest with gilded corner flourishes
        var headerBox = new VBoxContainer();
        headerBox.AddThemeConstantOverride("separation", 2);
        vbox.AddChild(headerBox);

        var titleBand = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        titleBand.AddThemeConstantOverride("separation", 14);
        headerBox.AddChild(titleBand);

        var leftFlourish = new Label { Text = "✦ ───" };
        leftFlourish.AddThemeFontSizeOverride("font_size", 14);
        leftFlourish.AddThemeColorOverride("font_color", new Color(0.84f, 0.66f, 0.34f, 0.86f));
        titleBand.AddChild(leftFlourish);

        _codexTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        GothicUiTheme.StyleGildedTitle(_codexTitleLabel, 25, GothicUiTheme.BrightGold);
        titleBand.AddChild(_codexTitleLabel);

        var rightFlourish = new Label { Text = "─── ✦" };
        rightFlourish.AddThemeFontSizeOverride("font_size", 14);
        rightFlourish.AddThemeColorOverride("font_color", new Color(0.84f, 0.66f, 0.34f, 0.86f));
        titleBand.AddChild(rightFlourish);

        var subRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        subRow.AddThemeConstantOverride("separation", 18);
        headerBox.AddChild(subRow);

        _codexSubLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _codexSubLabel.AddThemeFontSizeOverride("font_size", 13);
        _codexSubLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.82f, 0.70f));
        subRow.AddChild(_codexSubLabel);

        _codexHighestLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _codexHighestLabel.AddThemeFontSizeOverride("font_size", 13);
        _codexHighestLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.78f, 0.36f));
        subRow.AddChild(_codexHighestLabel);

        var topRule = new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.76f, 0.58f, 0.28f, 0.52f)
        };
        vbox.AddChild(topRule);

        // Two-page spread: Left Folio (A00..A07) | Sculpted Book-Binding Spine Gutter | Right Folio (A08..A15)
        var spread = new HBoxContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        spread.AddThemeConstantOverride("separation", 12);
        vbox.AddChild(spread);

        var leftPage = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        leftPage.AddThemeConstantOverride("separation", 5);
        spread.AddChild(leftPage);

        _codexLeftHeader = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _codexLeftHeader.AddThemeFontSizeOverride("font_size", 12);
        _codexLeftHeader.AddThemeColorOverride("font_color", new Color(0.88f, 0.72f, 0.42f, 0.92f));
        leftPage.AddChild(_codexLeftHeader);

        _codexLeftCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _codexLeftCol.AddThemeConstantOverride("separation", 5);
        leftPage.AddChild(_codexLeftCol);

        // Tactile leather book-spine binding gutter with twin gilded spine fillets & central blood-gold clasp diamond
        var spineContainer = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(20, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        spineContainer.AddThemeConstantOverride("separation", 3);
        spread.AddChild(spineContainer);

        spineContainer.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.72f, 0.54f, 0.26f, 0.50f)
        });

        var spineCenterVBox = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(10, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        spineCenterVBox.AddThemeConstantOverride("separation", 14);
        spineContainer.AddChild(spineCenterVBox);

        spineCenterVBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(4, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.020f, 0.008f, 0.014f, 0.90f)
        });
        var spineClasp = new Label { Text = "✦", HorizontalAlignment = HorizontalAlignment.Center };
        spineClasp.AddThemeFontSizeOverride("font_size", 14);
        spineClasp.AddThemeColorOverride("font_color", new Color(0.96f, 0.76f, 0.36f, 0.92f));
        spineCenterVBox.AddChild(spineClasp);
        spineCenterVBox.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(4, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.020f, 0.008f, 0.014f, 0.90f)
        });

        spineContainer.AddChild(new ColorRect
        {
            CustomMinimumSize = new Vector2(1, 0),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            Color = new Color(0.72f, 0.54f, 0.26f, 0.50f)
        });

        var rightPage = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        rightPage.AddThemeConstantOverride("separation", 5);
        spread.AddChild(rightPage);

        _codexRightHeader = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _codexRightHeader.AddThemeFontSizeOverride("font_size", 12);
        _codexRightHeader.AddThemeColorOverride("font_color", new Color(0.98f, 0.48f, 0.42f, 0.94f));
        rightPage.AddChild(_codexRightHeader);

        _codexRightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        _codexRightCol.AddThemeConstantOverride("separation", 5);
        rightPage.AddChild(_codexRightCol);

        var botRule = new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 1),
            Color = new Color(0.76f, 0.58f, 0.28f, 0.45f)
        };
        vbox.AddChild(botRule);

        var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        footer.AddThemeConstantOverride("separation", 18);
        vbox.AddChild(footer);

        var stepperNorm = GothicUiTheme.CreatePanelBox(
            new Color(0.090f, 0.052f, 0.070f, 0.94f),
            new Color(0.78f, 0.62f, 0.34f, 0.92f),
            borderWidth: 1,
            cornerRadius: 5,
            shadowSize: 6);
        stepperNorm.ContentMarginLeft = 14;
        stepperNorm.ContentMarginRight = 14;
        stepperNorm.ContentMarginTop = 5;
        stepperNorm.ContentMarginBottom = 5;
        var stepperHov = (StyleBoxFlat)stepperNorm.Duplicate();
        stepperHov.BgColor = new Color(0.16f, 0.088f, 0.105f, 0.98f);
        stepperHov.BorderColor = new Color(1.0f, 0.86f, 0.44f);

        _codexPrevBtn = new Button { CustomMinimumSize = new Vector2(148, 36) };
        _codexPrevBtn.AddThemeStyleboxOverride("normal", stepperNorm);
        _codexPrevBtn.AddThemeStyleboxOverride("hover", stepperHov);
        _codexPrevBtn.AddThemeStyleboxOverride("pressed", stepperNorm);
        _codexPrevBtn.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
        _codexPrevBtn.AddThemeColorOverride("font_hover_color", GothicUiTheme.BrightGold);
        _codexPrevBtn.Pressed += () => StepAscension(-1, wrap: true);
        footer.AddChild(_codexPrevBtn);

        _codexCloseBtn = new Button { CustomMinimumSize = new Vector2(230, 38) };
        GothicUiTheme.ApplyTierPrimaryButton(_codexCloseBtn, AugmentRarity.Gold);
        _codexCloseBtn.Pressed += () =>
        {
            _codexOpen = false;
            Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.90f);
        };
        footer.AddChild(_codexCloseBtn);

        _codexNextBtn = new Button { CustomMinimumSize = new Vector2(148, 36) };
        _codexNextBtn.AddThemeStyleboxOverride("normal", stepperNorm);
        _codexNextBtn.AddThemeStyleboxOverride("hover", stepperHov);
        _codexNextBtn.AddThemeStyleboxOverride("pressed", stepperNorm);
        _codexNextBtn.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
        _codexNextBtn.AddThemeColorOverride("font_hover_color", GothicUiTheme.BrightGold);
        _codexNextBtn.Pressed += () => StepAscension(1, wrap: true);
        footer.AddChild(_codexNextBtn);
    }

    private void RebuildCodexRows()
    {
        if (_codexLeftCol is null || !GodotObject.IsInstanceValid(_codexLeftCol) ||
            _codexRightCol is null || !GodotObject.IsInstanceValid(_codexRightCol))
            return;

        var key = $"{_lang}|{_ascension}|{_highestClearedAscension}";
        if (string.Equals(key, _renderedCodexKey, StringComparison.Ordinal))
            return;
        _renderedCodexKey = key;

        var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);
        _codexTitleLabel.Text = Match3Loc.Tr(_lang, "menu.codex.title");
        _codexSubLabel.Text = Match3Loc.Tr(_lang, "menu.codex.sub");
        var maxUnlocked = Match3Balance.MaxUnlockedAscension(_highestClearedAscension);
        _codexHighestLabel.Text = _highestClearedAscension >= 0
            ? $"✦ {string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "menu.codex.highest"), _highestClearedAscension)}"
            : Match3Loc.Tr(_lang, "menu.codex.none_cleared");
        _codexLeftHeader.Text = isEn ? "✦ TIERS A0 – A2 · RISING ECLIPSE ✦" : "✦ 卷一 · 初蚀试炼 (A0 – A2) ✦";
        _codexRightHeader.Text = isEn ? "✦ TIERS A3 – A5 · FINAL BLOOD ECLIPSE ✦" : "✦ 卷二 · 终焉血蚀 (A3 – A5) ✦";
        _codexPrevBtn.Text = isEn ? "◀ Lower Tier" : "◀ 降低蚀度";
        _codexPrevBtn.Modulate = _ascension <= 0 ? new Color(0.58f, 0.56f, 0.60f, 0.82f) : Colors.White;
        _codexCloseBtn.Text = Match3Loc.Tr(_lang, "menu.codex.close");
        _codexNextBtn.Text = isEn ? "Raise Tier ▶" : "提升蚀度 ▶";
        _codexNextBtn.Modulate = _ascension >= maxUnlocked ? new Color(0.58f, 0.56f, 0.60f, 0.82f) : Colors.White;

        foreach (var child in _codexLeftCol.GetChildren())
            child.QueueFree();
        foreach (var child in _codexRightCol.GetChildren())
            child.QueueFree();

        for (var level = 0; level <= Match3Keys.MaxAscensionLevel; level++)
        {
            var capturedLevel = level;
            var (tierName, tierDesc) = Match3Loc.TrAscension(_lang, level);
            var isLocked = level > maxUnlocked;
            var isSelected = !isLocked && level == _ascension;
            var isCumulativeActive = !isLocked && level > 0 && level <= _ascension;
            var isConquered = _highestClearedAscension >= 0 && level <= _highestClearedAscension;

            var rowBtn = new Button
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 58),
                Disabled = isLocked,
                Text = string.Empty
            };

            // Distinct Gothic visual hierarchy: Selected vs Conquered vs Active vs Unlocked vs Locked
            var bgCol = isLocked
                ? new Color(0.036f, 0.030f, 0.044f, 0.72f)
                : isSelected
                    ? new Color(0.32f, 0.088f, 0.118f, 0.96f)
                    : isConquered
                        ? new Color(0.132f, 0.094f, 0.058f, 0.92f)
                        : isCumulativeActive
                            ? new Color(0.145f, 0.048f, 0.068f, 0.92f)
                            : new Color(0.065f, 0.050f, 0.072f, 0.84f);
            var borderCol = isLocked
                ? new Color(0.24f, 0.21f, 0.20f, 0.48f)
                : isSelected
                    ? new Color(1.0f, 0.84f, 0.36f, 1.0f)
                    : isConquered
                        ? new Color(0.74f, 0.58f, 0.30f, 0.82f)
                        : isCumulativeActive
                            ? new Color(0.76f, 0.24f, 0.30f, 0.88f)
                            : new Color(0.36f, 0.30f, 0.24f, 0.60f);
            var normBox = GothicUiTheme.CreatePanelBox(bgCol, borderCol, borderWidth: isSelected ? 2 : 1, cornerRadius: 5);
            var hovBox = (StyleBoxFlat)normBox.Duplicate();
            if (!isLocked)
            {
                hovBox.BgColor = bgCol.Lightened(0.12f);
                hovBox.BorderColor = new Color(1.0f, 0.88f, 0.48f);
            }
            rowBtn.AddThemeStyleboxOverride("normal", normBox);
            rowBtn.AddThemeStyleboxOverride("hover", hovBox);
            rowBtn.AddThemeStyleboxOverride("pressed", normBox);
            rowBtn.AddThemeStyleboxOverride("disabled", normBox);
            if (!isLocked)
                rowBtn.Pressed += () => SelectAscension(capturedLevel);

            var rowMargin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            rowMargin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            rowMargin.AddThemeConstantOverride("margin_left", 12);
            rowMargin.AddThemeConstantOverride("margin_right", 12);
            rowMargin.AddThemeConstantOverride("margin_top", 5);
            rowMargin.AddThemeConstantOverride("margin_bottom", 5);
            rowBtn.AddChild(rowMargin);

            var rowVBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            rowVBox.AddThemeConstantOverride("separation", 2);
            rowMargin.AddChild(rowVBox);

            var topLine = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            topLine.AddThemeConstantOverride("separation", 8);
            rowVBox.AddChild(topLine);

            var tierBadge = new Label
            {
                Text = $"A{level:00} · {tierName}",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            tierBadge.AddThemeFontSizeOverride("font_size", 14);
            tierBadge.AddThemeColorOverride("font_color", isLocked
                ? new Color(0.46f, 0.43f, 0.45f)
                : isSelected
                    ? new Color(1.0f, 0.90f, 0.44f)
                    : isCumulativeActive
                        ? new Color(0.98f, 0.84f, 0.62f)
                        : new Color(0.76f, 0.72f, 0.66f));
            topLine.AddChild(tierBadge);

            if (isLocked)
            {
                var lockedLbl = new Label
                {
                    Text = string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "menu.codex.locked"), Math.Max(0, level - 1)),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                lockedLbl.AddThemeFontSizeOverride("font_size", 11);
                lockedLbl.AddThemeColorOverride("font_color", new Color(0.62f, 0.44f, 0.44f));
                topLine.AddChild(lockedLbl);
            }
            else if (isConquered)
            {
                var clearedLbl = new Label
                {
                    Text = Match3Loc.Tr(_lang, "menu.codex.cleared"),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                clearedLbl.AddThemeFontSizeOverride("font_size", 11);
                clearedLbl.AddThemeColorOverride("font_color", new Color(0.96f, 0.80f, 0.36f));
                topLine.AddChild(clearedLbl);
            }

            if (isSelected || isCumulativeActive)
            {
                var stateLbl = new Label
                {
                    Text = isSelected ? Match3Loc.Tr(_lang, "menu.codex.selected") : Match3Loc.Tr(_lang, "menu.codex.active"),
                    MouseFilter = Control.MouseFilterEnum.Ignore
                };
                stateLbl.AddThemeFontSizeOverride("font_size", 11);
                stateLbl.AddThemeColorOverride("font_color", isSelected ? new Color(1.0f, 0.94f, 0.56f) : new Color(1.0f, 0.48f, 0.52f));
                topLine.AddChild(stateLbl);
            }

            var descLbl = new Label
            {
                Text = tierDesc,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            descLbl.AddThemeFontSizeOverride("font_size", 12);
            descLbl.AddThemeColorOverride("font_color", isLocked
                ? new Color(0.42f, 0.40f, 0.42f)
                : isSelected
                    ? new Color(0.98f, 0.94f, 0.86f)
                    : isCumulativeActive
                        ? new Color(0.88f, 0.82f, 0.76f)
                        : new Color(0.64f, 0.60f, 0.58f));
            rowVBox.AddChild(descLbl);

            var targetCol = level < 3 ? _codexLeftCol : _codexRightCol;
            targetCol.AddChild(rowBtn);
        }
    }

    private void StepAscension(int delta, bool wrap)
    {
        if (_highestClearedAscension < 0)
            return;

        var maxUnlocked = Match3Balance.MaxUnlockedAscension(_highestClearedAscension);
        if (maxUnlocked <= 0)
            return;

        var next = _ascension + delta;
        if (wrap)
        {
            if (next > maxUnlocked)
                next = 0;
            else if (next < 0)
                next = maxUnlocked;
        }
        else
        {
            next = Math.Clamp(next, 0, maxUnlocked);
        }

        if (next != _ascension)
            SelectAscension(next);
    }

    private void SelectAscension(int level)
    {
        var maxUnlocked = Match3Balance.MaxUnlockedAscension(_highestClearedAscension);
        _ascension = Math.Clamp(level, 0, maxUnlocked);
        _orreryUnlockBannerTimer = 0f;
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemAscensionKey, _ascension);
        Match3EffectsController.TargetAscension = _ascension;
        _astrolabeSpinBoost = 1.0f;
        var pitch = 0.84f + 0.30f * (_ascension / (float)Match3Keys.MaxAscensionLevel);
        Match3AudioManager.Play(Match3Sfx.AstrolabeTurn, pitch);
        RefreshLocalizedLabels();
        RebuildCodexRows();
    }

    private void UpdateHoverFromMouse(Vector2 mousePos, bool canResume)
    {
        if (_rig is null)
            return;

        var camera = GetViewport()?.GetCamera3D();
        if (camera is null)
            return;

        var rayOrigin = camera.ProjectRayOrigin(mousePos);
        var rayDir = camera.ProjectRayNormal(mousePos);

        string? nextScroll = null;
        string? nextAction = null;

        // Priority 1: Check unfurled physical wax-sealed save scrolls when Load is expanded
        if ((_scrollsExpanded || AuditForceScrollsExpanded) && _scrollsOpenBlend > 0.45f)
        {
            var bestDist = float.MaxValue;
            foreach (var scroll in _rig.SaveScrolls)
            {
                if (!scroll.Root.Visible)
                    continue;
                var d = RayPointDistance(rayOrigin, rayDir, scroll.Root.GlobalPosition, out var along);
                if (along > 0f && d < 1.55f && along < bestDist)
                {
                    bestDist = along;
                    nextScroll = scroll.SlotId;
                }
            }
        }

        // Priority 2: Check discrete foreground desk heirlooms BEFORE the broad velvet shroud cover
        if (nextScroll is null)
        {
            var bestAlong = float.MaxValue;
            foreach (var art in _rig.Artifacts)
            {
                if (string.Equals(art.ActionId, "start", StringComparison.Ordinal))
                    continue;
                if (string.Equals(art.ActionId, "resume", StringComparison.Ordinal) && (!HasActiveRun || !canResume))
                    continue;
                if (string.Equals(art.ActionId, "difficulty", StringComparison.Ordinal) &&
                    (_highestClearedAscension < 0 || (_orreryIntroTimer >= 0f && !_orreryIntroLanded)))
                    continue;
                if (!art.Root.Visible)
                    continue;

                var dist = RayPointDistance(rayOrigin, rayDir, art.HitCenter, out var along);
                if (along > 0f && dist <= art.HitRadius && along < bestAlong)
                {
                    bestAlong = along;
                    nextAction = art.ActionId;
                }
            }

            // Priority 3: Check the draped embroidered velvet shroud (box top plane Z = 0.64 OR front face Y = -6.0)
            if (nextAction is null && HitVelvetShroud(rayOrigin, rayDir))
                nextAction = "start";
        }

        if (!string.Equals(nextAction, _hoveredActionId, StringComparison.Ordinal) ||
            !string.Equals(nextScroll, _hoveredScrollSlot, StringComparison.Ordinal))
        {
            _hoveredActionId = nextAction;
            _hoveredScrollSlot = nextScroll;
            var anyHover = _hoveredActionId is not null || _hoveredScrollSlot is not null;
            Input.SetDefaultCursorShape(anyHover ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
            UpdateWhisperText();
        }

        Match3EffectsController.ShroudHoverTarget = string.Equals(_hoveredActionId, "start", StringComparison.Ordinal) ? 1f : 0f;
    }

    private static bool HitVelvetShroud(Vector3 rayOrigin, Vector3 rayDir)
    {
        // Hit box top surface covered by the shroud: X in [-5.8, +16.9], Y in [-5.7, +5.7], Z = 0.64
        if (MathF.Abs(rayDir.Z) > 0.001f)
        {
            var tTop = (0.64f - rayOrigin.Z) / rayDir.Z;
            if (tTop > 0f)
            {
                var p = rayOrigin + rayDir * tTop;
                if (p.X >= -5.8f && p.X <= 16.9f && p.Y >= -5.8f && p.Y <= 5.8f)
                    return true;
            }
        }

        // Hit front draped skirt of the shroud: X in [-6.0, +17.1], Z in [-4.8, +0.64], Y = -5.85
        if (MathF.Abs(rayDir.Y) > 0.001f)
        {
            var tFront = (-5.85f - rayOrigin.Y) / rayDir.Y;
            if (tFront > 0f)
            {
                var p = rayOrigin + rayDir * tFront;
                if (p.X >= -6.0f && p.X <= 17.1f && p.Z >= -4.8f && p.Z <= 0.8f)
                    return true;
            }
        }

        return false;
    }

    private static float RayPointDistance(Vector3 origin, Vector3 dir, Vector3 point, out float along)
    {
        var diff = point - origin;
        along = diff.Dot(dir);
        if (along <= 0f)
            return float.MaxValue;
        var closest = origin + dir * along;
        return closest.DistanceTo(point);
    }

    private void HandleArtifactClick(string actionId)
    {
        if (Match3Telemetry.HasListeners)
        {
            Match3Telemetry.Emit("menu_object_clicked", new Dictionary<string, object?>
            {
                ["action"] = actionId,
                ["ascension"] = _ascension,
                ["lang"] = _lang
            });
        }

        switch (actionId)
        {
            case "start":
                _scrollsExpanded = false;
                StartNewRunSeamlessly();
                break;

            case "resume":
                _scrollsExpanded = false;
                ResumeActiveRunSeamlessly();
                break;

            case "continue":
                if (!_hasAnySave)
                {
                    Match3AudioManager.Play(Match3Sfx.TileRevert, 0.90f);
                    return;
                }
                _scrollsExpanded = false;
                Match3AudioManager.Play(Match3Sfx.PaperRustle, 1.0f);
                _input.CancelTargeting();
                _ = _entry.Context.Persistence.Lifecycle.RequestContinueGame();
                break;

            case "load_toggle":
                _scrollsExpanded = !_scrollsExpanded;
                Match3AudioManager.Play(Match3Sfx.PaperRustle, _scrollsExpanded ? 1.05f : 0.88f);
                RefreshSavesCache();
                break;

            case "difficulty":
                StepAscension(1, wrap: true);
                break;

            case "language":
                _lang = string.Equals(_lang, Match3Loc.LangZh, StringComparison.Ordinal)
                    ? Match3Loc.LangEn
                    : Match3Loc.LangZh;
                _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemLangKey, _lang);
                _quillDipTimer = 0.55f;
                Match3AudioManager.Play(Match3Sfx.PaperRustle, 1.15f);
                RefreshLocalizedLabels();
                break;

            case "quit":
                if (OS.HasFeature("web"))
                    break;
                _scrollsExpanded = false;
                Match3AudioManager.Play(Match3Sfx.CandleSnuff, 1.0f);
                _quitSnuffTimer = 0f;
                break;
        }
    }

    private void HandleScrollClick(string slotId, bool isRightClick)
    {
        var hasSave = _cachedSaves.ContainsKey(slotId);
        if (!hasSave)
        {
            Match3AudioManager.Play(Match3Sfx.TileRevert, 0.90f);
            return;
        }

        if (isRightClick)
        {
            try
            {
                _entry.Context.Persistence.Save.DeleteSave(slotId);
                Match3AudioManager.Play(Match3Sfx.PaperRustle, 0.80f);
            }
            catch (InvalidOperationException)
            {
                // Ignore race if already removed.
            }

            RefreshSavesCache();
            return;
        }

        if (Match3Telemetry.HasListeners)
        {
            Match3Telemetry.Emit("menu_object_clicked", new Dictionary<string, object?>
            {
                ["action"] = "load_slot",
                ["slot"] = slotId
            });
        }

        _scrollsExpanded = false;
        Match3AudioManager.Play(Match3Sfx.PaperRustle, 1.08f);
        _input.CancelTargeting();
        _entry.Context.Persistence.Save.RequestLoadGame(slotId);
    }

    private void StartNewRunSeamlessly()
    {
        _input.CancelTargeting();
        var session = _entry.Runtime.SessionManager.ForegroundSession;
        var board = session?.FindByName(Match3Keys.BoardEntityName);
        var battle = session?.FindByName(Match3Keys.BattleEntityName);
        if (board is null || battle is null)
            return;

        var newSeed = _dailyMode ? DailyRunCatalog.Resolve(DailyRunCatalog.TodayUtcKey()).Seed : $"run-{Guid.NewGuid().ToString("N")[..10]}";
        board.InvokeStrategy(Match3Keys.BoardResetActive, JsonSerializer.Serialize(new ResetRequest(newSeed)));
        battle.InvokeStrategy(Match3Keys.BattleOpenPrepActive);
    }

    private void ResumeActiveRunSeamlessly()
    {
        _input.CancelTargeting();
        var battle = _entry.Runtime.SessionManager.ForegroundSession?.FindByName(Match3Keys.BattleEntityName);
        battle?.InvokeStrategy(Match3Keys.BattleStartActive);
    }

    private void Update3DMenuArtifacts(float menuPose, bool canResume, float dt)
    {
        if (_rig is null || !GodotObject.IsInstanceValid(_rig.Root))
            return;

        var showProps = menuPose > 0.10f;
        _rig.Root.Visible = showProps;
        if (!showProps)
            return;

        _astrolabeSpinBoost = MathF.Max(0f, _astrolabeSpinBoost - dt * 1.45f);
        _quillDipTimer = MathF.Max(0f, _quillDipTimer - dt);

        var bloodBlend = Match3EffectsController.EclipseIntensity;
        if (GodotObject.IsInstanceValid(_rig.BloodMoonRimLight))
        {
            _rig.BloodMoonRimLight.LightEnergy = 0f;
            _rig.BloodMoonRimLight.Visible = false;
        }

        // Flickering right-desk brass vigil stub candle (physically lights Chronicle Grimoire & right desk props with fiery amber/blood-ember glow!)
        var vigilFade = Mathf.Clamp((menuPose - 0.35f) / 0.65f, 0f, 1f);
        var vigilFlicker = 0.90f + 0.10f * MathF.Sin(_elapsed * 9.4f + 1.9f) * MathF.Cos(_elapsed * 5.7f);
        if (GodotObject.IsInstanceValid(_rig.RightVigilLight))
        {
            _rig.RightVigilLight.LightColor = new Color(1.0f, 0.66f, 0.30f).Lerp(new Color(1.0f, 0.42f, 0.22f), bloodBlend);
            var vigilEnergy = Mathf.Lerp(5.6f, 6.8f, bloodBlend) * vigilFlicker * vigilFade;
            _rig.RightVigilLight.LightEnergy = vigilEnergy;
            _rig.RightVigilLight.Visible = vigilEnergy > 0.015f;
        }

        if (GodotObject.IsInstanceValid(_rig.RightVigilFlame))
        {
            var fs = 0.92f + 0.10f * MathF.Sin(_elapsed * 11.2f + 0.6f);
            _rig.RightVigilFlame.Scale = new Vector3(fs, fs, 0.92f + 0.14f * MathF.Cos(_elapsed * 8.6f));
        }

        if (GodotObject.IsInstanceValid(_rig.RightVigilFlameCoreMat))
        {
            _rig.RightVigilFlameCoreMat.AlbedoColor = new Color(1.0f, 0.90f, 0.54f).Lerp(new Color(1.0f, 0.72f, 0.32f), bloodBlend);
            _rig.RightVigilFlameCoreMat.Emission = new Color(1.0f, 0.72f, 0.24f).Lerp(new Color(1.0f, 0.42f, 0.14f), bloodBlend);
        }

        if (GodotObject.IsInstanceValid(_rig.RightVigilFlameHaloMat))
        {
            _rig.RightVigilFlameHaloMat.AlbedoColor = new Color(1.0f, 0.56f, 0.18f, 0.36f)
                .Lerp(new Color(0.98f, 0.24f, 0.12f, 0.44f), bloodBlend);
        }

        // Drive all 5 perimeter jewel notch pips + central Black-Core Eclipse Orb on the 3D Orrery Dial!
        for (var p = 0; p < _rig.OrreryPipMaterials.Count; p++)
        {
            var pipMat = _rig.OrreryPipMaterials[p];
            if (!GodotObject.IsInstanceValid(pipMat))
                continue;
            var lit = p < _ascension;
            if (!lit)
            {
                pipMat.AlbedoColor = new Color(0.14f, 0.14f, 0.20f);
                pipMat.Emission = new Color(0.14f, 0.16f, 0.24f);
                pipMat.EmissionEnergyMultiplier = 0.04f;
            }
            else
            {
                // Sequential tier chroma across A1..A5: silver-gold -> warm amber -> ember vermilion -> deep blood crimson!
                var frac = p / (float)Math.Max(1, _rig.OrreryPipMaterials.Count - 1);
                var pipCol = frac < 0.5f
                    ? new Color(0.86f, 0.92f, 1.0f).Lerp(new Color(1.0f, 0.72f, 0.26f), frac * 2f)
                    : new Color(1.0f, 0.72f, 0.26f).Lerp(new Color(1.0f, 0.12f, 0.16f), (frac - 0.5f) * 2f);
                var pulse = 0.86f + 0.14f * MathF.Sin(_elapsed * 3.4f - p * 0.65f);
                pipMat.AlbedoColor = pipCol;
                pipMat.Emission = pipCol;
                pipMat.EmissionEnergyMultiplier = (p == _ascension - 1 ? 2.45f : 1.55f) * pulse;
            }
        }

        if (GodotObject.IsInstanceValid(_rig.OrreryMoonShader))
        {
            _rig.OrreryMoonShader.SetShaderParameter("u_eclipse", bloodBlend);
            _rig.OrreryMoonShader.SetShaderParameter("u_time", _elapsed);
        }

        if (GodotObject.IsInstanceValid(_rig.OrreryEclipseCore))
        {
            _rig.OrreryEclipseCore.Visible = false;
        }

        if (GodotObject.IsInstanceValid(_rig.OrreryCoronaRingMat))
        {
            var coronaT = Mathf.Clamp((bloodBlend - 0.45f) / 0.55f, 0f, 1f);
            var pulse = 0.85f + 0.15f * MathF.Sin(_elapsed * 4.2f);
            _rig.OrreryCoronaRingMat.AlbedoColor = new Color(1.0f, 0.16f, 0.18f, coronaT * 0.85f);
            _rig.OrreryCoronaRingMat.Emission = new Color(1.0f, 0.12f, 0.18f);
            _rig.OrreryCoronaRingMat.EmissionEnergyMultiplier = coronaT * 3.1f * pulse;
        }

        // Smoothly sweep the cast-brass Celestial Pointer Needle straight onto the active Ascension pip (A1..A5)!
        if (GodotObject.IsInstanceValid(_rig.OrreryPointerNeedle))
        {
            var targetDeg = _ascension <= 0 ? 0f : -(_ascension - 1) * (360f / Match3Keys.MaxAscensionLevel);
            var curZ = _rig.OrreryPointerNeedle.RotationDegrees.Z;
            var nextZ = Mathf.LerpAngle(Mathf.DegToRad(curZ), Mathf.DegToRad(targetDeg), MathF.Min(1f, dt * 8.5f));
            _rig.OrreryPointerNeedle.RotationDegrees = new Vector3(0f, 0f, Mathf.RadToDeg(nextZ));
        }

        // Physically grounded unified desk: ALL 5 foreground relics stay 100% stationary at Y=-8.74 across 01->04->05
        // (ZERO teleportation, ZERO fake sliding, ZERO mid-transition vanishing — the forward-leaning camera naturally clears them!).
        var lift = Match3EffectsController.ClothLiftAmount;
        var bannerFade = Mathf.Clamp(1f - lift * 12.0f, 0f, 1f);
        var appearEase = Mathf.Clamp((menuPose - 0.14f) / 0.45f, 0f, 1f);
        var labelAlpha = bannerFade * Mathf.Clamp((menuPose - 0.25f) / 0.65f, 0f, 1f);

        // Decorative center Hunter's Guild signet press remains physically anchored at Y=-8.74 (never slides or vanishes in view!)
        if (GodotObject.IsInstanceValid(_rig.CenterSignetDecor))
        {
            var showSignet = !(HasActiveRun && canResume) && appearEase > 0.02f;
            _rig.CenterSignetDecor.Visible = showSignet;
            if (showSignet)
            {
                _rig.CenterSignetDecor.Position = new Vector3(5.55f, -8.74f, -5.01f);
                _rig.CenterSignetDecor.Scale = Vector3.One;
            }
        }

        foreach (var art in _rig.Artifacts)
        {
            if (!GodotObject.IsInstanceValid(art.Root))
                continue;

            var isStart = string.Equals(art.ActionId, "start", StringComparison.Ordinal);
            var isQuit = string.Equals(art.ActionId, "quit", StringComparison.Ordinal);
            var isDiff = string.Equals(art.ActionId, "difficulty", StringComparison.Ordinal);
            if (string.Equals(art.ActionId, "resume", StringComparison.Ordinal))
            {
                art.Root.Visible = HasActiveRun && canResume && appearEase > 0.04f;
            }
            else if (isDiff)
            {
                // Brand-new save: Orrery does NOT exist on the desk until first victory (and stays inside the dimensional rift until t=0.60s!)
                art.Root.Visible = _highestClearedAscension >= 0 && appearEase > 0.04f &&
                    (_orreryIntroTimer < 0f || _orreryIntroTimer >= 0.60f);
            }
            else if (isStart)
            {
                // Cleanly yield the velvet tabletop CTA plaque while the 3 save scrolls rest on the tabletop lectern!
                art.Root.Visible = bannerFade > 0.06f && _scrollsOpenBlend < 0.25f;
            }
            else if (isQuit)
            {
                // Browser tabs cannot invoke GetTree().Quit(), so hide the quit snuffer cleanly on Web; keep physically seated on Desktop.
                art.Root.Visible = !OS.HasFeature("web") && appearEase > 0.04f && menuPose > 0.72f;
            }
            else
            {
                art.Root.Visible = appearEase > 0.04f;
            }

            if (!art.Root.Visible)
                continue;

            var auditStartHover = isStart && (Match3EffectsController.AuditShroudHoverOverride ?? 0f) > 0.5f;
            var isHovered = string.Equals(_hoveredActionId, art.ActionId, StringComparison.Ordinal) || auditStartHover;
            var isDisabled = string.Equals(art.ActionId, "continue", StringComparison.Ordinal) && !_hasAnySave;
            art.HoverAmount = auditStartHover
                ? 1f
                : Mathf.Lerp(art.HoverAmount, isHovered ? 1f : 0f, MathF.Min(1f, dt * 10f));
            var h = art.HoverAmount;

            // Every physical desk artifact stays truthfully seated at BasePos (ZERO teleporting or sliding across the tabletop!)
            var liftZ = h * (isStart ? 0.24f : 0.22f);
            art.Root.Position = art.BasePos + new Vector3(0f, 0f, liftZ);

            var menuPopScale = Mathf.Clamp((menuPose - 0.14f) / 0.45f, 0f, 1f);
            var appearScale = (isStart || isQuit) ? 1f : (0.85f + 0.15f * menuPopScale);
            art.Root.Scale = Vector3.One * (appearScale * (1f + h * 0.065f));
            if (isDiff && _orreryIntroTimer >= 0f)
                ApplyOrreryIntroMotion(art);

            // Clean AAA diegetic focus:
            // - At rest (01), display ONLY the hero shroud CTA ("掀开天鹅绒 · 开启新局") so zero floating tag boxes clutter the gold velvet hem;
            //   peripheral desk relics reveal their floating plaques dynamically on mouse hover!
            // - When save scrolls are unfurled (03), keep only the scroll cradle & resume crossbow plaques visible for crisp modal guidance.
            var shroudHoverFocus = (Match3EffectsController.AuditShroudHoverOverride ?? 0f) > 0.5f
                || string.Equals(_hoveredActionId, "start", StringComparison.Ordinal);
            var scrollsFocus = _scrollsExpanded || AuditForceScrollsExpanded || _scrollsOpenBlend > 0.5f;
            // In scroll-archive view (03), keep ONLY the actionable Resume crossbow plaque visible (removes redundant floating tray tag over the crimson hem!)
            var keepInScrollFocus = string.Equals(art.ActionId, "resume", StringComparison.Ordinal);
            var lblA = isStart
                ? bannerFade
                : (shroudHoverFocus
                    ? 0f
                    : (scrollsFocus
                        ? (keepInScrollFocus ? labelAlpha : 0f)
                        : (isHovered ? labelAlpha : 0f)));
            if (art.FloatingPromptQuad is not null && GodotObject.IsInstanceValid(art.FloatingPromptQuad) && art.FloatingPromptMat is not null)
            {
                art.FloatingPromptQuad.Visible = lblA > 0.05f;
                if (art.FloatingPromptQuad.Visible)
                {
                    // Gentle ethereal levitation & semi-transparent gold breathing shimmer (zero rigid frame, zero mismatched scaling!)
                    var floatBob = MathF.Sin(_elapsed * 1.55f) * 0.105f;
                    var breathe = 0.76f + 0.08f * MathF.Sin(_elapsed * 2.05f);
                    var alpha = Mathf.Clamp((breathe + h * 0.20f) * lblA, 0f, 0.96f);
                    art.FloatingPromptQuad.Position = art.FloatingPromptBasePos + new Vector3(0f, 0f, floatBob + h * 0.16f);
                    art.FloatingPromptQuad.Scale = Vector3.One * (1f + h * 0.045f);
                    var tint = new Color(1.0f, 0.95f, 0.84f, alpha).Lerp(new Color(1.0f, 0.98f, 0.90f, alpha), h);
                    art.FloatingPromptMat.AlbedoColor = tint;
                }
            }
            else if (art.Nameplate is not null && GodotObject.IsInstanceValid(art.Nameplate))
            {
                if (art.Nameplate.GetParent() is Node3D plaquePivot)
                    plaquePivot.Visible = lblA > 0.06f;

                var baseLblCol = isDisabled
                    ? new Color(0.76f, 0.70f, 0.62f, lblA * 0.88f)
                    : new Color(0.96f, 0.91f, 0.78f, lblA * 0.96f).Lerp(new Color(1.0f, 0.92f, 0.44f, lblA), h);
                art.Nameplate.Modulate = baseLblCol;
                var outCol = art.Nameplate.OutlineModulate;
                outCol.A = lblA * 0.96f;
                art.Nameplate.OutlineModulate = outCol;
                art.Nameplate.Scale = Vector3.One * (1f + h * 0.04f);
            }

            art.AccentMaterial.EmissionEnergyMultiplier = art.BaseEmission + h * 0.95f;
            if (art.LocalLight is not null && GodotObject.IsInstanceValid(art.LocalLight))
            {
                var localEnergy = h * 0.85f * appearEase;
                art.LocalLight.LightEnergy = localEnergy;
                art.LocalLight.Visible = localEnergy > 0.015f;
            }

            // Artifact-specific physical animation
            switch (art.ActionId)
            {
                case "start":
                    if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                    {
                        var pulse = 1f + 0.04f * MathF.Sin(_elapsed * 3.0f) + h * 0.08f;
                        art.AnimPartA.Scale = Vector3.One * pulse;
                    }
                    break;

                case "continue":
                    if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                    {
                        var openDeg = isDisabled ? 0f : -22f * h;
                        art.AnimPartA.RotationDegrees = new Vector3(0f, openDeg, 0f);
                    }
                    break;

                case "load_toggle":
                    if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                    {
                        // Physically empty the rolled scroll cradle when the 3 scrolls are unfurled onto the tabletop lectern!
                        art.AnimPartA.Visible = _scrollsOpenBlend < 0.22f;
                    }
                    break;

                case "difficulty":
                    {
                        var silverCol = new Color(0.66f, 0.86f, 1.0f);
                        var bloodCol = new Color(1.0f, 0.22f, 0.28f);
                        var moodCol = silverCol.Lerp(bloodCol, bloodBlend);
                        art.AccentMaterial.AlbedoColor = moodCol;
                        art.AccentMaterial.Emission = moodCol;
                        if (art.LocalLight is not null && GodotObject.IsInstanceValid(art.LocalLight))
                            art.LocalLight.LightColor = moodCol;

                        var spinSpeed = 14f + h * 58f + _astrolabeSpinBoost * 240f;
                        if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                            art.AnimPartA.RotateZ(Mathf.DegToRad(spinSpeed * dt));
                        if (art.AnimPartB is not null && GodotObject.IsInstanceValid(art.AnimPartB))
                            art.AnimPartB.RotateZ(Mathf.DegToRad(-spinSpeed * 1.45f * dt));
                        break;
                    }

                case "language":
                    if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                    {
                        var sway = MathF.Sin(_elapsed * 3.2f) * (2.5f + h * 6.5f);
                        var dip = _quillDipTimer > 0f ? MathF.Sin((_quillDipTimer / 0.55f) * MathF.PI) * 26f : 0f;
                        art.AnimPartA.RotationDegrees = new Vector3(dip, sway, 0f);
                    }
                    break;

                case "quit":
                    if (art.AnimPartA is not null && GodotObject.IsInstanceValid(art.AnimPartA))
                    {
                        var snuffT = _quitSnuffTimer >= 0f ? Math.Clamp(_quitSnuffTimer / 0.30f, 0f, 1f) : h * 0.72f;
                        art.AnimPartA.Position = new Vector3(
                            Mathf.Lerp(0f, -0.25f, snuffT),
                            Mathf.Lerp(0f, 0.35f, snuffT),
                            Mathf.Lerp(0f, 0.55f - (_quitSnuffTimer >= 0f ? 0.22f * snuffT : 0f), snuffT));
                        art.AnimPartA.RotationDegrees = new Vector3(0f, 0f, Mathf.Lerp(0f, -18f, snuffT));
                    }
                    break;
            }
        }

        // Update 3 physical wax-sealed save scrolls + their antique-brass gallery hanger rail
        var wantScrolls = (_scrollsExpanded || AuditForceScrollsExpanded) && menuPose > 0.72f;
        var scrollGoal = wantScrolls ? 1f : 0f;
        var prevScrollsOpen = _scrollsOpenBlend > 0.5f;
        _scrollsOpenBlend = AuditForceScrollsExpanded
            ? 1f
            : Mathf.Lerp(_scrollsOpenBlend, scrollGoal, MathF.Min(1f, dt * 8.5f));
        if ((_scrollsOpenBlend > 0.5f) != prevScrollsOpen)
            UpdateWhisperText();
        if (GodotObject.IsInstanceValid(_rig.SaveScrollRail))
        {
            _rig.SaveScrollRail.Visible = _scrollsOpenBlend > 0.08f;
            var railEase = _scrollsOpenBlend * _scrollsOpenBlend * (3f - 2f * _scrollsOpenBlend);
            _rig.SaveScrollRail.Scale = new Vector3(0.35f + 0.65f * railEase, 1f, 1f);
        }

        for (var i = 0; i < _rig.SaveScrolls.Count; i++)
        {
            var scroll = _rig.SaveScrolls[i];
            if (!GodotObject.IsInstanceValid(scroll.Root))
                continue;

            var visible = _scrollsOpenBlend > 0.04f;
            scroll.Root.Visible = visible;
            if (!visible)
                continue;

            var isHovered = string.Equals(_hoveredScrollSlot, scroll.SlotId, StringComparison.Ordinal);
            scroll.HoverAmount = Mathf.Lerp(scroll.HoverAmount, isHovered ? 1f : 0f, MathF.Min(1f, dt * 11f));

            var ease = _scrollsOpenBlend * _scrollsOpenBlend * (3f - 2f * _scrollsOpenBlend);
            var pos = scroll.RestPos.Lerp(scroll.OpenPos, ease);
            pos.Z += scroll.HoverAmount * 0.28f;
            scroll.Root.Position = pos;
            scroll.Root.Scale = Vector3.One * (0.28f + 0.72f * ease + scroll.HoverAmount * 0.08f);
            scroll.SealMaterial.EmissionEnergyMultiplier = (scroll.HasSave ? 0.45f : 0.22f) + scroll.HoverAmount * 0.85f;
        }

        if (_orreryIntroTimer >= 0f)
            UpdateBlackHoleRiftVisuals(dt);
    }

    private void UpdateAtmosphericOverlay(float menuPose)
    {
        // Vanish title crest, whisper bar & codex cleanly before t = 0.14 cloth lift so transitions are 100% pure cinema!
        var clothFade = Mathf.Clamp(1f - Match3EffectsController.ClothLiftAmount * 11.5f, 0f, 1f);
        var alpha = Mathf.Clamp((menuPose - 0.25f) / 0.65f, 0f, 1f) * clothFade;
        _overlayRoot.Visible = alpha > 0.01f;
        _overlayRoot.Modulate = new Color(1f, 1f, 1f, alpha);

        var orreryVisible = _highestClearedAscension >= 0 && (_orreryIntroTimer < 0f || _orreryIntroLanded);

        if (_codexBackdrop is not null && GodotObject.IsInstanceValid(_codexBackdrop))
        {
            var wantCodex = (_codexOpen || AuditForceCodexOpen) && orreryVisible && alpha > 0.5f;
            _codexBackdrop.Visible = wantCodex;
            // Cleanly hide background header & footer banners while the 2-page Blood Pact Grimoire is open!
            if (_titleCard is not null && GodotObject.IsInstanceValid(_titleCard))
                _titleCard.Visible = !wantCodex;
            if (_whisperPanel is not null && GodotObject.IsInstanceValid(_whisperPanel))
                _whisperPanel.Visible = !wantCodex;
            if (_ascDockPanel is not null && GodotObject.IsInstanceValid(_ascDockPanel))
                _ascDockPanel.Visible = !wantCodex && orreryVisible;
            if (_classDockPanel is not null && GodotObject.IsInstanceValid(_classDockPanel))
                _classDockPanel.Visible = !wantCodex;
            if (_orreryUnlockBanner is not null && GodotObject.IsInstanceValid(_orreryUnlockBanner))
            {
                var showBanner = !wantCodex && _orreryUnlockBannerTimer > 0f && alpha > 0.5f;
                _orreryUnlockBanner.Visible = showBanner;
                if (showBanner)
                {
                    var bFade = _orreryUnlockBannerTimer < 0.8f ? _orreryUnlockBannerTimer / 0.8f : 1f;
                    _orreryUnlockBanner.Modulate = new Color(1f, 1f, 1f, bFade);
                }
            }
            if (wantCodex)
                RebuildCodexRows();
        }
    }

    private void StartOrreryBlackHoleIntro()
    {
        if (_rig is null || !GodotObject.IsInstanceValid(_rig.Root))
            return;

        CleanupBlackHoleRig();
        _orreryIntroTimer = 0f;
        _orreryIntroLanded = false;
        Match3AudioManager.Play(Match3Sfx.ColorBombCharge, 0.86f);

        var diffArt = _rig.Artifacts.Find(static a => string.Equals(a.ActionId, "difficulty", StringComparison.Ordinal));
        var diffBase = diffArt?.BasePos ?? new Vector3(10.05f, -8.74f, -4.96f);

        _blackHoleRig = new Node3D
        {
            Name = "OrreryDimensionalRift",
            Position = diffBase + new Vector3(0f, 0f, 2.38f),
            Scale = new Vector3(0.02f, 0.02f, 1f)
        };
        _rig.Root.AddChild(_blackHoleRig);

        // Painted Gothic Dimensional Rift / Arcane Portal (portal_rift.png) on a camera-facing billboard with
        // subtle WebGL2-safe single-exit shader breathing, inner abyss ripple, and golden crack shimmer.
        var portalTex = GothicCharacterFactory.LoadSpriteTexture("portal_rift.png");
        var riftShader = new Shader
        {
            Code = """
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

uniform sampler2D u_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform float u_time = 0.0;
uniform float u_alpha = 1.0;
uniform float u_shimmer = 0.0;

void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
        INV_VIEW_MATRIX[0],
        INV_VIEW_MATRIX[1],
        INV_VIEW_MATRIX[2],
        MODEL_MATRIX[3]);
    MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(
        vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
        vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
        vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
        vec4(0.0, 0.0, 0.0, 1.0));
}

void fragment() {
    vec2 centered = UV - vec2(0.5);
    float dist = length(centered);

    // Subtle swirling arcane distortion strictly inside the smoky abyssal core (preserves crisp outer golden runes)
    float inner_mask = 1.0 - smoothstep(0.14, 0.34, dist);
    vec2 ripple = vec2(
        sin(centered.y * 22.0 - u_time * 4.2) * 0.009,
        cos(centered.x * 20.0 + u_time * 3.6) * 0.009) * inner_mask;
    vec4 tex = texture(u_tex, clamp(UV + ripple, vec2(0.002), vec2(0.998)));

    // Gentle luminous breathing along the gilded crimson fissure edges (brightens when the Orrery emerges)
    float lum = max(tex.r, max(tex.g, tex.b));
    float crack_mask = smoothstep(0.28, 0.72, lum);
    float pulse = 1.0 + (0.18 + 0.35 * u_shimmer) * crack_mask * (0.75 + 0.25 * sin(u_time * 5.6 - dist * 14.0));

    ALBEDO = tex.rgb * pulse;
    ALPHA = clamp(tex.a * u_alpha, 0.0, 1.0);
}
"""
        };
        var riftMat = new ShaderMaterial { Shader = riftShader };
        if (portalTex is not null)
            riftMat.SetShaderParameter("u_tex", portalTex);
        riftMat.SetShaderParameter("u_time", 0f);
        riftMat.SetShaderParameter("u_alpha", 0f);
        riftMat.SetShaderParameter("u_shimmer", 0f);

        _blackHoleOuterRing = new MeshInstance3D
        {
            Name = "GothicPortalRiftQuad",
            Mesh = new QuadMesh { Size = new Vector2(4.65f, 4.65f) },
            MaterialOverride = riftMat
        };
        _blackHoleRig.AddChild(_blackHoleOuterRing);

        // Warm amber-crimson portal glow illuminating the slate desk & carved reliquary front below the rift
        _portalLight = new OmniLight3D
        {
            Name = "DimensionalRiftLight",
            Position = diffBase + new Vector3(0f, -0.35f, 2.25f),
            LightColor = new Color(1.0f, 0.62f, 0.28f),
            LightEnergy = 0f,
            OmniRange = 6.2f,
            OmniAttenuation = 1.6f,
            ShadowEnabled = false
        };
        _rig.Root.AddChild(_portalLight);

        // 26 delicate floating arcane embers & golden dust motes swirling around the dimensional tear
        _blackHoleInnerRing = new Node3D
        {
            Name = "DimensionalRiftParticles",
            Position = diffBase + new Vector3(0f, 0f, 2.38f)
        };
        _rig.Root.AddChild(_blackHoleInnerRing);

        var emberMesh = new SphereMesh { Radius = 0.042f, Height = 0.084f, RadialSegments = 8, Rings = 6 };
        var rng = new Random(7331);
        for (var i = 0; i < 26; i++)
        {
            var isCrimson = i % 3 == 0;
            var baseCol = isCrimson
                ? new Color(0.95f, 0.28f, 0.16f, 0f)
                : new Color(1.0f, 0.80f, 0.36f, 0f);
            var pMat = new StandardMaterial3D
            {
                AlbedoColor = baseCol,
                EmissionEnabled = true,
                Emission = isCrimson ? new Color(0.96f, 0.24f, 0.12f) : new Color(1.0f, 0.76f, 0.30f),
                EmissionEnergyMultiplier = isCrimson ? 2.6f : 3.0f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            var pMesh = new MeshInstance3D
            {
                Mesh = emberMesh,
                MaterialOverride = pMat,
                Visible = false
            };
            _blackHoleInnerRing.AddChild(pMesh);
            _portalParticles.Add(new PortalParticle
            {
                Mesh = pMesh,
                Material = pMat,
                BaseAngle = (float)(rng.NextDouble() * MathF.Tau),
                BaseRadius = 0.42f + (float)rng.NextDouble() * 1.35f,
                HeightOffset = ((float)rng.NextDouble() - 0.5f) * 2.15f,
                AngularSpeed = (rng.Next(2) == 0 ? 1f : -1f) * (1.25f + (float)rng.NextDouble() * 1.65f),
                DriftSpeed = 0.45f + (float)rng.NextDouble() * 0.85f,
                BurstSpeed = 0.75f + (float)rng.NextDouble() * 1.35f,
                BaseScale = 0.55f + (float)rng.NextDouble() * 0.95f,
                Phase = (float)(rng.NextDouble() * MathF.Tau)
            });
        }

        // Desk-surface burnished-gold shockwave ring expanding when the Orrery lands
        _landingShockwaveMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.96f, 0.74f, 0.30f, 0f),
            EmissionEnabled = true,
            Emission = new Color(0.95f, 0.68f, 0.26f),
            EmissionEnergyMultiplier = 2.2f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        _landingShockwave = new MeshInstance3D
        {
            Name = "OrreryLandingShockwave",
            Mesh = new TorusMesh { InnerRadius = 0.86f, OuterRadius = 0.94f, Rings = 32, RingSegments = 8 },
            MaterialOverride = _landingShockwaveMat,
            Position = diffBase + new Vector3(0f, 0f, 0.14f),
            RotationDegrees = new Vector3(90f, 0f, 0f),
            Scale = Vector3.One * 0.1f,
            Visible = false
        };
        _rig.Root.AddChild(_landingShockwave);
    }

    private void ApplyOrreryIntroMotion(GothicStudySceneBuilder.DeskMenuArtifact art)
    {
        var t = _orreryIntroTimer;
        if (t < 0.60f)
        {
            art.Root.Visible = false;
            return;
        }

        if (t < 1.35f)
        {
            // Emerge smoothly out of the Gothic dimensional rift, arc slightly forward, and descend onto the slate desk
            var u = (t - 0.60f) / 0.75f;
            var popArc = MathF.Sin(u * MathF.PI) * 0.68f;
            var zOffset = Mathf.Lerp(2.38f, 0f, u * u) + popArc;
            var sc = Mathf.Lerp(0.14f, 1.0f, MathF.Min(1f, u * 1.45f));
            art.Root.Position = art.BasePos + new Vector3(0f, 0f, zOffset);
            art.Root.Scale = Vector3.One * sc;
            art.Root.RotationDegrees = new Vector3(0f, 0f, (1f - u) * 240f);
            return;
        }

        // Tactile metallic landing bounce & settle on the desk
        var bt = t - 1.35f;
        var bounce = bt < 0.55f ? MathF.Abs(MathF.Sin(bt * 12.0f)) * MathF.Exp(-bt * 5.8f) : 0f;
        art.Root.Position = art.BasePos + new Vector3(0f, 0f, bounce * 0.36f);
        var squash = bt < 0.18f ? 1f + MathF.Sin(bt / 0.18f * MathF.PI) * 0.12f : 1f;
        art.Root.Scale = new Vector3(squash, squash, 1f / MathF.Max(0.88f, squash));
        art.Root.RotationDegrees = Vector3.Zero;
    }

    private void UpdateBlackHoleRiftVisuals(float dt)
    {
        _orreryIntroTimer += dt;
        var t = _orreryIntroTimer;

        if (!_orreryIntroLanded && t >= 1.35f)
        {
            _orreryIntroLanded = true;
            _astrolabeSpinBoost = 1.4f;
            Match3AudioManager.Play(Match3Sfx.AstrolabeTurn, 1.06f);
            Match3AudioManager.Play(Match3Sfx.LevelUp, 0.96f);
            if (_orreryUnlockBannerLabel is not null && GodotObject.IsInstanceValid(_orreryUnlockBannerLabel))
            {
                var maxUnlocked = Match3Balance.MaxUnlockedAscension(_highestClearedAscension);
                _orreryUnlockBannerLabel.Text = string.Format(
                    CultureInfo.InvariantCulture,
                    Match3Loc.Tr(_lang, "menu.orrery_unlocked_banner"),
                    maxUnlocked);
            }
            _orreryUnlockBannerTimer = 9.5f;
        }

        // Compute refined vertical dimensional tear-open -> breathing hold -> vertical seal-shut envelope
        float scaleX;
        float scaleY;
        float alpha;
        float shimmer;
        if (t < 0.60f)
        {
            var u = t / 0.60f;
            var easeY = 1f - MathF.Pow(1f - u, 3f);
            var easeX = u < 0.20f ? (u / 0.20f) * 0.12f : (0.12f + 0.88f * (1f - MathF.Pow(1f - (u - 0.20f) / 0.80f, 2.6f)));
            scaleX = MathF.Max(0.03f, easeX);
            scaleY = MathF.Max(0.05f, easeY * 1.04f);
            alpha = Math.Clamp(u * 2.2f, 0f, 1f);
            shimmer = u * 0.85f;
        }
        else if (t < 1.50f)
        {
            var hold = t - 0.60f;
            var emergePulse = hold < 0.35f ? MathF.Sin(hold / 0.35f * MathF.PI) * 0.14f : 0f;
            scaleX = 1.0f + emergePulse + 0.03f * MathF.Sin(hold * 6.5f);
            scaleY = 1.04f + emergePulse * 0.65f + 0.025f * MathF.Cos(hold * 5.2f);
            alpha = 1f;
            shimmer = 0.65f + emergePulse * 3.0f;
        }
        else
        {
            var u = Math.Clamp((t - 1.50f) / 0.85f, 0f, 1f);
            var easeClose = u * u;
            scaleX = MathF.Max(0.02f, 1.0f - easeClose * 0.96f);
            scaleY = MathF.Max(0.04f, 1.04f * (1f - MathF.Pow(u, 1.8f) * 0.72f));
            alpha = 1f - MathF.Pow(u, 1.4f);
            shimmer = (1f - u) * 0.9f;
        }

        if (_blackHoleRig is not null && GodotObject.IsInstanceValid(_blackHoleRig))
        {
            _blackHoleRig.Visible = alpha > 0.015f;
            _blackHoleRig.Scale = new Vector3(scaleX, scaleY, 1f);
            if (_blackHoleOuterRing is MeshInstance3D riftQuad && GodotObject.IsInstanceValid(riftQuad) &&
                riftQuad.MaterialOverride is ShaderMaterial rMat)
            {
                rMat.SetShaderParameter("u_time", t);
                rMat.SetShaderParameter("u_alpha", alpha);
                rMat.SetShaderParameter("u_shimmer", shimmer);
            }
        }

        if (_portalLight is not null && GodotObject.IsInstanceValid(_portalLight))
        {
            var flicker = 0.90f + 0.10f * MathF.Sin(t * 13.5f);
            _portalLight.LightEnergy = alpha * (3.2f + shimmer * 1.8f) * flicker;
            _portalLight.Visible = _portalLight.LightEnergy > 0.03f;
        }

        // Animate the 26 floating arcane embers & golden dust motes (swirl -> emergence burst -> upward fade)
        var burstT = MathF.Max(0f, t - 0.60f);
        var particleFade = t < 0.25f ? t / 0.25f : (t > 1.75f ? Math.Clamp(1f - (t - 1.75f) / 0.75f, 0f, 1f) : 1f);
        for (var i = 0; i < _portalParticles.Count; i++)
        {
            var p = _portalParticles[i];
            if (!GodotObject.IsInstanceValid(p.Mesh))
                continue;

            var ang = p.BaseAngle + t * p.AngularSpeed;
            var radial = p.BaseRadius * (0.45f + 0.55f * scaleX) + burstT * p.BurstSpeed * 0.85f;
            var x = MathF.Cos(ang) * radial * 0.78f;
            var y = MathF.Sin(ang) * radial * 0.36f;
            var z = p.HeightOffset * scaleY + burstT * p.DriftSpeed * 0.72f + MathF.Sin(t * 4.2f + p.Phase) * 0.14f;
            var twinkle = 0.68f + 0.32f * MathF.Sin(t * 8.5f + p.Phase);
            var pa = particleFade * twinkle * 0.92f;

            p.Mesh.Visible = pa > 0.02f;
            if (p.Mesh.Visible)
            {
                p.Mesh.Position = new Vector3(x, y, z);
                p.Mesh.Scale = Vector3.One * (p.BaseScale * (0.75f + 0.25f * twinkle) * Math.Clamp(1.1f - burstT * 0.32f, 0.35f, 1.1f));
                var c = p.Material.AlbedoColor;
                c.A = pa;
                p.Material.AlbedoColor = c;
            }
        }

        if (_landingShockwave is not null && GodotObject.IsInstanceValid(_landingShockwave) && _landingShockwaveMat is not null)
        {
            if (t >= 1.35f && t < 2.15f)
            {
                var u = (t - 1.35f) / 0.80f;
                _landingShockwave.Visible = true;
                _landingShockwave.Scale = Vector3.One * (0.45f + u * 3.1f);
                var col = _landingShockwaveMat.AlbedoColor;
                col.A = (1f - u) * (1f - u) * 0.86f;
                _landingShockwaveMat.AlbedoColor = col;
            }
            else
            {
                _landingShockwave.Visible = false;
            }
        }

        if (t >= 2.55f)
        {
            CleanupBlackHoleRig();
            _orreryIntroTimer = -1f;
        }
    }

    private void CleanupBlackHoleRig()
    {
        if (_blackHoleRig is not null && GodotObject.IsInstanceValid(_blackHoleRig))
            _blackHoleRig.QueueFree();
        _blackHoleRig = null;
        _blackHoleOuterRing = null;
        if (_blackHoleInnerRing is not null && GodotObject.IsInstanceValid(_blackHoleInnerRing))
            _blackHoleInnerRing.QueueFree();
        _blackHoleInnerRing = null;
        _portalParticles.Clear();
        if (_portalLight is not null && GodotObject.IsInstanceValid(_portalLight))
            _portalLight.QueueFree();
        _portalLight = null;
        if (_landingShockwave is not null && GodotObject.IsInstanceValid(_landingShockwave))
            _landingShockwave.QueueFree();
        _landingShockwave = null;
        _landingShockwaveMat = null;
    }

    private static ImageTexture CreateTopVignetteTexture()
    {
        const int w = 4;
        const int h = 64;
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (var y = 0; y < h; y++)
        {
            var v = y / (float)(h - 1);
            var a = MathF.Pow(1f - v, 1.85f) * 0.72f;
            var col = new Color(0.02f, 0.015f, 0.038f, Math.Clamp(a, 0f, 1f));
            for (var x = 0; x < w; x++)
                img.SetPixel(x, y, col);
        }

        return ImageTexture.CreateFromImage(img);
    }

    private void RefreshSavesCache()
    {
        try
        {
            _cachedSaves = _entry.Context.Persistence.Save.ListSavesWithMetaData()
                .ToDictionary(e => e.SaveId, StringComparer.Ordinal);
        }
        catch (InvalidOperationException)
        {
            _cachedSaves = new Dictionary<string, SaveMetaDataEntry>(StringComparer.Ordinal);
        }

        _hasAnySave = _cachedSaves.Count > 0;
        RefreshScrollLabels();
    }

    private void RefreshLocalizedLabels()
    {
        if (_titleLabel is not null && GodotObject.IsInstanceValid(_titleLabel))
            _titleLabel.Text = Match3Loc.Tr(_lang, "title");
        if (_subtitleLabel is not null && GodotObject.IsInstanceValid(_subtitleLabel))
            _subtitleLabel.Text = Match3Loc.Tr(_lang, "subtitle");

        if (_ascCodexBtn is not null && GodotObject.IsInstanceValid(_ascCodexBtn))
        {
            _ascCodexBtn.Text = string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, "menu.codex.btn"),
                _ascension);
        }

        if (_orreryUnlockBannerLabel is not null && GodotObject.IsInstanceValid(_orreryUnlockBannerLabel))
        {
            var maxUnlocked = Match3Balance.MaxUnlockedAscension(_highestClearedAscension);
            _orreryUnlockBannerLabel.Text = string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, "menu.orrery_unlocked_banner"),
                maxUnlocked);
        }

        if (_rig is not null)
        {
            var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.OrdinalIgnoreCase);
            foreach (var art in _rig.Artifacts)
            {
                if (art.FloatingPromptQuad is not null && GodotObject.IsInstanceValid(art.FloatingPromptQuad) && art.FloatingPromptMat is not null)
                {
                    var texFile = isEn ? "prompt_start_en.png" : "prompt_start_zh.png";
                    art.FloatingPromptMat.AlbedoTexture = GothicCharacterFactory.LoadSpriteTexture(texFile);
                    if (art.FloatingPromptQuad.Mesh is QuadMesh qm)
                        qm.Size = isEn ? new Vector2(6.95f, 1.22f) : new Vector2(6.40f, 1.54f);
                    continue;
                }

                if (art.Nameplate is null || !GodotObject.IsInstanceValid(art.Nameplate))
                    continue;
                art.Nameplate.Text = art.ActionId switch
                {
                    "start" => Match3Loc.Tr(_lang, "menu.prop.start"),
                    "resume" => Match3Loc.Tr(_lang, "menu.prop.resume"),
                    "continue" => Match3Loc.Tr(_lang, _hasAnySave ? "menu.prop.continue" : "menu.prop.continue_empty"),
                    "load_toggle" => Match3Loc.Tr(_lang, "menu.prop.load"),
                    "difficulty" => _ascension == 0
                        ? Match3Loc.Tr(_lang, "menu.prop.asc_silver")
                        : string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "menu.prop.asc_blood"), _ascension),
                    "language" => Match3Loc.Tr(_lang, "menu.prop.lang"),
                    "quit" => Match3Loc.Tr(_lang, "menu.prop.quit"),
                    _ => art.ActionId
                };
            }
        }

        RefreshScrollLabels();
        RefreshClassAndDailyLabels();
        UpdateWhisperText();
        if (_codexOpen || AuditForceCodexOpen)
            RebuildCodexRows();
    }

    private void RefreshScrollLabels()
    {
        if (_rig is null)
            return;

        foreach (var art in _rig.Artifacts)
        {
            if (string.Equals(art.ActionId, "continue", StringComparison.Ordinal)
                && art.Nameplate is not null && GodotObject.IsInstanceValid(art.Nameplate))
            {
                art.Nameplate.Text = Match3Loc.Tr(_lang, _hasAnySave ? "menu.prop.continue" : "menu.prop.continue_empty");
                break;
            }
        }

        for (var i = 0; i < _rig.SaveScrolls.Count && i < _manualSlots.Length; i++)
        {
            var scroll = _rig.SaveScrolls[i];
            if (!GodotObject.IsInstanceValid(scroll.Label))
                continue;

            var scrollTitle = Match3Loc.Tr(_lang, $"menu.scroll.{i + 1}");
            var hasSave = _cachedSaves.TryGetValue(scroll.SlotId, out var meta);
            scroll.HasSave = hasSave;
            scroll.Label.Text = scrollTitle;
            if (hasSave && meta is not null)
            {
                var score = meta.MetaData.TryGetValue("match3.score", out var s) ? s : "0";
                var savedAt = meta.MetaData.TryGetValue("match3.saved", out var t) ? t : string.Empty;
                scroll.SubLabel.Text = $"{Match3Loc.Tr(_lang, "hud.score")} {score}" +
                    (string.IsNullOrEmpty(savedAt) ? string.Empty : $"\n{savedAt}");
                scroll.SubLabel.Modulate = new Color(0.20f, 0.075f, 0.025f, 0.96f);
                // Rich sculpted oxblood sealing wax (subtle specular sheen, NEVER flat neon red!)
                scroll.SealMaterial.AlbedoColor = new Color(0.46f, 0.036f, 0.048f);
                scroll.SealMaterial.EmissionEnabled = false;
            }
            else
            {
                scroll.SubLabel.Text = Match3Loc.Tr(_lang, "menu.scroll.unsealed");
                scroll.SubLabel.Modulate = new Color(0.20f, 0.080f, 0.030f, 0.96f);
                scroll.SealMaterial.AlbedoColor = new Color(0.38f, 0.030f, 0.042f);
                scroll.SealMaterial.EmissionEnabled = false;
            }
        }
    }

    private void UpdateWhisperText()
    {
        if (_whisperLabel is null || !GodotObject.IsInstanceValid(_whisperLabel))
            return;

        if (_hoveredScrollSlot is { } slotId)
        {
            var hasSave = _cachedSaves.ContainsKey(slotId);
            _whisperLabel.Text = string.Format(
                CultureInfo.InvariantCulture,
                Match3Loc.Tr(_lang, hasSave ? "menu.whisper.scroll_load" : "menu.whisper.scroll_empty"),
                slotId.ToUpperInvariant());
            return;
        }

        if (_hoveredActionId is null && (_scrollsExpanded || AuditForceScrollsExpanded || _scrollsOpenBlend > 0.5f))
        {
            _whisperLabel.Text = Match3Loc.Tr(_lang, "menu.whisper.scrolls_open");
            return;
        }

        _whisperLabel.Text = _hoveredActionId switch
        {
            "start" => Match3Loc.Tr(_lang, "menu.whisper.start"),
            "resume" => Match3Loc.Tr(_lang, "menu.whisper.resume"),
            "continue" => Match3Loc.Tr(_lang, _hasAnySave ? "menu.whisper.continue" : "menu.whisper.continue_empty"),
            "load_toggle" => Match3Loc.Tr(_lang, "menu.whisper.load"),
            "difficulty" => FormatAscensionWhisper(),
            "language" => Match3Loc.Tr(_lang, "menu.whisper.lang"),
            "quit" => Match3Loc.Tr(_lang, "menu.whisper.quit"),
            _ => Match3Loc.Tr(_lang, "menu.whisper.idle")
        };
    }

    private string FormatAscensionWhisper()
    {
        var (name, summary) = Match3Loc.TrAscension(_lang, _ascension);
        return string.Format(
            CultureInfo.InvariantCulture,
            Match3Loc.Tr(_lang, "menu.whisper.asc"),
            _ascension,
            name,
            summary);
    }
    private void BuildShroudCalloutAndClassDock()
    {
        _classDockPanel = new PanelContainer
        {
            Name = "HunterClassDock",
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        _classDockPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _classDockPanel.OffsetLeft = 14;
        _classDockPanel.OffsetRight = 446;
        _classDockPanel.OffsetTop = -76;
        _classDockPanel.OffsetBottom = -6;
        _classDockPanel.AddThemeStyleboxOverride("panel", GothicUiTheme.CreatePanelBox(
            new Color(0.042f, 0.022f, 0.046f, 0.94f),
            new Color(0.84f, 0.64f, 0.34f, 0.90f),
            borderWidth: 1,
            cornerRadius: 6,
            shadowSize: 10,
            shadowColor: new Color(0f, 0f, 0f, 0.65f)));
        _overlayRoot.AddChild(_classDockPanel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 8);
        margin.AddThemeConstantOverride("margin_right", 8);
        margin.AddThemeConstantOverride("margin_top", 5);
        margin.AddThemeConstantOverride("margin_bottom", 5);
        _classDockPanel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        margin.AddChild(vbox);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 5);
        vbox.AddChild(topRow);

        for (var i = 0; i < StarterClassCatalog.All.Count && i < _classButtons.Length; i++)
        {
            var cls = StarterClassCatalog.All[i];
            var btn = new Button
            {
                CustomMinimumSize = new Vector2(88, 25),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            btn.AddThemeFontSizeOverride("font_size", 12);
            GothicUiTheme.ApplyGhostSecondaryButton(btn, GothicUiTheme.ParchmentIvory);
            btn.Pressed += () => SelectStarterClass(cls.Id);
            topRow.AddChild(btn);
            _classButtons[i] = btn;
        }

        _dailyToggleBtn = new Button { CustomMinimumSize = new Vector2(114, 25) };
        _dailyToggleBtn.AddThemeFontSizeOverride("font_size", 12);
        GothicUiTheme.ApplyGhostSecondaryButton(_dailyToggleBtn, new Color(1.0f, 0.68f, 0.42f));
        _dailyToggleBtn.Pressed += ToggleDailyMode;
        topRow.AddChild(_dailyToggleBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(bottomRow);

        _classDescLabel = new Label
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true
        };
        _classDescLabel.AddThemeFontSizeOverride("font_size", 12);
        _classDescLabel.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        bottomRow.AddChild(_classDescLabel);

        _featsBadgeLabel = new Label { HorizontalAlignment = HorizontalAlignment.Right };
        _featsBadgeLabel.AddThemeFontSizeOverride("font_size", 12);
        _featsBadgeLabel.AddThemeColorOverride("font_color", GothicUiTheme.BrightGold);
        bottomRow.AddChild(_featsBadgeLabel);
    }

    private void SelectStarterClass(string classId)
    {
        Match3AudioManager.Play(Match3Sfx.UiClick, 1.04f);
        _selectedClassId = StarterClassCatalog.Resolve(classId).Id;
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemStarterClassKey, _selectedClassId);
        RefreshClassAndDailyLabels();
    }

    private void ToggleDailyMode()
    {
        Match3AudioManager.Play(Match3Sfx.AstrolabeTurn, _dailyMode ? 0.92f : 1.08f);
        _dailyMode = !_dailyMode;
        _entry.Context.State.SystemBlackboard.SetValue(Match3Keys.SystemDailyModeKey, _dailyMode);
        if (_dailyMode)
        {
            var daily = DailyRunCatalog.Resolve(DailyRunCatalog.TodayUtcKey());
            Match3EffectsController.TargetAscension = daily.Modifier.Ascension;
        }
        else
        {
            Match3EffectsController.TargetAscension = _ascension;
        }
        RefreshClassAndDailyLabels();
    }

    private void RefreshClassAndDailyLabels()
    {
        if (_dailyToggleBtn is null || !GodotObject.IsInstanceValid(_dailyToggleBtn))
            return;

        var isEn = string.Equals(_lang, Match3Loc.LangEn, StringComparison.Ordinal);

        for (var i = 0; i < StarterClassCatalog.All.Count && i < _classButtons.Length; i++)
        {
            if (_classButtons[i] is null || !GodotObject.IsInstanceValid(_classButtons[i]))
                continue;
            var cls = StarterClassCatalog.All[i];
            var active = string.Equals(cls.Id, _selectedClassId, StringComparison.Ordinal);
            var label = isEn ? cls.NameEn : cls.NameZh;
            _classButtons[i].Text = active ? $"★ {label}" : label;
            _classButtons[i].AddThemeColorOverride("font_color", active ? GothicUiTheme.BrightGold : GothicUiTheme.ParchmentIvory);
        }

        var selected = StarterClassCatalog.Resolve(_selectedClassId);
        var daily = DailyRunCatalog.Resolve(DailyRunCatalog.TodayUtcKey());
        if (_dailyMode)
        {
            _dailyToggleBtn.Text = string.Format(CultureInfo.InvariantCulture, Match3Loc.Tr(_lang, "menu.daily.on"), daily.DateKey[5..]);
            _dailyToggleBtn.AddThemeColorOverride("font_color", new Color(1.0f, 0.76f, 0.42f));
            var mName = isEn ? daily.Modifier.NameEn : daily.Modifier.NameZh;
            var mDesc = isEn ? daily.Modifier.DescEn : daily.Modifier.DescZh;
            _classDescLabel.Text = $"DAILY [{mName}] {mDesc}";
            _classDescLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.74f, 0.56f));
        }
        else
        {
            _dailyToggleBtn.Text = Match3Loc.Tr(_lang, "menu.daily.off");
            _dailyToggleBtn.AddThemeColorOverride("font_color", GothicUiTheme.ParchmentIvory);
            _classDescLabel.Text = isEn ? selected.DescEn : selected.DescZh;
            _classDescLabel.AddThemeColorOverride("font_color", GothicUiTheme.MutedParchment);
        }

        _featsBadgeLabel.Text = string.Format(
            CultureInfo.InvariantCulture,
            Match3Loc.Tr(_lang, "menu.feats.badge"),
            _featsCount,
            FeatsCatalog.All.Count);
    }

}
