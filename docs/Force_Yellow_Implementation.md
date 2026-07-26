# Force Yellow 游戏接入与验证记录

最后核对：2026-07-27 +08:00

状态：代码与自动化验证已完成；Release 候选已按目标机真实补丁顺序完成离线合并和 IL 校验。活动补丁部署与游戏实机视觉验收分别记录在本文末尾。

## 目标

让 MajdataEdit 导出的 Force Yellow 在 165 游戏中复用完整 EACH 黄色外观，同时保持真实 `isEach`、EACH 分组、判定、得分、音效和 Soflan 行为不变。

当前支持普通/EX Tap、Hold、Star、TouchTap、TouchHold、Slide/Wifi 和 ConnectSlide。Break/EX Break 不支持 Yellow；`!yh` 仅支持非 Connect 的根 Slide/Wifi 正文。SHL 的普通/EX/Connect 变体沿用同一 Slide 类型路径，Break/BX SHL 仍受 Yellow/Break 互斥约束，详见 [SHL Slide 支持](SHL_Slide_Support.md)。

目标环境：

- 游戏程序集：`F:\SDEZ_165\Package\Sinmai_Data\Managed\Assembly-CSharp.dll`
- 运行时 MonoMod：`F:\SDEZ_165\Package\BepInEx\core\MonoMod.dll`
- 活动补丁目录：`F:\SDEZ_165\Package\BepInEx\monomod`
- 实际加载顺序：AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport

## MA2 私有尾协议

私有标记只允许位于 MA2 Note 记录唯一的最终扩展字段：

| 标记 | 含义 |
| --- | --- |
| `!m` | 当前记录为 Mine |
| `!y` | 当前记录自身使用 Force Yellow 外观 |
| `!yh` | 当前 Slide/Wifi 分支的移动星使用 Force Yellow 外观；只写在分支首个正文记录 |

规范输出顺序为 `!m`、`!yh`、`!y`、`#...`。读取时顺序无关，但先匹配较长的 `!yh`。私有标记移除后，剩余文本原样交给原版和 SoflanSupport；本补丁不解析、校验或改写 `#groupFspeed`。

严格拒绝以下输入：

- 重复 `!m`、`!y` 或 `!yh`；
- 未知、残缺或大小写错误的 `!...`；
- 私有标记位于非 Note 记录、非最终字段或多个字段；
- `!m` 与任一 Yellow 标记共存；
- Break 与 Yellow 在同一 Slide 分支共存；
- 普通物件或连接续段使用 `!yh`；
- 可见首分支有 `!yh`，但对应静态星头没有 `!y`；
- Yellow ConnectSlide 没有所属根分支。

## Slide 分支语义

- `!y` 在普通物件或 `STR` 记录上控制该静态物件；在 Slide/Wifi 正文上只控制当前轨迹段。
- `!yh` 独立控制本分支移动星，不从共享静态星头推导，因此同头 `*` 的每个分支可以独立着色。
- 有头 Yellow 分支规范写出星头 `!y` 和首段 `!yh`；无头分支没有 `STR`，但首段仍可写 `!yh`。
- 连接续段不重复 `!yh`。轨迹 `!y` 逐段生效，接缝箭头按原版展开规则归前一段。
- 旧版 MA2 若只有可见星头 `!y` 而首分支缺少 `!yh`，读取器仅为第一个可见分支推导移动星 Yellow，并写一次兼容警告。旧版无头或同头后续分支丢失的状态无法恢复。
- 自然 EACH 的普通物件/可见星头会清除冗余 Force Yellow 状态；对应首分支 `!yh` 同步清除，轨迹段自身的 `!y` 保留。

## 运行时视觉

- Tap、Hold、Touch、TouchHold 和 Star 调用各自原生 `SetEach(true)`，复用主体、引导、EX 覆盖层及 Hold 动画素材，然后恢复真实逻辑 `EachFlag`。
- SlideRoot 分开选择移动星 Sprite 与每段箭头 Sprite；Wifi 分开选择三枚移动星与轨迹配色。
- 每次 `Initialize` 都从真实自然 EACH/普通状态重新建立视觉，避免对象池复用导致 Yellow 串色。
- 后加载 SoflanSupport 会覆盖 HoldNote 和 TouchNoteB 的外层 `Initialize` 包装。最终补丁在稳定保留的 `NoteBase.SetJudgeObject` 中按 `MonitorId + NoteIndex` 找回 `NoteData` 并重新应用 Yellow，保证该组合顺序下视觉不丢失。
- Yellow 与 Mine、Break 互斥，因此 Yellow 不改变 Mine 材质、判定来源或反馈状态机。

## 主要代码边界

- `MineTailParser.cs`：统一严格解析 `!m`、`!yh`、`!y`，保留 `#...` 其余文本。
- `NoteModifierChartLoader.cs`：记录位置、分支一致性、自然 EACH 规范化和旧谱警告。
- `Manager.NotesReader.Mine.mm.cs`：加载前净化、加载后绑定独立元数据，以及 Yellow/Mine 分支校验。
- `ForceYellowRuntime.cs`：运行时状态查询和 Soflan 后加载兜底查找。
- `Monitor.*.Mine.mm.cs`：普通物件、Slide 与 Wifi 的独立完整 EACH 视觉。
- `tools/NoteFeatureSupport.OfflineValidator`：真实顺序合并后的字段重连、调用链和视觉 IL 断言。

完整项目功能入口、构建命令与日志规则见 [文档总览](README.md) 和 [构建、验证与部署](Build_Test_Deployment.md)。

## 自动化验证

2026-07-27 按当前源码重新执行：

- Patch Debug/Release 构建：通过，均为 0 warning、0 error。
- CoreTests、ChartTests、LogTests Release：PASS。
- OfflineValidator：PASS；按 Assets/Dp/本地新建 NoteFeatureSupport/Soflan 的真实顺序合并，Force Yellow 字段、分支视觉和后加载 Soflan 兜底 IL 断言通过。输出 `artifacts\validation\Assembly-CSharp.docs-sync-validated.dll`，SHA-256 `0070A7C65FB55CB27966FECEC84F2BAB14DD406EE3A4B83CACF0B72FF9AA5AE5`。
- 未启动游戏；外部 SoflanMarkerTests/SoflanLogTests 与 Unity AssetBundle 未在本轮重跑。

2026-07-26 部署候选验证记录：

- Patch Debug 构建：通过，0 warning，0 error。
- Patch Release 构建：通过，0 warning，0 error；输出目录仅包含 `.mm.dll` 与 `.pdb`。
- CoreTests Release：PASS；包含严格尾解析与目标机对象池问题谱命令验证。
- ChartTests Release：PASS；包含 661 Note 全 Mine 谱、`!yh` 合法位置、同头分支隔离、自然 EACH、旧谱推导和冲突拒绝。
- LogTests Release：PASS；日志为 UTF-8 without BOM。
- SoflanMarkerTests Release、SoflanLogTests Release：PASS。
- OfflineValidator：PASS；使用目标 BepInEx MonoMod，按 Assets/Dp/NoteFeatureSupport/Soflan 顺序合并。

2026-07-26 已部署的 Release 候选：

- DLL：`105472` bytes，SHA-256 `9FF80B4DA784EC7A8A72FCB091EAB8BBF29D621716694896A73DFECC2B470CD2`
- PDB：`32372` bytes，SHA-256 `3BC9118BD1CAB0CD430806A98F158285E6CCB9FA1FA1DFC97609375441ADDBA5`
- 四补丁合并候选：`20741120` bytes；仓库当前保留文件 `artifacts\validation\Assembly-CSharp_force_yellow_candidate.dll` 的 SHA-256 为 `CDBF97C581C84DFD7DC1167326A0194FAE004B10C2BF54A8CF2AA510883B2BC2`

## 部署与实机验收

2026-07-26 已执行部署：

- 备份目录：`F:\SDEZ_165\Package\BepInEx\backups\backup-NoteFeatureSupport-forceyellow-20260726-154324`，含替换前的活动 `Assembly-CSharp.NoteFeatureSupport.mm.dll`/`.pdb` 与 `DumpedAssemblies\sinmai` 全部旧缓存。
- 活动补丁：`F:\SDEZ_165\Package\BepInEx\monomod\Assembly-CSharp.NoteFeatureSupport.mm.dll` 已替换为上述 Release 候选，部署后 SHA-256 与本文“Release 候选”记录逐字节一致（DLL `9FF80B4D...`，PDB `3BC9118B...`）。
- `DumpedAssemblies\sinmai` 已清空，下次启动由 BepInEx 按 AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport 顺序重新合并。
- 助手不启动游戏。

仍需用户实机确认：

- 普通、EX、Hold 按下/松开、Touch、TouchHold 与独立 Star 的完整 Yellow 外观；
- 有头、无头、连接、同头 `*` 与 Wifi 的静态星头、移动星、逐段轨迹独立组合；
- 自然 EACH、对象池反复复用、Quick Retry、1P/2P 和多皮肤零回归；
- `dpNoteFeatureSupport.log` 中没有加载拒绝或运行时异常，旧谱兼容场景只出现预期警告。
