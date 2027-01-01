using System;
using System.Collections.Generic;
using Godot;

namespace CrimsonReliquary;

/// <summary>Canonical sound-effect identifiers for Match3Demo.</summary>
/// <summary>Adaptive BGM mood state crossfaded smoothly based on game phase.</summary>
public enum BgmMood
{
    Study = 0,
    Combat = 1,
    Boss = 2
}

public enum Match3Sfx
{
    TileSelect,
    TileSwap,
    TileRevert,
    TileDrop,
    MatchClear,
    SpecialForge,
    LaserBlast,
    BombBlast,
    ColorBombCharge,
    ColorBombShatter,
    GemDyeEmerald,
    CurseLock,
    PurifyLock,
    HeroShoot,
    EnemyHit,
    EnemyKill,
    SanctumHit,
    BoxLatchTurn,
    BoxOpen,
    BoxClose,
    ShopBuy,
    ShopEvolve,
    UiClick,
    ClothLift,
    PaperRustle,
    AstrolabeTurn,
    CandleSnuff,
    XpPickup,
    GoldPickup,
    LevelUp,
    BanReroll,
    RitualWarning,
    RitualInterrupt,
    BellToll,
    PlagueHiss
}

/// <summary>
///     Stereo 44.1 kHz physical-modeling &amp; layered-foley audio manager for Match3Demo.
///     Provides 16-channel smart voice pooling, multi-variant round-robin playback, dedicated
///     8-tier Battlefield-inspired combo escalation, per-SFX cooldown throttling, and master
///     bus peak limiting so high-combo cascades and dense battles stay crisp and punchy.
/// </summary>
public partial class Match3AudioManager : Node
{
    private const int _poolSize = 16;

    private static Match3AudioManager? _instance;

    private readonly Dictionary<Match3Sfx, SfxEntry> _bank = [];
    private readonly AudioStreamWav[][] _comboTiers = new AudioStreamWav[Match3SoundSynth.ComboTierCount][];
    private readonly Dictionary<Match3Sfx, double> _lastPlayedTime = [];
    private readonly Dictionary<Match3Sfx, int> _variantCursor = [];
    private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[_poolSize];
    private readonly AudioStreamPlayer?[] _bgmTracks = new AudioStreamPlayer?[3];
    private readonly float[] _bgmWeights = [1f, 0f, 0f];
    private static BgmMood _targetMood = BgmMood.Study;
    private int _nextStealChannel;
    private int _comboVariantCursor;
    private double _lastComboTime;
    private static bool _isMuted;
    private static bool _isBgmMuted;
    private static float _masterVolume = 1.0f;
    private static float _sfxVolume = 0.90f;
    private static float _bgmVolume = 0.72f;

    /// <summary>Whether all game audio (SFX + BGM) is currently muted.</summary>
    public static bool IsMuted
    {
        get => _isMuted;
        set
        {
            _isMuted = value;
            SyncBgmPlayback();
        }
    }

    /// <summary>Whether the procedural ambient BGM loop is independently muted.</summary>
    public static bool IsBgmMuted
    {
        get => _isBgmMuted;
        set
        {
            _isBgmMuted = value;
            SyncBgmPlayback();
        }
    }

    /// <summary>Master volume scalar in [0, 1].</summary>
    public static float MasterVolume
    {
        get => _masterVolume;
        set
        {
            _masterVolume = Mathf.Clamp(value, 0f, 1f);
            SyncBgmPlayback();
        }
    }

    /// <summary>SFX volume scalar in [0, 1].</summary>
    public static float SfxVolume
    {
        get => _sfxVolume;
        set => _sfxVolume = Mathf.Clamp(value, 0f, 1f);
    }

    /// <summary>BGM volume scalar in [0, 1].</summary>
    public static float BgmVolume
    {
        get => _bgmVolume;
        set
        {
            _bgmVolume = Mathf.Clamp(value, 0f, 1f);
            SyncBgmPlayback();
        }
    }

    /// <summary>Sets the active adaptive BGM mood smoothly crossfaded over ~1.4 seconds.</summary>
    public static void SetBgmMood(BgmMood mood) => _targetMood = mood;

    /// <inheritdoc />
    public override void _Ready()
    {
        _instance = this;
        if (DisplayServer.GetName() == "headless")
            return;

        EnsureMasterLimiter();

        for (var i = 0; i < _poolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"SfxChannel_{i}" };
            AddChild(p);
            _pool[i] = p;
        }

        string[] moodNames = ["GothicBgmStudy", "GothicBgmCombat", "GothicBgmBoss"];
        for (var m = 0; m < 3; m++)
        {
            var stream = MakeLoopingAmbientWav(Match3SoundSynth.SynthGothicBgmTrack(m));
            var p = new AudioStreamPlayer
            {
                Name = moodNames[m],
                Stream = stream,
                VolumeDb = -60f
            };
            AddChild(p);
            _bgmTracks[m] = p;
        }

        BuildSoundBank();
        if (!OS.HasFeature("web"))
            SyncBgmPlayback();
    }

    /// <inheritdoc />
    public override void _Input(InputEvent @event)
    {
        // On WebAssembly, browsers block audio until the first user gesture; start BGM smoothly on first click/key.
        if (@event is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true } or InputEventScreenTouch { Pressed: true })
            SyncBgmPlayback();
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        if (ReferenceEquals(_instance, this))
            _instance = null;
        Array.Clear(_bgmTracks);
        _bank.Clear();
        Array.Clear(_comboTiers);
    }

    /// <summary>Plays <paramref name="sfx" /> with optional pitch multiplier, respecting mute and cooldown throttling.</summary>
    public static void Play(Match3Sfx sfx, float pitchScale = 1.0f)
    {
        if (IsMuted || _instance is null || !GodotObject.IsInstanceValid(_instance))
            return;
        SyncBgmPlayback();
        _instance.PlayInternal(sfx, pitchScale);
    }

    /// <summary>
    ///     Plays a dedicated combo-escalating Match-3 clear impact + Battlefield-style silver-crystal
    ///     confirmation ring scaled by <paramref name="combo" /> and <paramref name="clearedCount" />.
    /// </summary>
    public static void PlayMatchCombo(int combo, int clearedCount = 3)
    {
        if (IsMuted || _instance is null || !GodotObject.IsInstanceValid(_instance))
            return;
        SyncBgmPlayback();
        _instance.PlayMatchComboInternal(combo, clearedCount);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        var dt = (float)Math.Clamp(delta, 0.0, 0.1);
        var fadeSpeed = dt * 1.15f;
        var moodHeadroom = _targetMood == BgmMood.Study ? 0.24f : 0.20f;
        var baseGain = (_isMuted || _isBgmMuted) ? 0f : _masterVolume * _bgmVolume * moodHeadroom;

        for (var m = 0; m < 3; m++)
        {
            var targetW = (int)_targetMood == m ? 1f : 0f;
            _bgmWeights[m] = Mathf.MoveToward(_bgmWeights[m], targetW, fadeSpeed);
            var player = _bgmTracks[m];
            if (player is null || !GodotObject.IsInstanceValid(player))
                continue;
            var linear = baseGain * _bgmWeights[m];
            player.VolumeDb = linear <= 0.0008f ? -60f : Mathf.LinearToDb(linear);
        }
    }

    private static void SyncBgmPlayback()
    {
        if (_instance is null || !GodotObject.IsInstanceValid(_instance))
            return;

        var shouldPlay = !_isMuted && !_isBgmMuted && _masterVolume > 0.001f && _bgmVolume > 0.001f;
        for (var m = 0; m < 3; m++)
        {
            var player = _instance._bgmTracks[m];
            if (player is null || !GodotObject.IsInstanceValid(player))
                continue;
            if (!shouldPlay)
            {
                if (player.Playing)
                    player.Stop();
            }
            else if (!player.Playing)
            {
                player.Play();
            }
        }
    }

    private void PlayInternal(Match3Sfx sfx, float pitchScale)
    {
        var sfxGain = _masterVolume * _sfxVolume;
        if (sfxGain <= 0.001f || !_bank.TryGetValue(sfx, out var entry) || entry.Streams.Length == 0)
            return;

        var now = Time.GetTicksMsec() * 0.001;
        if (_lastPlayedTime.TryGetValue(sfx, out var last) && (now - last) < entry.CooldownSec)
            return;
        _lastPlayedTime[sfx] = now;

        var cursor = _variantCursor.TryGetValue(sfx, out var cur) ? cur : 0;
        var stream = entry.Streams[cursor % entry.Streams.Length];
        _variantCursor[sfx] = cursor + 1;

        var player = AcquireChannel();
        if (player is null)
            return;

        player.Stream = stream;
        player.VolumeDb = entry.VolumeDb + Mathf.LinearToDb(sfxGain);
        player.PitchScale = Mathf.Clamp(pitchScale, 0.55f, 2.2f);
        player.Play();
    }

    private void PlayMatchComboInternal(int combo, int clearedCount)
    {
        var sfxGain = _masterVolume * _sfxVolume;
        if (sfxGain <= 0.001f)
            return;

        var now = Time.GetTicksMsec() * 0.001;
        if ((now - _lastComboTime) < 0.055)
            return;
        _lastComboTime = now;

        var tier = Math.Clamp(combo - 1, 0, _comboTiers.Length - 1);
        var variants = _comboTiers[tier];
        if (variants is null || variants.Length == 0)
            return;

        var stream = variants[_comboVariantCursor++ % variants.Length];
        var player = AcquireChannel();
        if (player is null)
            return;

        // Larger clears (4+, 6+, 9+ gems) gain crisp presence boost while staying well under limiter ceiling
        var sizeBoostDb = clearedCount >= 9 ? 2.0f : clearedCount >= 6 ? 1.2f : clearedCount >= 4 ? 0.6f : 0f;
        player.Stream = stream;
        player.VolumeDb = -6.5f + sizeBoostDb + Mathf.LinearToDb(sfxGain);
        player.PitchScale = 1.0f;
        player.Play();
    }

    private AudioStreamPlayer? AcquireChannel()
    {
        // Prefer an idle channel so active combo bells and explosions never get truncated early
        for (var i = 0; i < _poolSize; i++)
        {
            var idx = (_nextStealChannel + i) % _poolSize;
            var candidate = _pool[idx];
            if (candidate is not null && GodotObject.IsInstanceValid(candidate) && !candidate.Playing)
            {
                _nextStealChannel = (idx + 1) % _poolSize;
                return candidate;
            }
        }

        var stolen = _pool[_nextStealChannel];
        _nextStealChannel = (_nextStealChannel + 1) % _poolSize;
        return stolen is not null && GodotObject.IsInstanceValid(stolen) ? stolen : null;
    }

    private static void EnsureMasterLimiter()
    {
        var masterIdx = AudioServer.GetBusIndex("Master");
        if (masterIdx < 0)
            return;

        var count = AudioServer.GetBusEffectCount(masterIdx);
        for (var i = 0; i < count; i++)
        {
            if (AudioServer.GetBusEffect(masterIdx, i) is AudioEffectHardLimiter)
                return;
        }

        AudioServer.AddBusEffect(masterIdx, new AudioEffectHardLimiter
        {
            CeilingDb = -0.5f,
            Release = 0.08f
        });
    }

    private void BuildSoundBank()
    {
        for (var tier = 0; tier < _comboTiers.Length; tier++)
        {
            _comboTiers[tier] =
            [
                MakeStereoWav(Match3SoundSynth.SynthMatchClearCombo(tier, 0)),
                MakeStereoWav(Match3SoundSynth.SynthMatchClearCombo(tier, 1))
            ];
        }

        _bank[Match3Sfx.TileSelect] = new(
            [MakeStereoWav(Match3SoundSynth.SynthTileSelect(0)), MakeStereoWav(Match3SoundSynth.SynthTileSelect(1)), MakeStereoWav(Match3SoundSynth.SynthTileSelect(2))],
            -12.5f, 0.04);
        _bank[Match3Sfx.TileSwap] = new(
            [MakeStereoWav(Match3SoundSynth.SynthTileSwap(0)), MakeStereoWav(Match3SoundSynth.SynthTileSwap(1)), MakeStereoWav(Match3SoundSynth.SynthTileSwap(2))],
            -11.5f, 0.055);
        _bank[Match3Sfx.TileRevert] = new([MakeStereoWav(Match3SoundSynth.SynthTileRevert())], -10.5f, 0.08);
        _bank[Match3Sfx.TileDrop] = new(
            [MakeStereoWav(Match3SoundSynth.SynthTileDrop(0)), MakeStereoWav(Match3SoundSynth.SynthTileDrop(1)), MakeStereoWav(Match3SoundSynth.SynthTileDrop(2))],
            -16.0f, 0.065);
        _bank[Match3Sfx.MatchClear] = new(_comboTiers[0], -6.5f, 0.055);
        _bank[Match3Sfx.SpecialForge] = new([MakeStereoWav(Match3SoundSynth.SynthSpecialForge())], -7.0f, 0.085);
        _bank[Match3Sfx.LaserBlast] = new([MakeStereoWav(Match3SoundSynth.SynthLaserBlast())], -7.5f, 0.075);
        _bank[Match3Sfx.BombBlast] = new([MakeStereoWav(Match3SoundSynth.SynthBombBlast())], -6.5f, 0.085);
        _bank[Match3Sfx.ColorBombCharge] = new([MakeStereoWav(Match3SoundSynth.SynthColorBombCharge())], -7.5f, 0.18);
        _bank[Match3Sfx.ColorBombShatter] = new([MakeStereoWav(Match3SoundSynth.SynthColorBombShatter())], -5.5f, 0.14);
        _bank[Match3Sfx.GemDyeEmerald] = new([MakeStereoWav(Match3SoundSynth.SynthGemDyeEmerald())], -9.5f, 0.085);
        _bank[Match3Sfx.CurseLock] = new([MakeStereoWav(Match3SoundSynth.SynthCurseLock())], -8.0f, 0.13);
        _bank[Match3Sfx.PurifyLock] = new([MakeStereoWav(Match3SoundSynth.SynthPurifyLock())], -8.0f, 0.095);
        _bank[Match3Sfx.HeroShoot] = new(
            [MakeStereoWav(Match3SoundSynth.SynthHeroShoot(0)), MakeStereoWav(Match3SoundSynth.SynthHeroShoot(1)), MakeStereoWav(Match3SoundSynth.SynthHeroShoot(2))],
            -13.5f, 0.06);
        _bank[Match3Sfx.EnemyHit] = new(
            [MakeStereoWav(Match3SoundSynth.SynthEnemyHit(0)), MakeStereoWav(Match3SoundSynth.SynthEnemyHit(1)), MakeStereoWav(Match3SoundSynth.SynthEnemyHit(2))],
            -15.5f, 0.055);
        _bank[Match3Sfx.EnemyKill] = new(
            [MakeStereoWav(Match3SoundSynth.SynthEnemyKill(0)), MakeStereoWav(Match3SoundSynth.SynthEnemyKill(1)), MakeStereoWav(Match3SoundSynth.SynthEnemyKill(2))],
            -11.5f, 0.065);
        _bank[Match3Sfx.SanctumHit] = new([MakeStereoWav(Match3SoundSynth.SynthSanctumHit())], -6.0f, 0.22);
        _bank[Match3Sfx.BoxLatchTurn] = new([MakeStereoWav(Match3SoundSynth.SynthBoxLatchTurn())], -8.5f, 0.14);
        _bank[Match3Sfx.BoxOpen] = new([MakeStereoWav(Match3SoundSynth.SynthBoxOpen())], -8.5f, 0.25);
        _bank[Match3Sfx.BoxClose] = new([MakeStereoWav(Match3SoundSynth.SynthBoxClose())], -8.0f, 0.25);
        _bank[Match3Sfx.ShopBuy] = new([MakeStereoWav(Match3SoundSynth.SynthShopBuy())], -8.5f, 0.07);
        _bank[Match3Sfx.ShopEvolve] = new([MakeStereoWav(Match3SoundSynth.SynthShopEvolve())], -6.0f, 0.20);
        _bank[Match3Sfx.UiClick] = new(
            [MakeStereoWav(Match3SoundSynth.SynthUiClick(0)), MakeStereoWav(Match3SoundSynth.SynthUiClick(1)), MakeStereoWav(Match3SoundSynth.SynthUiClick(2))],
            -12.5f, 0.04);
        _bank[Match3Sfx.ClothLift] = new([MakeStereoWav(Match3SoundSynth.SynthClothLift())], -8.0f, 0.30);
        _bank[Match3Sfx.PaperRustle] = new(
            [MakeStereoWav(Match3SoundSynth.SynthPaperRustle(0)), MakeStereoWav(Match3SoundSynth.SynthPaperRustle(1))],
            -11.0f, 0.11);
        _bank[Match3Sfx.AstrolabeTurn] = new([MakeStereoWav(Match3SoundSynth.SynthAstrolabeTurn())], -8.5f, 0.14);
        _bank[Match3Sfx.CandleSnuff] = new([MakeStereoWav(Match3SoundSynth.SynthCandleSnuff())], -9.5f, 0.25);
        _bank[Match3Sfx.XpPickup] = new(
            [MakeStereoWav(Match3SoundSynth.SynthXpPickup(0)), MakeStereoWav(Match3SoundSynth.SynthXpPickup(1)), MakeStereoWav(Match3SoundSynth.SynthXpPickup(2))],
            -11.0f, 0.045);
        _bank[Match3Sfx.GoldPickup] = new(
            [MakeStereoWav(Match3SoundSynth.SynthGoldPickup(0)), MakeStereoWav(Match3SoundSynth.SynthGoldPickup(1)), MakeStereoWav(Match3SoundSynth.SynthGoldPickup(2))],
            -11.5f, 0.05);
        _bank[Match3Sfx.LevelUp] = new([MakeStereoWav(Match3SoundSynth.SynthLevelUp())], -5.5f, 0.25);
        _bank[Match3Sfx.BanReroll] = new([MakeStereoWav(Match3SoundSynth.SynthBanReroll())], -8.0f, 0.14);
        _bank[Match3Sfx.RitualWarning] = new([MakeStereoWav(Match3SoundSynth.SynthRitualWarning())], -6.5f, 0.40);
        _bank[Match3Sfx.RitualInterrupt] = new([MakeStereoWav(Match3SoundSynth.SynthRitualInterrupt())], -5.5f, 0.25);
        _bank[Match3Sfx.BellToll] = new([MakeStereoWav(Match3SoundSynth.SynthBellToll())], -9.0f, 0.16);
        _bank[Match3Sfx.PlagueHiss] = new([MakeStereoWav(Match3SoundSynth.SynthPlagueHiss())], -10.5f, 0.14);
    }

    private static AudioStreamWav MakeStereoWav(byte[] pcm) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = Match3SoundSynth.SampleRate,
        Stereo = true,
        Data = pcm
    };

    private static AudioStreamWav MakeLoopingAmbientWav(byte[] pcm) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = Match3SoundSynth.AmbientSampleRate,
        Stereo = true,
        LoopMode = AudioStreamWav.LoopModeEnum.Forward,
        LoopBegin = 0,
        LoopEnd = pcm.Length / 4,
        Data = pcm
    };

    private sealed record SfxEntry(AudioStreamWav[] Streams, float VolumeDb, double CooldownSec);
}
