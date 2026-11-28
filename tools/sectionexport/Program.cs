using System.Globalization;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

class Program
{
    static void Main(string[] args)
    {
        string path = args.Length > 0 ? args[0] : "HT/Content/Characters/Player/057_Akane_fashion1/player_057_Akane_fashion1_skin";
        string outObj = args.Length > 1 ? args[1] : @"D:\project\mod\work\akane_sections.obj";
        int lod = args.Length > 2 ? int.Parse(args[2]) : 0;

        string gamePaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        string modDir = args.Length > 3 ? args[3] : null;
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
        string mtlPath = Path.ChangeExtension(outObj, ".mtl");
        var inv = CultureInfo.InvariantCulture;

        using (var w = new StreamWriter(outObj))
        {
            w.WriteLine("# NTE mesh sections exported per material slot");
            w.WriteLine("mtllib " + Path.GetFileName(mtlPath));
            foreach (var v in verts)
                w.WriteLine(string.Format(inv, "v {0:F6} {1:F6} {2:F6}", v.Pos.X, v.Pos.Y, v.Pos.Z));
            foreach (var v in verts)
            {
                var uv = v.UVs != null && v.UVs.Length > 0 ? v.UVs[0] : default;
                w.WriteLine(string.Format(inv, "vt {0:F6} {1:F6}", uv.U, uv.V));
            }

            for (int si = 0; si < m.Sections.Length; si++)
            {
                var s = m.Sections[si];
                string slot = mesh.SkeletalMaterials[s.MaterialIndex].MaterialSlotName.ToString().Trim();
                string safeSlot = string.Concat(slot.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_'));
                string mat = $"sec{si}_{safeSlot}";
                w.WriteLine($"g section_{si}_{safeSlot}");
                w.WriteLine("usemtl " + mat);
                int baseIndex = (int)s.BaseIndex;
                int numTris = (int)s.NumTriangles;
                for (int t = 0; t < numTris; t++)
                {
                    int o = baseIndex + t * 3;
                    uint a = idx[o], b = idx[o + 1], c = idx[o + 2];
                    w.WriteLine($"f {a + 1}/{a + 1} {b + 1}/{b + 1} {c + 1}/{c + 1}");
                }

                int start = (int)s.BaseVertexIndex, count = (int)s.NumVertices;
                float zmin = float.MaxValue, zmax = float.MinValue;
                for (int k = start; k < start + count; k++)
                { zmin = Math.Min(zmin, verts[k].Pos.Z); zmax = Math.Max(zmax, verts[k].Pos.Z); }
                Console.WriteLine($"section={si} slot={slot} material={s.MaterialIndex} tris={numTris} verts={count} Z={zmin:F1}..{zmax:F1}");
            }
        }

        var palette = new (double r, double g, double b)[]
        {
            (0.90,0.10,0.10),(0.10,0.80,0.90),(0.95,0.50,0.08),(0.60,0.20,0.90),
            (0.20,0.80,0.20),(0.95,0.20,0.60),(0.15,0.35,0.95),(0.95,0.85,0.10),
            (0.10,0.70,0.55),(0.65,0.65,0.65),(0.95,0.45,0.35)
        };
        using (var w = new StreamWriter(mtlPath))
        {
            w.WriteLine("# Diagnostic section colors - not final game materials");
            for (int si = 0; si < m.Sections.Length; si++)
            {
                var s = m.Sections[si];
                string slot = mesh.SkeletalMaterials[s.MaterialIndex].MaterialSlotName.ToString().Trim();
                string safeSlot = string.Concat(slot.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_'));
                string mat = $"sec{si}_{safeSlot}";
                var c = palette[si % palette.Length];
                w.WriteLine("newmtl " + mat);
                w.WriteLine(string.Format(inv, "Kd {0:F3} {1:F3} {2:F3}", c.r, c.g, c.b));
                w.WriteLine("Ka 0.080 0.080 0.080");
                w.WriteLine("Ks 0.100 0.100 0.100");
                w.WriteLine("Ns 24");
                w.WriteLine();
            }
        }

        Console.WriteLine($"OBJ={outObj}");
        Console.WriteLine($"MTL={mtlPath}");
    }
}
