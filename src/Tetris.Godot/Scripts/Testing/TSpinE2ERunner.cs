using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;
using Tetris.Godot.Render;
using Tetris.Godot.UI;

namespace Tetris.Godot.Testing;

/// <summary>
/// Real-engine Godot E2E runner triggered by `--e2e-tspin`.
/// Instantiates SinglePlayer.tscn and drives all 10 Huiji Wiki T-Spin setups purely via
/// synthesized InputEventKey presses routed through Godot's full input pipeline.
/// Renders a visual keypress HUD and saves PNG frames per setup for GIF generation.
/// </summary>
public sealed partial class TSpinE2ERunner : Control
{
    private sealed class AlwaysTGenerator : IPieceGenerator
    {
        public PieceType Next() => PieceType.T;
    }

    private sealed record TestCase(
        string Id,
        string Title,
        string Subtitle,
        string[] BoardTopDown,
        Func<TSpinE2ERunner, CancellationToken, Task> Execute);

    private SinglePlayerController _sp = null!;
    private string _outDir = string.Empty;
    private readonly Dictionary<Key, PanelContainer> _keyCaps = new();
    private readonly List<string> _history = new();

    private Label _caseTitleLbl = null!;
    private Label _caseSubLbl = null!;
    private Label _stateLbl = null!;
    private Label _historyLbl = null!;
    private Label _activeKeyLbl = null!;
    private Label _resultLbl = null!;

    private int _frameIndex;
    private string _currentCaseId = string.Empty;
    private Key? _highlightedKey;
    private readonly CancellationTokenSource _cts = new();

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        Position = Vector2.Zero;
        Size = GetViewport().GetVisibleRect().Size;
        _outDir = ParseOutDir();
        Directory.CreateDirectory(_outDir);

        // Hide Startup scene underneath
        if (GetTree().CurrentScene is CanvasItem prevScene)
        {
            prevScene.Visible = false;
        }

        // Disable audio output during automated capture
        AudioServer.SetBusMute(0, true);

        var packed = ResourceLoader.Load<PackedScene>("res://Scenes/SinglePlayer.tscn");
        _sp = packed.Instantiate<SinglePlayerController>();
        _sp.Name = "SinglePlayer";
        _sp.SetAnchorsPreset(LayoutPreset.FullRect);
        _sp.Position = Vector2.Zero;
        _sp.Size = Size;
        AddChild(_sp);
        _sp.HideVirtualPadForE2E();

        BuildHudOverlay();

        // Start async E2E sequence after scene layout settles
        _ = RunAllCasesAsync(_cts.Token);
    }

    public override void _ExitTree()
    {
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task RunAllCasesAsync(CancellationToken ct)
    {
        try
        {
            await WaitFrames(6, ct);
            var cases = BuildCases();
            var passed = 0;

            for (var i = 0; i < cases.Count; i++)
            {
                var tc = cases[i];
                _currentCaseId = tc.Id;
                _frameIndex = 0;
                _history.Clear();
                SetKeyHighlight(null);

                _caseTitleLbl.Text = $"{i + 1}/{cases.Count} · {tc.Title}";
                _caseSubLbl.Text = tc.Subtitle;
                _resultLbl.Text = "执行中…";
                _resultLbl.AddThemeColorOverride("font_color", ThemePalette.WarnYellow);
                _historyLbl.Text = "(准备起手)";

                _sp.StartCustomTestGame(GameMode.Versus, new AlwaysTGenerator(), board => LoadAscii(board, tc.BoardTopDown));
                await WaitFrames(4, ct);
                UpdateStateLabel();
                await CaptureFrame("00_spawn", ct);

                await tc.Execute(this, ct);

                await WaitFrames(1, ct);
                await CaptureFrame("99_pass", ct);
                passed++;
                GD.Print($"E2E PASS [{tc.Id}] {tc.Title}");
                await WaitFrames(4, ct);
            }

            GD.Print($"E2E T-SPIN ALL {passed}/{cases.Count} PASSED out={_outDir}");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"E2E T-SPIN FAILED [{_currentCaseId}]: {ex.Message}");
            GD.PrintErr($"E2E T-SPIN FAILED [{_currentCaseId}]: {ex}");
            GetTree().Quit(1);
        }
    }

    private List<TestCase> BuildCases() =>
    [
        new(
            "01_tss",
            "TSS 经典 T 旋单消",
            "R -> 2 Test 0 · 双前角 · 消 1 行 · 攻击 +2",
            [
                "...#......",
                "###...####",
                "####.###..",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: true);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.X, "X(顺时针入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(1, TSpinKind.Full, 2, expectB2B: false, expectCombo: 0);
            }),

        new(
            "02_tsd_left",
            "TSD 左屋檐双消",
            "R -> 2 Test 0 · 左屋檐顺时针 · 消 2 行 · 攻击 +4",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: true);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.X, "X(顺时针入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);
            }),

        new(
            "03_tsd_right",
            "TSD 右屋檐双消",
            "L -> 2 Test 0 · 右屋檐逆时针 · 消 2 行 · 攻击 +4",
            [
                ".....#....",
                "###...####",
                "####.#####",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.Z, "Z(逆时针)", ct, capture: true);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.Z, "Z(逆时针入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);
            }),

        new(
            "04_mini_t1",
            "Mini T1 小 T 旋单消",
            "贴墙单前角且非第 5 踢 · 消 1 行 · Mini · 激活 B2B",
            [
                "#.........",
                "...#######",
                "#.######..",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: true);
                await r.TapKeyRepeat(Key.Left, 3, "←", ct, captureAfter: true);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.Z, "Z(逆时针入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(1, TSpinKind.Mini, 0, expectB2B: false, expectCombo: 0);
                if (!r._sp.CurrentGame.IsBackToBackActive) throw new Exception("Expected B2B active after Mini T-Spin Single");
            }),

        new(
            "05_tst",
            "TST 经典 T 旋三消",
            "0 -> R 第 5 踢 (-1, -2) · 消 3 行 · 攻击 +6",
            [
                "..#.......",
                "..........",
                "##.#######",
                "##..######",
                "##.#######",
            ],
            async (r, ct) =>
            {
                await r.SoftDropViaKeys(3, ct, captureAtEnd: true);
                await r.TapKey(Key.Left, "←(滑入屋檐下)", ct, capture: true);
                await r.TapKey(Key.X, "X(第5踢下钻)", ct, capture: true);
                r.AssertActive(2, 1, RotationState.Right);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(3, TSpinKind.Full, 6, expectB2B: false, expectCombo: 0);
            }),

        new(
            "06_iso",
            "ISO 新式 T2 (双前角)",
            "2 -> R Test 3 (0, -2) · 消 2 行 · Full · 攻击 +4",
            [
                "..##......",
                "..........",
                "....#.....",
                "###..#####",
                "###.######",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: false);
                await r.TapKeyRepeat(Key.Left, 4, "←", ct, captureAfter: false);
                await r.SoftDropViaKeys(3, ct, captureAtEnd: true);
                await r.TapKey(Key.Right, "→", ct, capture: false);
                await r.TapKey(Key.X, "X(转Reverse)", ct, capture: true);
                await r.TapKeyRepeat(Key.Right, 2, "→", ct, captureAfter: true);
                await r.TapKey(Key.Z, "Z(逆时针下踢2格)", ct, capture: true);
                r.AssertActive(3, 1, RotationState.Right);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);
            }),

        new(
            "07_neo",
            "NEO 新式 T2 (单前角 Mini)",
            "2 -> R Test 3 (0, -2) · 消 2 行 · Mini · 攻击 +1",
            [
                "..##......",
                "..........",
                "..#.......",
                "###..#####",
                "###.######",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.A, "A(180°)", ct, capture: false);
                await r.TapKey(Key.Right, "→", ct, capture: false);
                await r.SoftDropViaKeys(3, ct, captureAtEnd: true);
                await r.TapKeyRepeat(Key.Left, 2, "←", ct, captureAfter: true);
                await r.TapKey(Key.Z, "Z(逆时针下踢2格)", ct, capture: true);
                r.AssertActive(3, 1, RotationState.Right);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Mini, 1, expectB2B: false, expectCombo: 0);
            }),

        new(
            "08_fin",
            "FIN 新式 T2 (第 5 踢晋升)",
            "2 -> R Test 4 (-1, -2) · 单前角晋升 Full · 攻击 +4",
            [
                "..##......",
                "..........",
                ".#........",
                "##..######",
                "##.#######",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.A, "A(180°)", ct, capture: false);
                await r.TapKey(Key.Right, "→", ct, capture: false);
                await r.SoftDropViaKeys(3, ct, captureAtEnd: true);
                await r.TapKeyRepeat(Key.Left, 2, "←", ct, captureAfter: true);
                await r.TapKey(Key.Z, "Z(第5踢晋升TSD)", ct, capture: true);
                r.AssertActive(2, 1, RotationState.Right);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);
            }),

        new(
            "09_fractal_stsd",
            "双层连续 TSD (B2B + Combo)",
            "连发两发 TSD · 第 2 发 B2B+Combo=1 · 攻击 +5",
            [
                "...#......",
                "###...####",
                "####.#####",
                "###...####",
                "####.#####",
            ],
            async (r, ct) =>
            {
                // First TSD
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: false);
                await r.SoftDropViaKeys(3, ct, captureAtEnd: true);
                await r.TapKey(Key.X, "X(第1发入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(第1发硬降)", ct, capture: true, extraWaitFrames: 3);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);

                // Second TSD
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: false);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.X, "X(第2发入槽)", ct, capture: true);
                await r.TapKey(Key.Space, "Space(第2发硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 5, expectB2B: true, expectCombo: 1);
            }),

        new(
            "10_180_tsd",
            "180° 翻转 TSD (SRS+)",
            "竖直进槽 -> 转 Spawn -> A(180°) 翻转入槽 · 攻击 +4",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            async (r, ct) =>
            {
                await r.TapKey(Key.X, "X(顺时针)", ct, capture: true);
                await r.SoftDropViaKeys(1, ct, captureAtEnd: true);
                await r.TapKey(Key.Z, "Z(摆正Spawn)", ct, capture: true);
                await r.TapKey(Key.A, "A(180°翻转)", ct, capture: true);
                r.AssertActive(4, 1, RotationState.Reverse);
                await r.TapKey(Key.Space, "Space(硬降)", ct, capture: true, extraWaitFrames: 4);
                r.AssertClear(2, TSpinKind.Full, 4, expectB2B: false, expectCombo: 0);
            }),
    ];

    private async Task TapKey(
        Key key,
        string label,
        CancellationToken ct,
        bool capture,
        int extraWaitFrames = 1,
        bool recordHistory = true)
    {
        if (recordHistory)
        {
            _history.Add(label);
            RefreshHistoryLabel();
        }

        SetKeyHighlight(key);
        PushKey(key, pressed: true);
        await WaitFrames(1, ct);
        UpdateStateLabel();

        if (capture && key != Key.Space)
        {
            await WaitFrames(1, ct);
            await CaptureFrame(SanitizeStep(label), ct);
        }

        PushKey(key, pressed: false);
        await WaitFrames(Math.Max(1, extraWaitFrames), ct);
        UpdateStateLabel();

        if (capture && key == Key.Space)
        {
            await CaptureFrame(SanitizeStep(label), ct);
        }

        SetKeyHighlight(null);
    }

    private async Task TapKeyRepeat(Key key, int count, string symbol, CancellationToken ct, bool captureAfter)
    {
        for (var i = 0; i < count; i++)
        {
            SetKeyHighlight(key);
            PushKey(key, pressed: true);
            await WaitFrames(1, ct);
            PushKey(key, pressed: false);
            await WaitFrames(1, ct);
        }

        _history.Add(count > 1 ? $"{symbol}×{count}" : symbol);
        RefreshHistoryLabel();
        UpdateStateLabel();
        if (captureAfter)
        {
            SetKeyHighlight(key);
            await WaitFrames(1, ct);
            await CaptureFrame($"{SanitizeStep(symbol)}x{count}", ct);
            SetKeyHighlight(null);
        }
    }

    private async Task SoftDropViaKeys(int targetY, CancellationToken ct, bool captureAtEnd)
    {
        var steps = 0;
        var guard = 40;
        while (_sp.CurrentGame.Active.Y > targetY && guard-- > 0)
        {
            SetKeyHighlight(Key.Down);
            PushKey(Key.Down, pressed: true);
            await WaitFrames(1, ct);
            PushKey(Key.Down, pressed: false);
            await WaitFrames(1, ct);
            steps++;
        }

        SetKeyHighlight(null);
        if (_sp.CurrentGame.Active.Y != targetY)
        {
            throw new Exception($"SoftDropViaKeys stopped at y={_sp.CurrentGame.Active.Y}, expected y={targetY}");
        }

        _history.Add($"↓×{steps}");
        RefreshHistoryLabel();
        UpdateStateLabel();

        if (captureAtEnd)
        {
            SetKeyHighlight(Key.Down);
            await WaitFrames(1, ct);
            await CaptureFrame($"drop_y{targetY}", ct);
            SetKeyHighlight(null);
        }
    }

    private void AssertActive(int expectedX, int expectedY, RotationState expectedRot)
    {
        var a = _sp.CurrentGame.Active;
        if (a.X != expectedX || a.Y != expectedY || a.Rotation != expectedRot)
        {
            throw new Exception($"Active mismatch: got ({a.X},{a.Y},{a.Rotation}), expected ({expectedX},{expectedY},{expectedRot})");
        }
    }

    private void AssertClear(int lines, TSpinKind tSpin, int rawAttack, bool expectB2B, int expectCombo)
    {
        var c = _sp.CurrentGame.LastClear;
        if (c.LinesCleared != lines || c.TSpin != tSpin || c.RawAttack != rawAttack
            || c.IsBackToBack != expectB2B || c.Combo != expectCombo)
        {
            var msg = $"FAIL: Lines={c.LinesCleared}(exp {lines}), TSpin={c.TSpin}(exp {tSpin}), Atk={c.RawAttack}(exp {rawAttack}), B2B={c.IsBackToBack}(exp {expectB2B}), Combo={c.Combo}(exp {expectCombo})";
            _resultLbl.Text = msg;
            _resultLbl.AddThemeColorOverride("font_color", ThemePalette.DangerRed);
            throw new Exception(msg);
        }

        var b2bTag = c.IsBackToBack ? " · B2B" : "";
        var comboTag = c.Combo >= 1 ? $" · Combo×{c.Combo}" : "";
        _resultLbl.Text = $"✓ PASS\n{c.TSpin} · 消 {c.LinesCleared} 行\n攻击 +{c.RawAttack}{b2bTag}{comboTag}";
        _resultLbl.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
    }

    private void PushKey(Key key, bool pressed)
    {
        var ev = new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
            Pressed = pressed,
            Echo = false,
        };
        GetViewport().PushInput(ev);
    }

    private async Task CaptureFrame(string tag, CancellationToken ct)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        ct.ThrowIfCancellationRequested();

        using var img = GetViewport().GetTexture().GetImage();
        var fileName = $"{_currentCaseId}_{_frameIndex:D2}_{tag}.png";
        var fullPath = Path.Combine(_outDir, fileName);
        img.SavePng(fullPath);
        _frameIndex++;
    }

    private async Task WaitFrames(int count, CancellationToken ct)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            ct.ThrowIfCancellationRequested();
        }
    }

    private void UpdateStateLabel()
    {
        var g = _sp.CurrentGame;
        var a = g.Active;
        _stateLbl.Text = $"当前 T 块: ({a.X}, {a.Y})  朝向: {a.Rotation}\n已消行: {g.LinesCleared}  ·  得分: {g.Score:N0}";
    }

    private void RefreshHistoryLabel()
    {
        _historyLbl.Text = string.Join(" → ", _history);
    }

    private void SetKeyHighlight(Key? key)
    {
        _highlightedKey = key;
        foreach (var kv in _keyCaps)
        {
            var active = key.HasValue && kv.Key == key.Value;
            kv.Value.AddThemeStyleboxOverride(
                "panel",
                ThemePalette.MakePanelStyle(
                    active ? ThemePalette.AccentGold with { A = 0.85f } : ThemePalette.PanelBgDark,
                    active ? Colors.White : ThemePalette.Border,
                    active ? 2 : 1,
                    8));
            if (kv.Value.GetChildOrNull<Label>(0) is Label lbl)
            {
                lbl.AddThemeColorOverride("font_color", active ? Colors.Black : ThemePalette.TextPrimary);
            }
        }

        _activeKeyLbl.Text = key switch
        {
            Key.Left => "当前按键: ← 左移",
            Key.Right => "当前按键: → 右移",
            Key.Down => "当前按键: ↓ 软降",
            Key.Space => "当前按键: Space 硬降",
            Key.Z => "当前按键: Z 逆时针",
            Key.X => "当前按键: X 顺时针",
            Key.A => "当前按键: A 180°",
            _ => "当前按键: (待机)",
        };
    }

    private void BuildHudOverlay()
    {
        var vpSize = GetViewport().GetVisibleRect().Size;
        var panelW = 344f;
        var panel = new PanelContainer
        {
            Position = new Vector2(vpSize.X - panelW - 18f, 70f),
            Size = new Vector2(panelW, vpSize.Y - 92f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        panel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg with { A = 0.96f }, ThemePalette.BorderAccent, 2, 12));
        AddChild(panel);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 14);
        panel.AddChild(margin);

        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 12);
        margin.AddChild(vb);

        var badge = new Label { Text = "REAL INPUT E2E · KEYBOARD" };
        badge.AddThemeFontSizeOverride("font_size", 12);
        badge.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        vb.AddChild(badge);

        _caseTitleLbl = new Label { Text = "初始化…", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _caseTitleLbl.AddThemeFontSizeOverride("font_size", 21);
        _caseTitleLbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        vb.AddChild(_caseTitleLbl);

        _caseSubLbl = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _caseSubLbl.AddThemeFontSizeOverride("font_size", 14);
        _caseSubLbl.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        vb.AddChild(_caseSubLbl);

        vb.AddChild(new HSeparator());

        _activeKeyLbl = new Label { Text = "当前按键: (待机)" };
        _activeKeyLbl.AddThemeFontSizeOverride("font_size", 16);
        _activeKeyLbl.AddThemeColorOverride("font_color", ThemePalette.AccentGold);
        vb.AddChild(_activeKeyLbl);

        // Visual keycap pad
        var keyRow1 = new HBoxContainer();
        keyRow1.AddThemeConstantOverride("separation", 8);
        keyRow1.AddChild(MakeKeyCap(Key.Z, "Z\n逆时针"));
        keyRow1.AddChild(MakeKeyCap(Key.X, "X\n顺时针"));
        keyRow1.AddChild(MakeKeyCap(Key.A, "A\n180°"));
        vb.AddChild(keyRow1);

        var keyRow2 = new HBoxContainer();
        keyRow2.AddThemeConstantOverride("separation", 8);
        keyRow2.AddChild(MakeKeyCap(Key.Left, "←\n左"));
        keyRow2.AddChild(MakeKeyCap(Key.Down, "↓\n软降"));
        keyRow2.AddChild(MakeKeyCap(Key.Right, "→\n右"));
        keyRow2.AddChild(MakeKeyCap(Key.Space, "Space\n硬降"));
        vb.AddChild(keyRow2);

        vb.AddChild(new HSeparator());

        var seqHeader = new Label { Text = "按键轨迹" };
        seqHeader.AddThemeFontSizeOverride("font_size", 13);
        seqHeader.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        vb.AddChild(seqHeader);

        _historyLbl = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _historyLbl.AddThemeFontSizeOverride("font_size", 15);
        _historyLbl.AddThemeColorOverride("font_color", ThemePalette.CounterCyan);
        vb.AddChild(_historyLbl);

        _stateLbl = new Label { Text = "" };
        _stateLbl.AddThemeFontSizeOverride("font_size", 14);
        _stateLbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        vb.AddChild(_stateLbl);

        vb.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });

        var resPanel = new PanelContainer();
        resPanel.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBgDark, ThemePalette.CounterCyan, 1, 10));
        var rm = new MarginContainer();
        rm.AddThemeConstantOverride("margin_left", 12);
        rm.AddThemeConstantOverride("margin_right", 12);
        rm.AddThemeConstantOverride("margin_top", 10);
        rm.AddThemeConstantOverride("margin_bottom", 10);
        resPanel.AddChild(rm);

        _resultLbl = new Label
        {
            Text = "准备中…",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _resultLbl.AddThemeFontSizeOverride("font_size", 19);
        _resultLbl.AddThemeColorOverride("font_color", ThemePalette.WarnYellow);
        rm.AddChild(_resultLbl);
        vb.AddChild(resPanel);
    }

    private PanelContainer MakeKeyCap(Key key, string text)
    {
        var cap = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 52f),
        };
        cap.AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBgDark, ThemePalette.Border, 1, 8));
        var lbl = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        lbl.AddThemeFontSizeOverride("font_size", 14);
        lbl.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        cap.AddChild(lbl);
        _keyCaps[key] = cap;
        return cap;
    }

    private static void LoadAscii(Board board, string[] rowsTopDown)
    {
        board.Clear();
        for (var i = 0; i < rowsTopDown.Length; i++)
        {
            var y = rowsTopDown.Length - 1 - i;
            var row = rowsTopDown[i];
            for (var x = 0; x < Board.Width && x < row.Length; x++)
            {
                if (row[x] == '#')
                {
                    board.SetCell(x, y, CellKind.Garbage);
                }
            }
        }
    }

    private static string SanitizeStep(string raw)
    {
        var chars = new List<char>(raw.Length);
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                chars.Add(ch);
            }
        }

        return chars.Count == 0 ? "step" : new string(chars.ToArray());
    }

    private static string ParseOutDir()
    {
        foreach (var arg in OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()))
        {
            if (arg.StartsWith("--e2e-out=", StringComparison.Ordinal))
            {
                return arg["--e2e-out=".Length..].Trim('"');
            }
        }

        return Path.Combine(ProjectSettings.GlobalizePath("res://../../build"), "e2e-tspin");
    }
}
