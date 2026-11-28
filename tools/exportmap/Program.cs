using System;
using System.IO;
using System.Linq;
using UAssetAPI;
using UAssetAPI.UnrealTypes;
using UAssetAPI.Unversioned;

// 用法: exportmap <uasset 路径> [输出txt]
// 打印 UAsset 的版本信息与导出表：序号、对象名、类索引、OuterIndex、SerialSize、SerialOffset
class Program
{
    static void Main(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("usage: exportmap <uasset> [out.txt]");
            return;
        }
        var usmap = new Usmap(@"D:\project\mod\work\NTE_v1.3.usmap");
        var asset = new UAsset(args[0], EngineVersion.VER_UE5_6, usmap);
        var lines = new System.Collections.Generic.List<string>();
        lines.Add($"=== {Path.GetFileName(args[0])}  Exports={asset.Exports.Count} Imports={asset.Imports.Count} PackageFlags={asset.PackageFlags}");
        lines.Add("EngineVersion: (api 不支持)");
        lines.Add("CustomVersions: (略)");

        long total = 0;
        for (int i = 0; i < asset.Exports.Count; i++)
        {
            var e = asset.Exports[i];
            total += e.SerialSize;
            lines.Add($"[{i}] {e.ObjectName} classIdx={e.ClassIndex} outer={e.OuterIndex} size={e.SerialSize} offset={e.SerialOffset}");
        }
        lines.Add($"total serial size = {total}");
        lines.Add("Imports:");
        for (int ii = 0; ii < asset.Imports.Count; ii++)
        {
            var im = asset.Imports[ii];
            lines.Add($"  IMP[{ii}] {im.ObjectName} class={im.ClassName} outer={im.OuterIndex}");
        }
        string outTxt = args.Length > 1 ? args[1] : args[0] + ".exportmap.txt";
        File.WriteAllLines(outTxt, lines, new System.Text.UTF8Encoding(false));
        Console.WriteLine($"已写出 {outTxt} 行数 {lines.Count} exports={asset.Exports.Count} totalSize={total}");
    }
}
