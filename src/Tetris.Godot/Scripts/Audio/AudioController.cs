using Godot;
using Tetris.Godot.Persistence;

namespace Tetris.Godot.Audio;

public sealed partial class AudioController : Node
{
    private const int SfxPoolSize = 8;

    private AudioStreamPlayer _bgmPlayer = null!;
    private readonly AudioStreamPlayer[] _sfxPool = new AudioStreamPlayer[SfxPoolSize];
    private int _sfxCursor;

    private Dictionary<SfxKind, AudioStreamWav> _sfxBank = null!;
    private readonly AudioStreamWav[] _comboBank = new AudioStreamWav[13];
    private AudioStreamWav _bgmNormal = null!;
    private AudioStreamWav _bgmFast = null!;

    private bool _isFastTempo;
    private bool _bgmPlaying;
    private SettingsData _settings = new();

    public override void _Ready()
    {
        _sfxBank = ProceduralSfx.CreateBank();
        for (var c = 0; c < _comboBank.Length; c++)
        {
            _comboBank[c] = ProceduralSfx.CreateComboSfx(c);
        }

        _bgmNormal = ChiptuneBgm.CreateNormal();
        _bgmFast = ChiptuneBgm.CreateFast();

        _bgmPlayer = new AudioStreamPlayer { Name = "BgmPlayer" };
        AddChild(_bgmPlayer);

        for (var i = 0; i < SfxPoolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"SfxPlayer{i}" };
            AddChild(p);
            _sfxPool[i] = p;
        }

        ApplySettings(_settings);
    }

    public void ApplySettings(SettingsData settings)
    {
        _settings = settings;
        if (_bgmPlayer is not null)
        {
            _bgmPlayer.VolumeDb = settings.BgmMuted || settings.BgmVolume <= 0.001f
                ? -80f
                : Mathf.LinearToDb(settings.BgmVolume);
        }

        var sfxDb = settings.SfxMuted || settings.SfxVolume <= 0.001f
            ? -80f
            : Mathf.LinearToDb(settings.SfxVolume);
        for (var i = 0; i < SfxPoolSize; i++)
        {
            if (_sfxPool[i] is not null)
            {
                _sfxPool[i].VolumeDb = sfxDb;
            }
        }
    }

    public void StartBgm(bool fastTempo = false)
    {
        _isFastTempo = fastTempo;
        _bgmPlaying = true;
        _bgmPlayer.Stream = fastTempo ? _bgmFast : _bgmNormal;
        _bgmPlayer.StreamPaused = false;
        _bgmPlayer.Play();
    }

    public void StopBgm()
    {
        _bgmPlaying = false;
        _bgmPlayer.Stop();
    }

    public void SetPaused(bool paused)
    {
        _bgmPlayer.StreamPaused = paused;
    }

    public void SetDangerTempo(bool fastTempo)
    {
        if (!_bgmPlaying || _isFastTempo == fastTempo)
        {
            return;
        }

        var ratio = 0f;
        var currentLen = _bgmPlayer.Stream?.GetLength() ?? 0.0;
        if (currentLen > 0.01)
        {
            ratio = (float)(_bgmPlayer.GetPlaybackPosition() / currentLen);
        }

        _isFastTempo = fastTempo;
        _bgmPlayer.Stream = fastTempo ? _bgmFast : _bgmNormal;
        var newLen = _bgmPlayer.Stream.GetLength();
        _bgmPlayer.Play((float)(ratio * newLen));
    }

    public void PlaySfx(SfxKind kind)
    {
        if (_settings.SfxMuted || _settings.SfxVolume <= 0.001f)
        {
            return;
        }

        if (!_sfxBank.TryGetValue(kind, out var stream))
        {
            return;
        }

        PlayStream(stream);
    }

    public void PlayCombo(int combo)
    {
        if (_settings.SfxMuted || _settings.SfxVolume <= 0.001f || combo < 1)
        {
            return;
        }

        var idx = Math.Clamp(combo, 0, _comboBank.Length - 1);
        PlayStream(_comboBank[idx]);
    }

    private void PlayStream(AudioStream stream)
    {
        var player = _sfxPool[_sfxCursor];
        _sfxCursor = (_sfxCursor + 1) % SfxPoolSize;
        player.Stream = stream;
        player.Play();
    }
}
