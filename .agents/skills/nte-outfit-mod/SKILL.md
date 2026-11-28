---
name: nte-outfit-mod
description: 制作/修改/排查 NTE（Neverness To Everness / 异环）角色服装 mod（IoStore .utoc/.ucas/.pak）。当用户要"给某个角色换服装/改模型/去掉某个部件/做一个新 mod"、要"改游戏模型/贴图/材质/自定义材质/换贴图"、要"手工改模型/编辑 Blender 工程"、或报告"mod 装了不生效/游戏闪退/模型趴在地上/T-pose/变黑/灰白格子/身体消失/衣服穿模/头饰颜色不对"时使用。也适用于任何 UE5.6 IoStore 资产替换类的排障（AssetEditor cook → retoc 打包 → 游戏内验证）。
---

# NTE 服装 Mod 制作与排障

这是一套在「异环 (NTE)」上做角色服装替换 mod 的实战流程。游戏本体基于 UE 5.6.1（官方分支有定制，
但 **mod 侧用官方 5.6.1 cook 就够**，只是版本号要按坑 3 处理），mod 通过 IoStore 容器
（`.utoc` + `.ucas` + 一个 347 字节 `.pak` 存根）在 `AuroraMods` 下被加载器（Everlight）挂载。

核心结论先看：**90% 的"不生效/闪退/姿势错"都来自下面 6 个坑**——遇到问题直接跳到 `references/pitfalls.md` 的决策树：

1. 容器缺 `.pak` 存根 → 游戏根本不挂载（表现：装了什么都没发生，或闪退后回退本体服装）
   （另一种"装了没反应"：没装极光管理器 Aurora，游戏目录里连 `AuroraMods\` 都没有）
2. 容器命名没有 `_999_P` 优先级 → 被热更包 `PatchPaks`（`pakchunkN-Windows_0_P.utoc`）覆盖
3. cook 的版本号与目标不符 → **不带 morph**：versioned / `-unversioned` 都能用；**带 morph**：必须 `-unversioned`，
   versioned 会在加载界面 `EXCEPTION_ACCESS_VIOLATION` 闪退（故障指令落在 `VCRUNTIME140`，即 memcpy 越界）
4. 带 morph 的网格骨骼变成 36x 根 → Armature 的 `NodeAttribute`(Null) 没删对 → T-pose + 表情全死
   （正确做法见「带 morph 三步法」第 2 步；删整个 Model 那种老办法会让 morph 位移放大 100× 炸开）
5. 网格坐标系是 Y-up（FBX 导入转角没做）→ 模型趴在地上、蒙皮扭曲
6. 网格 `Skeleton` 没指向游戏共享骨架 → 能显示但永远 T-pose

## 端到端清单（照这个顺序走，一步不落就是个完整 mod）

| # | 步骤 | 小节 / 参考 |
|---|---|---|
| 0 | 侦察目标资产（槽位、槽数、morph、骨架、LOD、包版本） | A / `references/commands.md` |
| 1 | 网格准备（上游模型对齐、权重复制、材质槽对齐） | B |
| 2 | 需要表情 → 形态键白名单 + 稀疏化 | 「带 morph 三步法」第 1 步 |
| 3 | FBX 后处理（无 morph 删 Null；有 morph 只删 NodeAttribute） | 三步法第 2 步 |
| 4 | UE 导入（旋转/单位按上面那张表选）+ 绑共享骨架 + MIC | C |
| 5 | Cook（版本号按 morph 选） | D |
| 6 | 打包（retoc + 347B `.pak` 存根 + `_999_P`） | E |
| 7 | 安装到 `AuroraMods` + 开关 | F |
| 8 | 进游戏前自检三连 | 三步法末尾 |
| 9 | 交付（`mod.json` + 安装说明 + 回滚包） | 「交付物」 |

## 换槽位速查（哪个槽位能用）

明音凛（057_Akane）实测：**fashion1 只有 324 骨，与我们网格的 360 骨只共享 92 根**；fashion2/3/4/5/6/nighty 全是 360 骨、100% 共享 → 换槽位选这几个零风险。
换槽位只需改三处：导入的目标路径、绑定的骨架路径、`DefaultGame.ini` 的 cook 目录；材质槽数量不同不影响显示（实测 9 槽放 10/11 槽位正常）。
同一槽位只能有一个 mod 生效——先检查 `AuroraMods` 里是否有别的 mod 覆盖同一个 `*_skin` 资产。

## 模型来源建议（非流水线职责）

本流程聚焦于**拿到服装网格之后**的绑定、Morph、材质、UE Cook、IoStore 打包与排障，不绑定特定建模方式。上游服装模型建议按品类选择：

- **布料/裙装/上衣**：推荐使用 Marvelous Designer（MD）基于裸模人台制作，或 Blender 手工建模；
- **硬表面/鞋靴/饰品**：推荐使用 Blender 手工建模或适配现成高精素材；
- **快速原型**：可借助 Tripo / Meshy 等 AI 3D 工具生成初稿，但导入流水线前需先在 Blender 中清理碎片（焊接、填洞、重拓扑）并校准尺度与朝向。

**通用原则：只改服装，不动身体。** 优先通过外推服装顶点和调整权重解决穿插，尽量不要内收或删除身体顶点，避免引发胸口空洞或四肢变形。

## 贴图复用与"不覆盖原版"技巧

想复用别人的贴图但不想覆盖游戏原贴图（会连带改坏同目录的其它服装）：

- cooked 贴图包内只有纯 ASCII 的名称/路径字符串，且**包内 `PackageName` 常为空**；
- 若新名字与原名字**长度相同**（如 `fashion3`→`fashion2`），可以直接**字节级等长替换**把包重定位到别的目录；
- 但编辑器**读不了**这种 cooked 包（日志："包含有当前版本不支持的烘焙数据"，改 `bAllowCookedDataInEditor`/CVar 都无效）；
  所以做法是：先在工程里导入一张**同名占位贴图**让 MIC 能建引用并 cook，打包时再用改名后的作者贴图**替换占位贴图的产物**；
- 替换必须用字节数组操作（`ASCII.GetString`→`GetBytes` 会把 >0x7F 的字节变成 `?`，直接损坏文件头，表现为 retoc `Package file magic mismatch`）。

## 适用环境速查

游戏与工具路径（**本机示例**；换机器只改 `references/commands.md` 顶部的变量）：

| 用途 | 路径 |
|---|---|
| 游戏根 | `G:\Neverness To Everness` |
| mod 安装目录 | `G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks\AuroraMods\<AU GRP - 角色>\<mod名>\` |
| 热更新容器（优先级高） | `...\HT\Content\PatchPaks\`（`*_0_P.utoc`） |
| 基础容器 | `...\HT\Content\Paks\`（`pakchunk0..N`、`global.utoc`） |
| CN AES key | `0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7` |

工程侧工具（本机为 `D:\project\mod\tools\`；`retoc` 与 `meshverify` / `exportmap` / `morphprobe`
的源码已随本 skill 放在 `scripts/tools/`）：

| 工具 | 作用 |
|---|---|
| `retoc.exe` | IoStore 读写：`list --path` / `info` / `to-zen` / `to-legacy`（读容器需 `-a <key>`） |
| `NTE-UE5.6-custom\Engine\Binaries\Win64\UnrealEditor-Cmd.exe` | 无界面编辑器：导入、修资产、`-run=Cook` |
| `blender\blender-4.5.16-windows-x64\blender.exe` | 网格编辑、渲染验证、FBX/PSK 转换 |
| `meshverify`（CUE4Parse，自建） | `slots` 材质槽/形态键、`mat` 槽位→材质路径、`dump` 属性、`render` LOD/顶点、`poses` 骨骼绑定姿势、`validate` 索引/权重/坐标轴检查、`ver` 包版本、`raw` 导出原始块 |
| `exportmap`（UAssetAPI，自建） | 读 **cook 后 uasset 的导入表**（`IMP[n]` 路径），确认网格到底引用了哪些外部资产 |

## 工作流程（分阶段，每阶段都有可验证的产物）

详细命令模板见 `references/commands.md`，脚本清单见 `references/pipeline.md`。

### A. 侦察：先搞清楚"游戏里那套资产长什么样"

永远不要凭猜测做资产。先查清目标槽位的**真实结构**：

1. 找到目标资产的虚拟路径（`retoc -a <key> list <utoc> --path`），注意搜 **Paks 和 PatchPaks 两个目录**——很多新服装在 `PatchPaks` 里，优先级比普通 mod 高。
2. 用 `meshverify slots / mat / render / dump / poses` 记录目标的：材质槽数量+名称+真实材质路径、形态键数量+顺序、LOD 数、各 LOD 段数、骨骼数、`Skeleton` 引用、`PostProcessAnimBlueprint`、包版本。
3. 用 `exportmap <cooked uasset>` 看**导入表**：这是判断"引用哪个骨架/材质/ABP"的唯一可靠方式（CUE4Parse 解析不到时会显示 `-23` 之类的未解析索引，别误判成 null）。
4. 找一个**游戏内确认可用**的同类 mod 作参考（`AuroraMods` 里正在生效的最好），把它的容器与你的逐项对比。

### B. 网格准备（Blender）

- 坐标：Blender 侧用 UE 约定（Z 轴朝上、单位 cm）。从 PSKX 导入最省事（骨架/权重/UV/形态键都是游戏原生约定）。
- 形态键：**要表情就走「带 morph 三步法」**（已实战打通，可交付）；不需要表情时不导入 morph 更省心。
- 材质槽：数量与顺序要和你打算引用的游戏资产对齐；每个槽的名字/路径最终要能落到游戏里真实存在的材质资产上（用占位 MIC 资产占住同名路径，cook 时不打包它，游戏就会解析到自己的同名资产）。
- FBX 导出：`add_leaf_bones=False`、`axis_forward='-Z'`、`axis_up='Y'`；
  不带 morph → `armature_nodetype='NULL'`，之后删掉 UE 不认的 Armature Null 节点；
  带 morph → `armature_nodetype='ROOT'`，只删 `NodeAttribute`、保留 Model（见三步法第 2 步），**不要**走 `edit_fbx_json.py` 的整体 JSON 往返。

### C. UE 导入（无界面 Python 脚本）

用一个 `ImportXxx.py` 通过 `-run=pythonscript` 执行，关键设置：

**导入参数按"带不带 morph"分两套，混用必挂：**

| 场景 | import_morph_targets | import_rotation | import_uniform_scale |
|---|---|---|---|
| 不带 morph | `False` | `Rotator(-90,0,0)`（修 Y-up → Z-up） | `1.0` |
| 带 morph | `True` | `Rotator(0,0,0)` | `0.01` |

> 带 morph 那条路的坐标系/单位已经由 JSON 往返处理过，再加 -90° + 1.0 会躺倒并放大 100 倍。

- 绑定游戏共享骨架：先让导入生成骨架资产，再把它 `rename_asset` 到游戏共享骨架路径
  `/Game/Characters/Player/<角色>/<角色>_fashion2/player_<角色>_fashion2_skin_Skeleton`（明音凛即 `057_Akane_fashion2/player_057_Akane_fashion2_skin_Skeleton`），并确保 `DefaultGame.ini` 的 `+DirectoriesToAlwaysCook` 覆盖该目录（否则 cook 会把引用清成空 → T-pose）。**不要把这个骨架资产打进 mod 容器**，游戏用自己那份。
- 材质：把 10 个材质槽（具体数量按目标）指回游戏真实材质路径；身体皮肤要用游戏 body 材质（body mesh 里的 `MI_..._body_01` / `MI_..._b` 之类），服装用 `MI_..._fashionN_a/b`。
- `PostProcessAnimBlueprint`：只有在你确实需要原 mod 的 Ctrl+K/布料后处理逻辑时才设置，且必须把那份 ABP/BP/WBP 一并打包；否则留空。

### D. Cook（版本号按 morph 决定）

```
# 不带 morph：versioned 即可（默认，不要加 -unversioned）
UnrealEditor-Cmd.exe <uproject> -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI -DDC=... -UTF8Output

# 带 morph：必须加 -unversioned
UnrealEditor-Cmd.exe <uproject> -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI -DDC=... -UTF8Output -unversioned
```

cook 后立刻检查 cooked 网格的包头版本（`meshverify ver`）和导入表——这一步能提前发现 90% 的闪退：

| 场景 | 期望 |
|---|---|
| 不带 morph | `UE4=522 / UE5=1017` + 12 个自定义版本（UNVERSIONED=0） |
| 带 morph | `bUnversioned = True`（版本号全 0 是**对的**，不是错误） |

### E. 打包（retoc）

```
retoc to-zen --version UE5_6 <pack目录> <输出>\zzz_<Name>_999_P.utoc
```

- 目录结构：`<pack>\HT\Content\...`（对应游戏虚拟路径）
- 容器名：`zzz_<Name>_999_P`，数字越大越晚加载 → 才能压过 `PatchPaks` 的 `_0_P`
- **必须**给同名 347 字节 `.pak` 存根（从任意社区 mod 复制 `<Name>_P.pak.disabled` 改名即可）

### F. 安装与开关

- 放到 `AuroraMods\<AU GRP - 角色>\<mod名>\`（两级目录；Aurora 扫描显示）
- Aurora 的"开关"= 把 `.pak` 重命名为 `.pak.disabled`；**没有 `.pak` 时既不能开关、游戏也不会挂载**
- 真正禁用 = 把整个 mod 文件夹移出 `AuroraMods`（Aurora 界面开关不影响 Everlight 实际挂载，历史上多次遇到"界面上关了但游戏里还生效"）
- 每次换文件前必须完全退出游戏，否则文件被占用、替换失败（会白白浪费一轮测试）

## 交付物（做完 ≠ 交付，这一节经常被漏）

一个可交付的版本 = **容器三件套 + mod.json + 安装说明**，并且上一版留在 `out\` 里可回滚。

```
out\AU GRP - <角色>\<mod名>-v<版本>\
    zzz_<Name>_999_P.utoc
    zzz_<Name>_999_P.ucas
    zzz_<Name>_999_P.pak.disabled     ← 347B 存根，改名即可开关
    mod.json
    安装说明.txt
```

`mod.json`（Aurora 读它显示名称/版本；字段大写开头，`Icon` 可为空字符串）：

```json
{
  "Name": "明音凛-短裤(fashion2)",
  "Version": "0.77.0",
  "Author": "local",
  "Icon": ""
}
```

需要填支持链接/封面图时再加可选字段：

```json
"Optionals": { "Support Link": "", "Custom Image URL": "" }
```

`安装说明.txt` 至少写四条：放到哪个目录、装前必须完全退出游戏、怎么关（改回 `.pak.disabled`）、
以及**与哪些 mod 冲突**（同槽位只能一个生效）。

> 回滚约定：每次出包都保留上一版目录，并记下"当前游戏里装的是哪一版"；出问题直接把上一版 4 个文件拷回去。

## 崩溃诊断（闪退时别猜）

游戏 `HT.log` 是**加密**的（base64 行，解出来是随机字节），别浪费时间解它。直接用 dump：

| 工具 | 作用 |
|---|---|
| `scripts/tools/pdump.py` | 解 `%LOCALAPPDATA%\HT\Saved\Crashes\UECC-*\UEMinidump.dmp`：异常码、故障指令地址、访问地址 |
| `scripts/tools/pmod.py` | 把故障指令地址映射到模块 + 偏移（例：`VCRUNTIME140.dll+0x100E7` = memcpy 越界） |
| `scripts/tools/pstack.py` | 导出崩溃线程的返回地址与栈上字符串 |

判定套路：
- `ntdll.dll 0xc0000005 @ Rtl*` + `VCRUNTIME140` → 反序列化读到垃圾长度 → 先查 cook 版本号（坑 3）
- 加载界面就崩、角色还没出现 → 十有八九是 morph + versioned
- 进游戏后几秒炸开/闪烁 → morph 位移被当绝对坐标（坑 4 的老办法）

## 材质（三条路线，详见 `references/materials.md`）

| 路线 | 做法 | 可行性 |
|---|---|---|
| **1. 直接引用游戏材质** | 材质槽指向游戏已有资产路径（`MI_player_057_Akane_fashion3_a` 等），容器不打包材质 | ✅ 零风险，首选 |
| **2. MaterialInstance + 自建贴图** | 建 MIC，**父材质=游戏 `MI_CharacterToon_Lit_MatCap` 的占位路径**，覆盖 `BaseColor` 贴图/颜色参数；自建贴图可 cook 并打包 | ✅ 推荐（社区 mod 实证） |
| **3. 全新 Material（`MaterialFactoryNew`）** | 自己连 BaseColor/Roughness/Metallic 节点 | ❌ 游戏里加载失败 → 灰白格子（WorldGrid） |

关键事实：
- 身体皮肤 = 网格里的独立身体岛 + 服装材质 `fashion3_a` + **作者自带的 4 张服装贴图**（`T_player_057_Akane_fashion3_01_d/id/m/n`，贴图里画了皮肤区域）。缺贴图 → 黑红/灰白。
- 头饰红白是游戏发型贴图自带花纹，不是独立几何；要黑蝴蝶结就打包作者的 `Bowknot/Akane057_fashion3_Bowknot_skin` 资产。
- 自定义贴图（PNG→Texture2D）cook 后要带 `.uasset/.uexp/.ubulk` 三件套一起打包。
- **PBR 通道在 toon MIC 下不生效**：`MI_CharacterToon_Lit_MatCap` 那类父材质只吃
  `BaseColor` / `ID_Tex` / `LightMap` / `NomralMap`，**没有 metallic / roughness 入口**。
  想让"金属件"（扣具、铆钉）真的反光，只能：
  ① 给它单独一个材质槽，指向游戏里已有的金属材质（推荐）；
  ② 或者接受"银灰底色"——金属感只剩 BaseColor 亮度，不会反光。
  GLB 里做的 ORM 贴图在游戏侧基本无效，别指望它。

## 手工修改流程（用户不想/不会建模时，详见 `references/manual-edit.md`）

- agent 侧：`make_editable_blend.py` 生成按部件彩色材质的 `work\editable\..._edit.blend`（肤色=身体、黄=头发、黑=背带、深蓝=热裤、银=金属、白=鞋）。
- 用户侧：Blender GUI 里 Tab 进编辑模式 → 点部件按 L 选整块 → G/S/R 调整（G 后按轴再输入数字，1=1cm）→ Ctrl+S。
- 常见障碍：顶点嵌在身体里 → 选中身体按 H 隐藏、改完 Alt+H；精确移动 → G→Y→数字→回车；沿法线外推 → Alt+S。
- 用户保存后 agent 重新导出（把 EDIT_* 槽映射回标准槽）、fixup、cook、打包、装机。

## 排障决策树

先看 `references/pitfalls.md`（按报错现象索引）。速查：

| 现象 | 首查 |
|---|---|
| Fatal `ObjectSerializationError ... MorphTarget ... Serial size mismatch` | 先确认包不是 versioned（带 morph 必须 `-unversioned`）→ 再按「带 morph 三步法」排查 |
| 闪退 + 事件日志 `ntdll.dll 0xc0000005 @ Rtl*` | cook 版本是否与"带不带 morph"相反（有 morph 却 versioned / 无 morph 却 unversioned） |
| 装了没反应 / 显示本体服装 | `.pak` 存根缺失、目录层级不对、容器没 `_999_P`、游戏没重启 |
| 模型趴在地上 / 蒙皮拉花 | 顶点是 Y-up；检查 cooked 顶点 `Z≈150` 而不是 `Y≈150`。**不带 morph** 用 `import_rotation Rotator(-90,0,0)`；**带 morph** 用 `Rotator(0,0,0)` + `scale 0.01` |
| 能显示但只有 T-pose | 网格 `Skeleton` 没指向游戏共享骨架（且该目录要进 cook 列表）；**如果加了 morph，多半是骨骼 36x 根**（Armature Null 节点）|
| 模型每几秒闪烁 / 炸成巨大色块 | 形态键位移被放大 100×（UE 把位移当绝对坐标读）→ 按「带 morph 三步法」重导 |
| 微微闭眼/眨眼时眼睛形状反转 | `Basis` 烘进了 `look_U` 偏移（其他 82 个表情携带统一反向偏移）→ 用 `prune_morphs.py` 自动还原 `Basis` 眼周顶点 |
| 脸和身体肤色不一致（身体发灰、发平） | 皮肤 MIC 父材质太"裸"，缺 `RampAltas`/`RampID` → 换成游戏同槽位材质，只覆盖 4 张贴图 |
| 衣服变**灰白格子** | 用了自建 Material（加载失败）→ 改游戏材质或 MIC |
| **身体消失**（只剩衣服/头发飘着） | 把含身体的 section 整段删了；身体是大块材质里的独立网格岛 |
| 皮肤**黑红紧身衣/灰白花纹** | 身体缺作者 4 张服装贴图 → 打包它们 |
| **头饰红白**改不掉 | 游戏发型贴图自带花纹，非独立几何；换作者 Bowknot 资产或接受 |
| 服装**嵌进身体** / 短裙抬腿穿模或前中线僵硬 | 常规穿插沿法线外推；贴身短裙用「前后解耦权重 + 下摆跨中线桥接」（见 `pitfalls.md` §16） |
| 隔离桌面运行 UE5.6 报 `0xC0000142` | UE5.6 需要交互桌面会话 → 启动 `启动本地打包监听.bat`（`tools/ue_build_watcher.ps1`）通过任务队列执行 |
| 容器挂载了但闪退在游戏逻辑里 | 容器中带了与当前游戏版本不兼容的第三方 ABP/BP 资产 |

## 工具链

**源码都随本 skill 提供**，放在 `scripts/tools/`，编译一次即可离线使用：

| 工具 | 作用 |
|---|---|
| `scripts/tools/retoc/retoc.exe` | IoStore 打包/解包（`retoc_cli 0.1.5`，已附带） |
| `scripts/tools/meshverify/` | `slots` / `mat` / `render` / `dump` / `poses` / `validate` / `ver` / `morphchk` / `mic` / `raw` |
| `scripts/tools/exportmap/` | 读 cooked `uasset` 的导入表（判断引用了哪个骨架/材质/ABP） |
| `scripts/tools/morphprobe/` | 逐 morph 打印量化边界（可选，`morphchk` 已够用） |
| `scripts/tools/pdump.py`、`pmod.py`、`pstack.py` | 闪退时解 minidump |

```
# retoc 直接可用，无需编译
& scripts/tools/retoc/retoc.exe list <utoc> --path -a <key>

# 三个 C# 工具各 build 一次（把 obj/bin 指到临时目录，避免 skill 目录权限问题）
$T = "$env:TEMP\dshmod_tools"
dotnet build scripts/tools/meshverify -c Debug -p:BaseIntermediateOutputPath="$T\mv\obj\" -p:BaseOutputPath="$T\mv\bin\"
dotnet build scripts/tools/exportmap  -c Debug -p:BaseIntermediateOutputPath="$T\em\obj\" -p:BaseOutputPath="$T\em\bin\"
dotnet "$T\mv\bin\Debug\net10.0\meshverify.dll" validate <容器目录> <包路径> out.txt
```

- `meshverify` / `morphprobe` 是 net10.0，`exportmap` 是 net8.0（各用对应的 dotnet 运行时）。
- 依赖 `CUE4Parse` / `UAssetAPI` NuGet 包，`dotnet build` 自动还原（首次需联网）。
- 读加密容器要 CN AES key（见上面「适用环境速查」）。
- 带 morph 这条路的关键脚本：`tools/prune_morphs.py`（白名单 + 稀疏化 + `Basis` 眼部偏移修复）、`tools/build_md_final.ps1`（FBX 删 NodeAttribute + UE 导入/Fixup/Cook/retoc/校验一条龙）、`work/UE_Project/HT/SourceAssets/ImportAkaneF2MorphRaw.py` & `FixupMDGarment.py`。

## 带 morph（表情）的网格：三步法（2026-11 实战打通，照抄即可）

以前"带 morph 必崩"的结论**已推翻**。让 UE 同时拿到「360 骨 + 正确单位轴向 + 稀疏正确的形态键」，必须这三步，缺一步就挂：

**第 1 步：形态键白名单 + 稀疏化（Blender 侧）**
- 白名单 = **游戏原版网格里真实存在的 morph 名字**（`meshverify slots` 取）；作者工程里常带
  `NTE_SOFT_*`（软组织）/ `NTE_RIPPLE_*` / `fangda` 之类非表情 morph，全部剔掉。
- 把 |位移| < 0.01cm 的顶点吸附回 Basis：**不吸附的话每个形态键都"覆盖全部顶点"**
  （FBX 往返的浮点噪声），morph 数据会从 ~3000 批膨胀到 ~64000 批。
- 导出 `armature_nodetype='ROOT'`。
- 参考实现：`tools/prune_morphs.py`（含 numpy 批量吸附、`MORPH_DUMMY` 垫位、以及 `Basis` 眼部 `look_U` 偏移自动修复）。
- **眼部 Morph 反转坑（实测已解决）**：若底模 `Basis` 误烘入了某个表情（如 `look_U` 约 1544 个眼周顶点），会导致 `look_U` 变空、其余 82 个表情携带统一反向偏移，进游戏微微闭眼时眼睛形状反转。`prune_morphs.py` 会通过 `jawOpen` 与 `mouthPucker` 共有非零顶点交集自动还原 `Basis`（不碰身体与 `vert0`），同时使 `MorphData` 体积减半（如 `3160 → 1615`）。

**第 2 步：FBX JSON 只删 Armature 的 NodeAttribute（关键中的关键）**

Blender 会把 Armature 对象本身写成一个 `Model`（`NodeAttribute` 类型 `Null`）。UE 把它当成额外根骨 → 36x 根，
与游戏共享骨架不兼容 → **T-pose + 表情全死**。但删它又有讲究：

| 做法 | 后果 |
|---|---|
| 删整个 Model（老 `edit_fbx_json.py` 那种整体 JSON 往返） | 骨数对，但 UE 把 morph 位移当绝对坐标读，**放大 100× → 模型每几秒炸开** |
| NodeAttribute 类型改成 Camera | 骨数对，但单位/轴向/morph 语义全丢 |
| Armature 改名成 root | UE 自动改叫 root1，还是 36x 根 |
| **只删 NodeAttribute 节点、保留 Model** | ✅ 骨数对、坐标对、morph 稀疏正确 |

实现脚本：`scripts/templates/drop_attr.py`（在 FBX 的 JSON 里删 `NodeAttribute` 且 `props[2]=="Null"` 的那个对象，
Model 原样保留，再 `json2fbx` 回写）。流程是 `fbx2json.py` → `drop_attr.py` → `json2fbx.py`。

**第 3 步：UE 导入参数 + cook**
- 导入脚本：`scripts/templates/ImportAkaneF2MorphRaw.py`（推荐，配合上面的 JSON 往返）
  或 `ImportAkaneF2Morph.py`（不做 JSON 往返时用）
- `import_rotation = Rotator(0,0,0)`、`import_uniform_scale = 0.01`（别再用 -90°+1.0，跳过往返后会躺倒放大 100 倍）
- **cook 必须加 `-unversioned`（带 morph 时）**：versioned 包带 morph 会在加载界面
  `EXCEPTION_ACCESS_VIOLATION ... 0x00000012a6bcffff`（故障指令落在 `VCRUNTIME140`，即 memcpy 越界）。
  不带 morph 的包 versioned 也能用，所以只有加表情时才咬人。

**自检三连（全过才进游戏，全部用 `meshverify`，不需要别的工具）**

| 命令 | 期望 |
|---|---|
| `meshverify validate` | `bones=360`、`vert0.Pos` 与已知可用版一致（`Z≈150`，不是 `Y≈150`） |
| `meshverify poses` | `[0] root` 的旋转不能出现 0.707（那是 90°） |
| `meshverify morphchk` | `sumBatches` ≈ `MorphData` 条数（约 3000，不是 64000+）、`NaN=0`、`invertedRange=0`、`min/max` 在 ±1 内（不是 ±17000） |
| `meshverify ver` | `bUnversioned = True` |

> `morphchk` 输出示例：`LOD0: nv=31460 MorphData=3160 ...` 然后一行
> `sumBatches=3160 expect=3160 nonMono=0 zeroBatchMorphs=0 degenMinMax=1 NaN=0 invertedRange=0 zeroDataSamples=0`
> —— 只看 `sumBatches == expect`、`NaN=0`、`invertedRange=0` 三项就够判断。
> 需要逐 morph 明细时才用 `morphprobe`（源码在 `scripts/tools/morphprobe/`，可选）。

## 皮肤/身体颜色和脸对不上（发灰、发平）

根因不是贴图不够，而是**自建 MIC 的父材质不对**：只设 `BaseColor` 会缺 `RampAltas`（卡通渐变图集）
与 `RampID / RimLight / ShadowOffsetRange` 这组标量，而脸的材质是另一套 master，两边着色自然对不上。

**修法**：把皮肤的 `MIC_SkinBody` 父材质改成**游戏同槽位的材质**（例：
`/Game/Characters/Player/057_Akane_fashion2/ter/cloth_ter/MI_player_057_Akane_fashion2_a`），
只覆盖 4 个贴图参数 `BaseColor` / `ID_Tex` / `LightMap` / `NomralMap`（游戏里就是拼错的 `NomralMap`）。
这个父材质**绝对不要打进 pack**，运行时解析到游戏自带那份。

⚠️ 打包坑：如果打包时从"模板 pack 目录"拷材质，工程里改好的 MIC **不会进包**。
必须把 cook 输出里的 `MIC_*.uasset/uexp` 覆盖进 pack。校验：
`meshverify mic <容器> <MIC 包路径> out.txt` 看 `Parent -->` 与 `TextureParameterValues`。

## 重要限制（写在这里避免重复踩）

- **带 morph 已可用**（见上面三步法）；不带 morph 时更省心。
- **自建 Material 不可用**（shader 不兼容 → 灰白格子）；只能用游戏材质或 MIC+贴图。
- 带 `PostProcessAnimBlueprint`（原 mod 的 Ctrl+K ABP）会让容器依赖第三方 runtime 资产，兼容性风险高；不需要显隐逻辑就留空。
- UE 自动生成 LOD（`regenerate_lod`）在 50k+ 顶点网格上可能**挂死数分钟**，默认跳过（社区 mod 都是 1 级 LOD）。
- 防穿插只能缓解不能完全消除；残留需要手工 Blender 微调。
- 闪退不要猜，按「崩溃诊断」解 minidump；`HT.log` 是加密的别浪费时间。
