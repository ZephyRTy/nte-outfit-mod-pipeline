# 裸模母本（只读基线）

**规则：任何后续模型都必须从这里复制出去做，禁止直接改这两个文件。**

## 文件

| 文件 | 大小 | 用途 |
|---|---|---|
| `nude_master.fbx` | 5,058,012 B | 唯一合法起点。所有变体构建脚本的第一个参数都指向它的**副本** |
| `nude_master.blend` | 59,446,434 B | 同一状态的 Blender 工程，用于手工检查/渲染 |
| `skin_tex\` | 4 套 × 3 文件 | 已重命名为 `fashion2` 的 4 张皮肤贴图（`_d/_id/_m/_n`，打包直拷） |
| `placeholder\T_player_057_Akane_fashion2_01_d.png` | 748,953 B | UE 工程占位贴图（供 `FixupNudeF2.py` 导入） |
| `stub_999_P.pak` | 347 B | IoStore 容器挂载必需的 `.pak` 存根 |
| `game_morph_whitelist.txt` | 1,961 B | 游戏 133 名表情形态键白名单（供 `prune_morphs.py` 过滤） |

两个文件已设 **只读**。要改基线必须显式去掉只读并在此处记录原因。

## 已验证内容（2026-11-26）

```
MESH            player_057_Akane_fashion2_skin
verts           31,460
faces           61,956
material slots  8
  0 player_057_Akane_hair_02    11,639 faces
  1 shadowglass                     78
  2 face                         5,176
  3 " eyelash"                   1,272
  4 eyes                           336
  5 eyelight                       124
  6 player_057_Akane_hair_01    16,441
  7 cloth1                      26,890   <- 身体（皮肤槽，权重取样只用这一槽）
shape keys      116（含 index 1 的 MORPH_DUMMY 占位，保护 look_U 不被 FBX 导出丢弃）
vertex groups   200
armature        player_057_Akane_fashion2_skin_Skeleton, 360 bones
```

**裸模自证**：无任何服装/头饰材质槽，槽数只有 8（含衣服的版本是 9 槽），
`trisSum` 与 `faces` 完全相等（61,956），不存在残留几何。

## 与下游的一致性（该母本已产出过的合法包）

用它走完整条链得到的 `zzz_Akane_NudeBody_f2_999_P` 结构自检全部通过：

```
bones=360  lods=1  morphs=82
sections=8  MaxBoneInfluences=4
trisSum=61956        (与 faces 一致)
vert0.Pos = X=4.629 Y=-2.613 Z=150.769   (与游戏基线一致)
weightsSample=2000 zeroWeightVerts=0  avgWeightSum=255.0000
MorphData=3160  min/max per morph=82  nonMono=0  NaN=0
bUnversioned = True
MIC_SkinBody.Parent = MI_player_057_Akane_fashion2_a + 4 张贴图
```

## 复制流程

```powershell
# 推荐：用工具新建（自动复制 + 校验 + 生成清单）
# 注意：本机执行策略限制，必须用 -ExecutionPolicy Bypass 调用
powershell -NoProfile -ExecutionPolicy Bypass -File D:\project\mod\tools\new_build.ps1 -Name jacket_test

# 产出：
#   work\builds\夹克试验\base.fbx         <- 母本副本（构建脚本用这个）
#   work\builds\夹克试验\README.txt       <- 该次构建的流水线清单
```

手工复制也可以，但**必须**校验哈希：

```powershell
Get-FileHash work\builds\夹克试验\base.fbx -Algorithm SHA256
# 应等于 SHA256.txt 里 nude_master.fbx 那一行
```

## 绝对不要做的事

1. 不要 `prune_morphs.py` 直接输出到母本（会删掉 34 个 morph，母本从此不可逆）
2. 不要把服装合并进母本（合并后的网格只能存在于 `work\builds\<名>\` 里）
3. 不要为了"省一步"直接在母本上跑 `build_*.py`（那些脚本会原地改网格）
4. 不要在母本上试 `remesh` / `decimate` / `solidify` 之类的破坏性操作
