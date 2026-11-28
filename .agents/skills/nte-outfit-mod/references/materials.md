# 材质路线（NTE 服装 mod）

给 mod 网格上材质有**三条路线**，风险从低到高。**不要走第三条**——实测失败。

## 路线 1：直接引用游戏自带材质（零风险，首选）

网格的材质槽直接指向游戏里已存在的材质资产路径，容器里**不打包任何材质**。cook 时这些引用保留为 import，运行时由游戏解析。

明音凛（057_Akane）可用材质路径（都在游戏 pak 里，名称可用 `retoc list --path` 确认）：

| 路径 | 用途猜测 |
|---|---|
| `/Game/Characters/Player/057_Akane_fashion3/ter/cloth_ter/MI_player_057_Akane_fashion3_a` | fashion3（全金属摇滚）主布料（含皮肤区域贴图） |
| `.../057_Akane_fashion3/ter/cloth_ter/MI_player_057_Akane_fashion3_b` | fashion3 副布料 |
| `.../057_Akane_fashion2/ter/cloth_ter/MI_player_057_Akane_fashion2_a` / `_b` / `..._b` | fashion2（校服）布料 |
| `.../057_Akane_fashion4/ter/cloth/MI_player_057_Akane_fashion4_01..04` | fashion4 布料 |
| `.../057_Akane_nighty/ter/cloth/MI_player_057_Akane_nighty_a` / `_b` | 睡衣（偏浅色） |
| `.../057_Akane_fashion2/ter/hair_ter/MI_player_057_Akane_fashion2_hair2` | 发型（含发饰丝带花纹） |
| `.../057_Akane/ter/face/MI_player_057_Akane_face_new` / `_eyelash` / `_eyes` / `_gaoguang` | 脸/睫毛/眼/高光 |
| `.../057_Akane/ter/hair/MI_player_057_Akane_hair1` | 另一束头发 |

**身体皮肤**也走这条路线，但需要配合路线 1 的变体：见下面「身体与皮肤」。

## 路线 2：MaterialInstance + 自建贴图（可控外观，推荐进阶）

**参考实证**：社区可用 mod「九原·自律时间-黑珍珠NSFW版」容器里只有 **1 个 MaterialInstance + 4 张贴图 + 网格**，说明这是游戏认可的做法。

原理：游戏材质是**卡通渲染材质实例链**，新材质只要挂同一个父材质并覆盖参数，就**不需要自定义 shader**，所以能加载。

### 游戏材质的真实结构（实例）

`MI_player_057_Akane_fashion3_a`：
- `Parent` = `/Game/CoreMaterials/Character/ToonMaterial/Instances/MI_CharacterToon_Lit_MatCap`
- Texture 参数：`BaseColor`、`ID_Tex`、`LightMap`、`RampAltas`、`NomralMap`、`SkilHighLightMatCap`、`Matcap2/3/4` 等 12 个
- Vector 参数：`BaseColor`、`SkinBlendColor`、`ID0_BaseColor`、`SkilColor1/2`、`SpecColor2/3/4` 等 20 个
- Scalar 参数：`RampID`、`RampID1`、`RimLight`、`ShadowOffsetRange`、雨滴相关等 59 个

### 做法（UE Python，`fixup_custom_mic_textures.py` 模板）

1. 在项目里建**占位父材质**：`/Game/CoreMaterials/Character/ToonMaterial/Instances/MI_CharacterToon_Lit_MatCap`
   （新 MIC 资源占位即可；cook 时不打包它 → 运行时解析到游戏真正的父材质）
2. 导入自建贴图：PNG → `unreal.AssetImportTask` + `unreal.TextureFactory()` →
   放到 `/Game/.../<角色>_fashionN/ter/cloth_ter/T_Custom_*`
3. 建 MaterialInstanceConstant（`MaterialInstanceConstantFactoryNew`），
   - `mel.set_material_instance_parent(mic, 占位父材质)`
   - `mel.set_material_instance_texture_parameter_value(mic, "BaseColor", 贴图)`
   - `mel.set_material_instance_vector_parameter_value(mic, "BaseColor", LinearColor(1,1,1,1))`
4. 网格材质槽指向这些 MIC
5. cook 后把 **MIC 的 .uasset/.uexp + 贴图的 .uasset/.uexp/.ubulk** 一起打进容器（父材质/占位不打包）

### 贴图注意

- 自建 Texture2D 可以正常 cook 与加载（参考 mod 已实证）。
- cook 输出里贴图会带 `.ubulk`（BC 压缩后的 mip 数据），**三件套都要拷**。
- 贴图尺寸 256/512 足够；用 `TextureFactory` 默认压缩即可（`TC_DEFAULT` 会走 BC7/DXT）。

## 路线 3：全新 Material（❌ 实测不可用）

用 `MaterialFactoryNew` 新建 `M_*` 材质 + 连线（BaseColor/Roughness/Metallic/Specular）→ cook 能成功，
但**游戏里加载失败，回退到 `WorldGridMaterial`**，表现就是衣服变成**灰白格子**。

原因与 morph target 类似：全新材质的 shader map 是 stock 引擎编出来的，与游戏的定制分支不兼容。
**结论：永远不要自建 Material，只自建 MaterialInstance（父材质必须指向游戏材质路径）。**

## 身体与皮肤（重要）

- 角色身体在网格里是**独立网格岛**（明音凛原 mod 的 57k 面大块里有约 10,214 顶点的裸体：躯干/手臂/手/大腿；另有一段小腿+脚）。
- 皮肤颜色能正常的真正原因：**原 mod 容器自带 4 张改过的服装贴图**（`T_player_057_Akane_fashion3_01_d/id/m/n`，同名覆盖游戏贴图），这些贴图里画了皮肤区域；身体 UV 指向这些区域，所以身体用 `fashion3_a` 材质就渲染成皮肤。
- 因此：**身体材质槽 = `MI_player_057_Akane_fashion3_a`，并且必须把作者这 4 张贴图一起打进容器**。少了贴图身体就会是黑红/灰白斑纹。
- 不要试图给身体换"皮肤材质"（如 `MI_player_057_Akane_fashion2_a`）：那是校服布料，UV 对不上会发白发灰。

## 材质槽数量会被 UE 导入裁剪

UE 导入 FBX 时只创建**实际被面用到的**材质槽，未使用的槽会被丢掉 → **后续槽位索引整体前移**。

对策：导入后用 `meshverify mat` 打印实际槽位，再按"实际索引"写 fixup 映射；或让 Blender 导出时保证每个槽都有面（占位三角面）。

## 材质验证办法

```powershell
# 1) cook 后网格的槽位 → 材质路径
& $DN $MV mat <容器目录> <pkg路径> out_mat.txt
# 2) 网格导入表：确认引用的是游戏路径还是自建 MIC/贴图
& $DN2 $EM <pack>\...\xxx.uasset out_map.txt
# 3) 容器内是否真的带上了材质/贴图
& $RT -a $KEY list <容器>.utoc --path
```

## 材质相关症状速查

| 症状 | 原因 | 处理 |
|---|---|---|
| 灰白格子（WorldGrid） | 材质加载失败（自建 Material / 缺失依赖） | 改走路线 1 或 2 |
| 纯黑/纯灰 | 材质槽指向不存在的路径 → 默认材质 | 用 `meshverify mat` 核对路径 |
| 皮肤黑红紧身衣 | 身体用了服装材质但**缺作者贴图** | 打包作者 4 张贴图 |
| 皮肤发白发灰 | 身体材质换成了校服/其它布料，UV 对不上 | 身体回到 `fashion3_a` |
| 身体消失 | 把含身体的 section 整段删了 | 保留身体岛；用岛分析区分身体/衣服 |
| 头饰红白不变 | 那是**游戏发型材质自带的丝带花纹**，不是独立几何 | 只能替换游戏蝴蝶结资产（作者 Bowknot 网格），或接受 |
