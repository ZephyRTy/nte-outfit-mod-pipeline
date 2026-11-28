using System;
using System.IO;
using System.Linq;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.UnrealTypes;
using UAssetAPI.Unversioned;

class Program
{
    static void Main(string[] args)
    {
        var usmap = new Usmap(@"D:\project\mod\work\NTE_v1.3.usmap");
        var asset = new UAsset(args[0], EngineVersion.VER_UE5_6, usmap);
        Console.WriteLine($"== {Path.GetFileName(args[0])} Exports={asset.Exports.Count} Imports={asset.Imports.Count} ==");
        for (int i = 0; i < asset.Imports.Count; i++)
        {
            var imp = asset.Imports[i];
            Console.WriteLine($"  IMP[{-i-1}] class={imp.ClassName} pkg={imp.ClassPackage} outer={imp.OuterIndex} name={imp.ObjectName}");
        }
        var main = asset.Exports.OrderByDescending(x => x.SerialSize).First();
        if (main is NormalExport ne)
        {
            Console.WriteLine($"== Main Export {ne.ObjectName} props={ne.Data.Count} ==");
            foreach (var p in ne.Data)
                Console.WriteLine($"  {p.Name} ({p.GetType().Name}) = {p}");
        }
    }
}
