# NoteFeatureSupport 文档总览

最后更新：2026-07-27 +08:00

本目录描述 `Assembly-CSharp.NoteFeatureSupport.mm.dll` 当前源码实际提供的能力。历史调查和设计访谈保留决策背景；功能契约、配置格式和维护命令以本页链接的当前文档为准。

## 功能矩阵

| 功能 | 谱面或配置入口 | 当前行为 | 文档 |
| --- | --- | --- | --- |
| Mine | MA2 Note 最终扩展字段中的 `!m` | 使用基础物件原生判定路径；内部自动完成得到 `Critical`，玩家触发得到 `TooLate`；应用灰阶纹理材质并隔离 Each/Touch Group | [Mine 实施记录](Mine_Implementation_Plan.md)、[AutoPlay 行为契约](Mine_AutoPlay_Behavior_Contract.md) |
| Force Yellow | MA2 Note 最终扩展字段中的 `!y`、Slide 分支首段的 `!yh` | 仅复用原生 EACH 视觉，不改变真实 Each、判定、得分、时序或 Soflan | [Force Yellow 实施记录](Force_Yellow_Implementation.md) |
| SHL Slide | `SHL`、`NMSHL`、`BRSHL`、`EXSHL`、`BXSHL`、`CNSHL` | 向 MA2 和 `SlideManager` 注册同键折返轨迹，使用 DLL 内嵌 SVG 与专用判定区域 | [SHL Slide 支持](SHL_Slide_Support.md) |
| 物件池容量 | `mai2.ini` 的 `[Patches]`，或 MA2 顶层容量命令 | 按玩家和谱面解析容量，创建物件池时只补足、不缩小；谱面值覆盖全局值 | [物件池容量配置](Object_Pool_Capacity.md) |
| 诊断日志 | 自动写入 `dpNoteFeatureSupport.log` | 后台批量写入 UTF-8 without BOM；Release 保留 Error 和 Warning | [构建、验证与部署](Build_Test_Deployment.md#日志与诊断) |

## 私有尾字段

NoteFeatureSupport 只在 MA2 Note 记录唯一的最终制表符字段中识别以下精确小写标记：

| 标记 | 作用域 | 限制 |
| --- | --- | --- |
| `!m` | 当前物件 | 不能与 `!y` 或 `!yh` 共存 |
| `!y` | 当前物件或当前 Slide 轨迹段 | 不能用于 Break；同一 Slide 分支不能与 Mine 或 Break 混用 |
| `!yh` | 当前根 Slide/Wifi 分支的移动星 | 只能写在非 Connect 的分支首个正文记录 |

解析器先匹配 `!yh`，标记顺序不影响读取。私有标记被临时移除后，剩余尾文本原样交给原版和后序补丁，因此 `#groupFspeed` 等 Soflan 内容不由本项目解释或改写。重复、大小写错误、残缺、未知或放错字段的私有标记会拒绝当前谱面/难度并写 Error。

## 加载与运行边界

完整谱面加载时的主要顺序如下：

1. MonoMod PostProcessor 扩展 SHL 的 MA2 枚举、记录元数据和 `SlideType`，并重连与后序 SoflanSupport 重叠的 Mine 包装。
2. `NotesReader` 先验证 SHL 记录和运行时资源，再解析并净化 `!m`、`!y`、`!yh`。
3. 原版创建 `NoteData` 后，补丁绑定独立元数据；随后校验 Mine 连接链和 Yellow 分支，并重建排除 Mine 后的 Each/Touch Group。
4. `GameScoreList` 按 monitor 读取当前 MA2 的物件池容量命令；`GameCtrl.CreateNotePool()` 先创建原版池，再补足到解析后的目标容量。
5. 新局或 Quick Retry 会清理全部运行时绑定、视觉快照和谱面级容量状态；隐藏成绩初始化会清理对应 monitor 的容量覆盖。Mine/Yellow/SHL 谱面拒绝会清理 Mine 运行时与视觉状态，容量表则已在本局初始化入口清空，且被拒绝谱面不会进入正常建池流程。

Mine、Force Yellow 和 SHL 共用 MA2 加载入口，但状态彼此独立。SHL 的普通、EX、Break、EX Break 和 Connect 变体仍进入对应的原生 Slide 类别；Mine/Yellow 组合继续受各自的分支一致性和互斥规则约束。

## 兼容目标

- 游戏目标：SDEZ 1.65 的 `Assembly-CSharp.dll`。
- Patch 目标框架：`.NET Framework 4.7.2`。
- MonoMod：目标 BepInEx 自带版本；项目当前参考路径为 `F:\SDEZ_165\Package\BepInEx\core`。
- 视觉 AssetBundle：Unity `2018.4.7f1`、`StandaloneWindows64`。
- 已知组合顺序：AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport。

`MonoModRules.cs` 对目标程序集的枚举值、方法签名、常量和私有字段设置了严格锚点。目标游戏版本或其他补丁改变这些结构时，应视为需要重新验证的兼容性变更，不能假定可直接复用。

## 文档分类

当前功能与运维：

- [Mine 实施与验证记录](Mine_Implementation_Plan.md)
- [Mine AutoPlay 行为契约](Mine_AutoPlay_Behavior_Contract.md)
- [Force Yellow 游戏接入与验证记录](Force_Yellow_Implementation.md)
- [SHL Slide 支持](SHL_Slide_Support.md)
- [物件池容量配置](Object_Pool_Capacity.md)
- [构建、验证与部署](Build_Test_Deployment.md)

历史背景与问题记录：

- [Tap 黄色显示机制调查](Tap_Yellow_Display_Investigation.md)
- [Mine 机制设计访谈](Mine_Design_Interview.html)
- [Mine Slide 物件池耗尽问题](problems/Mine_Slide_Object_Pool_Exhaustion.md)

## 源码入口

| 边界 | 主要文件 |
| --- | --- |
| MA2 私有尾解析与绑定 | `MineTailParser.cs`、`NoteModifierChartLoader.cs`、`Manager.NotesReader.Mine.mm.cs` |
| Mine 结果与生命周期 | `MinePolicyCore.cs`、`MineRuntime.cs`、`Manager.GameScoreList.Mine.mm.cs`、`Monitor.*.Mine.mm.cs` |
| Mine 视觉资源 | `MineVisual.cs`、`assets/MineVisuals`、`build/Build-MineVisualBundle.ps1` |
| Force Yellow 视觉 | `ForceYellowRuntime.cs`、`Monitor.*.Mine.mm.cs` |
| SHL 注册与资源 | `ShlCommand.cs`、`ShlChartLoader.cs`、`ShlEmbeddedResource.cs`、`ShlSlideManagerSupport.cs`、`MonoModRules.cs` |
| 物件池配置 | `ObjectPoolCapacityCommands.cs`、`ObjectPoolCapacityRuntime.cs`、`Setting.mm.cs`、`Monitor.Game.GameCtrl.Pool.mm.cs` |
| 日志和验证工具 | `PatchLog.mm.cs`、`tests`、`tools` |
