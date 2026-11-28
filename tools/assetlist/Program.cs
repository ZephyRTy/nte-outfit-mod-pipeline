using System;
using System.IO;
using System.Linq;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

class Program
{
    // args: <filter> <outTxt> [modDir]
    // 列出游戏（或 mod 容器）中所有匹配 filter 的资产路径
    static void Main(string[] args)
    {
        string filter = args.Length > 0 ? args[0] : "Characters/Player";
        string outTxt = args.Length > 1 ? args[1] : @"D:\project\mod\work\_assetlist.txt";
        string modDir = args.Length > 2 ? args[2] : null;

        string gamePaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        DefaultFileProvider provider;
        if (modDir != null)
            provider = new DefaultFileProvider(new DirectoryInfo(modDir), new[] { new DirectoryInfo(gamePaks) },
                SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        else
            provider = new DefaultFileProvider(gamePaks, SearchOption.TopDirectoryOnly, true,
                new VersionContainer(EGame.GAME_UE5_6));

        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));

        var all = provider.Files.Keys.ToList();
        Console.WriteLine($"total files = {all.Count}");

        var hits = all.Where(k => k.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                      .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
                      .ToList();
        File.WriteAllLines(outTxt, hits);
        Console.WriteLine($"filter='{filter}' matched={hits.Count} -> {outTxt}");
        foreach (var h in hits.Take(20)) Console.WriteLine("  " + h);
    }
}
