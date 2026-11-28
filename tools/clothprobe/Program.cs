using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

// 探测：骨骼网格里有没有布料（Chaos Cloth）数据
// usage: clothprobe <containerDir> <packagePath>
class Program
{
    const string Usmap = @"D:\project\mod\work\NTE_v1.3.usmap";
    const string AesKey = "0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7";

    static void Main(string[] args)
    {
        string containerDir = args[0];
        string path = args[1].Replace('\\', '/').TrimEnd('/');
        var extra = new List<DirectoryInfo>();
        foreach (var d in new[] { @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks",
                                  @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\PatchPaks" })
            if (Directory.Exists(d)) extra.Add(new DirectoryInfo(d));

        var provider = new DefaultFileProvider(new DirectoryInfo(containerDir), extra.ToArray(),
            SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        if (File.Exists(Usmap)) provider.MappingsContainer = new FileUsmapTypeMappingsProvider(Usmap);
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey(AesKey));

        var pkg = provider.LoadPackage(path);
        var mesh = pkg?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
        if (mesh == null) { Console.WriteLine("no mesh"); return; }

        // 材质路径
        try
        {
            var sms = mesh.SkeletalMaterials;
            Console.WriteLine("SkeletalMaterials=" + sms.Length);
            for (int i = 0; i < sms.Length; i++)
            {
                string slot = ""; string matp = "?";
                try { slot = sms[i].MaterialSlotName.ToString(); } catch { }
                try { matp = sms[i].MaterialInterface?.ResolvedObject?.GetPathName() ?? "null"; } catch { }
                Console.WriteLine("  slot" + i + " " + slot + " -> " + matp);
            }
        }
        catch (Exception e) { Console.WriteLine("materials err " + e.Message); }
        // ClothingAssets 属性
        try
        {
            var prop = mesh.GetType().GetProperty("ClothingAssets");
            var val = prop?.GetValue(mesh);
            if (val is Array arr) Console.WriteLine("ClothingAssets=" + arr.Length);
            else Console.WriteLine("ClothingAssets=" + (val == null ? "null" : val.ToString()));
        }
        catch (Exception e) { Console.WriteLine("ClothingAssets err " + e.Message); }

        for (int i = 0; i < mesh.LODModels.Length; i++)
        {
            var lod = mesh.LODModels[i];
            var cvb = lod.ClothVertexBuffer;
            string info = "LOD" + i + " clothVertexBuffer=" + (cvb == null ? "null" : "present");
            if (cvb != null)
            {
                foreach (var p in cvb.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                             .Concat(cvb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()))
                {
                    object v = null;
                    try { v = p is PropertyInfo pi ? pi.GetValue(cvb) : ((FieldInfo)p).GetValue(cvb); } catch { continue; }
                    if (v is Array a) info += " " + p.Name + "=" + a.Length;
                }
            }
            Console.WriteLine(info);
        }
        Console.WriteLine("CLOTHPROBE_DONE");
    }
}
