using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.Animation;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

// Dump morph target vertex deltas of a NTE skeletal mesh, with absolute vertex positions.
//
// usage: morphdump <containerDir> <packagePath> <out.txt> [lod]
//
// output (ASCII, tab separated):
//   # BBOX x0 x1 y0 y1 z0 z1
//   # MORPHCOUNT n
//   M <morphName> <deltaCount>
//   <px> <py> <pz> <dx> <dy> <dz>          (one line per delta)
//
// NOTE: keep this file ASCII-only. PowerShell 5.1 mangles UTF-8 CJK on read/write.
class Program
{
    const string GamePaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
    const string PatchPaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\PatchPaks";
    const string Usmap = @"D:\project\mod\work\NTE_v1.3.usmap";
    const string AesKey = "0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7";

    static int Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("usage: morphdump <containerDir> <packagePath> <out.txt> [lod]");
            return 2;
        }
        string containerDir = args[0];
        string packagePath = args[1].Replace('\\', '/').TrimEnd('/');
        string outPath = args[2];
        int lod = args.Length > 3 ? int.Parse(args[3]) : 0;

        var extra = new List<DirectoryInfo>();
        foreach (var d in new[] { GamePaks, PatchPaks })
            if (Directory.Exists(d)) extra.Add(new DirectoryInfo(d));

        var provider = new DefaultFileProvider(new DirectoryInfo(containerDir), extra.ToArray(),
            SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        if (File.Exists(Usmap)) provider.MappingsContainer = new FileUsmapTypeMappingsProvider(Usmap);
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey(AesKey));

        var pkg = provider.LoadPackage(packagePath);
        var mesh = pkg?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
        if (mesh == null) { Console.WriteLine("no mesh"); return 1; }
        if (mesh.MorphTargets == null || mesh.MorphTargets.Length == 0) { Console.WriteLine("no morphs"); return 1; }

        // cooked NTE meshes strip per-morph vertex arrays; the deltas live in the LOD's
        // MorphTargetVertexInfoBuffers and are decoded by this call.
        try { mesh.PopulateMorphTargetVerticesData(); }
        catch (Exception e) { Console.WriteLine("populate failed: " + e.Message); }

        var lodModel = mesh.LODModels[lod];
        var vb = lodModel.VertexBufferGPUSkin;
        var pos = new List<double[]>();
        if (vb != null)
        {
            if (vb.VertsFloat is { Length: > 0 })
                foreach (var v in vb.VertsFloat) pos.Add(new double[] { v.Pos.X, v.Pos.Y, v.Pos.Z });
            else if (vb.VertsHalf is { Length: > 0 })
                foreach (var v in vb.VertsHalf) pos.Add(new double[] { v.Pos.X, v.Pos.Y, v.Pos.Z });
        }
        Console.WriteLine("positions=" + pos.Count + " packed=" + (vb?.bUsePackedPosition ?? false));
        if (pos.Count == 0) { Console.WriteLine("no positions"); return 1; }

        // packed positions need MeshOrigin / MeshExtension
        double x0 = pos.Min(p => p[0]), x1 = pos.Max(p => p[0]);
        double y0 = pos.Min(p => p[1]), y1 = pos.Max(p => p[1]);
        double z0 = pos.Min(p => p[2]), z1 = pos.Max(p => p[2]);
        bool needDecode = (x1 - x0) < 5.0 && (y1 - y0) < 5.0 && (z1 - z0) < 5.0;
        if (needDecode)
        {
            var o = vb.MeshOrigin; var e = vb.MeshExtension;
            Console.WriteLine("decoding packed positions origin=(" + o.X + "," + o.Y + "," + o.Z + ") ext=(" + e.X + "," + e.Y + "," + e.Z + ")");
            for (int i = 0; i < pos.Count; i++)
                pos[i] = new double[] { o.X + pos[i][0] * e.X, o.Y + pos[i][1] * e.Y, o.Z + pos[i][2] * e.Z };
            x0 = pos.Min(p => p[0]); x1 = pos.Max(p => p[0]);
            y0 = pos.Min(p => p[1]); y1 = pos.Max(p => p[1]);
            z0 = pos.Min(p => p[2]); z1 = pos.Max(p => p[2]);
        }
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "bbox X[{0:F2},{1:F2}] Y[{2:F2},{3:F2}] Z[{4:F2},{5:F2}]", x0, x1, y0, y1, z0, z1));

        var sb = new StringBuilder(1 << 22);
        sb.AppendFormat(CultureInfo.InvariantCulture, "# BBOX {0:F3} {1:F3} {2:F3} {3:F3} {4:F3} {5:F3}\n", x0, x1, y0, y1, z0, z1);
        sb.Append("# MORPHCOUNT " + mesh.MorphTargets.Length + "\n");

        int written = 0, skipped = 0, totalDeltas = 0;
        for (int i = 0; i < mesh.MorphTargets.Length; i++)
        {
            if (!mesh.MorphTargets[i].TryLoad<UMorphTarget>(out var mt) || mt?.MorphLODModels == null || mt.MorphLODModels.Length <= lod)
            {
                skipped++;
                continue;
            }
            var deltas = mt.MorphLODModels[lod].Vertices;
            if (deltas == null || deltas.Length == 0) { skipped++; continue; }
            string name = mt.Name;
            sb.Append("M\t").Append(name).Append('\t').Append(deltas.Length).Append('\n');
            foreach (var d in deltas)
            {
                uint si = d.SourceIdx;
                if (si >= pos.Count) continue;
                var p = pos[(int)si];
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:F4} {1:F4} {2:F4} {3:F6} {4:F6} {5:F6}\n",
                    p[0], p[1], p[2], d.PositionDelta.X, d.PositionDelta.Y, d.PositionDelta.Z);
                totalDeltas++;
            }
            written++;
        }
        File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine("morphs_written=" + written + " skipped=" + skipped + " deltas=" + totalDeltas + " -> " + outPath);

        if (written == 0)
        {
            for (int i = 0; i < Math.Min(4, mesh.MorphTargets.Length); i++)
            {
                bool ok = mesh.MorphTargets[i].TryLoad<UMorphTarget>(out var mt);
                string info = "morph[" + i + "] load=" + ok;
                if (ok && mt != null)
                {
                    info += " name=" + mt.Name + " lodModels=" + (mt.MorphLODModels?.Length ?? -1);
                    if (mt.MorphLODModels != null && mt.MorphLODModels.Length > 0)
                        info += " verts0=" + (mt.MorphLODModels[0].Vertices?.Length ?? -1)
                              + " numBase=" + mt.MorphLODModels[0].NumBaseMeshVerts;
                    info += " compressed=" + mt.TryGetCompressedLODModel(0, out _);
                }
                Console.WriteLine(info);
            }
        }
        return 0;
    }
}
