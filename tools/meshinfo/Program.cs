using System;
using System.IO;
using System.Linq;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

class Program
{
    static void Main()
    {
        string modDir = @"D:\project\mod\work\source_mod\AU GRP - 明音凛·全金属摇滚\AkaneFullMetalRock-V1-BodyTypeToggleMod-Ctrl+K AutoSwitchingOnOff\AkaneFullMetalRock-V1-BodyTypeToggleMod-Ctrl+K AutoSwitchingOnOff";
        string paksDir = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        var provider = new DefaultFileProvider(new DirectoryInfo(modDir), new[] { new DirectoryInfo(paksDir) }, SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        provider.MappingsContainer = new FileUsmapTypeMappingsProvider(@"D:\project\mod\work\NTE_v1.3.usmap");
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));

        Console.WriteLine("=== All 057_Akane files in game+mod (excluding L10N/Animation) ===");
        foreach (var k in provider.Files.Keys.Where(k => k.Contains("057_Akane", StringComparison.OrdinalIgnoreCase) && !k.Contains("L10N") && !k.Contains("Animation") && k.EndsWith(".uasset")).OrderBy(k => k))
            Console.WriteLine("  " + k);

        var ipkg = provider.LoadPackage("HT/Content/Characters/Player/057_Akane_fashion3/player_057_Akane_fashion3_skin");
        var pkg = (IoPackage)ipkg;
        Console.WriteLine("\n=== ImportMap of fashion3_skin ===");
        for (int i = 0; i < pkg.ImportMap.Length; i++)
        {
            var r = pkg.ResolveObjectIndex(pkg.ImportMap[i]);
            Console.WriteLine($"  IMP[{-i-1}] idx={pkg.ImportMap[i]} -> name={r?.Name} path={r?.GetPathName()}");
        }

        var mesh = ipkg.GetExports().OfType<USkeletalMesh>().First();
        Console.WriteLine($"\n=== Mesh Skeleton index = {mesh.Skeleton} ===");
        for (int i = 0; i < mesh.SkeletalMaterials.Length; i++)
        {
            var m = mesh.SkeletalMaterials[i];
            if (i < 12 || i == 73 || i >= 106)
                Console.WriteLine($"  [{i}] slot={m.MaterialSlotName} idx={m.MaterialInterface} -> {m.MaterialInterface?.ResolvedObject?.GetPathName()}");
        }
    }
}
