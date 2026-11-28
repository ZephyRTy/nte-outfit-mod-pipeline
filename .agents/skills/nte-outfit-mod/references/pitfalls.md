# 故障决策树（按现象索引）

NTE 的崩溃信息经常被加密日志吞掉，能拿到的线索只有：UE Fatal 文本、Windows 事件日志、`%LOCALAPPDATA%\HT\Saved\Crashes\` 下的 `CrashContext.runtime-xml`。按下面顺序排查，每条都给出"如何验证"。

## 1. 闪退：`Fatal error: ... ObjectSerializationError: ... MorphTarget ...: Serial size mismatch: Expected read size X, Actual read size Y`

- **含义**：游戏用自定义分支的 MorphTarget 序列化格式去读我们 stock 引擎 cook 出来的 morph 数据，读到尺寸不匹配。不是文件损坏。
- **验证**：`meshverify dump <容器> <pkg>` 看到 `MorphTargets = ObjectProperty[n]`；`exportmap` 里能看到 MorphTarget 导出对象。
- **修复**：**先分情况**——包是 versioned（`bUnversioned=False`）→ 用 `-unversioned` 重 cook，这是根治；
  仍报错 → 重新导入网格，`import_morph_targets = False`，代价是表情/眨眼/布料模拟不动。
- **不要尝试**：手改包版本号、手改 morph 数据（都会引入新问题）。
- 完整做法见 `SKILL.md` 的「带 morph（表情）的网格：三步法」。

## 2. 闪退：`EXCEPTION_ACCESS_VIOLATION`，事件日志 `ntdll.dll` 偏移 `0x31cf6` 一类

- **含义**：加载期堆损坏。两种成因要分开：**(a)** 包版本被清零（`-unversioned`）却**没有** morph → 按错误版本解析；**(b)** 包是 versioned 却**带** morph → 反序列化读到垃圾长度（故障指令落在 `VCRUNTIME140` 的 memcpy）。
- **验证**：`meshverify ver <容器> <pkg>` 看 `bUnversioned` 与 `FileVersionUE4/UE5`；再 `meshverify dump` 看有没有 `MorphTargets`。
- **修复**：
  - 有 morph + versioned → 加 `-unversioned` 重 cook（期望 `bUnversioned = True`，版本号全 0 是**对的**）
  - 无 morph + unversioned → 去掉 `-unversioned` 重 cook（期望 `UE4=522 / UE5=1017` + 12 个自定义版本，与原 mod 一致）

## 3. 装了 mod 但游戏里毫无变化（显示本体服装）

按可能性排序：

1. **缺 `.pak` 存根**。游戏按 `.pak` 存在与否决定是否挂载容器。`ls` 一下 mod 目录，必须有 `zzz_<Name>_999_P.pak`（347B）。缺了还表现为 Aurora 报 "has no .pak file to disable"。
2. **目录层级错**。必须是 `AuroraMods\<AU GRP - 角色>\<mod名>\`，不能直接放 `AuroraMods\<mod名>\`。
3. **容器命名优先级不够**。assets 在 `PatchPaks`（`_0_P`）时，mod 容器必须用 `zzz_..._999_P` 这种更大数字命名才会覆盖。
4. **游戏没重启 / 文件被占用**。安装时必须先完全退出游戏；如果进程还在，复制会失败（用循环等进程退出再复制）。
5. **Aurora 开关是假开关**。Aurora 的启用/禁用只是把 `.pak` ↔ `.pak.disabled` 改名；界面"已关闭"不代表没被挂载，真正的判定是看看目录里有没有 active `.pak`。

## 4. 模型趴在地上 / 蒙皮像被拉花

- **含义**：顶点坐标系是 Y-up（人物"身高方向"在 Y），游戏是 Z-up。
- **验证**：`meshverify validate <容器> <pkg>`，看 `vert0.Pos`：正确应 `Z≈150`，错误是 `Y≈150`。
- **修复**：UE 导入时设置旋转，**按是否带 morph 二选一**：
  - 不带 morph：`import_rotation = Rotator(-90, 0, 0)`、`import_uniform_scale = 1.0`
  - 带 morph：`import_rotation = Rotator(0, 0, 0)`、`import_uniform_scale = 0.01`
  重新导入 + cook。旋转会同时作用于网格与骨架，蒙皮关系保持一致。

## 5. 模型能显示但永远 T-pose（不跟随动画）

- **含义**：网格没有绑定到游戏播放动画的那根骨架。
- **验证**：`exportmap` 看 cooked uasset 的导入表里是否出现 `/Game/Characters/Player/<角色>_fashion2/player_<角色>_fashion2_skin_Skeleton`；`meshverify dump` 看 `Skeleton`。
- **修复**：
  1. 导入后把自动生成的骨架资产 `rename_asset` 到共享骨架路径；
  2. 把该目录加进 `DefaultGame.ini` 的 `+DirectoriesToAlwaysCook`（否则 cook 会清掉引用）；
  3. **不要**把这个骨架资产打进容器（游戏用自己那份）；
  4. 重新 cook，确认导入表里有共享骨架路径。

## 6. 身体/四肢像"穿着黑红紧身衣"，皮肤不对

- **含义**：材质槽映射错——身体皮肤多边形被挂到了服装 cloth 材质（`MI_..._fashionN_a/b`）。
- **验证**：`meshverify mat` 看 10 个槽的真实材质路径；对照 body mesh（`<角色>_fashion2/player_..._fashion2_skin`）的槽位：它的 `MI_..._body_01` / `MI_..._b` 才是皮肤材质。
- **修复**：把身体皮肤部分的材质槽重映射到 body 皮肤材质路径；服装（背带/热裤/鞋）保留 cloth 材质。需要在 Blender 里按"皮肤 vs 服装"给多边形分组（可在 blend 里按材质槽的包围盒/顶点区域判断）。

## 7. 容器被挂载但崩在游戏逻辑（例如换了 ABP 之后）

- **含义**：容器里带入了与当前游戏版本不兼容的第三方 runtime 资产（ABP/BP/WBP 由旧版本 cook，依赖的类/路径可能已变）。
- **验证**：把容器内容裁剪到只剩网格包，重启验证是否还能显示；再逐步加回资产定位。
- **建议**：不需要原 mod 的 Ctrl+K 逻辑时，`PostProcessAnimBlueprint` 留空，不要打包第三方 ABP。

## 8. 游戏日志读不到

`%LOCALAPPDATA%\HT\Saved\Logs\HT.log` 与崩溃目录下的 `HT.log` 都是加密的，别浪费时间。可用线索只有：
- 崩溃窗口的 Fatal 文本（含 `AsyncLoading2.cpp` 行号等）
- `Get-WinEvent -FilterHashtable @{LogName='Application'}` 里的 `HTGame.exe` 记录（exception code / faulting module / offset）
- `CrashContext.runtime-xml` 里的 `ErrorMessage` / `PCallStack`（游戏函数只有偏移，无符号）
- 游戏内现象（显示/不显示/姿势/颜色）

## 9. 衣服变成灰白格子

- **含义**：材质加载失败，回退到了引擎默认材质 `WorldGridMaterial`（就是那个灰白网格图案）。
- **最常见原因**：用了**自建 Material**（`MaterialFactoryNew` 新建的 `M_*`）。全新材质的 shader map 与游戏定制分支不兼容，加载失败。
- **修复**：不要自建 Material。改用（a）游戏自带材质路径，或（b）MaterialInstance（父材质指向游戏材质 `MI_CharacterToon_Lit_MatCap` 的占位路径）+ 自建贴图。详见 `references/materials.md`。

## 10. 身体消失 / 只剩衣服飘着

- **含义**：把包含**身体**的那段几何整段删掉了。角色身体在服装网格里是一个独立网格岛（明音凛原 mod 里约 10,214 顶点，位于 57k 面的大块材质 `fashion3_a` 内）。
- **验证**：用 `analyze_islands.py` 分析该材质的连通块并渲染（`analyze_color_slots.py`），最大的身体岛会显示成裸体轮廓。
- **修复**：保留身体岛，只删服装岛；或用"身体交给游戏渲染"的思路前，先确认游戏是否真的会单独渲染裸模（异环不会——服装网格里自带身体）。

## 11. 皮肤是黑红紧身衣 / 灰白花纹

- **含义**：身体用了服装材质 `fashion3_a`，但**没有打包作者自带的 4 张服装贴图**。这些贴图（`T_player_057_Akane_fashion3_01_d/id/m/n`）里画了皮肤区域，身体 UV 正指向那里；缺了它们，身体就采样到游戏原贴图的深色布料/其它区域。
- **修复**：把作者那 4 张贴图（`.uasset/.uexp/.ubulk` 三件套）打进容器。
- **不要**把身体改指向 `MI_player_057_Akane_fashion2_a` 之类的"皮肤材质"：那是校服布料，UV 对不上会发白发灰。

## 12. 头饰红白色改不掉

- **含义**：那个红白丝带是**游戏发型材质（`MI_player_057_Akane_fashion2_hair2`）贴图里自带的花纹**，不是独立几何，换材质槽没用。
- **修复**：原 mod 的黑色蝴蝶结是**独立网格资产** `Bowknot/Akane057_fashion3_Bowknot_skin`（+ 配套 ABP/BP）。把作者这套 Bowknot 资产打进容器即可替换掉红白丝带。
- 也可以接受它（属于游戏原设的一部分）。

## 13. 从其它服装网格提取的几何（鞋子等）方向/位置错乱

- **含义**：跨网格提取的几何其坐标空间、权重、UV 都可能与目标网格不一致；简单按 z<20 截取会连同小腿一起带出，权重转移也不一定对。
- **建议**：优先用目标网格自身的几何重做（可控），或提取后用 `export_parts_slots_fbx.py` 单件渲染（`analyze_color_slots.py`）先确认方向/包围盒再合并。

## 14. 材质槽数量/索引对不上（fixup 设错槽）

- **含义**：UE 导入 FBX 时只创建**实际被面用到**的材质槽，未用到的槽会被丢弃 → 后续索引整体前移，fixup 按旧索引写就会把材质设到错误部件上。
- **验证**：import 后立刻用 `meshverify mat` 打印实际槽位列表。
- **修复**：按"实际槽位"重写 fixup 映射；或在 Blender 里给每个槽至少放一个占位三角面，保证 13/14 个槽都被保留。

## 15. 微微闭眼/眨眼时眼睛形状反转（`Basis` 残留 `look_U` 偏移）

- **含义**：底模 FBX 的 `Basis` 中误烘入了 `look_U` 的眼周位移（约 1544 个眼睑/睫毛/眼球顶点偏移约 `0.46 cm`），导致 `look_U` 自身变成全零被裁掉，其余 82 个表情全部叠加了同一份反向偏移，微闭眼时眼睑反向变形。
- **验证**：检查无关表情（如 `jawOpen` 与 `mouthPucker`）是否在眼周共享完全一致的非零位移集合，或 `look_U` 是否因全零被 `DROPPED_EMPTY`。
- **修复**：使用最新版 `tools/prune_morphs.py`（内置 `FIXED_BASIS_LOOK_U_GHOST`），取 `jawOpen`/`mouthPucker` 交集偏移自动还原 `Basis`（及 `MORPH_DUMMY`），不触碰身体网格与 `vert0`；修复后 `look_U` 恢复且 `MorphData` 批次数大幅减少（如 `3160 → 1615`）。

## 16. 贴身短裙抬腿前片穿模 & 正中下摆硬直角僵硬

- **成因 A（前片穿模）**：为防后臀开叉对整条裙子做 20 次强平滑 + 上沿清零，会把前片 `Bone-L/R-Thigh-Twist` 权重洗得比皮肤低 14%~17%，抬腿时裙子滞后被大腿顶穿。
- **成因 B（前正中硬直角）**：直接从皮肤 K-NN 传权重时，前下摆正中（`x ∈ [-2, +2]`）会继承裆部皮肤 95% 的 `Bip001-Pelvis` 权重，像订书机一样把下摆正中钉死，抬腿时在正中折出硬直角。
- **修复（前后解耦 + 下摆跨中线桥接）**：
  1. **前片**：轻平滑（3 次）+ 同侧大腿权重略超前皮肤（如 `raw * 1.12 + 0.04`）防止抬腿顶穿；腰带上方（`t ≥ 0.84`）保持骨盆主导避免塌腰。
  2. **前下摆跨中线桥接**：仅在裙摆下半段（`t < 0.45`，避开小腹骨盆防向内塌陷）让左右大腿权重在 `x ∈ [-5.5, +6.5]` 宽幅平滑交叠，使中线下摆由骨盆 95% 降为约 `L 30% / R 30% / Pelvis 40%`，抬腿时形成自然斜弧。
  3. **后片**：保持 16 次强平滑与中心抑制，跑步时后臀不粘连不开叉。
  4. **离线验收**：在 Blender 中用真实前踢轴（绕世界 `+X` 旋转 `-65°`）渲染正/斜 45° 视图，进游戏前即可确认零穿模且下摆弧线顺滑。

## 17. 无头/隔离桌面下运行 UE5.6 报 `0xC0000142`

- **含义**：在自动化 Agent 的隔离 Windows 桌面（`exebox-*`）中直接启动 `UnrealEditor-Cmd.exe` 或 `blender.exe` 可能触发 `STATUS_DLL_INIT_FAILED (0xC0000142)`。
- **修复**：在普通交互桌面双击根目录 `启动本地打包监听.bat`（运行 `tools/ue_build_watcher.ps1`），将打包任务以 JSON 投递至 `work\ue_queue\pending\`，由本地交互桌面会话执行并回写 `done\<id>.result.json` 与 `.log`。

## 其他已知坑

- `AuroraMods` 下同时存在两个改同一资产的 mod 时，**按容器名前缀排序**决定谁赢；不要指望 Aurora 界面的开关。
- 改文件前必须彻底退出游戏（`HTGame.exe` / `NTEGame.exe`），否则复制失败且容易误判成"安装成功"。
- 社区 mod 的 `.pak.disabled` 是"禁用状态"的存根，不是垃圾文件；复制存根时注意不要用 29MB 的真 pak。
- 参考 mod（游戏内可用）是最有价值的对照物：把它的容器 `retoc list --path`、`meshverify slots/mat/render/poses/dump`、`exportmap` 全跑一遍，再逐项对比自己的产物。
