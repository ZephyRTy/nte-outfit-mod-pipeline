# 常用命令模板

变量约定：
- `$KEY` = `0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7`（CN AES key）
- `$GAME` = `G:\Neverness To Everness`
- `$TOOLS` = 工具根目录。`retoc.exe`、`meshverify` / `exportmap` / `morphprobe` 的源码都随本 skill 提供在
  `scripts/tools/`（`retoc` 直接可用，三个 C# 工具 `dotnet build` 一次即可），把产物目录当 `$TOOLS` 的子目录用
- `$RT` = `$TOOLS\retoc.exe`
- `$UE` = `$TOOLS\NTE-UE5.6-custom\Engine\Binaries\Win64\UnrealEditor-Cmd.exe`
- `$PROJ` = `D:\project\mod\work\UE_Project\HT\HT.uproject`

## 1. 侦察容器内容

```powershell
# 列出容器内所有 uasset 虚拟路径
& $RT -a $KEY list "$GAME\Client\WindowsNoEditor\HT\Content\PatchPaks\pakchunk2-Windows_0_P.utoc" --path

# 容器信息（mount/chunks/packages/flags/compression）
& $RT info "<mod>\Xxx_P.utoc"

# 在 Paks / PatchPaks 里搜目标角色资产
Get-ChildItem "$GAME\Client\WindowsNoEditor\HT\Content\Paks","$GAME\Client\WindowsNoEditor\HT\Content\PatchPaks" -Filter *.utoc |
  ForEach-Object { & $RT -a $KEY list $_.FullName --path } |
  Select-String "057_Akane.*_Skeleton\.uasset"
```

## 2. 资产结构检查（meshverify）

```powershell
$DN = "$TOOLS\dotnet10\dotnet.exe"; $MV = "$TOOLS\meshverify\bin\Debug\net10.0\meshverify.dll"
$PKGDIR = "<容器目录或 legacy 目录>"
$PKG = "HT/Content/Characters/Player/057_Akane_fashion3/player_057_Akane_fashion3_skin"

& $DN $MV slots    $PKGDIR $PKG out_slots.txt   # 材质槽名 + 形态键名/顺序
& $DN $MV mat      $PKGDIR $PKG out_mat.txt     # 槽位 -> 真实材质资产路径 + 骨骼数
& $DN $MV dump     $PKGDIR $PKG out_dump.txt    # Skeleton / LODInfo / MorphTargets / ABP 等属性
& $DN $MV render   $PKGDIR $PKG out_render.txt  # LOD 数、段数、顶点、UV、morph batch
& $DN $MV poses    $PKGDIR $PKG out_poses.txt   # RefBonePose（判断绑定姿势是否正确）
& $DN $MV validate $PKGDIR $PKG out_val.txt     # 索引越界 / 权重和 / 顶点坐标轴（Z-up 检查）
& $DN $MV ver      $PKGDIR $PKG out_ver.txt     # 包版本 + 自定义版本（0 表示 unversioned）
& $DN $MV raw      $PKGDIR $PKG out_raw\        # 导出 uasset/uexp 原始块
```

> `dump`/`mat` 里 `Skeleton = -23` 这类负数是**未解析的导入索引**，要看导入表才知道真实路径，不要当成 null。

## 3. 读 cook 后 uasset 的导入表（exportmap）

```powershell
$DN2 = "C:\Program Files\dotnet\dotnet.exe"; $EM = "$TOOLS\exportmap\bin\Debug\net8.0\exportmap.dll"
& $DN2 $EM "<pack>\HT\Content\...\player_057_Akane_fashion3_skin.uasset" out_map.txt
# 关注：IMP[n] 里的 /Game/... 包路径、Skeleton、ABP、材质
```

## 4. UE 导入 / 修资产

```powershell
$BASE = @($PROJ,'-unattended','-nop4','-NullRHI','-DDC=NoZenLocalFallback',
          '-LocalDataCachePath=D:\project\mod\work\UE_DDC','-UTF8Output')

& $UE @BASE -run=pythonscript "-Script=<SourceAssets>\ImportXxx.py"
& $UE @BASE -run=pythonscript "-Script=<SourceAssets>\FixupXxx.py"
```

Python 里关键 API：
- `unreal.FbxImportUI()` / `unreal.AssetImportTask()` / `asset_tools.import_asset_tasks([task])`
- `ui.skeletal_mesh_import_data.set_editor_property('import_morph_targets', False)`   # 带 morph 时改 True
- `ui.skeletal_mesh_import_data.set_editor_property('import_rotation', unreal.Rotator(-90.0, 0.0, 0.0))`  # 仅无 morph；带 morph 用 Rotator(0,0,0) + import_uniform_scale 0.01
- `unreal.EditorAssetLibrary.rename_asset(old, new)`（骨架绑定到共享路径靠它）
- `mesh.set_editor_property("materials", mats)`、`mesh.set_editor_property("post_process_anim_blueprint", cls)`
- `mesh.regenerate_lod(new_lod_count=4, regenerate_even_if_imported=True, generate_base_lod=False)`
- 注意：命令模式下 Python `print` 不一定出现在日志里 → 把结果写文件并回读。

## 5. Cook（带版本！）

```powershell
$INIT = @'
[/Script/UnrealEd.ProjectPackagingSettings]
BuildConfiguration=PPBC_Development
ForDistribution=False
bCookAll=False
bSkipEditorContent=False
bShareMaterialShaderCode=False
+DirectoriesToAlwaysCook=(Path="/Game/Characters/Player/057_Akane_fashion3")
+DirectoriesToAlwaysCook=(Path="/Game/Characters/Player/057_Akane_fashion2")
+DirectoriesToAlwaysCook=(Path="/Game/Characters/Player/057_Akane")
+DirectoriesToAlwaysCook=(Path="/Game/Characters/Player/Common_ter")
'@
# 写到 $PROJ\..\Config\DefaultGame.ini（即 UE_Project\HT\Config\DefaultGame.ini）

& $UE $PROJ -run=Cook -TargetPlatform=Windows -unattended -nop4 -NullRHI `
   -DDC=NoZenLocalFallback "-LocalDataCachePath=D:\project\mod\work\UE_DDC" -UTF8Output
```

Cook 产物：`work\UE_Project\HT\Saved\Cooked\Windows\HT\Content\Characters\Player\057_Akane_fashion3\*.uasset/.uexp`

## 6. 打包容器（retoc）

```powershell
# pack 目录结构：<pack>\HT\Content\...
& $RT to-zen --version UE5_6 "<pack>" "<out>\zzz_<Name>_999_P.utoc"
# 产物：zzz_<Name>_999_P.utoc / .ucas / .pak（.pak 是 347B 存根，必须保留！）
```

## 7. 安装 / 开关 / 回退

```powershell
$DEST = "$GAME\Client\WindowsNoEditor\HT\Content\Paks\AuroraMods\AU GRP - 明音凛·全金属摇滚\明音凛·全金属摇滚-背带热裤"
# 安装前必须确认游戏已退出
Get-Process HTGame -ErrorAction SilentlyContinue
Copy-Item "<out>\*" $DEST -Force
# 禁用（Aurora 视角）：Rename-Item "$DEST\zzz_X_999_P.pak" "zzz_X_999_P.pak.disabled"
# 彻底禁用：把整个 mod 文件夹移出 AuroraMods
```
