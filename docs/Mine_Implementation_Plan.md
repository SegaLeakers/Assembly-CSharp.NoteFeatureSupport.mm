# Mine 机制实施与验证记录

最后更新：2026-07-27 +08:00

状态：原设计 Q001-Q026 中的数据、视觉与兼容结论继续有效；Mine 运行时判定已按 [Mine AutoPlay 行为契约](Mine_AutoPlay_Behavior_Contract.md) 修订。项目现已同时包含 [Force Yellow](Force_Yellow_Implementation.md)、[SHL Slide](SHL_Slide_Support.md) 和[物件池容量配置](Object_Pool_Capacity.md)。自动化测试、真实顺序 patch 离线合并/IL 校验和目标部署已有历史通过记录，仍需用户执行实机矩阵，不能标记为完整验收。

## 目标与部署

- 目标程序集：`F:\SDEZ_165\Package\Sinmai_Data\Managed\Assembly-CSharp.dll`
- MonoMod：`F:\SDEZ_165\Package\BepInEx\core\MonoMod.dll`，程序集版本 `20.5.21.5`
- Patch：`F:\SDEZ_165\Package\BepInEx\monomod\Assembly-CSharp.NoteFeatureSupport.mm.dll`
- 视觉资源：以 `NoteFeatureSupport.NoteFeatureVisuals` 嵌入 `Assembly-CSharp.NoteFeatureSupport.mm.dll`，MonoMod 合并后由 `Assembly-CSharp` 从内存加载；源产物为 `dist\NoteFeatureSupport\notefeaturevisuals`
- 实际 patch 顺序：AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport
- 部署前旧 Mine DLL/PDB 已保存为 `.predeploy-20260724_015129` 后缀；线程上下文清理修订前的 DLL 另存为 `.pre-context-reset-20260724_020500`，视觉/生命周期最终版前另存为 `.pre-final-20260724_022107`。混合修饰读取改动前的 Mine 与 Soflan DLL/PDB 均另存为 `.pre-mixed-modifiers-20260724_031602`；内置资源版前的 Mine DLL/PDB 使用 `.pre-embedded-20260724_034824`，原外置资源目录保存为 `NoteFeatureSupport.pre-embedded-20260724_034824`。AutoPlay 行为修订前的活动 DLL/PDB 保存于 `backup-NoteFeatureSupport-autoplay-20260724-233307`，最终 Break Slide MISS 反馈修订前的候选版保存于 `backup-NoteFeatureSupport-autoplay-prefinal-20260724-233646`。这些备份都不位于活动 monomod 根目录，不会被 MonoMod.Loader 当成 patch 加载。

活动目录中 2026-07-26 已部署的 Release DLL SHA-256：

`9FF80B4DA784EC7A8A72FCB091EAB8BBF29D621716694896A73DFECC2B470CD2`

活动目录中 2026-07-26 已部署的 Release PDB SHA-256：

`3BC9118BD1CAB0CD430806A98F158285E6CCB9FA1FA1DFC97609375441ADDBA5`

2026-07-24 组合验证使用的 SoflanSupport Release DLL SHA-256：

`0E8A4A58EF8E3082136AD77AA9B85B936B1552FDDD5E4676B28D5C51650C2022`

当前 `notefeaturevisuals` SHA-256：

`F2F82E881B661CE005FABDFF44316A3D4FE981BED736B0B5234DAACB4B0A62DA`

## 已实现行为

### MA2 输入

- MA2 Note 记录唯一的最终扩展字段由统一解析器一次性识别精确小写 `!m`、`!yh` 和 `!y`；先匹配较长的 `!yh`，修饰顺序无关。
- `!m` 表示 Mine；`!y` 表示当前记录自身的 Yellow 外观；`!yh` 只允许位于 Slide/Wifi 分支首个正文记录，表示该分支移动星 Yellow。规范输出顺序为 `!m`、`!yh`、`!y`、`#...`。
- 重复标记、未知或残缺 `!...`、错误字段位置、非 Note 记录、`!m` 与 Yellow 共存，以及非法 `!yh` 位置均拒绝。旧版“可见星头 `!y`、首分支缺 `!yh`”仅推导首分支并记录兼容警告。
- 私有标记临时移除后，剩余文本原样交给原版与 SoflanSupport；NoteFeatureSupport 不解析或改写 `#groupFspeed`，Soflan token 合法性仍由既有逻辑负责。
- 拒绝范围限于当前谱面/难度；Release 与 Debug 都写 Error，不让整个进程因格式错误崩溃。
- Error 至少包含谱面路径、1-based MA2 记录序号、记录类型、原始尾字段和具体原因。

### SHL 与物件池

- `SHL`、`NMSHL`、`BRSHL`、`EXSHL`、`BXSHL` 和 `CNSHL` 作为原生 Slide 类型扩展接入；起终点必须相同，路径 SVG 内嵌于 patch。完整格式和兼容边界见 [SHL Slide 支持](SHL_Slide_Support.md)。
- `mai2.ini [Patches]` 和 MA2 顶层命令可分别设置 17 类全局/谱面级物件池容量；谱面值按 monitor 覆盖全局值，创建阶段只补足、不缩小。完整键表见 [物件池容量配置](Object_Pool_Capacity.md)。
- 物件池功能是预配置式扩容，不会运行中动态增长，也不会自动计算 Slide 箭头峰值；容量仍低于真实需求时，原版不完整分配风险仍存在。

### 判定与计分

- Mine 沿用基础物件原生判定窗口，不新增碰撞状态机。
- 所有 Mine 每帧先走零时间增量的玩家通道，再走一次自身原生 AutoPlay 通道；同帧玩家有效输入优先。
- 自动通道完成映射为 `Critical`；玩家完成映射为 `TooLate`。实时来源无法确定、强制超时和正常收尾未解决时按 `TooLate` 失败关闭。
- Hold/TouchHold 只要出现过一次原生窗口内的有效玩家交互，就永久锁定玩家来源；物件仍由自动通道推进到尾部后结算。
- Slide/ConnectSlide 由整条逻辑轨迹最后必需区域的来源决定；Fan/Wifi 由三路最后完成的必需区域来源决定。
- 最终结果继续进入基础 Tap/Hold/Slide/Break/Touch 的分值、Combo、Life、FC/AP、Ghost 和上传结构。
- 只转换 Live、强制超时和正常收尾上下文；Ghost、目标成绩生成和无上下文 `SetResult` 直通，避免二次反转。
- Track Skip 仍由原版在转换后强制为 `TooLate`，且不批量播放反馈。
- P1/P2 使用独立 `GameScoreList`、运行时绑定、输入、音量与反馈去重状态。

### AutoPlay 与反馈

- 玩家通道让 `GameManager.IsAutoPlay()` 返回 `false`，自动通道返回 `true`；两者都不修改全局 `GameManager.AutoPlay`。
- Mine 自动通道直接返回原生 `Critical`，不调用会设置 `SpecialAP` 的 `GameManager.AutoJudge` 原方法；普通物件和全局 AutoPlay 保持原逻辑。
- 实体按键、触摸和经输入层注入的 DJAuto 都按玩家输入处理；有效输入继续由原生逻辑消费，内部自动通道不消费输入。
- 原始 Critical/Perfect/Great/Good、Fast/Late、Break/EX、Touch、Hold Loop 和 Slide 命中反馈均被抑制。
- 自动 Critical 静默；玩家导致的最终 `TooLate` 在物件最终收尾时只播放一次原生 MISS 视觉和声音。Ghost、Track Skip、成绩生成和非实时清理静默。
- JudgeGrade/SlideJudge 继续使用各 monitor 已配置的原生显示选项；音量按最终基础计分类别读取玩家设置。

### Slide、Each 与 Touch Group

- Star 头和 Slide 本体按各自 MA2 记录独立标记、独立结果。
- `*` 同头多分支互相独立。
- ConnectSlide 的全部嵌套内部段必须与所属本体共享 Mine 状态；整条连接链仍只使用原生本体结果槽。
- Slide 逻辑/视觉进度取玩家与自动推进的单调最大值，箭头不会回退或重新出现。
- 孤立 Mine ConnectSlide 或连接链混合状态会拒绝谱面。
- `calcEach` 前临时移除 Mine，调用原版重新构建剩余普通节点的 Each/Touch Group，再按原索引放回 Mine；Mine 自身的 Each/Touch 链字段清空。
- 私有尾标记在进入原版和 Soflan hook 前临时移除，返回后完整恢复；SoflanSupport 从剩余文本中提取 `#groupFspeed`，速度、出现时间和判定窗口保持正交。
- Yellow 不修改 `isEach`、`indexEach`、Touch Group、EACH 连线或判定。自然 EACH 的普通物件/可见星头会清除冗余 `!y`，对应首分支 `!yh` 同步清除；轨迹段自己的 `!y` 保留。
- 每个 Slide/Wifi 分支的移动星只读取本分支首段 `!yh`，不从共享星头推断；同头 `*` 后续分支相互独立。连接 Slide 的 `!y` 逐段映射，接缝箭头归前一段。

### 视觉与资源

- Unity 2018.4.7f1、StandaloneWindows64 AssetBundle 以 `EmbeddedResource` 随 patch DLL 部署，版本 `mine-visual-v1`；运行时通过 `GetManifestResourceStream` 读取并调用 `AssetBundle.LoadFromMemory`，不依赖外置目录或临时文件。
- shader 使用 Rec.709 亮度，输出区间 0.58-1.0，并叠加静态斜线纹理和内部高对比轮廓；不使用闪烁。
- 每个运行时物件只在最派生 `Initialize` 完成后扫描一次子 `SpriteRenderer`，缓存原 `sharedMaterial`、颜色/alpha、enabled 和 EX 覆盖层 active 状态；Mine 期间同时禁止 Slide Break 动态闪烁。
- 每帧只遍历缓存数组重新施加材质，不做层级扫描或委托分配；结束、对象池复用和新一局边界幂等恢复。
- 嵌入资源缺失/损坏、版本不匹配、Material/Shader 缺失或 shader 不支持时，只拒绝含 Mine 的谱面；普通谱面不触发资源门禁。
- 资源 Error 包含程序集资源名、patch 版本、期望资源版本、失败阶段和异常类型，使用一次性 key 防止逐物件刷屏。
- Force Yellow 复用原生 EACH 的 Tap、Hold、Touch、TouchHold、Star、Slide 与 Wifi 素材/配色，但在调用后恢复真实逻辑 `EachFlag`。Hold 的按下/松开继续由原生 `EachOn` 视觉状态保持 Yellow。
- Slide/Wifi 将移动星与轨迹分开着色；对象池每次 `Initialize` 都从真实自然 EACH/普通状态重置，再叠加当前谱面的 Force Yellow，避免串色。

### 生命周期与日志

- `GamePlayManager.Initialize` 在新局和 Quick Retry 共用入口先清空运行时绑定、分数索引、视觉快照、反馈去重状态和全部谱面级物件池命令，再由各 `GameScoreList.Initialize` 重建 Mine 索引并按 monitor 读取当前 MA2 容量。
- 谱面格式、资源或 Slide 链加载失败会执行 Mine 运行时/视觉的相同幂等清理；谱面级容量表已由本局 `GamePlayManager.Initialize` 清空，被拒绝谱面不会进入正常建池流程。
- `dpNoteFeatureSupport.log` 使用后台队列、UTF-8 without BOM；每行包含 UTC ISO-8601 时间、线程 ID 和 INFO/ERROR 级别，兼容警告以 `[WARN]` 文本写入并同步转发 Unity Warning。
- `WriteLine` 仍仅在 Debug 编译存在；`Error`/`ErrorOnce` 在 Release 中无条件写文件并尝试转发 `UnityEngine.Debug.LogError`。

## 主要代码边界

- `MineTailParser.cs`：统一、严格、单次扫描的 `!m`/`!yh`/`!y` 私有尾解析；保留旧内部 Mine API 供既有工具兼容。
- `NoteModifierChartLoader.cs`：记录级位置校验、Yellow 分支一致性、旧谱兼容警告和自然 EACH 规范化。
- `MineChartLoader.cs`：谱面预检、错误元数据与连接 Slide 一致性。
- `Manager.NotesReader.Mine.mm.cs`：尾字段净化、Soflan 兼容、Each/Touch 重建与资源门禁。
- `MinePolicyCore.cs`、`MineRuntime.cs`：完成来源、Hold 玩家触发锁、每玩家绑定、双通道 AutoPlay、反馈调度与生命周期。
- `Manager.GameScoreList.Mine.mm.cs`：统一正式结果转换边界。
- `Manager.GameManager.Mine.mm.cs`：上下文感知的 AutoPlay/AutoJudge 与玩家通道零时间增量。
- `MonoModRules.cs`：注册 SHL 的 MA2/SlideManager 扩展，并在真实 Mine→Soflan 顺序下重连同名 NoteCheck/EndNote 包装。
- `Manager.GamePlayManager.Mine.mm.cs`：新局/重试瞬态清理。
- `MineVisual.cs`：嵌入 AssetBundle 读取、内存加载、版本验证、视觉缓存与对象池恢复。
- `ForceYellowRuntime.cs`、`Monitor.*.Mine.mm.cs`：各物件族判定、反馈，以及独立 Yellow/EACH 完整视觉接入。
- `ShlCommand.cs`、`ShlChartLoader.cs`、`ShlEmbeddedResource.cs`、`ShlSlideManagerSupport.cs`：SHL 数据契约、资源门禁和运行时注册。
- `ObjectPoolCapacityCommands.cs`、`ObjectPoolCapacityRuntime.cs`、`Setting.mm.cs`、`Monitor.Game.GameCtrl.Pool.mm.cs`：容量解析、优先级、生命周期和建池补足。
- `PatchLog.mm.cs`：Release 可用的异步 Error/兼容 Warning 日志。

## 离线验证证据

2026-07-27 按当前源码重新执行：

- Patch Debug/Release 构建：PASS，均为 0 warning、0 error。
- CoreTests Release：PASS；另以当前问题谱作为参数验证 `ArrowObjectPoolCapacity=2048`，PASS。
- ChartTests Release：PASS。
- LogTests Release：PASS；实际生成带 UTC、线程和 Error 的 UTF-8 without BOM 日志。
- OfflineValidator：PASS；按活动目录的 AssetsPatch、DpPatches、本地新建 NoteFeatureSupport Release、SoflanSupport 顺序真实合并，输出 `artifacts\validation\Assembly-CSharp.docs-sync-validated.dll`。
- 文档一致性：17 个容量键和 6 个 SHL 记录均与源码常量对应；本地 Markdown 链接和 `git diff --check` 通过。
- 未启动游戏，未重建 Unity AssetBundle，也未重新运行外部 SoflanMarkerTests/SoflanLogTests。

以下是 2026-07-24 至 2026-07-26 的历史验证记录；可重复命令及各测试的准确范围见 [构建、验证与部署](Build_Test_Deployment.md)：

- CoreTests：PASS。覆盖精确小写单次尾解析、重复/未知/残缺标记、Mine/Yellow 互斥、Soflan 剩余文本保留、结果来源策略和物件池容量命令。
- ChartTests：PASS。覆盖字段位置、错误原因、三段嵌套连接 Slide、Yellow 分支/自然 EACH、SHL 常量与同键约束，并验证生成的 661 Note 全 Mine 谱。
- SoflanMarkerTests：PASS。历史外部项目覆盖 FixedSoflan、无 marker、重复 marker、非法 group 和非法 fixed speed；`!m`/`!y` 的现行严格组合规则由本仓库 CoreTests/ChartTests 负责。
- SoflanLogTests（Release）：PASS。实际写出带 `[ERROR]` 的 UTF-8 无 BOM `dpSoflanSupport.log`。
- LogTests（Release）：PASS。实际写出带 UTC/线程/ERROR 的 UTF-8 无 BOM 日志。
- AssetBundle 构建：PASS。Unity 2018.4.7f1 构建后重新打开资源，校验版本 TextAsset、Material 和 Shader。
- 嵌入资源：PASS。当前 Patch 包含 `NoteFeatureSupport.NoteFeatureVisuals`；源 AssetBundle 长度 `14096`，运行时校验 UnityFS bundle、版本 TextAsset、Material 和 Shader。SHL 资源另以 `NoteFeatureSupport.SHL_1.svg` 嵌入。
- Debug 构建：PASS，0 warning，0 error。
- Release 构建：PASS，0 warning，0 error。
- 四 patch 离线合并：PASS。使用目标 BepInEx MonoMod，按真实顺序合并 Assets/Dp/Mine/Soflan。
- IL 校验：PASS。确认精确私有尾解析、Mine 净化期间的 NotesReader/Soflan hook、内嵌资源、玩家/自动双通道、局部 AutoJudge 不写 SpecialAP、SetResult/FinishPlay、Hold 玩家触发锁、Slide 最终区域来源与单调进度、Mine→Soflan helper 重连、生命周期清理、视觉恢复、SHL 注册及热点 NoteCheck 无 Action/Func 分配。
- 2026-07-24 部署后合并输出当前保存在 `D:\sdez165_note_feature_support\artifacts\validation\Assembly-CSharp_all_patched_audio_deployed.dll`，SHA-256 `DF572AF5373C3B08E0AB5D7CA2C926A54FF58E4228082DCEB2FBA6F2E9409B34`。
- 合并输出仍保留一个 Cecil 未清理的、未使用的 `MonoMod` AssemblyRef；没有 Mine 类型或方法引用 MonoMod。目标 BepInEx core 本身也提供对应程序集，验证器对此只记录说明，不虚报为“完全无引用”。

全量测试谱由 `tools/NoteFeatureSupport.ChartGenerator` 使用目标 `MA2Record` 生成：

- 文件：`tests/charts/mine_full_111960_02.ma2`
- Note 数：661
- 类型数：19，包含 `BRHLD`、Break/EX、Touch/TouchHold、Star、Wifi 与 `CNS*` ConnectSlide。

## 2026-07-24 实机问题 1 修正

- 用户实机在进入 `music005001` 的 `GameProcess` 时，由游戏错误处理器捕获 `NullReferenceException`；顶层帧为 `Manager.NotesReader.loadMa2Main`，IL 偏移 `0x00000`。Windows 事件日志没有 `Sinmai.exe` 的原生 APPCRASH。
- 根因是 `mineTailMap` 原先使用实例字段初始化器。目标 MonoMod `20.5.21.5` 会复制新增字段定义，但不会把初始化器 IL 注入 `NotesReader` 的既有构造函数；合并结果在空字段上直接调用 `Dictionary.Clear()`。
- `mineTailMap` 已改为通过 `__MineGetTailMap()` 惰性创建并写回；`loadMa2Main` 和 `loadNote` 均先取得非空字典再使用。离线 IL 已确认入口顺序为 `call __MineGetTailMap`、保存局部变量、再 `callvirt Dictionary.Clear`。
- 当前旧 MonoMod 不会串联 Mine 与 Soflan 对 `NoteData.clear` 的两个包装。为避免加载顺序覆盖，Mine 三个元数据字段改由每次成功创建 Note 后的 `__MineApplyTailInfo` 完整覆盖；普通 Note 明确写入 `false/0/空字符串`，Mine Note 写入本次记录数据。
- OfflineValidator 已增加惰性初始化、禁止包装方法直接读取空字段，以及每次加载完整覆盖 Mine 元数据的合并后 IL 断言。
- Debug/Release 构建均为 0 warning、0 error；CoreTests、ChartTests、LogTests 均 PASS。使用当前 BepInEx 自带 MonoMod，按真实 `Assets/Dp/Mine/Soflan` 顺序的部署后离线合并 PASS。
- 部署 DLL SHA-256：`20C8CB3A9A09A24092A1CB786377AD92BE794432355CD22C0196375FCF2DDF30`；部署后合并输出 SHA-256：`D3B2250E2757BDB8B1135E64E9FFB46876563CCCC5F162BECE42C72E36D1741C`。
- 旧 Mine DLL/PDB 与崩溃运行产生的 DumpedAssemblies 已保存到 `F:\SDEZ_165\Package\BepInEx\backups\backup-NoteFeatureSupport-problem1-20260724-131725`。活动 `DumpedAssemblies\sinmai` 中的旧 `Assembly-CSharp.dll` 和 `UnityEngine.CoreModule.dll` 已移出，确保用户下次启动时重新合并。
- 按用户要求，助手没有启动游戏；问题 1 仍需用户实机进入任意谱面，确认不再出现 `loadMa2Main [0x00000]` 后才能标记为实机通过。

## 2026-07-24 Mine AutoPlay 行为修订

- 所有 Mine 物件改为玩家通道优先、原生 AutoPlay 通道随后执行；玩家通道的游戏时间增量为零，自动通道每帧只推进一次真实时间。
- Tap/Star/Break/Touch 由首次有效玩家输入或原生自动时点决定来源；Hold/BreakHold/TouchHold 的任何有效玩家交互都会锁定最终 MISS，但自动通道继续推进到尾部。
- SlideRoot 以最后必需区域完成来源结算并保持 `_hitIndex` 单调最大；Fan/Wifi 在三路最后必需区域完成时锁定玩家来源，自动完成仍按原生时间路径。
- Mine 局部 `AutoJudge` 直接返回 Critical，不写 `SpecialAP`；全局 AutoPlay 与普通物件行为不变。
- 目标 MonoMod 20.5.21.5 在 Mine 后加载 Soflan 时会覆盖部分同名包装。本次增加 PostProcessor，把 NoteBase、Break、Hold/BreakHold 及 Soflan Hold 专用 Execute 的最终调用链重连到唯一 Mine helper；验证器对该链路做硬断言。
- 自动 Critical 静默；玩家 MISS 在最终收尾只发一次反馈。Break/EXBreak Slide 的 MISS Judge 继续带原生 Break 标志。
- 音效边界增加硬约束：Tap/Break/Hold/Touch/TouchHold/Slide/Fan 的原生命中、头、Loop 和轨迹音效均由 Mine gate 拦截；`PlayMissSound` 只能从具有玩家来源证据的实时 MISS 路径进入。
- Debug/Release 构建均为 0 warning、0 error；CoreTests、ChartTests、LogTests 和真实 Assets/Dp/Mine/Soflan 顺序 OfflineValidator 均 PASS。
- 活动 Mine DLL SHA-256：`3E61DF62EB77137CAB35E6266661982127CA312A27D1D43670C7B44C9DDEDE79`；PDB SHA-256：`D9AF4C4EB7E0B56ED0AF0244F2DC092368D60A3C6BA1C2663D7405301FA24C3F`。
- 行为修订前版本备份：`F:\SDEZ_165\Package\BepInEx\backups\backup-NoteFeatureSupport-autoplay-20260724-233307`；音效策略收紧前版本备份：`F:\SDEZ_165\Package\BepInEx\backups\backup-NoteFeatureSupport-pre-audio-policy-20260724-235639`；部署后四 patch 合并验证输出 SHA-256：`DF572AF5373C3B08E0AB5D7CA2C926A54FF58E4228082DCEB2FBA6F2E9409B34`。
- 按用户要求没有启动游戏；全物件、同帧竞争、Hold 中途交互、Slide/Fan 最后区域和反馈仍需用户实机验收。

## 未执行的实机验收

用户明确要求助手不得自行启动游戏。`mai2.ini` 已恢复为测试前文件，当前值与备份的 SHA-256 均为 `D58119AFFAC1527F39F321EE38CE14E0268BBA632646FABD1DB8E7F138718F58`，且没有 `Sinmai`、`amdaemon` 或 `inject` 进程。因此以下项目保留为用户执行项：

- 普通谱面零回归与全物件 Mine 灰阶/纹理显示。
- Mine 自动 Critical、实体输入/DJAuto 玩家 MISS、Hold 任意有效交互锁定 MISS，以及单次 MISS 视觉/声音。
- Slide 头/本体、同头分支、连接链和 Fan/Wifi 最后区域来源及进度不回退。
- Track Skip、Ghost、Quick Retry、正常收尾。
- 1P/2P 独立结果和用户显示/音量设置。
- 多皮肤与对象池反复复用后的材质、颜色、alpha、enabled 恢复。
- 无效 Mine 与嵌入资源损坏/版本不匹配的游戏内加载失败 UI/日志。
- 密集谱暖机后的 GC 分配、层级扫描和帧耗时普通基线对照。

在上述矩阵由用户完成并保留日志/截图/性能数据前，项目状态应写作“已部署，离线验证通过，实机待验”，不能写作“完整完成”。
