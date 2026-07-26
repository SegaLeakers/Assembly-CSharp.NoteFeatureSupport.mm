# NoteFeatureSupport

NoteFeatureSupport 是面向目标游戏的 `Assembly-CSharp` MonoMod 补丁，为游戏补充 Mine、Force Yellow、SHL Slide 和可配置物件池容量。

目标环境为 `.NET Framework 4.7.2`、BepInEx/MonoMod.Loader。Mine 视觉和 SHL 路径资源已经嵌入补丁 DLL，无需额外复制资源文件。

## 主要功能

### Mine

在 MA2 Note 记录的最终扩展字段中加入 `!m`，即可把该物件标记为 Mine：

```text
NMTAP	4	0	1	!m
NMHLD	4	96	2	192	!m
```

- Mine 使用灰阶纹理材质，与普通物件、EACH 和 Break 外观区分。
- Mine 始终运行内部原生 AutoPlay 通道：自动完成得到 `Critical`，玩家有效触发得到 `TooLate`（MISS）。
- Hold/TouchHold 只要出现过一次有效玩家交互，最终结果就锁定为 MISS。
- Slide、ConnectSlide 和 Wifi 按最后必需区域的完成来源结算。
- Mine 不进入普通 EACH、EachLine 或 Touch Group。
- Star 头和 Slide 本体是独立物件；ConnectSlide 的根段和全部连接段必须使用一致的 Mine 状态。

完整行为见 [Mine 实施记录](docs/Mine_Implementation_Plan.md) 和 [Mine AutoPlay 行为契约](docs/Mine_AutoPlay_Behavior_Contract.md)。

### Force Yellow

Force Yellow 复用游戏原生的完整 EACH 黄色外观，但不修改真实 `isEach`、EACH 分组、判定、得分、时序或 Soflan：

| 标记 | 作用 |
| --- | --- |
| `!y` | 当前普通物件或当前 Slide 轨迹段显示为黄色 |
| `!yh` | 当前根 Slide/Wifi 分支的移动星显示为黄色 |

示例：

```text
NMTAP	4	0	1	!y
NMSTR	5	0	2	!y
NMSI_	5	0	2	96	192	6	!yh!y
```

`!yh` 只能写在非 Connect 的根 Slide/Wifi 正文记录。Break/EX Break 不支持 Force Yellow，Mine 也不能与 `!y` 或 `!yh` 共存。

完整规则见 [Force Yellow 实施记录](docs/Force_Yellow_Implementation.md)。

### SHL Slide

项目新增同键折返 Slide：路径从外圈进入中心，再返回原起始键位。

支持以下 MA2 记录：

```text
SHL  NMSHL  BRSHL  EXSHL  BXSHL  CNSHL
```

SHL 使用普通 Slide 的参数格式，并要求 `start == end`：

```text
NMSTR	4	0	2
NMSHL	4	0	2	96	192	2
```

SHL 可以与 Mine、Force Yellow 和 Soflan 尾字段组合，但仍需满足各自的互斥和连接链规则。详细说明见 [SHL Slide 支持](docs/SHL_Slide_Support.md)。

### 物件池扩容

可以提高 Note、Slide、箭头、Judge 和 Guide 的预分配数量，避免高密度或超长连接 Slide 谱面耗尽原版固定池。

配置支持两种来源：

```text
谱面中的有效容量命令 > mai2.ini [Patches] > 原版默认值
```

该功能只在创建物件池时预分配，不会在游玩过程中动态扩容，也不会自动计算谱面峰值。

## 安装

1. 构建或取得 `Assembly-CSharp.NoteFeatureSupport.mm.dll` 和对应 PDB。
2. 将 DLL/PDB 放入游戏的 `BepInEx\monomod` 目录。
3. 清理 `BepInEx\DumpedAssemblies\game` 中的旧合并缓存。
4. 启动游戏，让 MonoMod.Loader 重新生成合并程序集。

本项目已按以下组合顺序进行离线验证：

```text
AssetsPatch -> DpPatches -> NoteFeatureSupport -> SoflanSupport
```

目标游戏版本或其他补丁改变 `Assembly-CSharp` 的枚举、方法签名或私有字段时，需要重新执行离线合并验证。

## MA2 私有尾字段规则

- `!m`、`!y`、`!yh` 必须使用精确小写。
- 标记只能出现在 MA2 Note 记录唯一的最终 Tab 字段。
- 标记顺序不影响解析，移除私有标记后的其余文本会原样交给后序补丁。
- 可与 `#groupFspeed` 等 Soflan 文本共用最终字段。
- 重复、未知、残缺、大小写错误或放错字段的私有标记会拒绝当前谱面/难度，并写入日志。

## 可配置选项

### 全局配置

在游戏工作目录的 `mai2.ini` 中加入或修改 `[Patches]`：

```ini
[Patches]
SlideObjectPoolCapacity=32
SlideJudgeObjectPoolCapacity=32
ArrowObjectPoolCapacity=2048
BreakArrowObjectPoolCapacity=2048
```

### 谱面级配置

也可以在 MA2 文件中使用两个以单个 Tab 分隔的字段。推荐放在文件头部：

```text
SlideObjectPoolCapacity	32
SlideJudgeObjectPoolCapacity	32
ArrowObjectPoolCapacity	2048
```

键名大小写敏感；重复键使用最后一个有效值。低于原版容量的值会被钳制到原版值，过大的值则可能增加初始化耗时和内存占用。

| 选项 | 默认值 | 控制对象 |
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
| `SlideObjectPoolCapacity` | 24 | 非 Fan SlideRoot |
| `FanSlideObjectPoolCapacity` | 4 | Fan/Wifi |
| `SlideJudgeObjectPoolCapacity` | 16 | SlideJudge |
| `ArrowObjectPoolCapacity` | 640 | 普通 Slide 箭头 |
| `BreakArrowObjectPoolCapacity` | 640 | Break Slide 箭头 |
| `GuideObjectPoolCapacity` | 128 | NoteGuide |
| `BarGuideObjectPoolCapacity` | 12 | BarGuide |

完整解析规则和容量选择建议见 [物件池容量配置](docs/Object_Pool_Capacity.md)。

## 构建

```powershell
dotnet build .\Assembly-CSharp.NoteFeatureSupport.mm.csproj -c Release
```

Release 输出位于：

```text
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.dll
bin\Release\Assembly-CSharp.NoteFeatureSupport.mm.pdb
```

项目使用 [Directory.Build.props](Directory.Build.props) 中的通用路径变量，公开默认根目录为 `F:\yourGame`：

| MSBuild 属性 | 默认值 |
| --- | --- |
| `GameRoot` | `F:\yourGame` |
| `GameManagedDir` | `$(GameRoot)\Package\Game_Data\Managed` |
| `BepInExCoreDir` | `$(GameRoot)\Package\BepInEx\core` |

本机目录不同时，可通过环境变量或 `-p:GameRoot=...`、`-p:GameManagedDir=...`、`-p:BepInExCoreDir=...` 覆盖，不要把真实路径提交到仓库。目标游戏版本不同也需要重新执行离线验证。

完整测试、AssetBundle 重建和 OfflineValidator 命令见 [构建、验证与部署](docs/Build_Test_Deployment.md)。

## 日志

运行时诊断写入：

```text
dpNoteFeatureSupport.log
```

日志使用 UTF-8 without BOM。谱面私有标记、Mine 资源、SHL 注册或容量命令错误在 Release 构建中也会记录。

更多实现和历史记录见 [docs 文档总览](docs/README.md)。
