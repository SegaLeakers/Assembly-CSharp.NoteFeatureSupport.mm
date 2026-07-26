# SHL Slide 支持

最后更新：2026-07-27 +08:00

状态：源码、嵌入资源、ChartTests 契约和 OfflineValidator IL 断言已接入；游戏实机轨迹、判定区域、镜像和组合谱面仍需用户验收。

## 功能定义

SHL 是起点与终点位于同一键位、路径从外圈折入中心再返回起点的 Slide。补丁把它作为第 15 种 `SlideType` 注册到 1.65 游戏中，不替换已有 14 种轨迹。

当前 MA2 记录扩展如下：

| 记录 | 数值 | 语义 | 内部 Note 类别 |
| --- | ---: | --- | ---: |
| `SHL` | 143 | 通用 SHL Slide 记录 | 5 |
| `NMSHL` | 144 | 普通 SHL Slide | 5 |
| `BRSHL` | 145 | Break SHL Slide | 14 |
| `EXSHL` | 146 | EX SHL Slide | 15 |
| `BXSHL` | 147 | EX Break SHL Slide | 16 |
| `CNSHL` | 148 | Connect SHL Slide | 18 |
| `End` | 149 | MA2 记录枚举末端，不是可用记录 | - |

同时新增 `SlideType.Slide_SHL = 14`，并把 `Slide_MAX` 从 14 调整为 15。

## MA2 写法

SHL 使用与其他 Slide 相同的 7 个整数参数和可选最终扩展字段：

```text
NMSHL	bar	grid	start	wait	duration	end
NMSHL	bar	grid	start	wait	duration	end	!m#groupFspeed
```

其中 `start` 和 `end` 必须都是十进制 32 位整数并且相等。例如：

```text
NMSTR	4	0	2
NMSHL	4	0	2	96	192	2
```

NoteFeatureSupport 只额外检查“可解析且相等”，不单独增加键位范围、时间或连接关系规则；这些继续由原版 MA2/Slide 加载路径处理。

加载器拒绝以下输入：

- `start` 或 `end` 不是整数；
- `start != end`；
- 含 SHL 的谱面加载时，内嵌 SVG 不存在、为空或结构不合法；
- `SlideManager` 注册锚点不兼容，或此前注册已经失败。

错误格式为：

```text
[SHL] chart rejected: path=<谱面>, record=<1-based 序号>, type=<记录>, reason=<原因>
```

资源或注册失败使用 `record=0, type=RESOURCE`。拒绝只影响当前谱面/难度，错误同时写入 `dpNoteFeatureSupport.log` 和 Unity Error。

## 轨迹与判定区域

轨迹资源为 `assets/SHL/SHL_1.svg`，以 `NoteFeatureSupport.SHL_1.svg` 嵌入 patch DLL。运行时只针对文件名为 `SHL_1.svg` 的请求改用程序集资源流；其他 Slide SVG 仍走原版文件读取。

SVG 必须包含且仅包含一条 `polyline`，当前几何为：

```text
723.733,96.43 540,540 723.733,96.43
```

以 1 号位为基准的必需判定序列为：

```text
A1 -> B1 -> C1/C2 -> B1 -> A1
```

其余起始键位由原版 Slide 旋转机制生成。`CreateHitAreas()` 只为基准方向注册数据，其余七个方向保留空列表，与原版 `SlideManager.AddHitArea` 的旋转展开方式一致。

## 运行时接入

MonoMod PostProcessor 在合并阶段完成以下修改：

1. 向 `Ma2fileRecordID.Def` 和记录元数据数组追加六种 SHL 记录，并扩展 `findID`、`clamp`、`getClampValue`、`isValid` 的末端范围。
2. 向 `SlideType` 追加 `Slide_SHL`。
3. 将 `SlideManager.loadXML()` 中唯一的 `File.Exists(string)` 和 `XmlDocument.Load(string)` 调用重连到嵌入资源适配器。
4. 在 `SlideManager` 无参构造结束前调用 `ShlSlideManagerSupport.Register()`，把一组路径数据和判定区域追加到原有 14 个槽位之后。
5. 镜像转换遇到 `Slide_SHL` 时保持类型不变；由于起终点相同，方向仍由起始键位的原版旋转处理。

注册前要求路径列表和判定区域列表都恰好为 14 项。任何反射锚点、构造签名、列表数量或追加结果不符合预期时，补丁回滚本次追加并只记录一次禁用错误，避免留下半注册状态。

## 与其他功能组合

- SHL 记录仍属于 MA2 Note，可使用最终扩展字段。
- `!m` 继续按 Mine 的整条 Slide/ConnectSlide 一致性规则工作。
- 普通和 EX SHL 可按 Force Yellow 的 Slide 分支规则使用 `!y`/`!yh`；Break/BX SHL 与 Yellow 互斥。
- `#groupFspeed` 等剩余尾字段由 SoflanSupport 处理，NoteFeatureSupport 不解释其值。
- `CNSHL` 必须由原版连接关系归属到根 Slide；孤立或修饰状态冲突仍会在相应 Mine/Yellow 校验阶段被拒绝。

上述组合来自共享加载和类型路径；当前自动化验证分别覆盖 SHL 注册契约与 Mine/Yellow 分支契约。SHL 与每种私有修饰的完整组合仍属于实机回归矩阵。

## 资源与部署

SHL SVG 通过主项目的 `EmbeddedResource` 项随 `.mm.dll` 构建，不需要在游戏目录单独部署 `SHL_1.svg`。若只复制 DLL 而使用不匹配的旧 PDB，不影响运行，但会降低诊断可读性；推荐 DLL/PDB 成对部署并清理 BepInEx 的已合并缓存。

构建和离线合并命令见 [构建、验证与部署](Build_Test_Deployment.md)。

## 验收矩阵

- 六种 MA2 记录均能加载，非法起终点能干净拒绝并记录准确行号。
- 1 到 8 号位的路径均为“外圈 -> 中心 -> 原位”，没有方向错位。
- 判定按 `A -> B -> C -> B -> A` 推进，中心 `C1/C2` 均可接受。
- 有头、无头、Connect、多分支、镜像与不同 Slide Design 显示正确。
- 普通、Break、EX、EX Break 的视觉、计分和反馈沿用对应基础 Slide。
- 与 Mine、Force Yellow、Soflan 和对象池扩容组合时无状态串扰。
- Quick Retry、1P/2P 与反复对象池复用无残留。
