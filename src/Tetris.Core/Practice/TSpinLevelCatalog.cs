using Tetris.Core.Model;

namespace Tetris.Core.Practice;

/// <summary>
/// Curated 20-level progressive T-Spin training catalog (R17).
/// Every level is verified solvable by deterministic tests in TSpinPracticeCatalogTests.
/// </summary>
public static class TSpinLevelCatalog
{
    public const int TotalLevels = 20;

    private static readonly TSpinLevelDefinition[] Levels =
    [
        // === 1-4: 入门 ===
        new(
            1,
            "经典 TSS 单消",
            "入门",
            "用 T 完成 1 次正式 T-Spin 单消",
            "先顺时针竖起来，软降到 y=1，再顺时针卡进屋檐下硬降。",
            [
                "...#......",
                "###...####",
                "####.###..",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 1),

        new(
            2,
            "左屋檐 TSD",
            "入门",
            "用 T 完成 1 次正式 T-Spin 双消",
            "顺时针转竖直，下降到 y=1，再顺时针旋入双消槽。",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            3,
            "右屋檐对称 TSD",
            "入门",
            "用 T 从右侧逆时针完成 TSD",
            "逆时针转竖直，下降到 y=1，再逆时针旋入右侧屋檐。",
            [
                ".....#....",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            4,
            "Mini T1 贴墙小旋",
            "入门",
            "用 T 完成 1 次 Mini T-Spin 单消",
            "顺时针竖直后左移到 x=1，降到 y=1，再逆时针转成朝上入槽。",
            [
                "#.........",
                "...#######",
                "#.######..",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.MiniTSpinClear,
            RequiredLines: 1),

        // === 5-8: 搭顶与 Hold ===
        new(
            5,
            "J 块盖屋檐 TSD",
            "搭顶",
            "先用 J 搭出左屋檐，再用 T 完成 TSD",
            "J 顺时针转竖放到 (3,2) 附近盖出左屋檐，或 180° 倒扣盖顶，再用 T 旋入。",
            [
                "##........",
                "###...####",
                "####.#####",
            ],
            [PieceType.J, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            6,
            "L 块盖屋檐 TSD",
            "搭顶",
            "先用 L 搭出右屋檐，再用 T 完成 TSD",
            "L 顺时针/逆时针放到右墙边盖住 (5,2) 形成右屋檐，再用 T 逆时针旋入。",
            [
                "......##..",
                "###...####",
                "####.#####",
            ],
            [PieceType.L, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            7,
            "Z 块斜顶屋檐 TSD",
            "搭顶",
            "先用 Z 补出屋檐角，再用 T 完成 TSD",
            "Z 横放左移到 x=2 盖住 (3,2) 屋檐角，再用 T 顺时针旋入双消槽。",
            [
                "##........",
                "###...####",
                "####.#####",
            ],
            [PieceType.Z, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            8,
            "Hold 暂存换序 TSD",
            "Hold",
            "先暂存 T，用 L 盖屋檐后换回 T 完成 TSD",
            "起手先按 Hold 存起 T，用 L 盖住 (5,2) 形成右屋檐，再换回 T 逆时针旋入。",
            [
                "......##..",
                "###...####",
                "####.#####",
            ],
            [PieceType.T, PieceType.L],
            AllowHold: true,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        // === 9-12: 180° 与新式 T2 (ISO/NEO/FIN) ===
        new(
            9,
            "180° 翻转 TSD",
            "踢墙",
            "最后一步用 180° 翻转完成 TSD",
            "竖直降到 (4,1)，逆时针摆正成朝上 Spawn，再按 180° 翻转锁定。",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            10,
            "ISO 新式 T2",
            "踢墙",
            "用 2->R 下踢 2 格完成正式 TSD",
            "竖直从最左侧绕过 y=4 屋檐降到 y=3，转倒 T 后右滑到 x=3，再逆时针下踢 2 格。",
            [
                "..##......",
                "..........",
                "....#.....",
                "###..#####",
                "###.######",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        new(
            11,
            "NEO 新式 T2 (Mini)",
            "踢墙",
            "用 2->R 下踢 2 格完成 Mini TSD",
            "先转 180° 右移到 x=5 绕过屋檐，降到 y=3 后左滑到 x=3，逆时针下踢 2 格。",
            [
                "..##......",
                "..........",
                "..#.......",
                "###..#####",
                "###.######",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.MiniTSpinClear,
            RequiredLines: 2),

        new(
            12,
            "FIN 第 5 踢晋升 TSD",
            "踢墙",
            "触发第 5 踢 (-1,-2) 将单前角晋升为正式 TSD",
            "先转 180° 右移到 x=5，降到 y=3 后左滑到 x=3，逆时针触发第 5 踢晋升 TSD。",
            [
                "..##......",
                "..........",
                ".#........",
                "##..######",
                "##.#######",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2),

        // === 13-16: TST 与双连击 ===
        new(
            13,
            "经典 TST 三消",
            "TST",
            "用 0->R 第 5 踢完成 T-Spin Triple",
            "朝上直接降到 y=3，左移 1 格到屋檐下 (3,3)，再按顺时针触发第 5 踢下钻三消。",
            [
                "..#.......",
                "..........",
                "##.#######",
                "##..######",
                "##.#######",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 3),

        new(
            14,
            "对称右槽 TST",
            "TST",
            "用 0->L 第 5 踢完成右侧 T-Spin Triple",
            "朝上直接降到 y=3，右移 2 格到右侧屋檐下 (6,3)，再按逆时针触发第 5 踢下钻。",
            [
                ".......#..",
                "..........",
                "#######.##",
                "######..##",
                "#######.##",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 3),

        new(
            15,
            "Fractal 双层连 TSD",
            "连招",
            "连续打出 2 发 B2B T-Spin Double",
            "第 1 发先消 y=2,3，上方屋檐会自动落下来变成第 2 发的屋檐。",
            [
                "...#......",
                "###...####",
                "####.#####",
                "###...####",
                "####.#####",
            ],
            [PieceType.T, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.BackToBackTSpins,
            RequiredLines: 2,
            RequiredTSpinClears: 2,
            RequiredFinalLines: 2),

        new(
            16,
            "错位双连 TSD",
            "连招",
            "第 1 发左侧顺时针 TSD，第 2 发右侧逆时针 B2B TSD",
            "先左移到 x=2 清上层 TSD，再右移到 x=7 逆时针打下方右屋檐 B2B TSD。",
            [
                ".#........",
                "#...######",
                "##.#######",
                "........#.",
                "######...#",
                "#######.##",
            ],
            [PieceType.T, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.BackToBackTSpins,
            RequiredLines: 2,
            RequiredTSpinClears: 2,
            RequiredFinalLines: 2),

        // === 17-20: 大师挑战 ===
        new(
            17,
            "DT 炮 (TSD -> TST)",
            "大师",
            "第 1 发右侧 TSD 后紧接第 2 发左侧 B2B TST 三消",
            "先右移到 x=7 清掉上层 TSD，再用第 2 块朝上降到 y=3 左滑触发第 5 踢完成 TST。",
            [
                "......#...",
                "######...#",
                "#######.##",
                "..#.......",
                "..........",
                "##.#######",
                "##..######",
                "##.#######",
            ],
            [PieceType.T, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.BackToBackTSpins,
            RequiredLines: 3,
            RequiredTSpinClears: 2,
            RequiredFinalLines: 3),

        new(
            18,
            "三连 B2B TSD 塔",
            "大师",
            "连续 3 发 T-Spin Double 保持 B2B",
            "每消一层，最上面的 (3,6) 屋檐角都会跟着下落成为下一层的屋檐。",
            [
                "...#......",
                "###...####",
                "####.#####",
                "###...####",
                "####.#####",
                "###...####",
                "####.#####",
            ],
            [PieceType.T, PieceType.T, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.BackToBackTSpins,
            RequiredLines: 2,
            RequiredTSpinClears: 3,
            RequiredFinalLines: 2),

        new(
            19,
            "垃圾行抵消反打",
            "大师",
            "面对 4 行来袭垃圾，用 TSD 全额抵消",
            "警告条已有 4 行待顶起垃圾，立刻完成 TSD 即可 4 行全额抵消！",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 4,
            TSpinGoalKind.TSpinCancelGarbage,
            RequiredLines: 2,
            RequiredCancelledGarbage: 4),

        new(
            20,
            "终极: TSD 接全消 (PC)",
            "毕业",
            "先完成 1 次正式 TSD，再用 I 达成全消 (PC)",
            "第 1 块 T 在 y=1 顺时针完成 TSD，第 2 块横置 I 补进第 4-7 列实现完美全消！",
            [
                "####....##",
                "###...####",
                "####.#####",
            ],
            [PieceType.T, PieceType.I],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.TSpinPerfectClear,
            RequiredLines: 1,
            RequiredTSpinClears: 1),
    ];

    public static IReadOnlyList<TSpinLevelDefinition> All => Levels;

    public static TSpinLevelDefinition GetLevel(int levelNumber)
    {
        if (levelNumber < 1 || levelNumber > Levels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(levelNumber), $"Level must be in 1..{Levels.Length}.");
        }

        return Levels[levelNumber - 1];
    }
}
