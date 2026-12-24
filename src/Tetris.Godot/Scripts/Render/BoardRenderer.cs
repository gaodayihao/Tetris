using Godot;
using Tetris.Core.Engine;
using Tetris.Core.Model;
using Tetris.Core.Rules;

namespace Tetris.Godot.Render;

/// <summary>
/// Procedural renderer for the 10x20 visible board, 2-row dashed Next[0] spawn preview (R9),
/// hollow Ghost piece (R10), R15 danger red outer glow pulsing, drop trail, flashes, shake, and callouts.
/// </summary>
public sealed partial class BoardRenderer : Control
{
    private const int SpawnHeaderRows = 2;

    private readonly List<FloatingCallout> _callouts = new();
    private readonly List<DropTrail> _trails = new();
    private readonly List<RowClearEffect> _rowClears = new();
    private readonly List<ClearParticle> _particles = new();
    private uint _vfxRng = 0x9E3779B9u;

    private TetrisGame? _game;
    private float _cellSize = 26f;
    private float _clearFlashTimer;
    private float _hitFlashTimer;
    private float _shakeTimer;
    private float _shakeIntensity;
    private float _animTime;
    private Vector2 _shakeOffset;

    public int CurrentDangerLevel { get; private set; }

    private sealed class FloatingCallout
    {
        public string Text = string.Empty;
        public Color Color;
        public float Elapsed;
        public float Duration = 1.15f;
        public float OffsetY;
    }

    private sealed class ClearParticle
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public Color Color;
        public float Size;
        public float Elapsed;
        public float Duration;
        public bool IsStar;
    }

    private sealed class DropTrail
    {
        public Rect2[] Rects = [];
        public Color Color;
        public float Elapsed;
        public float Duration = 0.22f;
    }

    private sealed class RowClearEffect
    {
        public int RowY;
        public Color Accent;
        public float Elapsed;
        public float Duration = 0.28f;
    }

    public override void _Ready()
    {
        ClipContents = false;
    }

    public void BindGame(TetrisGame game)
    {
        _game = game;
        _callouts.Clear();
        _trails.Clear();
        _rowClears.Clear();
        _particles.Clear();
        _clearFlashTimer = 0f;
        _hitFlashTimer = 0f;
        _shakeTimer = 0f;
        CurrentDangerLevel = 0;
        QueueRedraw();
    }

    public void NotifyHardDrop(ActivePiece pieceBeforeDrop, int ghostY)
    {
        if (pieceBeforeDrop.Y <= ghostY)
        {
            return;
        }

        var origin = GetBoardOrigin();
        var offsets = TetrominoData.GetCells(pieceBeforeDrop.Type, pieceBeforeDrop.Rotation);
        var rects = new Rect2[offsets.Length];
        for (var i = 0; i < offsets.Length; i++)
        {
            var x = pieceBeforeDrop.X + offsets[i].X;
            var startY = pieceBeforeDrop.Y + offsets[i].Y;
            var endY = ghostY + offsets[i].Y;
            var topRowScreen = Math.Min(Board.VisibleHeight - 1 - startY, Board.VisibleHeight - 1 - endY);
            var botRowScreen = Math.Max(Board.VisibleHeight - 1 - startY, Board.VisibleHeight - 1 - endY);
            var top = origin.Y + Math.Max(0, topRowScreen) * _cellSize;
            var bottom = origin.Y + (Math.Min(Board.VisibleHeight - 1, botRowScreen) + 1) * _cellSize;
            if (bottom > top)
            {
                rects[i] = new Rect2(origin.X + x * _cellSize, top, _cellSize, bottom - top);
            }
        }

        _trails.Add(new DropTrail
        {
            Rects = rects,
            Color = ThemePalette.GetPieceColor(pieceBeforeDrop.Type),
        });
        TriggerShake(3.2f, 0.08f);
    }

    public void NotifyClear(ClearResult result)
    {
        if (result.LinesCleared > 0)
        {
            _clearFlashTimer = 0.14f;
            if (result.ClearedRowMask != 0u)
            {
                var accent = result.IsPerfectClear
                    ? ThemePalette.AccentGold
                    : result.TSpin != TSpinKind.None
                        ? ThemePalette.GetPieceColor(PieceType.T).Lightened(0.3f)
                        : result.LinesCleared >= 4
                            ? ThemePalette.GetPieceColor(PieceType.I).Lightened(0.25f)
                            : ThemePalette.CounterCyan.Lightened(0.2f);

                for (var y = 0; y < Board.VisibleHeight; y++)
                {
                    if ((result.ClearedRowMask & (1u << y)) != 0u)
                    {
                        _rowClears.Add(new RowClearEffect
                        {
                            RowY = y,
                            Accent = accent,
                        });

                        if (!ArcadeTheme.SimpleEffectsMode)
                        {
                            var count = result.IsPerfectClear ? 22 : result.TSpin != TSpinKind.None ? 16 : result.LinesCleared >= 4 ? 14 : 9;
                            SpawnRowParticles(y, accent, count, result.IsPerfectClear || result.TSpin != TSpinKind.None || result.LinesCleared >= 4);
                        }
                    }
                }
            }
        }

        if (result.RisenGarbage > 0)
        {
            _hitFlashTimer = 0.28f;
            TriggerShake(5.5f, 0.14f);
        }

        if (result.IsPerfectClear)
        {
            AddCallout("PERFECT CLEAR!", ThemePalette.AccentGold, -48f);
        }

        if (result.TSpin == TSpinKind.Full)
        {
            var suffix = result.LinesCleared switch
            {
                1 => " SINGLE",
                2 => " DOUBLE",
                3 => " TRIPLE",
                _ => "",
            };
            AddCallout($"T-SPIN{suffix}!", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.25f), -16f);
        }
        else if (result.TSpin == TSpinKind.Mini)
        {
            AddCallout("T-SPIN MINI", ThemePalette.GetPieceColor(PieceType.T).Lightened(0.15f), -16f);
        }
        else if (result.LinesCleared == 4)
        {
            AddCallout("TETRIS!", ThemePalette.GetPieceColor(PieceType.I).Lightened(0.25f), -16f);
        }

        if (result.IsBackToBack)
        {
            AddCallout("BACK-TO-BACK", ThemePalette.WarnOrange, 16f);
        }

        if (result.Combo >= 1)
        {
            AddCallout($"COMBO ×{result.Combo}", ThemePalette.CounterCyan, 44f);
        }
    }

    public void TriggerShake(float intensity, float duration)
    {
        _shakeIntensity = Math.Max(_shakeIntensity, intensity);
        _shakeTimer = Math.Max(_shakeTimer, duration);
    }

    public void TriggerHitFlash(float duration = 0.28f)
    {
        _hitFlashTimer = Math.Max(_hitFlashTimer, duration);
    }

    public void AddCallout(string text, Color color, float offsetY = 0f)
    {
        _callouts.Add(new FloatingCallout
        {
            Text = text,
            Color = color,
            OffsetY = offsetY,
        });
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animTime += dt;

        if (_clearFlashTimer > 0f)
        {
            _clearFlashTimer = Math.Max(0f, _clearFlashTimer - dt);
        }

        if (_hitFlashTimer > 0f)
        {
            _hitFlashTimer = Math.Max(0f, _hitFlashTimer - dt);
        }

        if (_shakeTimer > 0f)
        {
            _shakeTimer = Math.Max(0f, _shakeTimer - dt);
            var amp = _shakeIntensity * (_shakeTimer > 0f ? 1f : 0f);
            _shakeOffset = new Vector2(
                MathF.Sin(_animTime * 95f) * amp,
                MathF.Cos(_animTime * 117f) * amp);
        }
        else
        {
            _shakeIntensity = 0f;
            _shakeOffset = Vector2.Zero;
        }

        for (var i = _trails.Count - 1; i >= 0; i--)
        {
            _trails[i].Elapsed += dt;
            if (_trails[i].Elapsed >= _trails[i].Duration)
            {
                _trails.RemoveAt(i);
            }
        }

        for (var i = _callouts.Count - 1; i >= 0; i--)
        {
            _callouts[i].Elapsed += dt;
            if (_callouts[i].Elapsed >= _callouts[i].Duration)
            {
                _callouts.RemoveAt(i);
            }
        }

        for (var i = _rowClears.Count - 1; i >= 0; i--)
        {
            _rowClears[i].Elapsed += dt;
            if (_rowClears[i].Elapsed >= _rowClears[i].Duration)
            {
                _rowClears.RemoveAt(i);
            }
        }

        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Elapsed += dt;
            if (p.Elapsed >= p.Duration)
            {
                _particles.RemoveAt(i);
                continue;
            }

            p.Vel.Y += 460f * dt;
            p.Vel.X *= MathF.Max(0f, 1f - 1.4f * dt);
            p.Pos += p.Vel * dt;
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        var origin = GetBoardOrigin() + _shakeOffset;
        var boardW = Board.Width * _cellSize;
        var boardH = Board.VisibleHeight * _cellSize;
        var spawnH = SpawnHeaderRows * _cellSize;
        var boardRect = new Rect2(origin, new Vector2(boardW, boardH));
        var spawnRect = new Rect2(new Vector2(origin.X, origin.Y - spawnH), new Vector2(boardW, spawnH));

        // R15: Red outer glow pulsing around the 10x20 visible playfield only (excludes top 2-row spawn preview)
        var dangerLevel = DrawDangerGlow(boardRect);
        CurrentDangerLevel = dangerLevel;

        // Spawn zone strip (y = 20..21)
        DrawRect(spawnRect, ThemePalette.SpawnZoneBg, filled: true);
        DrawRect(spawnRect, ThemePalette.BorderAccent with { A = 0.35f }, filled: false, width: 1.5f);

        // Visible board background (deep translucent midnight glass for high block contrast)
        DrawRect(boardRect, Color.Color8(10, 14, 30, 228), filled: true);

        // Subtle grid lines
        for (var x = 1; x < Board.Width; x++)
        {
            var lx = origin.X + x * _cellSize;
            DrawLine(new Vector2(lx, origin.Y), new Vector2(lx, origin.Y + boardH), ThemePalette.GridLine, 1f);
        }

        for (var y = 1; y < Board.VisibleHeight; y++)
        {
            var ly = origin.Y + y * _cellSize;
            DrawLine(new Vector2(origin.X, ly), new Vector2(origin.X + boardW, ly), ThemePalette.GridLine, 1f);
        }

        if (_game is not null)
        {
            // Draw any solid cells occupying buffer rows 20..21 (faded)
            for (var y = Board.VisibleHeight; y < Board.VisibleHeight + SpawnHeaderRows; y++)
            {
                for (var x = 0; x < Board.Width; x++)
                {
                    var cell = _game.Board.GetCell(x, y);
                    if (cell == CellKind.Empty)
                    {
                        continue;
                    }

                    var rect = CellToRect(origin, x, y);
                    ThemePalette.DrawStyledCell(this, rect, cell, alpha: 0.55f);
                }
            }

            // R9: Dashed outline preview of Next[0] in the top spawn zone
            DrawNextSpawnDashedPreview(origin);

            // Hard drop light trails
            foreach (var trail in _trails)
            {
                var alpha = (1f - trail.Elapsed / trail.Duration) * 0.28f;
                foreach (var r in trail.Rects)
                {
                    if (r.Size.Y > 0f)
                    {
                        DrawRect(r, trail.Color with { A = alpha }, filled: true);
                    }
                }
            }

            // Locked cells (visible rows 0..19)
            for (var y = 0; y < Board.VisibleHeight; y++)
            {
                for (var x = 0; x < Board.Width; x++)
                {
                    var cell = _game.Board.GetCell(x, y);
                    if (cell == CellKind.Empty)
                    {
                        continue;
                    }

                    ThemePalette.DrawStyledCell(this, CellToRect(origin, x, y), cell);
                }
            }

            // Active piece & R10 hollow Ghost piece
            if (!_game.IsGameOver)
            {
                var ghostY = _game.GetGhostY();
                var ghostPiece = _game.Active with { Y = ghostY };
                var activeKind = (CellKind)_game.Active.Type;
                var activeColor = ThemePalette.GetPieceColor(_game.Active.Type);

                var offsets = TetrominoData.GetCells(_game.Active.Type, _game.Active.Rotation);
                for (var i = 0; i < offsets.Length; i++)
                {
                    var gx = ghostPiece.X + offsets[i].X;
                    var gy = ghostPiece.Y + offsets[i].Y;
                    if (gy >= 0 && gy < Board.VisibleHeight + SpawnHeaderRows)
                    {
                        ThemePalette.DrawStyledCell(this, CellToRect(origin, gx, gy), activeColor, hollow: true);
                    }
                }

                for (var i = 0; i < offsets.Length; i++)
                {
                    var ax = _game.Active.X + offsets[i].X;
                    var ay = _game.Active.Y + offsets[i].Y;
                    if (ay >= 0 && ay < Board.VisibleHeight + SpawnHeaderRows)
                    {
                        ThemePalette.DrawStyledCell(this, CellToRect(origin, ax, ay), activeKind);
                    }
                }
            }
        }

        // Horizontal row line-clear sweep & center-outward cell dissolve VFX
        DrawRowClearEffects(origin, boardW);

        // Juicy colorful line-clear confetti/star burst particles
        DrawClearParticles();

        // Line clear flash overlay
        if (_clearFlashTimer > 0f)
        {
            var a = (_clearFlashTimer / 0.14f) * 0.28f;
            DrawRect(boardRect, Colors.White with { A = a }, filled: true);
        }

        // Hit / garbage rise red tint flash
        if (_hitFlashTimer > 0f)
        {
            var a = (_hitFlashTimer / 0.28f) * 0.32f;
            DrawRect(boardRect, ThemePalette.DangerRed with { A = a }, filled: true);
            DrawRect(boardRect, ThemePalette.DangerRed with { A = Math.Min(1f, a * 2.5f) }, filled: false, width: 4f);
        }

        // Dual-layer arcade neon border (outer soft cyan/violet rim + crisp inner border)
        var mainBorderColor = dangerLevel switch
        {
            2 => ThemePalette.DangerRed,
            1 => ThemePalette.DangerRed.Lerp(ThemePalette.BorderAccent, 0.25f),
            _ => ThemePalette.BorderAccent,
        };
        if (dangerLevel == 0)
        {
            DrawRect(boardRect.Grow(4f), Color.Color8(146, 84, 255, 115), filled: false, width: 4f);
            DrawRect(boardRect.Grow(2f), mainBorderColor with { A = 0.45f }, filled: false, width: 3f);
        }

        DrawRect(boardRect, mainBorderColor, filled: false, width: dangerLevel > 0 ? 3f : 2.2f);

        // Floating arcade callouts with bounce scale and bold outline
        var font = ArcadeTheme.GetUiFont();
        var centerX = origin.X + boardW * 0.5f;
        var centerY = origin.Y + boardH * 0.38f;
        foreach (var c in _callouts)
        {
            var t = c.Elapsed / c.Duration;
            var alpha = t < 0.72f ? 1f : (1f - (t - 0.72f) / 0.28f);
            var pop = t < 0.16f
                ? 0.65f + (t / 0.16f) * 0.55f
                : t < 0.28f
                    ? 1.20f - ((t - 0.16f) / 0.12f) * 0.20f
                    : 1.0f;
            var fontSize = Math.Max(18, (int)MathF.Round(28f * pop));
            var y = centerY + c.OffsetY - t * 38f;
            var strSize = font.GetStringSize(c.Text, HorizontalAlignment.Center, -1, fontSize);
            var pos = new Vector2(centerX - strSize.X * 0.5f, y);
            DrawStringOutline(font, pos, c.Text, HorizontalAlignment.Left, -1, fontSize, 6, Color.Color8(12, 16, 42, (byte)(alpha * 240)));
            DrawString(font, pos, c.Text, HorizontalAlignment.Left, -1, fontSize, c.Color with { A = alpha });
        }
    }

    private float NextRand()
    {
        var x = _vfxRng;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _vfxRng = x;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    private void SpawnRowParticles(int rowY, Color accent, int count, bool includeStars)
    {
        var origin = GetBoardOrigin();
        var screenRow = Board.VisibleHeight - 1 - rowY;
        var y = origin.Y + (screenRow + 0.5f) * _cellSize;
        var boardW = Board.Width * _cellSize;

        for (var i = 0; i < count; i++)
        {
            var px = origin.X + NextRand() * boardW;
            var vx = (px - (origin.X + boardW * 0.5f)) * (1.2f + NextRand() * 1.4f) + (NextRand() - 0.5f) * 140f;
            var vy = -120f - NextRand() * 240f;
            var mix = NextRand();
            var col = mix > 0.72f
                ? ThemePalette.AccentGold
                : mix > 0.45f
                    ? Colors.White
                    : accent;
            _particles.Add(new ClearParticle
            {
                Pos = new Vector2(px, y + (NextRand() - 0.5f) * _cellSize * 0.6f),
                Vel = new Vector2(vx, vy),
                Color = col,
                Size = 4f + NextRand() * 5.5f,
                Duration = 0.42f + NextRand() * 0.36f,
                IsStar = includeStars && NextRand() > 0.45f,
            });
        }
    }

    private void DrawClearParticles()
    {
        for (var i = 0; i < _particles.Count; i++)
        {
            var p = _particles[i];
            var t = Math.Clamp(p.Elapsed / p.Duration, 0f, 1f);
            var alpha = (1f - t) * (1f - t);
            var s = p.Size * (1f - t * 0.45f);
            var col = p.Color with { A = alpha };

            if (p.IsStar)
            {
                // Crisp 4-point diamond star
                var pts = new[]
                {
                    p.Pos + new Vector2(0f, -s * 1.4f),
                    p.Pos + new Vector2(s * 0.42f, -s * 0.42f),
                    p.Pos + new Vector2(s * 1.4f, 0f),
                    p.Pos + new Vector2(s * 0.42f, s * 0.42f),
                    p.Pos + new Vector2(0f, s * 1.4f),
                    p.Pos + new Vector2(-s * 0.42f, s * 0.42f),
                    p.Pos + new Vector2(-s * 1.4f, 0f),
                    p.Pos + new Vector2(-s * 0.42f, -s * 0.42f),
                };
                DrawColoredPolygon(pts, col);
            }
            else
            {
                DrawRect(new Rect2(p.Pos.X - s * 0.5f, p.Pos.Y - s * 0.5f, s, s), col, filled: true);
            }
        }
    }

    private void DrawRowClearEffects(Vector2 origin, float boardW)
    {
        if (_rowClears.Count == 0)
        {
            return;
        }

        for (var i = 0; i < _rowClears.Count; i++)
        {
            var fx = _rowClears[i];
            var t = Math.Clamp(fx.Elapsed / fx.Duration, 0f, 1f);
            var invT = 1f - t;
            var screenRow = Board.VisibleHeight - 1 - fx.RowY;
            var rowY = origin.Y + screenRow * _cellSize;
            var rowCenterY = rowY + _cellSize * 0.5f;
            var rowCenterX = origin.X + boardW * 0.5f;

            // 1. Initial white-hot full-row flash
            if (t < 0.35f)
            {
                var flashAlpha = (1f - t / 0.35f) * 0.68f;
                var flashRect = new Rect2(origin.X, rowY, boardW, _cellSize);
                DrawRect(flashRect, Colors.White with { A = flashAlpha }, filled: true);
            }

            // 2. Center-outward 10-cell dissolve
            for (var x = 0; x < Board.Width; x++)
            {
                var distFromCenter = MathF.Abs(x - 4.5f) / 4.5f;
                var ct = Math.Clamp((t - distFromCenter * 0.22f) / 0.78f, 0f, 1f);
                if (ct >= 1f)
                {
                    continue;
                }

                var cellScale = 1f - ct * 0.85f;
                var cellW = _cellSize * cellScale;
                var cellH = _cellSize * (1f - ct * 0.65f);
                var cx = origin.X + (x + 0.5f) * _cellSize;
                var cellRect = new Rect2(cx - cellW * 0.5f, rowCenterY - cellH * 0.5f, cellW, cellH);
                var cellColor = Colors.White.Lerp(fx.Accent, Math.Clamp(ct * 1.4f, 0f, 1f));
                DrawRect(cellRect, cellColor with { A = (1f - ct) * 0.92f }, filled: true);
            }

            // 3. Horizontal light sweep beam expanding slightly past board edges
            var beamW = boardW * (1f + 0.14f * t);
            var beamH = Math.Max(1.5f, _cellSize * 0.42f * invT);
            var beamRect = new Rect2(rowCenterX - beamW * 0.5f, rowCenterY - beamH * 0.5f, beamW, beamH);
            DrawRect(beamRect, fx.Accent with { A = invT * 0.78f }, filled: true);

            var coreH = Math.Max(1.0f, beamH * 0.36f);
            var coreRect = new Rect2(rowCenterX - beamW * 0.5f, rowCenterY - coreH * 0.5f, beamW, coreH);
            DrawRect(coreRect, Colors.White with { A = invT * 0.95f }, filled: true);

            // 4. Left/right outward edge spark streaks
            var sparkTravel = _cellSize * (0.35f + 1.15f * t);
            var sparkLen = _cellSize * (0.48f * invT + 0.12f);
            var sparkH = Math.Max(1.8f, _cellSize * 0.16f * invT);
            var sparkColor = Colors.White.Lerp(fx.Accent, 0.45f) with { A = invT * 0.9f };
            DrawRect(new Rect2(origin.X - sparkTravel - sparkLen, rowCenterY - sparkH * 0.5f, sparkLen, sparkH), sparkColor, filled: true);
            DrawRect(new Rect2(origin.X + boardW + sparkTravel, rowCenterY - sparkH * 0.5f, sparkLen, sparkH), sparkColor, filled: true);
        }
    }

    private void DrawNextSpawnDashedPreview(Vector2 origin)
    {
        if (_game is null || _game.IsGameOver)
        {
            return;
        }

        var nextType = _game.GetNext(0);
        var spawnPiece = TetrominoData.GetSpawnPiece(nextType);
        var blocked = _game.IsNextSpawnBlocked();
        var color = blocked
            ? ThemePalette.DangerRed with { A = 0.65f + 0.35f * MathF.Sin(_animTime * 14f) }
            : ThemePalette.GetPieceColor(nextType) with { A = 0.82f };

        var offsets = TetrominoData.GetCells(spawnPiece.Type, spawnPiece.Rotation);
        for (var i = 0; i < offsets.Length; i++)
        {
            var cx = spawnPiece.X + offsets[i].X;
            var cy = spawnPiece.Y + offsets[i].Y;
            var rect = CellToRect(origin, cx, cy);
            var pad = 2f;
            var inner = new Rect2(rect.Position + new Vector2(pad, pad), rect.Size - new Vector2(pad * 2f, pad * 2f));
            ThemePalette.DrawDashedRect(this, inner, color, width: blocked ? 2.4f : 1.8f, dashLen: 4f, gapLen: 3f);
        }
    }

    /// <summary>
    /// Draws pulsing multi-layer red outer glow around the 10x20 visible board only.
    /// Returns 0 = safe, 1 = warning (>= row 15, 5th from top), 2 = critical (>= row 17 or Next[0] blocked).
    /// </summary>
    private int DrawDangerGlow(Rect2 boardRect)
    {
        if (_game is null || _game.IsGameOver)
        {
            return 0;
        }

        var dangerRow = _game.GetEffectiveDangerRow();
        var blocked = _game.IsNextSpawnBlocked();
        var level2 = dangerRow >= TetrisGame.DangerLevel2Row || blocked;
        var level1 = dangerRow >= TetrisGame.DangerLevel1Row || level2;
        if (!level1)
        {
            return 0;
        }

        var freq = level2 ? 11.5f : 5.2f;
        var pulse = 0.5f + 0.5f * MathF.Sin(_animTime * freq);
        var baseAlpha = level2 ? (0.48f + 0.44f * pulse) : (0.28f + 0.36f * pulse);

        for (var layer = 6; layer >= 1; layer--)
        {
            var expand = layer * (level2 ? 5.2f : 4.4f);
            var glowRect = boardRect.Grow(expand);
            var a = baseAlpha * (0.28f + (7 - layer) * 0.14f) / MathF.Sqrt(layer);
            DrawRect(
                glowRect,
                ThemePalette.DangerRed with { A = Math.Clamp(a, 0f, 0.92f) },
                filled: false,
                width: level2 ? 6.5f : 5.0f);
        }

        return level2 ? 2 : 1;
    }

    private Vector2 GetBoardOrigin()
    {
        var totalRows = Board.VisibleHeight + SpawnHeaderRows;
        var availW = Math.Max(100f, Size.X - 28f);
        var availH = Math.Max(200f, Size.Y - 28f);
        _cellSize = MathF.Floor(Math.Min(availW / Board.Width, availH / totalRows));
        if (_cellSize < 12f)
        {
            _cellSize = 12f;
        }

        var boardW = Board.Width * _cellSize;
        var boardH = Board.VisibleHeight * _cellSize;
        var spawnH = SpawnHeaderRows * _cellSize;
        var ox = MathF.Floor((Size.X - boardW) * 0.5f);
        var oy = MathF.Floor((Size.Y - (boardH + spawnH)) * 0.5f + spawnH);
        return new Vector2(ox, oy);
    }

    private Rect2 CellToRect(Vector2 origin, int x, int y)
    {
        var screenRow = Board.VisibleHeight - 1 - y;
        return new Rect2(origin.X + x * _cellSize, origin.Y + screenRow * _cellSize, _cellSize, _cellSize);
    }
}
