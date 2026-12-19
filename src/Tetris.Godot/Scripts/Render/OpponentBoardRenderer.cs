using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Protocol;
using Tetris.Core.Rules;

namespace Tetris.Godot.Render;

/// <summary>
/// Compact opponent board renderer for 1v1 versus mode.
/// Unpacks 110-byte GridNibbles snapshots, displays opponent active piece, Hold indicator,
/// vertical garbage gauge, score/lines/combo header, hit flash, and R15 danger red outer glow.
/// </summary>
public sealed partial class OpponentBoardRenderer : PanelContainer
{
    private readonly Board _board = new();
    private readonly Label _nameLabel;
    private readonly Label _scoreLabel;
    private readonly Label _metaLabel;
    private readonly OpponentCanvas _canvas;

    private BoardSnapshotMessage _snapshot;
    private bool _hasSnapshot;
    private float _hitFlashTimer;
    private float _animTime;

    public OpponentBoardRenderer()
    {
        ClipContents = false;
        AddThemeStyleboxOverride("panel", ThemePalette.MakePanelStyle(ThemePalette.PanelBg, ThemePalette.Border, 1, 10));

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        AddChild(margin);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 4);
        margin.AddChild(root);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 6);
        _nameLabel = new Label
        {
            Text = "对手",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
        };
        _nameLabel.AddThemeFontSizeOverride("font_size", 17);
        _nameLabel.AddThemeColorOverride("font_color", ThemePalette.WarnOrange);
        header.AddChild(_nameLabel);

        _scoreLabel = new Label
        {
            Text = "0",
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        _scoreLabel.AddThemeFontSizeOverride("font_size", 18);
        _scoreLabel.AddThemeColorOverride("font_color", ThemePalette.TextPrimary);
        header.AddChild(_scoreLabel);
        root.AddChild(header);

        _metaLabel = new Label
        {
            Text = "LINES 0",
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        _metaLabel.AddThemeFontSizeOverride("font_size", 14);
        _metaLabel.AddThemeColorOverride("font_color", ThemePalette.TextMuted);
        root.AddChild(_metaLabel);

        _canvas = new OpponentCanvas(this)
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipContents = false,
        };
        root.AddChild(_canvas);
    }

    public void SetOpponentName(string name)
    {
        _nameLabel.Text = string.IsNullOrWhiteSpace(name) ? "对手" : name;
    }

    public void ApplySnapshot(in BoardSnapshotMessage snapshot)
    {
        _snapshot = snapshot;
        _hasSnapshot = true;
        if (snapshot.GridNibbles is not null && snapshot.GridNibbles.Length == Board.GridNibblesLength)
        {
            _board.UnpackNibbles(snapshot.GridNibbles);
        }

        _scoreLabel.Text = snapshot.Score.ToString("N0");
        var b2b = (snapshot.Flags & BoardSnapshotMessage.FlagBackToBack) != 0;
        var comboText = snapshot.Combo >= 1 ? $" · ×{snapshot.Combo}" : "";
        var b2bText = b2b ? " · B2B" : "";
        _metaLabel.Text = $"LINES {snapshot.Lines}{comboText}{b2bText}";
        _canvas.QueueRedraw();
    }

    public void ResetBoard()
    {
        _board.Clear();
        _hasSnapshot = false;
        _snapshot = default;
        _hitFlashTimer = 0f;
        _scoreLabel.Text = "0";
        _metaLabel.Text = "LINES 0";
        _canvas.QueueRedraw();
    }

    public void TriggerHitFlash()
    {
        _hitFlashTimer = 0.22f;
        _canvas.QueueRedraw();
    }

    public Vector2 GetBoardCenterGlobal()
    {
        return _canvas.GlobalPosition + _canvas.Size * 0.5f;
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animTime += dt;
        if (_hitFlashTimer > 0f)
        {
            _hitFlashTimer = Math.Max(0f, _hitFlashTimer - dt);
        }

        _canvas.QueueRedraw();
    }

    private void DrawCanvas(Control canvas)
    {
        var size = canvas.Size;
        if (size.X < 40f || size.Y < 80f)
        {
            return;
        }

        const float gaugeW = 10f;
        const float gaugeGap = 7f;
        const float framePad = 3.5f;
        const float holdGap = 7f;
        const float holdAreaW = 28f;
        var availW = Math.Max(40f, size.X - gaugeW - gaugeGap - holdGap - holdAreaW - framePad * 2f - 10f);
        var availH = Math.Max(80f, size.Y - framePad * 2f - 10f);
        var cellSize = MathF.Floor(Math.Min(availW / Board.Width, availH / Board.VisibleHeight));
        if (cellSize < 6f)
        {
            cellSize = 6f;
        }

        var boardW = cellSize * Board.Width;
        var boardH = cellSize * Board.VisibleHeight;
        var frameW = boardW + framePad * 2f;
        var frameH = boardH + framePad * 2f;
        var totalContentW = gaugeW + gaugeGap + frameW + holdGap + holdAreaW;
        var startX = MathF.Floor((size.X - totalContentW) * 0.5f);
        var frameX = startX + gaugeW + gaugeGap;
        var frameY = MathF.Floor((size.Y - frameH) * 0.5f);
        var frameRect = new Rect2(frameX, frameY, frameW, frameH);
        var boardX = frameX + framePad;
        var boardY = frameY + framePad;
        var boardRect = new Rect2(boardX, boardY, boardW, boardH);

        // R15: Opponent danger outer glow border based on maxOccupiedRow + min(pendingGarbage, 8)
        var maxRow = _hasSnapshot ? _board.GetMaxOccupiedRow() : -1;
        var pending = _hasSnapshot ? (int)_snapshot.PendingGarbage : 0;
        var dangerRow = maxRow >= 0 ? maxRow + Math.Min(pending, GarbageQueue.MaxRisePerLock) : -1;
        if (dangerRow >= TetrisGame.DangerLevel1Row)
        {
            var level2 = dangerRow >= TetrisGame.DangerLevel2Row;
            var freq = level2 ? 12f : 5.5f;
            var pulse = 0.5f + 0.5f * MathF.Sin(_animTime * freq);
            var alpha = (level2 ? 0.45f : 0.28f) + pulse * (level2 ? 0.45f : 0.35f);
            for (var layer = 1; layer <= 4; layer++)
            {
                var g = frameRect.Grow(layer * (level2 ? 3.2f : 2.5f));
                canvas.DrawRect(g, ThemePalette.DangerRed with { A = Math.Clamp(alpha / MathF.Sqrt(layer), 0f, 0.9f) }, filled: false, width: 3.5f);
            }
        }

        // Garbage gauge strip
        var gaugeRect = new Rect2(startX, frameY, gaugeW, frameH);
        canvas.DrawRect(gaugeRect, ThemePalette.PanelBgDark, filled: true);
        canvas.DrawRect(gaugeRect, ThemePalette.Border, filled: false, width: 1f);
        if (pending > 0)
        {
            var shown = Math.Min(pending, Board.VisibleHeight);
            var h = shown * cellSize;
            var color = pending >= 8 ? ThemePalette.DangerRed : pending >= 4 ? ThemePalette.WarnOrange : ThemePalette.WarnYellow;
            canvas.DrawRect(new Rect2(startX + 1.5f, frameY + frameH - 1.5f - h, gaugeW - 3f, h), color, filled: true);
        }

        // Mini board padded background frame
        canvas.DrawRect(frameRect, ThemePalette.PanelBgDark, filled: true);

        // Subtle inner grid lines
        var gridColor = ThemePalette.GridLine with { A = 0.45f };
        for (var x = 1; x < Board.Width; x++)
        {
            var lx = boardX + x * cellSize;
            canvas.DrawLine(new Vector2(lx, boardY), new Vector2(lx, boardY + boardH), gridColor, 1f);
        }

        for (var y = 1; y < Board.VisibleHeight; y++)
        {
            var ly = boardY + y * cellSize;
            canvas.DrawLine(new Vector2(boardX, ly), new Vector2(boardX + boardW, ly), gridColor, 1f);
        }

        // Locked cells
        for (var y = 0; y < Board.VisibleHeight; y++)
        {
            for (var x = 0; x < Board.Width; x++)
            {
                var kind = _board.GetCell(x, y);
                if (kind == CellKind.Empty)
                {
                    continue;
                }

                var rect = new Rect2(boardX + x * cellSize, boardY + (Board.VisibleHeight - 1 - y) * cellSize, cellSize, cellSize).Grow(-1.0f);
                var color = ThemePalette.GetCellColor(kind);
                canvas.DrawRect(rect, color, filled: true);
                canvas.DrawRect(rect, color.Lightened(0.28f) with { A = 0.55f }, filled: false, width: 1f);
            }
        }

        // Opponent active piece
        if (_hasSnapshot && _snapshot.ActivePiece >= 1 && _snapshot.ActivePiece <= 7)
        {
            var pieceType = (PieceType)_snapshot.ActivePiece;
            var rot = (RotationState)(_snapshot.ActiveRot & 3);
            var offsets = TetrominoData.GetCells(pieceType, rot);
            var color = ThemePalette.GetPieceColor(pieceType);
            for (var i = 0; i < offsets.Length; i++)
            {
                var cx = _snapshot.ActiveX + offsets[i].X;
                var cy = _snapshot.ActiveY + offsets[i].Y;
                if (cx < 0 || cx >= Board.Width || cy < 0 || cy >= Board.VisibleHeight)
                {
                    continue;
                }

                var rect = new Rect2(boardX + cx * cellSize, boardY + (Board.VisibleHeight - 1 - cy) * cellSize, cellSize, cellSize).Grow(-1.0f);
                var fill = color.Lightened(0.12f);
                canvas.DrawRect(rect, fill, filled: true);
                canvas.DrawRect(rect, fill.Lightened(0.30f) with { A = 0.65f }, filled: false, width: 1f);
            }
        }

        // Mini Hold indicator badge aligned to outer frame
        var holdX = frameRect.End.X + holdGap;
        var holdRect = new Rect2(holdX, frameY, holdAreaW, holdAreaW);
        canvas.DrawRect(holdRect, ThemePalette.PanelBgDark, filled: true);
        canvas.DrawRect(holdRect, ThemePalette.Border, filled: false, width: 1f);
        if (_hasSnapshot && (_snapshot.Flags & BoardSnapshotMessage.FlagHasHold) != 0 && _snapshot.HoldPiece >= 1 && _snapshot.HoldPiece <= 7)
        {
            var holdType = (PieceType)_snapshot.HoldPiece;
            var hColor = ThemePalette.GetPieceColor(holdType);
            var miniCell = holdAreaW * 0.19f;
            var offsets = TetrominoData.GetCells(holdType, RotationState.Spawn);
            var hc = holdRect.GetCenter();
            for (var i = 0; i < offsets.Length; i++)
            {
                var p = new Vector2(hc.X + offsets[i].X * miniCell - miniCell * 0.5f, hc.Y - offsets[i].Y * miniCell - miniCell * 0.5f);
                canvas.DrawRect(new Rect2(p, new Vector2(miniCell - 0.8f, miniCell - 0.8f)), hColor, filled: true);
            }
        }

        // Main outer frame border (danger tinted when near top-out)
        var borderColor = dangerRow >= TetrisGame.DangerLevel1Row ? ThemePalette.DangerRed : ThemePalette.BorderAccent;
        canvas.DrawRect(frameRect, borderColor, filled: false, width: dangerRow >= TetrisGame.DangerLevel1Row ? 2.2f : 1.4f);

        // Hit flash overlay when outgoing projectile lands
        if (_hitFlashTimer > 0f)
        {
            var a = (_hitFlashTimer / 0.22f) * 0.45f;
            canvas.DrawRect(frameRect, new Color(1f, 0.92f, 0.72f, a), filled: true);
            canvas.DrawRect(frameRect.Grow(2f), ThemePalette.AccentGold with { A = a * 1.8f }, filled: false, width: 3f);
        }
    }

    private sealed partial class OpponentCanvas : Control
    {
        private readonly OpponentBoardRenderer _owner;

        public OpponentCanvas(OpponentBoardRenderer owner)
        {
            _owner = owner;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            _owner.DrawCanvas(this);
        }
    }
}
