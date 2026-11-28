using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

class Program
{
    // args: assetPath outObj [lod] [exclude] [modDir] [torsoSplit]
    // torsoSplit=1 时：被排除的 section 只删除「躯干区域」的三角形，手臂等保留
    static void Main(string[] args)
    {
        string path = args[0];
        string outObj = args[1];
        int lod = args.Length > 2 && args[2] != "-" ? int.Parse(args[2]) : 0;

        var exclude = new HashSet<int>();
        if (args.Length > 3 && args[3] != "-")
            foreach (var s in args[3].Split(',')) exclude.Add(int.Parse(s.Trim()));

        string modDir = args.Length > 4 && args[4] != "-" ? args[4] : null;
        bool torsoOnly = args.Length > 5 && args[5] == "1";

        string gamePaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        DefaultFileProvider provider;
        if (modDir != null)
            provider = new DefaultFileProvider(new DirectoryInfo(modDir), new[] { new DirectoryInfo(gamePaks) },
                SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        else
            provider = new DefaultFileProvider(gamePaks, SearchOption.TopDirectoryOnly, true,
                new VersionContainer(EGame.GAME_UE5_6));
        provider.MappingsContainer = new FileUsmapTypeMappingsProvider(@"D:\project\mod\work\NTE_v1.3.usmap");
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));

        var mesh = provider.LoadPackage(path).GetExports().OfType<USkeletalMesh>().First();
        var m = mesh.LODModels[lod];
        var verts = m.VertexBufferGPUSkin.VertsFloat;
        var idx = m.Indices.Buffer;

        var tris = new List<(uint a, uint b, uint c)>();
        int removed = 0, kept = 0;
        for (int i = 0; i < m.Sections.Length; i++)
        {
            var s = m.Sections[i];
            int bi = (int)s.BaseIndex, nt = (int)s.NumTriangles;
            bool excl = exclude.Contains(i);
            for (int t = 0; t < nt; t++)
            {
                int o = bi + t * 3;
                uint ia = idx[o], ib = idx[o + 1], ic = idx[o + 2];
                if (excl)
                {
                    if (torsoOnly)
                    {
                        // 计算三角形中心（厘米）
                        var pa = verts[ia].Pos; var pb = verts[ib].Pos; var pc = verts[ic].Pos;
                        double cx = (pa.X + pb.X + pc.X) / 3.0;
                        double cz = (pa.Z + pb.Z + pc.Z) / 3.0;
                        // 躯干判定：横向在身体宽度内，且高度在上衣范围
                        bool isTorso = Math.Abs(cx) < 17.0 && cz > 99.0 && cz < 152.0;
                        if (!isTorso) { tris.Add((ia, ib, ic)); kept++; continue; }
                    }
                    removed++;
                    continue;
                }
                tris.Add((ia, ib, ic));
            }
        }

        Console.WriteLine($"exporting {path} LOD{lod}");
        Console.WriteLine($"  verts={verts.Length} tris={tris.Count} removed={removed} keptFromExcluded={kept} sections={m.Sections.Length}");
        for (int i = 0; i < m.Sections.Length; i++)
            Console.WriteLine($"   sec[{i}] mat={m.Sections[i].MaterialIndex} tris={m.Sections[i].NumTriangles}" +
                              (exclude.Contains(i) ? "  <EXCLUDED>" : ""));

        var inv = CultureInfo.InvariantCulture;
        using var w = new StreamWriter(outObj);
        w.WriteLine("# exported from Neverness To Everness");
        w.WriteLine($"# source: {path} LOD{lod} excluded={string.Join(",", exclude)} torsoOnly={torsoOnly}");
        foreach (var v in verts) w.WriteLine(string.Format(inv, "v {0:F6} {1:F6} {2:F6}", v.Pos.X, v.Pos.Y, v.Pos.Z));
        foreach (var v in verts)
        {
            var uv = (v.UVs != null && v.UVs.Length > 0) ? v.UVs[0] : default;
            w.WriteLine(string.Format(inv, "vt {0:F6} {1:F6}", uv.U, uv.V));
        }
        foreach (var t in tris) w.WriteLine($"f {t.a + 1}/{t.a + 1} {t.b + 1}/{t.b + 1} {t.c + 1}/{t.c + 1}");
        Console.WriteLine("written " + outObj + " (" + new FileInfo(outObj).Length + " bytes)");
    }
}
