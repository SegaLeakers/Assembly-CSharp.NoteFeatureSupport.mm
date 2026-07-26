# 物件池容量配置

最后更新：2026-07-27 +08:00

状态：全局配置、谱面级覆盖和创建阶段补足已实现；这是固定预分配机制，不包含游玩中的动态扩容、峰值自动计算或不完整 Slide 分配保护。

## 作用

原版 1.65 为每个玩家的 `GameCtrl` 创建固定数量的 Note、Slide 箭头、Judge 和 Guide。高密度或超长连接 Slide 谱面可能同时占用超过原版容量。NoteFeatureSupport 允许在建池前提高 17 类物件的目标数量。

容量解析优先级为：

```text
当前玩家 MA2 中的有效命令 > mai2.ini [Patches] > 原版容量
```

所有来源都只允许保持或提高原版容量。补丁调用原版 `CreateNotePool()` 后，仅实例化缺少的数量；不会删除原版物件，也不会把已有池缩小。

## 支持的键

同一组键同时用于 `mai2.ini` 和 MA2 顶层命令：

| 键 | 原版/默认值 | 对应池 |
| --- | ---: | --- |
| `TapObjectPoolCapacity` | 64 | Normal/EX Tap |
| `HoldObjectPoolCapacity` | 64 | Normal/EX Hold |
| `BreakHoldObjectPoolCapacity` | 64 | Break/EX Break Hold |
| `StarObjectPoolCapacity` | 64 | Normal/EX Star |
| `BreakStarObjectPoolCapacity` | 64 | Break/EX Break Star |
| `BreakObjectPoolCapacity` | 64 | Break/EX Break Tap |
| `TouchBObjectPoolCapacity` | 64 | 外圈 Touch Tap |
| `TouchCTapObjectPoolCapacity` | 8 | 中心 Touch Tap |
| `TouchBHoldObjectPoolCapacity` | 64 | 外圈 Touch Hold |
| `TouchCHoldObjectPoolCapacity` | 8 | 中心 Touch Hold |
| `SlideObjectPoolCapacity` | 24 | 非 Fan 的 SlideRoot |
| `FanSlideObjectPoolCapacity` | 4 | SlideFan/Wifi |
| `SlideJudgeObjectPoolCapacity` | 16 | SlideJudge |
| `ArrowObjectPoolCapacity` | 640 | 普通 Slide 箭头 |
| `BreakArrowObjectPoolCapacity` | 640 | Break Slide 箭头 |
| `GuideObjectPoolCapacity` | 128 | NoteGuide |
| `BarGuideObjectPoolCapacity` | 12 | BarGuide |

Touch 的判定、效果和 Reserve 槽位不在这组配置中。

## 全局配置

在游戏工作目录的 `mai2.ini` 中使用 `[Patches]`：

```ini
[Patches]
SlideObjectPoolCapacity=32
SlideJudgeObjectPoolCapacity=32
ArrowObjectPoolCapacity=2048
BreakArrowObjectPoolCapacity=2048
```

`Setting` 首次初始化时读取全部键。缺失键使用表中默认值；小于原版值的配置会被钳制到原版值。`IniFile` 的空白、注释和重复键行为由目标游戏的 `MAI2System.IniFile` 决定，本项目只读取最终整数值。

全局值适合为所有谱面提供统一余量。提高容量会增加每个玩家的初始化时间和常驻 Unity 对象数量，1P/2P 各有独立的一套池。

## 谱面级命令

MA2 命令可以放在任意独立行；推荐放在文件头部、首条 Note 之前。格式必须恰好是两个以单个 Tab 分隔的字段：

```text
ArrowObjectPoolCapacity	2048
SlideObjectPoolCapacity	32
SlideJudgeObjectPoolCapacity	32
```

解析规则：

- 键名大小写敏感，只识别上表的精确拼写；未知行按普通 MA2 内容忽略。
- 键和值之间必须存在 Tab，空格分隔无效。
- 只能有一个 Tab；值必须是有效的十进制 32 位整数。
- 文件或行首的 UTF-8 BOM 会被移除。
- 同一键重复出现时，最后一个有效值覆盖前值。
- 小于原版容量的值会钳制到原版容量。
- 没有额外上限；过大的值可能导致启动时间、内存或 Unity 实例化成本异常。

已识别但格式错误的命令不会拒绝整张谱面：该行不生效，并通过 `PatchLog.Error` 在 Debug/Release 中记录。如果同一键此前没有有效命令，它会回退到全局值；已有更早的有效命令时则保留该值。低于下限和重复覆盖属于非致命诊断，只通过 `PatchLog.WriteLine` 记录，因此仅 Debug 构建可见。

谱面文本优先从实际文件路径读取；文件不可用时，再尝试 `DLMusicScoreManager.ExistsMusicScore()` 返回的 DLC 谱面文本。每个 monitor 独立保存解析结果，隐藏成绩模式会清除该 monitor 的覆盖，新局或 Quick Retry 会清除全部旧覆盖后重新加载。

## 创建阶段

`Monitor.Game.GameCtrl.CreateNotePool()` 的处理顺序是：

1. 调用原版方法，创建所有原版容量的物件。
2. 按当前 monitor 解析后的 17 个目标值逐类比较 `List.Count`。
3. 数量不足时使用对应 `GameNotePrefabContainer` prefab 逐个实例化、设为 inactive，并加入原版列表和父节点。
4. 数量已达到或超过目标时不执行任何操作。

这意味着容量必须在 `CreateNotePool()` 前确定；运行中即使修改 `mai2.ini` 或 MA2 文本，也不会改变已经创建的池。修改后应重新开始游戏流程并确保 BepInEx 使用新的合并程序集。

## Slide 容量选择

容量取决于同时活跃的物件，而不是整张谱面的记录总数。连接 Slide 还会同时占用根对象、Judge 和每段路径需要的箭头。应至少分别评估：

- 普通与 Break 箭头峰值；
- 非 Fan SlideRoot 和 Fan/Wifi 峰值；
- SlideJudge 的同时引用数量；
- NoteGuide、Touch 和其他基础物件的同时活跃数量；
- 提前注册窗口和物件结束后的释放延迟。

已记录的问题谱在事故现场需要 1264 个普通箭头，离线估算峰值为 1776，因此建议的谱面值是 `ArrowObjectPoolCapacity<Tab>2048`。调查证据见 [Mine Slide 物件池耗尽问题](problems/Mine_Slide_Object_Pool_Exhaustion.md)。该数字只对应该谱面，不是所有自制谱面的通用安全值。

## 当前限制

- 不会根据 MA2 和 SVG 自动计算峰值。
- 不会在 `RegistNote()` 发现空闲对象不足时动态增池。
- 不会验证 Slide 实际拿到的箭头数等于理论需求。
- 不设置容量安全上限，也不处理实例化失败后的完整回滚。
- Release 构建不会记录正常容量加载与建池摘要，因为这些调用使用 `[Conditional("DEBUG")]` 的 `WriteLine`；格式错误和读取异常仍会记录 Error。

因此，本功能可以通过正确预配置避免已知的固定池耗尽，但没有从结构上消除“配置仍低于实际峰值”时的原版不完整分配风险。

## 代码与测试

- `ObjectPoolCapacityCommands.cs`：无游戏依赖的精确文本解析、下限和重复规则。
- `ObjectPoolCapacityRuntime.cs`：按 monitor 读取谱面并合并全局回退值。
- `Setting.mm.cs`：读取 `mai2.ini` 的 `[Patches]`。
- `Monitor.Game.GameCtrl.Pool.mm.cs`：原版建池后的逐类补足。
- `Manager.GameScoreList.Mine.mm.cs`、`Manager.GamePlayManager.Mine.mm.cs`：谱面绑定和生命周期清理。
- `tests/NoteFeatureSupport.CoreTests`：合法、错误、BOM、下限、大小写和重复命令测试。

验证命令见 [构建、验证与部署](Build_Test_Deployment.md)。
