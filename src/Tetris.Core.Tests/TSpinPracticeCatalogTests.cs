using Tetris.Core.Model;
using Tetris.Core.Practice;
using Xunit;

namespace Tetris.Core.Tests;

public sealed class TSpinPracticeCatalogTests
{
    private static void SoftDropToY(TSpinPracticeSession s, int targetY)
    {
        while (s.Game.Active.Y > targetY)
        {
            Assert.True(s.Game.TrySoftDropStep(), $"Lv.{s.Level.LevelNumber}: failed soft drop from y={s.Game.Active.Y} to y={targetY}");
        }

        Assert.Equal(targetY, s.Game.Active.Y);
    }

    [Fact]
    public void CatalogHas40ValidLevelsWithSequentialIds()
    {
        Assert.Equal(40, TSpinLevelCatalog.TotalLevels);
        Assert.Equal(TSpinLevelCatalog.TotalLevels, TSpinLevelCatalog.All.Count);
        for (var i = 0; i < TSpinLevelCatalog.All.Count; i++)
        {
            var lv = TSpinLevelCatalog.All[i];
            Assert.Equal(i + 1, lv.LevelNumber);
            Assert.False(string.IsNullOrWhiteSpace(lv.Title));
            Assert.False(string.IsNullOrWhiteSpace(lv.ObjectiveText));
            Assert.False(string.IsNullOrWhiteSpace(lv.HintText));
            Assert.NotEmpty(lv.PieceQueue);
            Assert.NotNull(lv.SolutionSteps);
            Assert.NotEmpty(lv.SolutionSteps);
            Assert.All(lv.BoardTopDown, row => Assert.Equal(Board.Width, row.Length));
        }
    }

    [Fact]
    public void Level01_TSpinSingle_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(1));
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level02_LeftOverhangTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(2));
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level03_RightOverhangTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(3));
        Assert.True(s.Game.TryRotateCcw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level04_MiniT1_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(4));
        Assert.True(s.Game.TryRotateCw());
        Assert.True(s.Game.TryMoveHorizontal(-3));
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level05_JRoofTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(5));
        // J Reverse at (3,3)? Place J in Spawn rotated 180° (Reverse: (-1,0),(0,0),(1,0),(1,-1)) at x=2 -> covers (1,3),(2,3),(3,3),(3,2)
        // At y=3: J bottom is (3,2) supported by (2,2)? Better: check row 2 has "##........" (x=0,1).
        // Put J in Spawn rotated CW (Right: (0,1),(1,1),(0,0),(0,-1)) at x=3? No, J in Reverse at x=2 rests on (1,2)?
        Assert.True(s.Game.TryRotate180()); // Reverse
        Assert.True(s.Game.TryMoveHorizontal(-2)); // x=2 -> (1,y),(2,y),(3,y),(3,y-1)
        SoftDropToY(s, 3);
        s.Game.HardDrop();

        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level06_LRoofTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(6));
        // L in Reverse: (-1,0),(0,0),(1,0),(-1,-1) at x=6 -> (5,3),(6,3),(7,3),(5,2), supported by row 2 cols 6,7!
        Assert.True(s.Game.TryRotate180());
        Assert.True(s.Game.TryMoveHorizontal(2)); // x=6
        SoftDropToY(s, 3);
        s.Game.HardDrop();

        Assert.True(s.Game.TryRotateCcw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level07_ZRoofTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(7));
        // Z in Spawn at x=2 -> (1,3),(2,3),(2,2),(3,2) rests on row 1 col 2 & row 2 col 1, forms overhang (3,2).
        Assert.True(s.Game.TryMoveHorizontal(-2)); // x=2
        SoftDropToY(s, 2);
        s.Game.HardDrop();

        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level08_HoldSwapTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(8));
        // Hold T first, use L to build right overhang at (5,2), then swap T back
        Assert.True(s.TryHold());
        Assert.True(s.Game.TryRotate180());
        Assert.True(s.Game.TryMoveHorizontal(2)); // x=6
        SoftDropToY(s, 3);
        s.Game.HardDrop();

        Assert.True(s.TryHold()); // swap T back
        Assert.True(s.Game.TryRotateCcw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level09_Rotate180TSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(9));
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        Assert.True(s.Game.TryRotate180());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level10_IsoTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(10));
        Assert.True(s.Game.TryRotateCw());
        Assert.True(s.Game.TryMoveHorizontal(-4));
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(1));
        Assert.True(s.Game.TryRotateCw());
        Assert.True(s.Game.TryMoveHorizontal(2));
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level11_NeoMiniTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(11));
        Assert.True(s.Game.TryRotate180());
        Assert.True(s.Game.TryMoveHorizontal(1));
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(-2));
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level12_FinTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(12));
        Assert.True(s.Game.TryRotate180());
        Assert.True(s.Game.TryMoveHorizontal(1));
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(-2));
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level13_ClassicTST_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(13));
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(-1));
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level14_MirroredRightTST_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(14));
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(2)); // x=6 under overhang (7,4)
        Assert.True(s.Game.TryRotateCcw()); // 0 -> L Test 4 (+1,-2) -> Left at (7,1)
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level15_FractalDoubleTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(15));
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.False(s.IsCompleted);

        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level16_AlternatingDoubleTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(16));
        Assert.True(s.Game.TryRotateCw());
        Assert.True(s.Game.TryMoveHorizontal(-2)); // x=2
        SoftDropToY(s, 4);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.False(s.IsCompleted);

        Assert.True(s.Game.TryRotateCcw());
        Assert.True(s.Game.TryMoveHorizontal(3)); // x=7
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCcw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level17_DtCannon_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(17));
        // Upper right TSD at x=7, y=5,6
        Assert.True(s.Game.TryRotateCw());
        Assert.True(s.Game.TryMoveHorizontal(3)); // x=7
        SoftDropToY(s, 6);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.False(s.IsCompleted);

        // Lower left TST
        SoftDropToY(s, 3);
        Assert.True(s.Game.TryMoveHorizontal(-1));
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level18_TripleTSDTower_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(18));
        for (var y = 5; y >= 1; y -= 2)
        {
            Assert.True(s.Game.TryRotateCw());
            SoftDropToY(s, y);
            Assert.True(s.Game.TryRotateCw());
            s.Game.HardDrop();
        }

        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void Level19_Cancel4GarbageWithTSD_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(19));
        Assert.Equal(4, s.Game.Garbage.TotalLines);
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
        Assert.Equal(0, s.Game.Garbage.TotalLines);
    }

    [Fact]
    public void Level20_TSDIntoPerfectClear_Completes()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(20));
        Assert.True(s.Game.TryRotateCw());
        SoftDropToY(s, 1);
        Assert.True(s.Game.TryRotateCw());
        s.Game.HardDrop();
        Assert.False(s.IsCompleted);

        // Horizontal I at x=4 fills cols 4,5,6,7 of remaining row 0 -> Perfect Clear!
        Assert.True(s.Game.TryMoveHorizontal(1));
        s.Game.HardDrop();
        Assert.True(s.IsCompleted);
    }

    [Fact]
    public void FailingToMeetGoalMarksSessionFailed()
    {
        var s = new TSpinPracticeSession(TSpinLevelCatalog.GetLevel(1));
        s.Game.HardDrop(); // drop without rotating
        Assert.False(s.IsCompleted);
        Assert.True(s.IsFailed);
    }

    [Fact]
    public void HoldBlockOutFailsPracticeSession()
    {
        var level = new TSpinLevelDefinition(
            LevelNumber: 99,
            Title: "Hold BlockOut",
            Category: "Test",
            ObjectiveText: "Test",
            HintText: "Test",
            BoardTopDown: [],
            PieceQueue: [PieceType.O, PieceType.L],
            AllowHold: true,
            InitialPendingGarbage: 0,
            GoalKind: TSpinGoalKind.AnyTSpinClear,
            RequiredLines: 1);

        var session = new TSpinPracticeSession(level);
        session.Game.Board.SetCell(3, 20, CellKind.T);

        string? failedReason = null;
        var failedCount = 0;
        session.Failed += reason =>
        {
            failedCount++;
            failedReason = reason;
        };

        Assert.True(session.TryHold());
        Assert.True(session.Game.IsGameOver);
        Assert.Equal(GameEndReason.BlockOut, session.Game.EndReason);
        Assert.True(session.IsFailed);
        Assert.False(session.IsCompleted);
        Assert.Equal(1, failedCount);
        Assert.False(string.IsNullOrWhiteSpace(failedReason));
    }

    [Fact]
    public void All40Levels_BuiltInSolutionDemo_CompletesEveryLevel()
    {
        string[] forbidden = ["\uFF08", "\uFF09", "\uFF1A"];

        foreach (var level in TSpinLevelCatalog.All)
        {
            Assert.NotNull(level.SolutionSteps);
            Assert.NotEmpty(level.SolutionSteps);
            Assert.DoesNotContain("x=", level.HintText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("y=", level.HintText, StringComparison.OrdinalIgnoreCase);
            foreach (var ch in forbidden)
            {
                Assert.DoesNotContain(ch, level.Title);
                Assert.DoesNotContain(ch, level.ObjectiveText);
                Assert.DoesNotContain(ch, level.HintText);
            }

            var s = new TSpinPracticeSession(level);
            foreach (var step in level.SolutionSteps)
            {
                Assert.True(step.Count > 0, $"Lv.{level.LevelNumber}: invalid step count {step.Count}");
                if (step.Caption is not null)
                {
                    foreach (var ch in forbidden)
                    {
                        Assert.DoesNotContain(ch, step.Caption);
                    }
                }

                for (var i = 0; i < step.Count; i++)
                {
                    Assert.True(
                        s.ExecuteDemoAction(step.Action),
                        $"Lv.{level.LevelNumber}: demo action {step.Action} (step {i + 1}/{step.Count}, '{step.Caption}') returned false");
                }
            }

            Assert.True(s.IsCompleted, $"Lv.{level.LevelNumber}: demo did not complete level (fail={s.FailureReason})");
            Assert.False(s.IsFailed, $"Lv.{level.LevelNumber}: demo marked level failed ({s.FailureReason})");
        }
    }
}
