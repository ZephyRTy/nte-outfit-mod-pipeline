# 可复用流水线（明音凛 / 057_Akane 实例，换角色时按同构替换路径即可）

本文件记录**已经跑通的最小流水线**和当前可用的基线配置。脚本都在 `D:\project\mod\work\UE_Project\HT\SourceAssets\`（不随 skill 复制，路径按本机约定）。

## 目录约定

```
D:\project\mod\
├─ tools\                     # retoc / UE 引擎 / blender / meshverify / exportmap
│                              #   ↑ retoc 与 meshverify/exportmap 随 skill 附带（scripts/tools/）
├─ work\
│  ├─ UE_Project\HT\          # 无界面编辑工程（.uproject 与 Content、Config）
│  │  ├─ Config\DefaultGame.ini
│  │  ├─ Content\Characters\Player\057_Akane_fashion3\...
│  │  └─ SourceAssets\        # 各类 import/fixup python 脚本
│  ├─ legacy_fullmetal\       # 原 FullMetalRock mod 的 legacy 解包结果（参考物）
│  ├─ source_mod\             # 原 mod 容器只读副本
│  ├─ variants\               # 各版本输入 FBX
│  ├─ variant_<X>\            # 各版本构建中间物（pack/out/logs）
│  └─ official_mod\           # （历史）官方 CreateIoStoreContainers 方案产物
└─ out\                       # 交付目录（按 <AU GRP - 角色>\<mod名>\ 组织）
```

## 关键脚本（推荐按顺序使用/复制）

| 脚本 | 作用 |
|---|---|
| `ImportAkaneT.py` | 删除旧网格 → 导入 FBX（无 morph、1 LOD、`import_rotation(-90)`、`import_mesh_lods=False`） |
| `ImportAkaneMorphRot.py` | 同上但**导入 morph**（当前会导致闪退，仅用于验证/研究） |
| `ImportAkaneNoMorphSkel.py` | 两次导入法：先生成骨架并 rename 到共享骨架路径，再以该骨架为 target 重新导入 |
| `MakeLOD4.py` | `mesh.regenerate_lod(new_lod_count=4, regenerate_even_if_imported=True)` 生成 4 级 LOD |
| `FixupMatOnly.py` | 只改材质槽（保留骨架引用），不碰骨架/ABP |
| `FixupU2.py` | 骨架 rename 到共享 fashion2 路径 + 材质槽指向游戏真实材质（含报告文件，建议保留报告写法） |
| `FixupT2.py` | 设置 `PostProcessAnimBlueprint`（原 mod ABP）+ 报告文件 |
| `FixupL.py` | 清空骨架 + 材质（历史用；`set skeleton None` 实际无效，别依赖） |

> 命令模式下 `-run=pythonscript` 的 `print` 经常不出现在日志里，脚本要**写报告文件**再回读。

## 端到端流水线（当前可用）

```powershell
# 0) 前置：DefaultGame.ini 的 DirectoriesToAlwaysCook 覆盖
#    /Game/Characters/Player/057_Akane_fashion3
#    /Game/Characters/Player/057_Akane_fashion2      ← 共享骨架所在目录，必须 cook 才能保住引用
#    /Game/Characters/Player/057_Akane
#    /Game/Characters/Player/Common_ter

# 1) 准备输入 FBX（Blender 导出后删掉 Armature Null 节点）
Copy-Item variants\G_base_structure.fbx $W\patch\in.fbx
& $PY $ADDON\fbx2json.py $W\patch\in.fbx
& $PY $TOOLS\edit_fbx_json.py $W\patch\in.json
& $PY $ADDON\json2fbx.py $W\patch\noroot.json
Copy-Item $W\patch\noroot.fbx SourceAssets\player_057_Akane_fashion3_skin.fbx

# 2) UE 导入
& $UE @BASE -run=pythonscript "-Script=$SA\ImportAkaneT.py"

# 3)（可选）4 级 LOD
& $UE @BASE -run=pythonscript "-Script=$SA\MakeLOD4.py"

# 4) 绑共享骨架 + 材质槽指向游戏真实材质
& $UE @BASE -run=pythonscript "-Script=$SA\FixupU2.py"      # 骨架 → 057_Akane_fashion2/..._Skeleton
& $UE @BASE -run=pythonscript "-Script=$SA\FixupMatOnly.py" # 材质（保留骨架）

# 5) cook：版本号按「带不带 morph」选（见 SKILL.md 三步法）
#    不带 morph → 下面这样（versioned）
#    带 morph   → 末尾追加 -unversioned
& $UE $PROJ -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI `
   -DDC=NoZenLocalFallback "-LocalDataCachePath=$DDC" -UTF8Output

# 5b) 带 morph 的额外三步（脚本在 scripts/templates/）
#   a. prune_morphs.py：白名单 + 稀疏化（0.01cm）+ MORPH_DUMMY 垫位 → armature_nodetype='ROOT'
#   b. fbx2json.py → drop_attr.py → json2fbx.py：只删 Armature 的 NodeAttribute
#   c. ImportAkaneF2MorphRaw.py：import_rotation(0,0,0) + import_uniform_scale 0.01
#   自检：meshverify validate(bones=360) / poses(root 非 90°) / morphchk(sumBatches==expect, NaN=0) / ver(bUnversioned=True)

# 6) 组装 pack（只打包网格；骨架/材质/ABP 都不打包）
$DEST = "$W\pack\HT\Content\Characters\Player\057_Akane_fashion3"
Copy-Item "$COOK\player_057_Akane_fashion3_skin.uasset" $DEST
Copy-Item "$COOK\player_057_Akane_fashion3_skin.uexp"   $DEST

# 7) retoc 打包 + 补 .pak 存根
& $RT to-zen --version UE5_6 "$W\pack" "$W\zzz_Akane_StrapsHotpants_999_P.utoc"
Copy-Item "<任意社区 mod 的 347B pak.disabled>" "$W\zzz_Akane_StrapsHotpants_999_P.pak"

# 8) 校验（发布前必做）
& $DN2 $EM "$DEST\player_057_Akane_fashion3_skin.uasset" map.txt   # 导入表需含 shared skeleton
& $DN  $MV render  $W ...\player_057_Akane_fashion3_skin            # LODs=4
& $DN  $MV validate $W ...\player_057_Akane_fashion3_skin           # vert0.Pos Z≈150

# 9) 安装（先退出游戏！）
Copy-Item "$W\zzz_*" "$GAME\Client\WindowsNoEditor\HT\Content\Paks\AuroraMods\AU GRP - <角色>\<mod名>\"
```

## 当前可用基线（2026-11 实战版：完整 83 表情 Morph + 自定义 MIC 贴图 + 零穿模）

| 项 | 配置 |
|---|---|
| cook | `-unversioned`（`bUnversioned = True`，带 morph 必须） |
| morph | 完整 83 个游戏白名单表情（`prune_morphs.py` 裁剪 + 稀疏化 + `Basis` 眼部偏移修复，`MorphData ≈ 1615`，`NaN=0`） |
| FBX 后处理 | `fbx2json.py` → 只删 Armature Null `NodeAttribute`（保留 Model）→ `json2fbx.py` |
| UE 导入 / Fixup | `ImportAkaneF2MorphRaw.py`（`Rotator(0,0,0)` + `scale 0.01`）+ `FixupMDGarment.py` |
| LOD | 1 级（社区 mod 普遍如此；`regenerate_lod` 在 50k+ 顶点网格上可能挂死，默认跳过） |
| 身体材质 | `MIC_SkinBody`（父材质指向游戏 `MI_player_057_Akane_fashion2_a`，覆盖 4 张皮肤贴图，父材质不打包） |
| 服装材质 | 路线 1 游戏材质，或路线 2 自建 MIC（父材质指向游戏同槽位 `MI_player_...`，覆盖自建 BaseColor / Normal 贴图） |
| Skeleton | `/Game/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin_Skeleton`（360 骨，不打包，cook 目录包含 fashion2） |
| PostProcessAnimBlueprint | 空（不需要 Ctrl+K 时） |
| 离线校验 | `meshverify validate / poses / ver / mic` + `morphprobe` + Blender 65° 前踢 QC 渲染 |
| 容器 | `zzz_Akane_<Name>_f2_999_P.{utoc,ucas,pak}`（347B `.pak` 存根必须有！） |
| 版本归档与安装 | 每次改包递增语义化版本号，同步 `out/`、`mod.json` 与 `AuroraMods` 目录名，旧版自动 `.pak.disabled` |

## 材质与外观（详见 references/materials.md）

- 三条路线：**游戏材质**（零风险）＞ **MIC + 自建贴图**（推荐）＞ 自建 Material（❌ 灰格子）。
- 身体皮肤：必须用 `fashion3_a` + 作者 4 张贴图；不要换成"皮肤材质"。
- 头饰红白：那是游戏发型贴图自带花纹；要黑蝴蝶结就打包作者的 `Bowknot/Akane057_fashion3_Bowknot_skin` 资产。

## 手工修改（详见 references/manual-edit.md）

- `make_editable_blend.py`：生成按部件彩色材质的可编辑工程（`work\editable\..._edit.blend`）。
- 用户只改形状（Tab/L/G/S/R/H/Alt+H/Alt+S），改完保存；agent 重新导出、fixup、cook、打包、装机。
- 常见问题：顶点嵌在身体里 → 选中身体按 H 隐藏；精确移动 → G 后按轴再输入数字（1 = 1cm）。

## 迭代效率建议

- 每次构建 ≈ 导入 40~90s + cook 40~60s + 打包 20s；**LOD 生成会额外 2~5 分钟且可能挂死，默认跳过**。
- 换版本前先确认游戏已退出（`Get-Process HTGame`），否则文件被占用、替换失败。
- 一次准备多个候选版本（不同材质），减少"改→cook→等用户重启"的往返。

## 其他角色/槽位复用要点

- 先按"侦察"流程确定**该槽位真实资产在哪个包**（PatchPaks 很常见）。
- 共享骨架路径按角色替换：`/Game/Characters/Player/<ID>_<Name>_fashion2/player_<ID>_<Name>_fashion2_skin_Skeleton`。
- 容器名前缀改成能压过该资产所在 patch 包的数字（`zzz_..._999_P` 通用）。
- 每个角色一个 `AU GRP - <角色名>` 分组目录。
