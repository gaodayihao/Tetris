using Godot;
using Tetris.Core.Model;
using Tetris.Core.Rules;

namespace Tetris.Godot.Render;

/// <summary>
/// Reusable procedural preview control for Hold (R7) and Next 1..4 queue (R8).
/// </summary>
public sealed partial class PiecePreviewControl : Control
{
    private readonly List<PieceType?> _pieces = new();
    private string _title = "NEXT";
    private bool _dimmed;
    private float _cellSize = 20f;

    public void Configure(string title, float cellSize = 20f)
    {
        _title = title;
        _cellSize = cellSize;
        QueueRedraw();
    }

    public void SetSinglePiece(PieceType? piece, bool dimmed = false)
    {
        _pieces.Clear();
        _pieces.Add(piece);
        _dimmed = dimmed;
        QueueRedraw();
    }

    public void SetPieces(ReadOnlySpan<PieceType> pieces)
    {
        _pieces.Clear();
        for (var i = 0; i < pieces.Length; i++)
        {
            _pieces.Add(pieces[i]);
        }

        _dimmed = false;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var panelStyle = ArcadeTheme.MakeGlassPanelStyle(square: _pieces.Count <= 1, contentPadX: 0, contentPadY: 0, modulate: _dimmed ? new Color(0.7f, 0.74f, 0.86f, 0.86f) : Colors.White);
        panelStyle.Draw(GetCanvasItem(), new Rect2(Vector2.Zero, Size));

        var font = ArcadeTheme.GetUiFont();
        const int fontSize = 15;
        var titleSize = font.GetStringSize(_title, HorizontalAlignment.Center, -1, fontSize);
        var titlePos = new Vector2((Size.X - titleSize.X) * 0.5f, 30f);
        DrawStringOutline(font, titlePos, _title, HorizontalAlignment.Left, -1, fontSize, 4, Color.Color8(14, 18, 48, 235));
        DrawString(font, titlePos, _title, HorizontalAlignment.Left, -1, fontSize, _dimmed ? ThemePalette.TextMuted : ThemePalette.CounterCyan);

        if (_pieces.Count == 0)
        {
            return;
        }

        var contentTop = 36f;
        var slotHeight = Math.Max(42f, (Size.Y - contentTop - 10f) / _pieces.Count);
        var cell = Math.Min(_cellSize, Math.Min((Size.X - 28f) / 4f, (slotHeight - 10f) / 2.2f));
        if (cell < 8f)
        {
            cell = 8f;
        }

        for (var idx = 0; idx < _pieces.Count; idx++)
        {
            var maybePiece = _pieces[idx];
            if (maybePiece is null)
            {
                continue;
            }

            var pieceType = maybePiece.Value;
            var offsets = TetrominoData.GetCells(pieceType, RotationState.Spawn);
            var minX = int.MaxValue;
            var maxX = int.MinValue;
            var minY = int.MaxValue;
            var maxY = int.MinValue;

            for (var i = 0; i < offsets.Length; i++)
            {
                minX = Math.Min(minX, offsets[i].X);
                maxX = Math.Max(maxX, offsets[i].X);
                minY = Math.Min(minY, offsets[i].Y);
                maxY = Math.Max(maxY, offsets[i].Y);
            }

            var w = (maxX - minX + 1) * cell;
            var h = (maxY - minY + 1) * cell;
            var slotCenterY = contentTop + idx * slotHeight + slotHeight * 0.5f;
            var startX = (Size.X - w) * 0.5f;
            var startY = slotCenterY - h * 0.5f;

            var kind = (CellKind)pieceType;
            var alpha = _dimmed ? 0.35f : 1f;

            for (var i = 0; i < offsets.Length; i++)
            {
                var px = startX + (offsets[i].X - minX) * cell;
                var py = startY + (maxY - offsets[i].Y) * cell;
                ThemePalette.DrawStyledCell(this, new Rect2(px, py, cell, cell), kind, alpha: alpha);
            }
        }
    }
}
