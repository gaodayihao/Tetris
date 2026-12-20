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
            "先把 T 顺时针转成竖直, 软降到屋檐口旁边, 再顺时针卡进屋檐下方硬降.",
            [
                "...#......",
                "###...####",
                "####.###..",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 1,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到屋檐缺口旁边"),
                new(DemoAction.RotateCw, 1, "顺时针旋入屋檐槽位"),
                new(DemoAction.HardDrop, 1, "硬降完成 T-Spin 单消"),
            ]),

        new(
            2,
            "左屋檐 TSD",
            "入门",
            "用 T 完成 1 次正式 T-Spin 双消",
            "先把 T 顺时针转成竖直, 软降到双消槽口上方, 再顺时针旋进左屋檐下方硬降.",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到双消槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针卡进左屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 T-Spin 双消"),
            ]),

        new(
            3,
            "右屋檐对称 TSD",
            "入门",
            "用 T 从右侧逆时针完成 TSD",
            "先把 T 逆时针转成竖直, 软降到双消槽口旁, 再逆时针旋进右屋檐下方硬降.",
            [
                ".....#....",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCcw, 1, "逆时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到双消槽口旁"),
                new(DemoAction.RotateCcw, 1, "逆时针卡进右屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成右侧 TSD"),
            ]),

        new(
            4,
            "Mini T1 贴墙小旋",
            "入门",
            "用 T 完成 1 次 Mini T-Spin 单消",
            "顺时针转竖直后一直左移贴近左墙, 降到单格缺口旁, 再逆时针转成朝上入槽.",
            [
                "#.........",
                "...#######",
                "#.######..",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.MiniTSpinClear,
            RequiredLines: 1,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.MoveLeft, 3, "左移贴近左侧缺口"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCcw, 1, "逆时针朝上旋入"),
                new(DemoAction.HardDrop, 1, "硬降完成 Mini T1"),
            ]),

        // === 5-8: 搭顶与 Hold ===
        new(
            5,
            "J 块盖屋檐 TSD",
            "搭顶",
            "先用 J 搭出左屋檐，再用 T 完成 TSD",
            "先把 J 翻转 180 度倒扣, 左移盖住左槽上方搭出屋檐, 再用 T 顺时针旋入双消.",
            [
                "##........",
                "###...####",
                "####.#####",
            ],
            [PieceType.J, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.Rotate180, 1, "J 翻转 180 度倒扣"),
                new(DemoAction.MoveLeft, 2, "左移对准左侧平台"),
                new(DemoAction.SoftDrop, 17, "软降落到平台上方"),
                new(DemoAction.HardDrop, 1, "锁定 J 搭出左屋檐"),
                new(DemoAction.RotateCw, 1, "T 顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋进左屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 TSD"),
            ]),

        new(
            6,
            "L 块盖屋檐 TSD",
            "搭顶",
            "先用 L 搭出右屋檐，再用 T 完成 TSD",
            "先把 L 翻转 180 度倒扣, 右移盖住右槽上方搭出屋檐, 再用 T 逆时针旋入双消.",
            [
                "......##..",
                "###...####",
                "####.#####",
            ],
            [PieceType.L, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.Rotate180, 1, "L 翻转 180 度倒扣"),
                new(DemoAction.MoveRight, 2, "右移对准右侧平台"),
                new(DemoAction.SoftDrop, 17, "软降落到平台上方"),
                new(DemoAction.HardDrop, 1, "锁定 L 搭出右屋檐"),
                new(DemoAction.RotateCcw, 1, "T 逆时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCcw, 1, "逆时针旋进右屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 TSD"),
            ]),

        new(
            7,
            "Z 块斜顶屋檐 TSD",
            "搭顶",
            "先用 Z 补出屋檐角，再用 T 完成 TSD",
            "Z 保持横放直接左移到左平台边缘探出一格当屋檐, 再用 T 顺时针旋入双消槽.",
            [
                "##........",
                "###...####",
                "####.#####",
            ],
            [PieceType.Z, PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.MoveLeft, 2, "Z 横放左移到边缘"),
                new(DemoAction.SoftDrop, 18, "软降盖住左屋檐角"),
                new(DemoAction.HardDrop, 1, "锁定 Z 形成屋檐"),
                new(DemoAction.RotateCw, 1, "T 顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋进屋檐槽"),
                new(DemoAction.HardDrop, 1, "硬降完成 TSD"),
            ]),

        new(
            8,
            "Hold 暂存换序 TSD",
            "Hold",
            "先暂存 T，用 L 盖屋檐后换回 T 完成 TSD",
            "开局先按暂存存起 T, 把 L 翻转倒扣右移搭出右屋檐, 再按暂存换回 T 逆时针旋入.",
            [
                "......##..",
                "###...####",
                "####.#####",
            ],
            [PieceType.T, PieceType.L],
            AllowHold: true,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.Hold, 1, "先暂存 T 换出 L"),
                new(DemoAction.Rotate180, 1, "L 翻转 180 度倒扣"),
                new(DemoAction.MoveRight, 2, "右移对准右侧平台"),
                new(DemoAction.SoftDrop, 17, "软降落到平台上方"),
                new(DemoAction.HardDrop, 1, "锁定 L 搭出右屋檐"),
                new(DemoAction.Hold, 1, "再按暂存换回 T"),
                new(DemoAction.RotateCcw, 1, "T 逆时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCcw, 1, "逆时针旋进右屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 TSD"),
            ]),

        // === 9-12: 180° 与新式 T2 (ISO/NEO/FIN) ===
        new(
            9,
            "180° 翻转 TSD",
            "踢墙",
            "最后一步用 180° 翻转完成 TSD",
            "竖直降进槽口后先逆时针摆正朝上, 最后按 180 度键直接翻进屋檐双消槽.",
            [
                "...#......",
                "###...####",
                "####.#####",
            ],
            [PieceType.T],
            AllowHold: false,
            InitialPendingGarbage: 0,
            TSpinGoalKind.FullTSpinClear,
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口高度"),
                new(DemoAction.RotateCcw, 1, "逆时针摆正朝上"),
                new(DemoAction.Rotate180, 1, "按 180 度翻进屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 180 度 TSD"),
            ]),

        new(
            10,
            "ISO 新式 T2",
            "踢墙",
            "用 2->R 下踢 2 格完成正式 TSD",
            "竖直贴最左墙绕过空中屋檐往下放, 转成倒 T 后向右滑到空中缺口上方, 再逆时针下踢 2 格.",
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
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.MoveLeft, 4, "贴最左墙绕过屋檐"),
                new(DemoAction.SoftDrop, 17, "降到屋檐下方高度"),
                new(DemoAction.MoveRight, 1, "向右移出左墙"),
                new(DemoAction.RotateCw, 1, "顺时针转成倒 T"),
                new(DemoAction.MoveRight, 2, "右滑到槽口上方"),
                new(DemoAction.RotateCcw, 1, "逆时针下踢 2 格入槽"),
                new(DemoAction.HardDrop, 1, "硬降完成 ISO TSD"),
            ]),

        new(
            11,
            "NEO 新式 T2 (Mini)",
            "踢墙",
            "用 2->R 下踢 2 格完成 Mini TSD",
            "先翻成倒 T 右移绕开左侧屋檐, 降到屋檐下方后左滑对准缺口, 逆时针下踢 2 格完成 Mini 双消.",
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
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.Rotate180, 1, "先翻成倒 T"),
                new(DemoAction.MoveRight, 1, "右移绕开空中屋檐"),
                new(DemoAction.SoftDrop, 17, "降到屋檐下方高度"),
                new(DemoAction.MoveLeft, 2, "左滑塞进屋檐下面"),
                new(DemoAction.RotateCcw, 1, "逆时针下踢 2 格入槽"),
                new(DemoAction.HardDrop, 1, "硬降完成 Mini TSD"),
            ]),

        new(
            12,
            "FIN 第 5 踢晋升 TSD",
            "踢墙",
            "触发第 5 踢 (-1,-2) 将单前角晋升为正式 TSD",
            "先翻成倒 T 并右移 1 格绕开屋檐, 软降到屋檐正下方再左滑 2 格贴住单块立柱, 最后按逆时针触发第 5 踢直接钻进正式 TSD.",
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
            RequiredLines: 2,
            SolutionSteps:
            [
                new(DemoAction.Rotate180, 1, "先翻成倒 T"),
                new(DemoAction.MoveRight, 1, "右移 1 格绕过屋檐"),
                new(DemoAction.SoftDrop, 17, "降到立柱旁边高度"),
                new(DemoAction.MoveLeft, 2, "左滑 2 格贴住屋檐下"),
                new(DemoAction.RotateCcw, 1, "逆时针触发第 5 踢晋升 TSD"),
                new(DemoAction.HardDrop, 1, "硬降完成 FIN 正式 TSD"),
            ]),

        // === 13-16: TST 与双连击 ===
        new(
            13,
            "经典 TST 三消",
            "TST",
            "用 0->R 第 5 踢完成 T-Spin Triple",
            "保持 T 朝上软降到左侧屋檐正下方, 左移 1 格贴住竖井口, 再按顺时针触发第 5 踢下钻三消.",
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
            RequiredLines: 3,
            SolutionSteps:
            [
                new(DemoAction.SoftDrop, 17, "朝上降到屋檐下方"),
                new(DemoAction.MoveLeft, 1, "左移 1 格贴入屋檐下"),
                new(DemoAction.RotateCw, 1, "顺时针第 5 踢下钻三消"),
                new(DemoAction.HardDrop, 1, "硬降完成经典 TST"),
            ]),

        new(
            14,
            "对称右槽 TST",
            "TST",
            "用 0->L 第 5 踢完成右侧 T-Spin Triple",
            "保持 T 朝上软降到右侧屋檐正下方, 右移 2 格贴住竖井口, 再按逆时针触发第 5 踢下钻三消.",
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
            RequiredLines: 3,
            SolutionSteps:
            [
                new(DemoAction.SoftDrop, 17, "朝上降到屋檐下方"),
                new(DemoAction.MoveRight, 2, "右移 2 格贴入右屋檐下"),
                new(DemoAction.RotateCcw, 1, "逆时针第 5 踢下钻三消"),
                new(DemoAction.HardDrop, 1, "硬降完成右侧 TST"),
            ]),

        new(
            15,
            "Fractal 双层连 TSD",
            "连招",
            "连续打出 2 发 B2B T-Spin Double",
            "先打上层屋檐的 TSD, 消除后上层结构会落下来自动组成下层屋檐, 再用第 2 块 T 连续打出 B2B.",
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
            RequiredFinalLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "第 1 块顺时针转竖直"),
                new(DemoAction.SoftDrop, 17, "降到上层槽口旁"),
                new(DemoAction.RotateCw, 1, "旋进上层屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 1 发 TSD"),
                new(DemoAction.RotateCw, 1, "第 2 块顺时针转竖直"),
                new(DemoAction.SoftDrop, 19, "降到下层槽口旁"),
                new(DemoAction.RotateCw, 1, "旋进下层屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 2 发 B2B TSD"),
            ]),

        new(
            16,
            "错位双连 TSD",
            "连招",
            "第 1 发左侧顺时针 TSD，第 2 发右侧逆时针 B2B TSD",
            "第 1 块顺时针左移清掉左上角 TSD, 第 2 块逆时针右移打掉右下角右屋檐 B2B TSD.",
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
            RequiredFinalLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "第 1 块顺时针转竖直"),
                new(DemoAction.MoveLeft, 2, "左移对准上层左槽"),
                new(DemoAction.SoftDrop, 16, "降到上层槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋入左屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 1 发左侧 TSD"),
                new(DemoAction.RotateCcw, 1, "第 2 块逆时针转竖直"),
                new(DemoAction.MoveRight, 3, "右移对准下层右槽"),
                new(DemoAction.SoftDrop, 19, "降到下层槽口旁"),
                new(DemoAction.RotateCcw, 1, "逆时针旋入右屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 2 发 B2B TSD"),
            ]),

        // === 17-20: 大师挑战 ===
        new(
            17,
            "DT 炮 (TSD -> TST)",
            "大师",
            "第 1 发右侧 TSD 后紧接第 2 发左侧 B2B TST 三消",
            "先用第 1 块右移清掉上方右屋檐 TSD, 再用第 2 块朝上降到下方左屋檐口左滑 1 格, 顺时针第 5 踢完成 TST.",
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
            RequiredFinalLines: 3,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "第 1 块顺时针转竖直"),
                new(DemoAction.MoveRight, 3, "右移对准上层右槽"),
                new(DemoAction.SoftDrop, 14, "降到上层槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋入上层槽"),
                new(DemoAction.HardDrop, 1, "完成第 1 发 TSD"),
                new(DemoAction.SoftDrop, 17, "第 2 块朝上降到下层屋檐口"),
                new(DemoAction.MoveLeft, 1, "左滑 1 格贴进屋檐下"),
                new(DemoAction.RotateCw, 1, "顺时针第 5 踢下钻 TST"),
                new(DemoAction.HardDrop, 1, "完成 DT 炮 B2B TST"),
            ]),

        new(
            18,
            "三连 B2B TSD 塔",
            "大师",
            "连续 3 发 T-Spin Double 保持 B2B",
            "从最上层开始依次打 3 发顺时针 TSD, 每消一层屋檐角都会跟着落下来接上下一层.",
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
            RequiredFinalLines: 2,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "第 1 块顺时针转竖直"),
                new(DemoAction.SoftDrop, 15, "降到第 1 层槽口旁"),
                new(DemoAction.RotateCw, 1, "旋入第 1 层屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 1 发 TSD"),
                new(DemoAction.RotateCw, 1, "第 2 块顺时针转竖直"),
                new(DemoAction.SoftDrop, 17, "降到第 2 层槽口旁"),
                new(DemoAction.RotateCw, 1, "旋入第 2 层屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 2 发 B2B TSD"),
                new(DemoAction.RotateCw, 1, "第 3 块顺时针转竖直"),
                new(DemoAction.SoftDrop, 19, "降到第 3 层槽口旁"),
                new(DemoAction.RotateCw, 1, "旋入第 3 层屋檐"),
                new(DemoAction.HardDrop, 1, "完成第 3 发 B2B TSD"),
            ]),

        new(
            19,
            "垃圾行抵消反打",
            "大师",
            "面对 4 行来袭垃圾，用 TSD 全额抵消",
            "左侧红条已有 4 行待顶起垃圾, 立刻用 T 顺时针旋入双消槽完成 TSD, 刚好 4 行全部抵消.",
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
            RequiredCancelledGarbage: 4,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋进左屋檐"),
                new(DemoAction.HardDrop, 1, "硬降抵消全部 4 行垃圾"),
            ]),

        new(
            20,
            "终极: TSD 接全消 (PC)",
            "毕业",
            "先完成 1 次正式 TSD，再用 I 达成全消 (PC)",
            "先用 T 顺时针旋入完成 TSD, 再把横置长条 I 右移 1 格对准中间缺口硬降, 即可清空全场达成 PC.",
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
            RequiredTSpinClears: 1,
            SolutionSteps:
            [
                new(DemoAction.RotateCw, 1, "T 顺时针转成竖直"),
                new(DemoAction.SoftDrop, 19, "软降到双消槽口旁"),
                new(DemoAction.RotateCw, 1, "顺时针旋进屋檐"),
                new(DemoAction.HardDrop, 1, "硬降完成 TSD"),
                new(DemoAction.MoveRight, 1, "I 横置右移 1 格对准缺口"),
                new(DemoAction.HardDrop, 1, "硬降清空全场达成 PC"),
            ]),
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
