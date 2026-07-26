# Mine 谱面 Slide 物件池耗尽与越界崩溃

## 状态

- 记录日期：2026-07-24
- 最后核对：2026-07-27 +08:00
- 严重程度：阻断游玩
- 当前状态：已部署可配置的建池预扩容，并为问题谱配置普通箭头 2048；自动化解析/构建通过，用户实机复测待确认
- 调查约束：未由开发侧自行启动游戏；崩溃复现与截图均来自用户实际游玩
- 受影响谱面：`F:\yourGame\Package\option\yourOption\music\yourMusic\chart.ma2`
- 事故时谱面 SHA-256：`CE13665FCC1C097339F25DCCD3CEBC67980323ED72EF24526AFDFDC5DC5AAAA4`
- 当前谱面 SHA-256：`B1A567BD32F078108352A8E9068800A20C70BAD7931FD05081E03F031DC0559D`
- 崩溃日志：`F:\yourGame\Package\Errorlog\error.log`

## 已实施的缓解

当前 NoteFeatureSupport 已增加全局和谱面级物件池容量配置，完整键表和规则见 [物件池容量配置](../Object_Pool_Capacity.md)。`GameCtrl.CreateNotePool()` 先创建原版池，再把普通/Break 箭头、SlideRoot、SlideJudge 及其他共 17 类池补足到目标值。

本问题谱当前第 8 行包含：

```text
ArrowObjectPoolCapacity<Tab>2048
```

目标机 `mai2.ini [Patches]` 的全局 `ArrowObjectPoolCapacity` 也为 2048。问题谱估算峰值 1776，因此两条配置路径都能让当前谱在建池时获得足够的普通箭头。活动 `Assembly-CSharp.NoteFeatureSupport.mm.dll` 的 SHA-256 为 `9FF80B4D...`，与 2026-07-26 已部署候选一致；2026-07-27 的本地源码重建和真实顺序离线合并另行通过，但未替换活动补丁。

这次实现采用“建池前已知容量、固定预分配”，没有实现本文最初建议的运行中按需扩容或 `RegistNote()` 完整分配校验。因此状态应理解为“已覆盖已知谱面的容量短缺”，而不是原版不完整分配风险已从结构上消除。若新谱峰值超过配置，仍可能复现同类问题。

## 问题摘要

游玩包含大量 Mine Slide 的谱面时，游戏在约 `9757.1 ms` 崩溃。异常发生在 `Monitor.SlideRoot.UpdateAlpha()`：

```text
System.ArgumentOutOfRangeException: Index was out of range.
at System.Collections.Generic.List`1[T].get_Item
at Monitor.SlideRoot.UpdateAlpha () [0x0013f]
at Monitor.SlideRoot.orig_Execute () [0x0001f]
at Monitor.SlideRoot.Execute () [0x00000]
at Monitor.Game.GameCtrl.UpdateNotes ()
```

这不是 `!m` 尾字段解析错误，也不是 Mine 材质或 AssetBundle 加载失败。根因是普通 Slide 箭头池不足后，原版分配逻辑仍允许创建一个箭头列表不完整的 `SlideRoot`，随后 `UpdateAlpha()` 按理论箭头数访问该列表并越界。

移除 `!m` 而保留相同 Slide 排布仍会触发同类问题。Mine 谱面只是暴露了原版固定池容量与不完整分配缺少保护的问题。

## 事故时实际生效的物件池

以下数量按事故发生后生成的 `F:\yourGame\Package\BepInEx\DumpedAssemblies\game\Assembly-CSharp.dll` 核对。它们是原版下限，不代表当前配置后的实际池大小。每个玩家侧的 `GameCtrl` 独立持有一套池；双人模式会创建两套，但不能跨玩家借用。

| 物件池 | 当前大小 | 共享范围 |
| --- | ---: | --- |
| Tap | 64 | Normal / EX Tap |
| Hold | 64 | Normal / EX Hold |
| Break Hold | 64 | Break / EX Break Hold |
| Star | 64 | Normal / EX Star |
| Break Star | 64 | Break / EX Break Star |
| Break Tap | 64 | Break / EX Break Tap |
| 外圈 Touch Tap | 64 | B / E / A / D 区域共用 |
| 中心 Touch Tap | 8 | C 区域 |
| 外圈 Touch Hold | 64 | B / E / A / D 区域共用 |
| 中心 Touch Hold | 8 | C 区域 |
| SlideRoot | 24 | 普通、EX、Break、EX Break 的非扇形 Slide 共用 |
| SlideFan | 4 | 扇形 Slide |
| 普通 Slide 箭头 | 640 | `SpriteRenderer` 箭头 |
| Break Slide 箭头 | 640 | `BreakSlide` 箭头 |
| SlideJudge | 16 | 按索引环形复用 |
| NoteGuide | 128 | Tap、Hold、Star 等物件使用 |
| BarGuide | 12 | 小节线 |

另外还存在按触摸区域固定创建的效果、判定和 Reserve 槽位：B/E/A/D 各 8 个，C 区域 1 个。它们不是本次越界的来源。

原版相关位置：

- `D:\yourGameSource\Monitor\Game\GameCtrl.cs:1037`：各列表初始化容量
- `D:\yourGameSource\Monitor\Game\GameCtrl.cs:1087`：实际物件实例化
- `D:\yourGameSource\Monitor\Game\GameCtrl.cs:1179`：普通箭头 640 个
- `D:\yourGameSource\Monitor\Game\GameCtrl.cs:1185`：Break 箭头 640 个

## 崩溃现场的资源需求

### 第 2～5 小节尚未释放的长 Slide

谱面第 13～27 行包含 8 条在第 7 小节结束的长圆形 Slide：

```text
NMSCR  2  0  ...  1536  384  ...
NMSCR  3  0  ...  1152  384  ...
NMSCR  4  0  ...   768  384  ...
NMSCR  5  0  ...   384  384  ...
```

每条完整圆形 Slide 需要 63 个普通箭头：

```text
8 × 63 = 504
```

### 第 7 小节新注册的连接 Slide

谱面第 30～45 行同时注册 8 组 `NMSCR + CNSCR`：

```text
NMSCR  7  0    lane  0  192  same-lane  !m
CNSCR  7  192  lane  0  192  lane+4     !m
```

单组连接 Slide 的箭头需求为：

```text
首段完整圆：64
连接半圆：  31
单组总计：  95
8 组总计： 760
```

### 崩溃时的同时占用

```text
SlideRoot：   8 + 8 = 16 / 24
SlideJudge：  16 / 16
普通箭头：    504 + 760 = 1264 / 640
Break 箭头：  0 / 640
中心 Touch Hold：1 / 8
```

普通箭头池确定短缺 624 个：

```text
1264 - 640 = 624
```

原版 `GameCtrl.RegistNote()` 会遍历普通箭头池，将仍空闲的箭头交给 `SlideRoot`。池耗尽时，它不会验证“实际分配数量是否等于 `GetSlideArrowNum()` 的需求”，仍继续执行 `SlideRoot.Initialize()` 并返回成功。

之后 `SlideRoot.UpdateAlpha()` 使用 `_dispLaneNum` 作为循环上限，但 `_spriteRenders.Count` 小于该值：

```csharp
for (int i = 0; i < _dispLaneNum; i++)
{
    _spriteRenders[i].color = color;
}
```

因此发生 `ArgumentOutOfRangeException`。

## 整张谱面的峰值需求

离线分析按以下数据建模：

- BPM：163
- 分辨率：每小节 384 grid
- 从实际崩溃时间反推的提前注册窗口：约 `549.648 ms`
- 710 个根 Slide 与 790 个 ConnectSlide 均能按相邻记录完整组成链，无孤立连接段
- 箭头数量由游戏实际 SVG 路径采样规则与 `SlideRoot.GetSlideArrowNum()` 公式计算

结果如下：

| 物件池 | 谱面峰值 | 当前容量 | 结果 |
| --- | ---: | ---: | --- |
| 普通 Slide 箭头 | 1776 | 640 | 短缺 1136 |
| Break Slide 箭头 | 36 | 640 | 足够 |
| 非扇形 SlideRoot | 22 | 24 | 接近上限 |
| 非扇形 SlideRoot（计入约 150 ms 判定/清理余量） | 26 | 24 | 可能短暂耗尽 |
| SlideFan | 2 | 4 | 足够 |
| Tap | 16 | 64 | 足够 |
| Hold | 10 | 64 | 足够 |
| Break Tap | 8 | 64 | 足够 |
| Star | 2 | 64 | 足够 |
| Break Star | 2 | 64 | 足够 |
| 外圈 Touch Tap | 3 | 64 | 足够 |
| 中心 Touch Tap | 1 | 8 | 足够 |
| 中心 Touch Hold | 1 | 8 | 足够 |
| NoteGuide（保守上界） | 18 | 128 | 足够 |

普通箭头峰值 1776 出现在第 7 小节的 760 个箭头尚未释放，而第 8 小节的 8 条双完整圆连接 Slide 已提前注册时：

```text
第 7 小节：8 × 95  = 760
第 8 小节：8 × 127 = 1016
同时占用：           1776
```

## DpPatches 中已有但未生效的实现

`Assembly-CSharp.DpPatches.mm.dll` 包含：

```text
ExternalDpPatches.Patches.SlideRootNumFix.GameCtrlEx
```

其预期行为是：

```text
调用原 CreateNotePool()
额外创建 40 个 SlideRoot：原版 24 → 预期 64
额外创建 640 个普通箭头：原版 640 → 预期 1280
```

但该类型缺少 `MonoModPatch("global::Monitor.Game.GameCtrl")`，名称也不符合 `patch_GameCtrl` 约定。当前 MonoMod 只把它作为独立类型加入目标程序集，没有替换 `GameCtrl.CreateNotePool()`。

最新 Dumped Assembly 中的 `GameCtrl.CreateNotePool()` 仍只有原版方法体，也没有 `orig_CreateNotePool()` 包装层，因此当前有效数量仍是 24 / 640 / 640。

即使让这段旧实现生效，也不能完整解决问题：

- 普通箭头 1280 仍小于本谱面峰值 1776，短缺 496。
- Break 箭头池完全没有扩容。
- 使用固定追加数量，不能适配未来更极端谱面。
- 没有验证实际分配数量。
- 没有扩容、耗尽或拒绝注册日志。

## 修复建议

本节保留事故调查时的理想修复建议，用于说明当前缓解方案仍缺少的结构性保护；不表示以下项目已经全部实现。

### P0：普通与 Break 箭头池采用对称的按需扩容

优先选择以下两种方式之一：

1. 在谱面加载完成后预扫描所有 Slide 链，计算每个根 Slide 的箭头需求和同时占用峰值，再一次性补足池。
2. 在 `RegistNote()` 分配前统计空闲箭头；不足时按缺口动态实例化，建议按固定块扩容以减少频繁创建。

普通与 Break 箭头必须使用相同策略，不能只处理普通箭头。

建议保留原版 640 作为基础容量，按 256 或 512 的块增长，并设置可配置安全上限。针对当前谱面，普通箭头容量必须至少覆盖 1776；若采用固定预分配，建议不低于 2048。

### P0：禁止不完整分配后继续初始化

在任何情况下都必须满足：

```text
实际分配箭头数 == SlideRoot.GetSlideArrowNum(note)
```

如果扩容失败或达到安全上限，应执行明确的失败路径：

- 不得调用该 `SlideRoot.Initialize()`。
- 不得把不完整的 SlideRoot 加入 `_activeSlideList`。
- 输出包含谱面、时间、lane、需求数、空闲数、池总量和安全上限的错误日志。
- 向上返回注册失败或中止该谱面，避免稍后以无关的列表越界形式崩溃。

### P1：处理 SlideRoot 池的边界风险

当前谱面无清理余量时峰值为 22，当前池为 24；考虑判定与帧序延迟后可能短暂达到约 26。

建议：

- 将 SlideRoot 一并纳入预扫描/按需扩容。
- 或至少将容量提升到 32，并记录池耗尽事件。
- 若沿用 DpPatches 的 64 个目标，应避免与未来恢复的 Dp 补丁重复追加。

### P1：审查 SlideJudge 的环形复用

`SlideJudge` 当前固定 16 个，并通过索引取模复用，不检查某个 Judge 是否仍被其他 SlideRoot 引用。

本次崩溃现场正好有 16 个 SlideRoot；全谱局部可能超过 16 个仍存活的根 Slide。虽然它不是当前异常堆栈的直接原因，但应增加复用冲突诊断，确认多个未结束 SlideRoot 不会在同一判定时刻共享同一 Judge 对象。

### P1：加入离线谱面容量验证

离线验证器应至少输出：

- 每条根 Slide 的连接段数量。
- 每段 SVG 路径点数与箭头数。
- 普通/Break 箭头各自的局部峰值。
- SlideRoot、SlideFan 的局部峰值。
- 超过配置安全上限时的谱面位置与记录行号。

该验证不应简单以 MA2 记录总数判断，因为物件池只受同时活跃数量影响。

### P1：记录运行时日志

Release 构建也应记录关键池事件，不能只依赖 `[Conditional("DEBUG")]` 日志：

```text
[NoteFeatureSupport][Pool] initialized normalArrow=640 breakArrow=640 slideRoot=24
[NoteFeatureSupport][Pool] expand type=normalArrow old=640 add=512 new=1152 required=1264
[NoteFeatureSupport][Pool] expand type=normalArrow old=1152 add=512 new=1664 required=1776
[NoteFeatureSupport][Pool] allocation-failed type=normalArrow required=... free=... total=... limit=...
```

还应记录当前音乐 ID、谱面路径或 SHA-256、MA2 bar/grid、note 类型、lane、是否 Mine、连接段数量。

## 不建议的处理方式

### 只在 UpdateAlpha 中截断循环

例如将循环上限改为 `_spriteRenders.Count` 虽能避开当前异常，却会隐藏池耗尽，造成 Slide 缺箭头、显示不完整，并可能在 `NoteCheck()` 等其他路径再次越界。

### 只把普通箭头固定改成 1280

当前谱面峰值为 1776，1280 仍不够；Break 路径也没有得到保护。

### 静默丢弃部分箭头

视觉缺失会使玩家无法准确理解 Slide 路径，也会让显示与判定数据不一致。分配必须全有或全无。

## 验收标准

| 标准 | 当前状态 |
| --- | --- |
| 离线合并后目标程序集可正常生成 | 已有通过记录 |
| 当前问题谱峰值 1776 可被容量 2048 覆盖 | 配置与解析测试已确认；实机待复测 |
| 普通与 Break 箭头均可预配置扩容 | 已实现 |
| 普通与 Break 箭头均有运行中按需扩容和失败保护 | 未实现 |
| 不出现少箭头、复用冲突或列表越界 | 用户实机待确认 |
| Release 记录格式/读取错误 | 已实现 |
| Release 记录正常建池摘要、动态扩容和分配失败详情 | 未实现；正常摘要仅 Debug，动态扩容路径不存在 |
| 原版非 Mine 谱面无回归 | 自动化覆盖有限，用户实机待确认 |

## 当前结论

事故直接崩溃点仍确定为普通 Slide 箭头池 640 小于现场需求 1264，整谱峰值为 1776。当前代码和谱面已采用 2048 的建池预分配覆盖该峰值，并把普通、Break 箭头及其他池统一纳入可配置补足。

剩余风险是容量依赖人工给定，且原版在实际分配不足时仍缺少全有或全无保护。后续若要把本问题从“已知谱缓解”提升为“结构性修复”，仍需实现峰值预扫描或运行中扩容、完整分配校验以及 Release 级分配失败日志。
