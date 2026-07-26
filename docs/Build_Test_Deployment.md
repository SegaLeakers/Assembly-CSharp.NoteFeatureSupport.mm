# 构建、验证与部署

最后更新：2026-07-27 +08:00

本文记录当前仓库可重复执行的维护流程。命令默认在仓库根目录以 PowerShell 运行。

## 环境要求

- Windows PowerShell。
- 可构建 `net472` 和 `net8.0` 项目的 .NET SDK，以及 .NET Framework 4.7.2 targeting pack。
- 目标游戏程序集的公开示例位置为 `F:\yourGame\Package\Game_Data\Managed`。
- BepInEx 的 MonoMod/Cecil 依赖的公开示例位置为 `F:\yourGame\Package\BepInEx\core`。
- 仅在重建 Mine 视觉资源时需要 Unity `2018.4.7f1`，默认路径为 `C:\Program Files\Unity\Editor\Unity.exe`。

所有项目从仓库根目录的 `Directory.Build.props` 读取 `GameRoot`、`GameManagedDir` 和 `BepInExCoreDir`。公开默认值使用 `F:\yourGame`；本机目录不同时，通过环境变量或 MSBuild `-p:` 参数覆盖，不要把真实路径写回受版本控制的文件。更换目标程序集后仍须重新运行离线验证，不能只让编译器找到任意同名 DLL。

## 构建 Patch

Debug：

```powershell
dotnet build .\Assembly-CSharp.NoteFeatureSupport.mm.csproj -c Debug
```

Release：

```powershell
dotnet build .\Assembly-CSharp.NoteFeatureSupport.mm.csproj -c Release
```

输出为：

```text
bin\Debug\Assembly-CSharp.NoteFeatureSupport.mm.dll
bin\Debug\Assembly-CSharp.NoteFeatureSupport.mm.pdb
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.dll
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.pdb
```

`CopyLocalLockFileAssemblies=false`，因此输出目录不会复制游戏、Unity、MonoMod 或 Cecil 依赖。`tests`、`tools`、`assets` 和 `build` 已从 patch 的编译项中排除。

主 DLL 内嵌两个运行时资源：

- `dist\NoteFeatureSupport\notefeaturevisuals` -> `NoteFeatureSupport.NoteFeatureVisuals`
- `assets\SHL\SHL_1.svg` -> `NoteFeatureSupport.SHL_1.svg`

## 重建 Mine 视觉资源

仅在修改 shader、材质参数或 bundle 版本时执行：

```powershell
.\build\Build-MineVisualBundle.ps1
```

自定义 Unity 或输出路径：

```powershell
.\build\Build-MineVisualBundle.ps1 `
  -UnityPath 'C:\yourUnity\Editor\Unity.exe' `
  -OutputDirectory '.\dist\NoteFeatureSupport'
```

脚本在系统临时目录创建最小 Unity 工程，导入 `MineSpriteEffect.shader`，生成 `MineSpriteMaterial` 和版本文本，以 `StandaloneWindows64`、ChunkBasedCompression 和 StrictMode 构建 `notefeaturevisuals`，然后重新打开 bundle 校验资源名与版本。临时工程会在下次构建前清除；不要把 `-OutputDirectory` 指向游戏目录。

资源版本由以下两处共同约束，修改时必须同步：

- `MineVisual.cs` 的 `BundleVersion`
- `assets\MineVisuals\Editor\NoteFeatureSupportBundleBuilder.cs` 的 `Version`

重新生成 bundle 后必须重建 patch DLL，内嵌资源才会更新。

## 自动化测试

核心纯逻辑测试：

```powershell
dotnet run --project .\tests\NoteFeatureSupport.CoreTests\NoteFeatureSupport.CoreTests.csproj -c Release
```

该项目覆盖私有尾标记、Mine 结果策略和物件池容量命令。可选地把一张 MA2 作为第一个参数，额外确认其中存在预期的 `ArrowObjectPoolCapacity=2048`：

```powershell
dotnet run --project .\tests\NoteFeatureSupport.CoreTests\NoteFeatureSupport.CoreTests.csproj -c Release -- 'F:\yourGame\charts\chart.ma2'
```

谱面结构测试：

```powershell
dotnet run --project .\tests\NoteFeatureSupport.ChartTests\NoteFeatureSupport.ChartTests.csproj -c Release
```

覆盖 Mine/Yellow 记录位置、连接链、自然 EACH、旧 Yellow 兼容和 SHL 常量/同键约束。该项目引用目标 `Assembly-CSharp.dll`，必须使用与目标游戏兼容的文件。

日志测试：

```powershell
dotnet run --project .\tests\NoteFeatureSupport.LogTests\NoteFeatureSupport.LogTests.csproj -c Release
```

测试会等待后台写线程并验证 `dpNoteFeatureSupport.log` 的 Error、UTC 时间、线程 ID 和 UTF-8 without BOM。日志文件属于生成物，不应提交。

## 谱面生成工具

`NoteFeatureSupport.ChartGenerator` 把输入 MA2 的每一条 Note 记录转换为 Mine 测试记录：

```powershell
dotnet run --project .\tools\NoteFeatureSupport.ChartGenerator\NoteFeatureSupport.ChartGenerator.csproj -c Release -- `
  '.\input.ma2' '.\output.mine.ma2'
```

工具在缺少尾字段时追加 `!m`，已有尾字段时把 `!m` 前置；已经包含精确 `!m` 或字段数量异常时失败。输出使用 UTF-8 without BOM，并打印各 Note 类型数量。它不会替代游戏端的连接链、Yellow、SHL 或资源校验，生成后仍应运行 ChartTests/实机检查。

## 离线合并验证

先构建验证器：

```powershell
dotnet build .\tools\NoteFeatureSupport.OfflineValidator\NoteFeatureSupport.OfflineValidator.csproj -c Release
```

调用格式：

```text
NoteFeatureSupport.OfflineValidator <target.dll> <output.dll> <patch1.mm.dll> [patch2.mm.dll ...]
```

只验证本 patch：

```powershell
dotnet run --project .\tools\NoteFeatureSupport.OfflineValidator\NoteFeatureSupport.OfflineValidator.csproj -c Release -- `
  'F:\yourGame\Package\Game_Data\Managed\Assembly-CSharp.dll' `
  '.\artifacts\validation\Assembly-CSharp.NoteFeatureSupport.current.dll' `
  '.\bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.dll'
```

验证实际组合时，把 patch 按加载顺序继续追加：AssetsPatch、DpPatches、NoteFeatureSupport、SoflanSupport。顺序是行为的一部分，尤其影响 Mine 与 Soflan 的同名包装重连。

验证器会真实运行 MonoMod 合并并检查：

- patch 类型已消除且目标程序集可重新读取；
- Mine/Yellow 字段、解析器、双判定通道、结果转换、反馈抑制、生命周期和视觉资源；
- 后序 Soflan 包装仍进入 Mine helper；
- SHL 枚举、记录元数据、嵌入 SVG、`SlideManager` 注册和 XML 调用重连；
- 热点 `NoteCheck` 没有新增委托分配。

它不启动游戏，也不替代 Unity 渲染、输入、音频、物件池峰值和实机性能验收。

## 部署

构建和离线验证通过后，将以下文件成对部署到活动 monomod 目录：

```text
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.dll
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.pdb
```

目标位置通常为：

```text
F:\yourGame\Package\BepInEx\monomod
```

部署前应备份当前活动 DLL/PDB。替换后清除或移走 `BepInEx\DumpedAssemblies\game` 中的旧合并缓存，使下次启动重新应用全部 patch。不要把备份 DLL 留在活动 `monomod` 根目录，也不需要单独复制 `notefeaturevisuals` 或 `SHL_1.svg`。

本仓库的自动化流程不启动游戏。最终验收由用户在目标机执行，并保留日志、截图以及必要的性能数据。

## 日志与诊断

运行时日志文件：

```text
dpNoteFeatureSupport.log
```

`PatchLog` 使用后台线程和最多 128 条的批次追加 UTF-8 without BOM 文本。每行包含 UTC ISO-8601 时间、托管线程 ID 和 `INFO`/`ERROR`：

```text
[2026-07-27T00:00:00.0000000Z][Thread: 1][ERROR] [SHL] chart rejected: ...
```

级别行为：

- `Error`：Debug/Release 都写文件，并尝试转发 `UnityEngine.Debug.LogError`。
- `ErrorOnce`：同一进程内按 key 只记录一次 Error，用于资源和注册故障。
- `Warning`：Debug/Release 都入队为带 `[WARN]` 文本的 INFO 行，并转发 Unity Warning。
- `WriteLine`：带 `[Conditional("DEBUG")]`，Release 调用点会被编译器移除。

进程首次使用日志类时，后台线程会尝试删除旧日志。文件删除或追加异常会被吞掉，以免诊断系统中断游戏；因此“没有日志文件”不能单独证明没有错误，还应检查目录写权限和 Unity/BepInEx 日志。

常见前缀：

| 前缀 | 含义 |
| --- | --- |
| `[NoteModifier]` | 私有尾字段位置、语法或组合错误 |
| `[Mine]` | Mine 结构、资源或运行时边界 |
| `[Yellow]` | 旧谱兼容推导警告 |
| `[SHL]` | SHL 记录、资源或注册错误 |
| `[Pool]` | 容量命令、读取或建池诊断 |
