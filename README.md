# NTE 角色服装 Mod 自动化工程流水线（Blender → UE5.6 → IoStore）

面向 **Neverness To Everness（异环 / NTE，UE 5.6 IoStore）** 的角色服装 Mod 工程化处理、打包、校验与排障脚手架（以 `057_Akane` 明音凛 `fashion2` 槽位为例）。

> **定位说明**：本仓库专注于**已有服装模型之后的工程化流水线**（Morph 规范化、UE 5.6 无界面导入/材质绑定/Cook、IoStore 打包、C# 自动校验、崩溃诊断与 Agent Skill）。**不内置任何模型/贴图的生成方式**，也不包含任何游戏原始资产（`.uasset/.pak/.fbx/.usmap`）及第三方二进制工具。

---

## 模型来源建议（流水线外，上游自行准备）

本流水线接收任意符合角色坐标系与材质槽约定的服装网格（FBX/OBJ）与贴图（PNG）。上游模型制作方式不限，常见建议如下：

- **Marvelous Designer（MD）**：适合需要真实布料褶皱与版型剪裁的服饰（上衣、裙装、外套、袜类），以角色裸模人台导出 OBJ 后制作并导出服装网格。
- **Blender / Maya / ZBrush 手工建模**：适合硬表面结构件（鞋子、扣具、饰品、盔甲）或对已有模型进行精确微调。
- **现成素材适配 / 游戏原版拆件**：复用开源/商用 3D 服饰素材或游戏内已有部件，在 Blender 中对齐体型、传递蒙皮权重与重映射 UV。
- **AI 3D 生成工具（如 Tripo / Meshy 等）**：可用于快速原型验证（注意需先在 Blender 中完成碎片焊接、填洞、减面与重拓扑后再进入本流水线）。
- **程序化贴图工具（如 Substance Painter / Photoshop / Python）**：按服装 UV 制作 BaseColor 与 Normal 贴图。

---

## 流水线核心能力

- **表情 Morph 规范化与修复**：
  - [prune_morphs.py](tools/prune_morphs.py)：按游戏官方白名单裁剪非表情 Morph、稀疏化去噪，并自动修复 `Basis` 残留偏移导致的闭眼/眯眼反转问题。
- **UE 5.6 一键导入、材质绑定、Cook 与 IoStore 打包**：
  - [build_md_final.ps1](tools/build_md_final.ps1) / [build_nude_final.ps1](tools/build_nude_final.ps1) + [work/UE_Project/HT/SourceAssets/](work/UE_Project/HT/SourceAssets/)：自动剥离 FBX Armature Null `NodeAttribute` → UE 5.6 Commandlet 导入 → 绑定游戏共享骨架与 MIC 材质实例 → `Cook -unversioned` → `retoc to-zen` 打包 `.utoc/.ucas/.pak`。
- **C# 自动化结构校验与崩溃诊断**：
  - [tools/meshverify/](tools/meshverify/)、`exportmap`、`morphprobe`：基于 CUE4Parse / UAssetAPI 校验骨骼数（360 骨）、坐标系（Z-up）、材质槽绑定、导入表、`bUnversioned` 版本头与 MorphData 完整性。
  - `tools/{pdump,pmod,pstack}.py`：解析崩溃 `UEMinidump.dmp`，快速定位反序列化或内存越界原因。
- **本地交互桌面打包监听与 AI Agent Skill**：
  - [ue_build_watcher.ps1](tools/ue_build_watcher.ps1) & [启动本地打包监听.bat](启动本地打包监听.bat)：常驻监听打包任务队列，解决隔离桌面下 UE5.6 / Blender 无法直接启动的问题。
  - [.agents/skills/nte-outfit-mod/](.agents/skills/nte-outfit-mod/)：内置完整的 NTE 服装 Mod 制作与排障 Agent Skill（含故障决策树、命令模板、材质路线与手工编辑指南）。

---

## 目录结构

```text
├── .agents/skills/nte-outfit-mod/  # AI Agent 技能包（SKILL.md + 排障/命令/材质参考文档）
├── docs/
│   ├── 游戏资产解包.md             # FModel / usmap / CUE4Parse 解包指南
│   └── 项目现状.md                 # 当前基线与工具链状态
├── tools/
│   ├── prune_morphs.py             # Morph 白名单裁剪、稀疏化与 Basis 眼部偏移修复
│   ├── build_md_final.ps1          # UE 导入 → Fixup → Cook → retoc → 自动校验
│   ├── build_nude_final.ps1        # 裸模基准 Cook 与打包校验
│   ├── ue_build_watcher.ps1        # 本地交互桌面任务队列监听服务
│   ├── cleanup_old_mods.ps1        # 旧版 Mod 清理脚本
│   ├── pdump.py / pmod.py / pstack.py  # 崩溃 Minidump 诊断工具
│   ├── meshverify/                 # C# (CUE4Parse) 网格/骨骼/材质/unversioned 校验
│   ├── exportmap/                  # C# (UAssetAPI) uasset 导入表检查
│   └── morphprobe/                 # C# MorphData 完整性探针
├── scripts/                        # 通用打包/解包辅助脚本
├── work/
│   ├── base_master/                # 裸模基线清单与 Morph 白名单（二进制资产需本地准备）
│   └── UE_Project/HT/SourceAssets/ # UE5.6 Editor Python 自动化脚本
├── AGENTS.md                       # 协作与 Mod 版本递增规范
└── 启动本地打包监听.bat             # 启动本地打包监听窗口
```

---

## 本地前置依赖（需自行准备，不随仓库分发）

1. **Blender 4.5+**：放置于 `tools/blender/blender-4.5.16-windows-x64/`。
2. **Unreal Engine 5.6（定制/兼容版）**：放置于 `tools/NTE-UE5.6-custom/` 及空壳工程 `work/UE_Project/HT/`。
3. **retoc.exe**：放置于 `tools/retoc.exe`（用于 `to-zen` IoStore 打包）。
4. **.NET 8 / 10 SDK**：用于编译运行 `tools/meshverify`、`tools/exportmap`、`tools/morphprobe` 等校验工具。
5. **游戏资产基线**：
   - `work/NTE_v1.3.usmap`（游戏反射映射文件）
   - `work/base_master/nude_master.fbx`、`skin_tex/*`、`stub_999_P.pak`（详见 [work/base_master/MANIFEST.md](work/base_master/MANIFEST.md)）

---

## 快速使用

1. 使用任意上游建模工具准备好已绑定骨骼权重并合并到裸模基准的服装 FBX（及可选 BaseColor / Normal PNG 贴图）。
2. 运行 [prune_morphs.py](tools/prune_morphs.py) 完成 Morph 白名单裁剪与稀疏化。
3. 执行 UE5.6 一键导入、Fixup、Cook、打包与校验：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build_md_final.ps1 `
     -PrunedFbx "<你的_pruned.fbx>" `
     -BaseColorPng "<贴图_BC.png>" `
     -NormalPng "<贴图_N.png>" `
     -WorkDir "D:\project\mod\work\builds\<名称>\ue_pack" `
     -PackName "zzz_Akane_<名称>_f2_999_P"
   ```
4. 确认 `meshverify validate / poses / ver / mic` 与 `morphprobe` 全通过后，将生成的 `.utoc` / `.ucas` / `.pak`（347B 存根）与 `mod.json` 归档至 `out/` 并安装到游戏 `AuroraMods` 目录。
