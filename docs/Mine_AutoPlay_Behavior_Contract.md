# Mine AutoPlay 行为契约

最后核对：2026-07-27 +08:00

状态：用户已逐项确认，代码、部署与离线验证已完成；实机验收待用户执行。

本文件取代 [Mine 设计访谈](Mine_Design_Interview.html) 中关于“普通 Miss 反转为 Critical、其他判定反转为 Miss”和“Mine 关闭 AutoPlay”的旧运行时结论。MA2 读取、Mine 视觉、Soflan、对象池与连接 Slide 数据规则见 [Mine 实施记录](Mine_Implementation_Plan.md)；其他项目功能从 [文档总览](README.md) 进入。

## 总规则

- 所有 Mine 物件始终执行自身的原生 AutoPlay 判定路径，与用户是否启用全局 AutoPlay 无关。
- 每帧先执行零时间增量的玩家通道，再执行一次原生自动通道；因此同帧玩家有效输入优先，且 Hold/Slide 的累计时间不会增加两次。
- Mine 自动通道使用目标游戏原生 AutoPlay 时点和路径推进，不复制 MajdataView 的具体时间公式。
- Mine 自动判定直接返回 `Critical`，不调用会设置 `GameManager.SpecialAP` 的原方法；普通物件和用户主动开启的全局 AutoPlay 保持原行为。
- Mine 玩家通道强制按非 AutoPlay 执行。有效输入仍由原生判定窗口、传感器、输入占用和路径检查决定，并按原生逻辑消费输入。
- 内部自动通道不调用 `InputManager.SetUsedThisFrame`，不会占用玩家输入。

## 最终结果来源

| 情形 | 最终结果 |
| --- | --- |
| 实时流程由 Mine 内部自动通道完成 | `Critical` |
| 实时流程由玩家有效输入完成 | `TooLate`（MISS） |
| 同一帧玩家与自动通道都可完成 | 玩家优先，`TooLate` |
| Hold/TouchHold 曾出现任意一次有效玩家交互 | 锁定为 `TooLate`，仍由自动通道推进到尾部后只结算一次 |
| 强制超时、注册过晚、正常 FinishPlay 时仍未解决 | `TooLate` |
| Track Skip 中尚未结算的 Mine | `TooLate`；已结算结果不改 |
| Ghost、目标成绩或其他生成结果 | 原值直通 |

结果只改变 timing，不改变基础物件的计分类别。因此 Tap/Hold/Slide/Break/Touch 原有分值权重、DX Score、Combo、Life、FC/AP 数据结构均保留。

## 各物件族

### Tap、Star、Break、Touch

- 原生判定窗口内的第一次有效玩家输入立即按玩家来源结算 MISS。
- 没有有效玩家输入时，在该物件原生 AutoPlay 时点自动结算 Critical。
- Star 头与 Slide 本体仍是两个独立结果；同头多分支也分别处理。

### Hold、EX Hold、Break Hold、EX Break Hold、TouchHold

- 玩家有效触发头部，或在原生持续区间内保持有效按压，都会永久设置 `PlayerTriggered`。
- 错误传感器、窗口外输入、已被其他判定占用的输入和已经结束的物件不设置该标记。
- 标记后不提前结束物件；自动通道继续维持 Hold 并在尾部走完原生生命周期，最终映射为一次 MISS。
- 完全没有有效玩家交互的 Hold 由自动通道完成并得到 Critical。

### Slide、ConnectSlide、Fan/Wifi

- 玩家通道先按原生 `CheckSlideTouch` 推进，自动通道再按原生 AutoPlay 时间推进。
- 逻辑与视觉进度取玩家/自动两者的单调最大值；已经隐藏的箭头不会重新出现。
- 普通 Slide/ConnectSlide 以整条逻辑轨迹的最后必需判定区域来源决定结果。
- Fan/Wifi 以三路全部完成时的最后必需区域来源决定结果。
- 玩家在最终传感器上的保持只有在原生检查接受时才算玩家完成。
- 连接链作为一个 Slide 本体结算；同头多分支互不污染。

## 反馈与生命周期

- 纯自动 Critical 完全静默，不播放 Mine 命中视觉、头音效、Hold Loop、Slide Touch 或结算音效。
- 玩家 MISS 在最终收尾时只播放一次原生 MISS 视觉和声音。
- Hold/TouchHold 若此前已有有效玩家交互，虽然由自动通道推进到尾部，结果来源仍属于玩家，因此保留上述一次 MISS 音效。
- Track Skip、Ghost、目标成绩生成和强制/自然清理不播放实时 Mine 反馈。
- Quick Retry、新局、加载失败和对象池复用会清空来源、玩家触发、结果和视觉瞬态状态。
- Soflan/HS/SV/FixedSoflan 的移动和时间轴保持不变；Mine 只借用最终原生 AutoPlay 判定路径。

## MonoMod/Soflan 组合

实际加载顺序为 AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport。目标 MonoMod 20.5.21.5 不能稳定串联多个同名 `orig_` 包装，因此 NoteFeatureSupport 保留唯一的 `__MineNoteCheck`/`__MineEndNote` helper，并在 PostProcessor 阶段把后序 Soflan 包装中的原方法调用重定向到 Mine helper。

离线验证器必须确认：

- NoteBase、BreakNote、HoldNote、BreakHoldNote 的最终包装均进入 Mine helper；
- Soflan Hold/BreakHold 的专用 `Execute` 分支也进入 Mine helper；
- 所有 Mine 热点 `NoteCheck` 同时包含玩家和自动通道，且不分配 `Action`/`Func`；
- SlideRoot 进度单调，SlideRoot/Fan 锁定最后必需区域来源；
- MineRuntime 不写全局 `AutoPlay` 或 `SpecialAP`。
