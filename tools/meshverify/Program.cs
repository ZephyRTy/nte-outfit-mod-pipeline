using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

// 鐢ㄦ硶:
//   meshverify dump <瀹瑰櫒鐩綍> <鍖呰矾寰? <杈撳嚭txt> [娓告垙Paks鐩綍]
//   meshverify mesh <瀹瑰櫒鐩綍> <鍖呰矾寰? [娓告垙Paks鐩綍] [楠ㄩ杈撳嚭txt]
class Program
{
    static readonly string Usmap = @"D:\project\mod\work\NTE_v1.3.usmap";

    static DefaultFileProvider MakeProvider(string containerDir, string paksDir)
    {
        var extraDirs = new List<DirectoryInfo>();
        foreach (var d in new[] { paksDir,
                                  @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\PatchPaks" })
        {
            if (Directory.Exists(d)) extraDirs.Add(new DirectoryInfo(d));
        }
        var provider = new DefaultFileProvider(
            new DirectoryInfo(containerDir),
            extraDirs.ToArray(),
            SearchOption.TopDirectoryOnly, false,
            new VersionContainer(EGame.GAME_UE5_6));
        if (File.Exists(Usmap))
            provider.MappingsContainer = new FileUsmapTypeMappingsProvider(Usmap);
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));
        return provider;
    }

    static double[] Vec4(object o)
    {
        var r = new double[4];
        if (o == null) return r;
        var t = o.GetType();
        string[] names = { "X", "Y", "Z", "W" };
        for (int i = 0; i < 4; i++)
        {
            object v = null;
            try
            {
                var f = t.GetField(names[i]);
                if (f != null) v = f.GetValue(o);
                else { var p = t.GetProperty(names[i]); if (p != null) v = p.GetValue(o); }
            }
            catch { }
            r[i] = v == null ? 0.0 : Convert.ToDouble(v);
        }
        return r;
    }

    static void AddNumbers(List<double> list, object o, int depth)
    {
        if (o == null || depth > 2) return;
        if (o is float f) { list.Add(f); return; }
        if (o is double d) { list.Add(d); return; }
        if (o is byte b) { list.Add(b); return; }
        if (o is sbyte sb) { list.Add(sb); return; }
        if (o is short s) { list.Add(s); return; }
        if (o is ushort us) { list.Add(us); return; }
        if (o is int i) { list.Add(i); return; }
        if (o is uint ui) { list.Add(ui); return; }
        var t = o.GetType();
        if (!t.IsValueType) return;
        foreach (var fld in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            object v = null; try { v = fld.GetValue(o); } catch { continue; }
            AddNumbers(list, v, depth + 1);
        }
    }

    static double[] Vec4Multi(object o)
    {
        var list = new List<double>();
        AddNumbers(list, o, 0);
        return list.ToArray();
    }

    static void Main(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("usage: meshverify dump|mesh <containerDir> <packagePath> ...");
            return;
        }
        string mode = args[0];
        string containerDir = args[1];
        string packagePath = args[2].Replace('\\', '/').TrimEnd('/');
        string paksDir = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
        var provider = MakeProvider(containerDir, paksDir);

        if (mode == "slots")
        {
            string outTxt = args.Length > 3 ? args[3] : "slots.txt";
            var ipkg2 = provider.LoadPackage(packagePath);
            if (ipkg2 == null) { Console.WriteLine("!! 鍔犺浇澶辫触"); return; }
            var mesh2 = ipkg2.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            if (mesh2 == null) { Console.WriteLine("!! 娌℃湁 SkeletalMesh"); return; }
            var lines = new List<string>();
            lines.Add("SLOTS " + mesh2.SkeletalMaterials.Length);
            for (int i = 0; i < mesh2.SkeletalMaterials.Length; i++)
                lines.Add(i + "\t" + mesh2.SkeletalMaterials[i].MaterialSlotName);
            lines.Add("MORPHS " + mesh2.MorphTargets.Length);
            for (int i = 0; i < mesh2.MorphTargets.Length; i++)
            {
                string nm = "?";
                try { nm = mesh2.MorphTargets[i]?.ResolvedObject?.Name.ToString() ?? "?"; } catch { }
                lines.Add(i + "\t" + nm);
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt + " 琛屾暟 " + lines.Count);
            return;
        }
        if (mode == "render")
        {
            string outTxt = args.Length > 3 ? args[3] : "render.txt";
            var pk = provider.LoadPackage(packagePath);
            if (pk == null) { Console.WriteLine("!! 鍔犺浇澶辫触"); return; }
            var meshR = pk.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            if (meshR == null) { Console.WriteLine("!! 娌℃湁 SkeletalMesh"); return; }
            var lines = new List<string>();
            lines.Add("bHasVertexColors=" + meshR.bHasVertexColors);
            var lods = meshR.LODModels;
            lines.Add("LODs=" + lods.Length);
            for (int li = 0; li < lods.Length; li++)
            {
                var lod = lods[li];
                lines.Add($"LOD{li}: sections={lod.Sections.Length} numVertices={lod.NumVertices}");
                DumpAllMembers(lod, lines, "    ", 2);
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "ver")
        {
            string outTxt = args.Length > 3 ? args[3] : "ver.txt";
            var pk = provider.LoadPackage(packagePath);
            var lines = new List<string>();
            lines.Add("pkg type = " + (pk?.GetType().FullName ?? "null"));
            if (pk != null)
            {
                foreach (var p in pk.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    object v = null;
                    try { v = p.GetValue(pk); } catch { continue; }
                    string sv = v == null ? "null" : (v.GetType().IsPrimitive || v is string ? v.ToString() : v.GetType().Name);
                    lines.Add("  " + p.Name + " = " + sv);
                    if (v != null && (p.Name.Contains("Summar") || p.Name.Contains("Version") || p.Name.Contains("Header")))
                    {
                        var members = v.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                            .Concat(v.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>());
                        foreach (var q in members)
                        {
                            object qv = null;
                            try { qv = q is PropertyInfo pp ? pp.GetValue(v) : ((FieldInfo)q).GetValue(v); } catch { lines.Add("      " + q.Name + " = <err>"); continue; }
                            string qs = qv == null ? "null" : (qv.GetType().IsPrimitive || qv is string ? qv.ToString() : qv.GetType().Name);
                            lines.Add("      " + q.Name + " = " + qs);
                            if (qv != null && (qv.GetType().Name.Contains("FileVersion") || qv.GetType().Name.Contains("CustomVersion")))
                            {
                                foreach (var r in qv.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                                             .Concat(qv.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()))
                                {
                                    object rv = null;
                                    try { rv = r is PropertyInfo rp ? rp.GetValue(qv) : ((FieldInfo)r).GetValue(qv); } catch { continue; }
                                    if (rv == null) { lines.Add("         ." + r.Name + " = null"); continue; }
                                    if (rv is System.Collections.IEnumerable en2 && !(rv is string))
                                    {
                                        lines.Add("         ." + r.Name + " :");
                                        foreach (var item in en2) lines.Add("            - " + item);
                                    }
                                    else lines.Add("         ." + r.Name + " = " + rv);
                                }
                            }
                            if (qv is System.Collections.IEnumerable en && !(qv is string))
                            {
                                int cnt = 0; foreach (var it in en) { if (cnt < 20) lines.Add("          - " + it); cnt++; }
                                lines.Add("          (count=" + cnt + ")");
                            }
                        }
                    }
                }
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "mat")
        {
            string outTxt = args.Length > 3 ? args[3] : "mat.txt";
            var ipkgM = provider.LoadPackage(packagePath);
            var meshM = ipkgM?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (meshM != null)
            {
                lines.Add("SLOTS=" + meshM.SkeletalMaterials.Length);
                for (int i = 0; i < meshM.SkeletalMaterials.Length; i++)
                {
                    var sm = meshM.SkeletalMaterials[i];
                    string slot = sm.MaterialSlotName.ToString();
                    string mi = "<null>";
                    try
                    {
                        var m = sm.MaterialInterface;
                        if (m != null)
                        {
                            var ro = m.ResolvedObject;
                            string owner = ""; try { owner = ro?.Package?.Name.ToString() ?? ""; } catch { owner = ""; }
                            string nm = ro?.Name.ToString() ?? "?";
                            mi = owner + " | " + nm;
                        }
                    }
                    catch (Exception e) { mi = "<err " + e.Message + ">"; }
                    lines.Add(i + "\t" + slot + "\t" + mi);
                }
                lines.Add("BONES=" + meshM.ReferenceSkeleton.FinalRefBoneInfo.Length);
                var names = meshM.ReferenceSkeleton.FinalRefBoneInfo.Select(b => b.Name.ToString()).ToList();
                lines.Add("BONELIST=" + string.Join(",", names));
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "aud")
        {
            string outTxt = args.Length > 3 ? args[3] : "aud.txt";
            var pkA = provider.LoadPackage(packagePath);
            var meshA = pkA?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (meshA != null)
            {
                lines.Add("Skeleton prop path: " + (meshA.Skeleton?.ResolvedObject?.Package?.Name.ToString() ?? "null") + " | " + (meshA.Skeleton?.ResolvedObject?.Name.ToString() ?? "?"));
                try
                {
                    var aud = meshA.AssetUserData;
                    lines.Add("AssetUserData count=" + (aud?.Length ?? -1));
                    if (aud != null)
                        for (int i = 0; i < aud.Length; i++)
                            lines.Add("  [" + i + "] " + (aud[i]?.ResolvedObject?.Name.ToString() ?? "?") + " pkg=" + (aud[i]?.ResolvedObject?.Package?.Name.ToString() ?? "?"));
                }
                catch (Exception e) { lines.Add("AssetUserData err " + e.Message); }
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "validate")
        {
            string outTxt = args.Length > 3 ? args[3] : "validate.txt";
            var pkV = provider.LoadPackage(packagePath);
            var meshV = pkV?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (meshV == null) { lines.Add("no mesh"); File.WriteAllLines(outTxt, lines); return; }
            int boneCount = meshV.ReferenceSkeleton.FinalRefBoneInfo.Length;
            lines.Add("bones=" + boneCount + " lods=" + meshV.LODModels.Length + " morphs=" + meshV.MorphTargets.Length);
            for (int li = 0; li < meshV.LODModels.Length; li++)
            {
                var lod = meshV.LODModels[li];
                int nv = lod.NumVertices;
                var idx = lod.Indices.Buffer;
                uint maxIdx = 0; int badIdx = 0;
                foreach (var v in idx) { if (v > maxIdx) maxIdx = v; if (v >= nv) badIdx++; }
                lines.Add($"LOD{li} nv={nv} idxLen={lod.Indices.Length} maxIdx={maxIdx} badIdx={badIdx}");
                var secArr = lod.Sections;
                lines.Add($"  sections={secArr.Length}");
                if (secArr.Length > 0)
                {
                    var s0 = secArr[0];
                    foreach (var mi in s0.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                                 .Concat(s0.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)))
                    {
                        object v = null; try { v = mi is PropertyInfo pi ? pi.GetValue(s0) : ((FieldInfo)mi).GetValue(s0); } catch { continue; }
                        if (vf0Names(mi.Name)) lines.Add("    section0." + mi.Name + " = " + v);
                    }
                    long triSum = 0;
                    foreach (var s in secArr)
                    {
                        object tri = null, fi = null;
                        try { tri = getMember(s, "NumTriangles"); } catch { }
                        try { fi = getMember(s, "FirstIndex"); } catch { }
                        if (tri != null) triSum += Convert.ToInt64(tri);
                    }
                    lines.Add("    trisSum=" + triSum + " idxLen/3=" + (lod.Indices.Length / 3));
                }
                var req = lod.RequiredBones;
                int badBone = 0; foreach (var b in req) if (b < 0 || b >= boneCount) badBone++;
                lines.Add($"  requiredBones={req.Length} badBone={badBone} activeBones={lod.ActiveBoneIndices.Length}");
                var vf = lod.VertexBufferGPUSkin.VertsFloat;
                lines.Add($"  vertsFloat={vf.Length} numTexCoords={lod.NumTexCoords}");
                if (vf.Length > 0)
                {
                    int zeroW = 0; double sumW = 0; int samples = Math.Min(2000, vf.Length);
                    for (int vi = 0; vi < samples; vi++)
                    {
                        var infs = vf[vi].Infs;
                        double sw = 0; int nz = 0;
                        foreach (var mi2 in infs.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                        {
                            var fv2 = mi2.GetValue(infs);
                            if (fv2 is Array arr2 && mi2.Name.IndexOf("Weight", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                foreach (var it in arr2) { double w = Convert.ToDouble(it); sw += w; if (w > 0.001) nz++; }
                            }
                        }
                        sumW += sw; if (nz == 0) zeroW++;
                    }
                    lines.Add($"  weightsSample={samples} zeroWeightVerts={zeroW} avgWeightSum={sumW / samples:F4}");
                }
                if (vf.Length > 0)
                {
                    var v0 = vf[0];
                    foreach (var mi in v0.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                                 .Concat(v0.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)))
                    {
                        object v = null; try { v = mi is PropertyInfo pi ? pi.GetValue(v0) : ((FieldInfo)mi).GetValue(v0); } catch { continue; }
                        lines.Add("    vert0." + mi.Name + " = " + v);
                    }
                }
                var m = lod.MorphTargetVertexInfoBuffers;
                lines.Add(m == null ? "  morphBuffers=null" : $"  morphBatches={m.NumTotalBatches} minPerMorph={m.MinimumValuePerMorph?.Length} batchStart={m.BatchStartOffsetPerMorph?.Length} batchesPerMorph={m.BatchesPerMorph?.Length}");
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "raw")
        {
            string outDir = args.Length > 3 ? args[3] : "raw_out";
            Directory.CreateDirectory(outDir);
            foreach (var ext in new[] { ".uasset", ".uexp", ".ubulk" })
            {
                string p2 = packagePath + ext;
                try
                {
                    if (!provider.Files.ContainsKey(p2)) { Console.WriteLine("missing " + p2); continue; }
                    var gf = provider.Files[p2];
                    var bytes = gf.Read();
                    string target = Path.Combine(outDir, Path.GetFileName(p2));
                    File.WriteAllBytes(target, bytes);
                    Console.WriteLine("saved " + target + " " + bytes.Length);
                }
                catch (Exception e) { Console.WriteLine("err " + p2 + " : " + e.Message); }
            }
            return;
        }
        if (mode == "poses")
        {
            string outTxt = args.Length > 3 ? args[3] : "poses.txt";
            var pk3 = provider.LoadPackage(packagePath);
            var mesh3 = pk3?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (mesh3 == null) { lines.Add("no mesh"); File.WriteAllLines(outTxt, lines); return; }
            var bones = mesh3.ReferenceSkeleton.FinalRefBoneInfo;
            var poses = mesh3.ReferenceSkeleton.FinalRefBonePose;
            lines.Add("bones=" + bones.Length + " poses=" + (poses?.Length ?? -1));
            int n = Math.Min(8, bones.Length);
            for (int i = 0; i < n; i++)
            {
                string nm = bones[i].Name.ToString();
                string tr = "?";
                try
                {
                    var t = poses[i];
                    tr = $"T={t.Translation} R={t.Rotation}";
                }
                catch (Exception e) { tr = "err " + e.Message; }
                lines.Add("  [" + i + "] " + nm + "  " + tr);
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "sections")
        {
            string outTxt = args.Length > 3 ? args[3] : "sections.txt";
            var pk9 = provider.LoadPackage(packagePath);
            var mesh9 = pk9?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (mesh9 == null) { lines.Add("no mesh"); File.WriteAllLines(outTxt, lines); return; }
            var slots = mesh9.SkeletalMaterials;
            lines.Add("SLOTS=" + slots.Length);
            var lod = mesh9.LODModels[0];
            var idx = lod.Indices.Buffer;
            var vf = lod.VertexBufferGPUSkin.VertsFloat;
            lines.Add("LOD0 verts=" + vf.Length + " sections=" + lod.Sections.Length);
            for (int si = 0; si < lod.Sections.Length; si++)
            {
                var s = lod.Sections[si];
                object bi = getMember(s, "BaseIndex"), nt = getMember(s, "NumTriangles"), mi = getMember(s, "MaterialIndex");
                int baseIdx = Convert.ToInt32(bi), nTri = Convert.ToInt32(nt), matIdx = Convert.ToInt32(mi);
                string slotName = matIdx < slots.Length ? slots[matIdx].MaterialSlotName.ToString() : "?";
                double minx = 1e9, miny = 1e9, minz = 1e9, maxx = -1e9, maxy = -1e9, maxz = -1e9;
                int cnt = 0;
                for (int t = 0; t < nTri; t++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        long ii = baseIdx + t * 3 + k;
                        if (ii < 0 || ii >= idx.Length) continue;
                        uint vi = idx[ii];
                        if (vi >= vf.Length) continue;
                        var p = (CUE4Parse.UE4.Objects.Core.Math.FVector)getMember(vf[(int)vi], "Pos");
                        minx = Math.Min(minx, p.X); miny = Math.Min(miny, p.Y); minz = Math.Min(minz, p.Z);
                        maxx = Math.Max(maxx, p.X); maxy = Math.Max(maxy, p.Y); maxz = Math.Max(maxz, p.Z);
                        cnt++;
                    }
                }
                lines.Add($"SEC[{si,3}] mat={matIdx,3} tris={nTri,6} slot={slotName,-40} x[{minx,7:F1},{maxx,7:F1}] y[{miny,6:F1},{maxy,6:F1}] z[{minz,7:F1},{maxz,7:F1}]");
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "obj")
        {
            string outTxt = args.Length > 3 ? args[3] : "mesh.obj";
            var pkO = provider.LoadPackage(packagePath);
            var meshO = pkO?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            if (meshO == null) { Console.WriteLine("no mesh"); return; }
            int lodIdx = 0;
            try { if (args.Length > 4) lodIdx = int.Parse(args[4]); } catch { }
            var lod = meshO.LODModels[lodIdx];
            var vf = lod.VertexBufferGPUSkin.VertsFloat;
            var idx = lod.Indices.Buffer;
            var sb = new StringBuilder();
            foreach (var v in vf)
            {
                var p = (CUE4Parse.UE4.Objects.Core.Math.FVector)getMember(v, "Pos");
                sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "v {0:F5} {1:F5} {2:F5}", p.X, p.Y, p.Z));
            }
            foreach (var v in vf)
            {
                object uvs = getMember(v, "UVs");
                object uv0 = null;
                if (uvs is Array ua && ua.Length > 0) uv0 = ua.GetValue(0);
                float u = 0, t = 0;
                if (uv0 != null) { try { u = Convert.ToSingle(getMember(uv0, "U")); t = Convert.ToSingle(getMember(uv0, "V")); } catch { } }
                sb.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "vt {0:F6} {1:F6}", u, t));
            }
            for (long i = 0; i + 2 < idx.Length; i += 3)
            {
                long a = idx[i] + 1, b = idx[i + 1] + 1, c2 = idx[i + 2] + 1;
                sb.AppendLine($"f {a}/{a} {b}/{b} {c2}/{c2}");
            }
            File.WriteAllText(outTxt, sb.ToString());
            Console.WriteLine("宸插啓鍑?" + outTxt + " verts=" + vf.Length + " tris=" + (idx.Length / 3));
            return;
        }
        if (mode == "mic")
        {
            string outTxt = args.Length > 3 ? args[3] : "mic.txt";
            var pkM = provider.LoadPackage(packagePath);
            var lines = new List<string>();
            if (pkM == null) { lines.Add("no package"); File.WriteAllLines(outTxt, lines); return; }
            foreach (var ex in pkM.GetExports())
            {
                string tn = ex.GetType().Name;
                if (!tn.Contains("MaterialInstance")) continue;
                lines.Add("=== " + ex.ExportType + " " + ex.Name);
                foreach (var mi in ex.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                             .Concat(ex.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)))
                {
                    object v = null;
                    try { v = mi is PropertyInfo pi ? pi.GetValue(ex) : ((FieldInfo)mi).GetValue(ex); } catch { continue; }
                    if (v == null) { lines.Add("  " + mi.Name + " = null"); continue; }
                    if (v.GetType().Name.Contains("Object") || mi.Name.IndexOf("Parent", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        lines.Add("  " + mi.Name + " = " + v.GetType().Name);
                    }
                    if (v is System.Collections.IEnumerable en && !(v is string))
                    {
                        int i2 = 0;
                        foreach (var it in en)
                        {
                            lines.Add("  " + mi.Name + "[" + i2 + "] " + it);
                            if (++i2 > 12) { lines.Add("  ..."); break; }
                        }
                        continue;
                    }
                    if (v.GetType().IsPrimitive || v is string) lines.Add("  " + mi.Name + " = " + v);
                }
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt);
            return;
        }
        if (mode == "morphchk")
        {
            // 妫€鏌?morph 椤剁偣缂撳啿鐨勮嚜娲芥€э細鎵规鏁般€佸亸绉诲崟璋冩€с€乵in/max 閫€鍖栥€丯aN
            string outTxt = args.Length > 3 ? args[3] : "morphchk.txt";
            var pkM = provider.LoadPackage(packagePath);
            var meshM2 = pkM?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
            var lines = new List<string>();
            if (meshM2 == null) { lines.Add("no mesh"); File.WriteAllLines(outTxt, lines); return; }
            lines.Add("morphs=" + meshM2.MorphTargets.Length + " lods=" + meshM2.LODModels.Length);
            for (int li = 0; li < meshM2.LODModels.Length; li++)
            {
                var lod = meshM2.LODModels[li];
                var mb = lod.MorphTargetVertexInfoBuffers;
                if (mb == null) { lines.Add($"LOD{li}: nv={lod.NumVertices} morphBuffers=null"); continue; }
                Array md = null, minA = null, maxA = null, bob = null, bpm = null;
                foreach (var mi in mb.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                             .Concat(mb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()))
                {
                    object v = null; try { v = mi is PropertyInfo pi ? pi.GetValue(mb) : ((FieldInfo)mi).GetValue(mb); } catch { continue; }
                    if (v is Array arr)
                    {
                        if (mi.Name == "MorphData") md = arr;
                        else if (mi.Name == "MinimumValuePerMorph") minA = arr;
                        else if (mi.Name == "MaximumValuePerMorph") maxA = arr;
                        else if (mi.Name == "BatchStartOffsetPerMorph") bob = arr;
                        else if (mi.Name == "BatchesPerMorph") bpm = arr;
                    }
                }
                int n = bpm?.Length ?? 0;
                lines.Add($"LOD{li}: nv={lod.NumVertices} MorphData={(md?.Length ?? -1)} min={minA?.Length} max={maxA?.Length} batchStart={bob?.Length} perMorph={n}");
                long sumB = 0; int nonmono = 0, zeroBatch = 0, degen = 0, nanCnt = 0, invRange = 0, zeroData = 0;
                uint prevEnd = 0;
                for (int i = 0; i < n; i++)
                {
                    uint bs = Convert.ToUInt32(bob.GetValue(i));
                    uint bp = Convert.ToUInt32(bpm.GetValue(i));
                    sumB += bp;
                    if (i == 0 && bs != 0) nonmono++;
                    if (i > 0 && bs != prevEnd) nonmono++;
                    prevEnd = bs + bp;
                    if (bp == 0) zeroBatch++;
                    double[] mn = Vec4(minA.GetValue(i)), mx = Vec4(maxA.GetValue(i));
                    bool bad = false, deg = true, inv = false;
                    for (int c = 0; c < 4; c++)
                    {
                        if (double.IsNaN(mn[c]) || double.IsNaN(mx[c]) || double.IsInfinity(mn[c]) || double.IsInfinity(mx[c])) bad = true;
                        if (Math.Abs(mx[c] - mn[c]) > 1e-9) deg = false;
                        if (mx[c] < mn[c]) inv = true;
                    }
                    if (bad) nanCnt++;
                    if (deg) degen++;
                    if (inv) invRange++;
                }
                if (md != null)
                {
                    int step = Math.Max(1, md.Length / 5000);
                    for (int i = 0; i < md.Length; i += step)
                    {
                        var e = md.GetValue(i);
                        double[] vals = Vec4Multi(e);
                        bool allz = true;
                        foreach (var x in vals) if (Math.Abs(x) > 1e-9) { allz = false; break; }
                        if (allz) zeroData++;
                    }
                }
                lines.Add($"    sumBatches={sumB} expect={md?.Length ?? -1} nonMono={nonmono} zeroBatchMorphs={zeroBatch} degenMinMax={degen} NaN={nanCnt} invertedRange={invRange} zeroDataSamples={zeroData}");
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("wrote " + outTxt);
            return;
        }

        if (mode == "dump")
        {
            string outTxt = args.Length > 3 ? args[3] : "dump.txt";
            var pkg = provider.LoadPackage(packagePath);
            if (pkg == null) { Console.WriteLine("!! 鍔犺浇澶辫触: " + packagePath); return; }
            var lines = new List<string> { "=== " + packagePath + "  exports=" + pkg.ExportMapLength };
            foreach (var export in pkg.GetExports())
            {
                lines.Add($"--- export {export.Name} class={export.ExportType}");
                DumpProps(export, lines, 1);
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt + " 琛屾暟 " + lines.Count);
            return;
        }

        if (mode == "exports")
        {
            string outTxt = args.Length > 3 ? args[3] : "exports.txt";
            var pkg = provider.LoadPackage(packagePath);
            if (pkg == null) { Console.WriteLine("!! 鍔犺浇澶辫触: " + packagePath); return; }
            var lines = new List<string> { "=== " + packagePath + "  type=" + pkg.GetType().Name };
            var emProp = pkg.GetType().GetProperty("ExportMap");
            var em = emProp?.GetValue(pkg) as IEnumerable;
            int idx = 0;
            if (em != null)
            {
                foreach (var entry in em)
                {
                    var parts = new List<string>();
                    foreach (var p in entry.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
                    {
                        object v = null;
                        try { v = p.GetValue(entry); } catch { continue; }
                        if (v == null) continue;
                        string s = DescribeValue(v, 0);
                        if (s != null && !s.Contains("CUE4Parse")) parts.Add(p.Name + "=" + s);
                    }
                    foreach (var fld in entry.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        object v = null;
                        try { v = fld.GetValue(entry); } catch { continue; }
                        if (v == null) continue;
                        string s = DescribeValue(v, 0);
                        if (s != null && !s.Contains("CUE4Parse")) parts.Add(fld.Name + "=" + s);
                    }
                    lines.Add($"[{idx}] " + string.Join(", ", parts));
                    idx++;
                }
            }
            else
            {
                lines.Add("!! ExportMap 灞炴€т笉鍙敤");
            }
            File.WriteAllLines(outTxt, lines, new UTF8Encoding(false));
            Console.WriteLine("宸插啓鍑?" + outTxt + " 琛屾暟 " + lines.Count);
            return;
        }

        // mesh 妯″紡
        string bonesOut = args.Length > 4 ? args[4] : null;
        var ipkg = provider.LoadPackage(packagePath);
        if (ipkg == null) { Console.WriteLine("!! 鍔犺浇澶辫触"); return; }
        Console.WriteLine($"exports = {ipkg.ExportMapLength}");
        var mesh = ipkg.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
        if (mesh == null) { Console.WriteLine("!! 娌℃湁 USkeletalMesh"); return; }
        Console.WriteLine($"Skeleton = {mesh.Skeleton?.ResolvedObject?.GetPathName()}");
        Console.WriteLine($"materials = {mesh.SkeletalMaterials.Length}");
        try
        {
            var morphs = mesh.MorphTargets;
            Console.WriteLine($"morph targets = {morphs.Length}");
            var names = new List<string>();
            for (int mi = 0; mi < morphs.Length; mi++)
            {
                var mt = morphs[mi];
                string nm = "?";
                int lodCount = -1, deltaCount = -1;
                try
                {
                    nm = mt?.ResolvedObject?.Name.ToString() ?? "?";
                    var obj = mt?.ResolvedObject?.Object?.Value;
                    if (obj != null)
                    {
                        var t = obj.GetType();
                        Array lodModels = null;
                        var p = t.GetProperty("MorphLODModels");
                        if (p != null) lodModels = p.GetValue(obj) as Array;
                        if (lodModels == null)
                        {
                            var f = t.GetField("MorphLODModels");
                            if (f != null) lodModels = f.GetValue(obj) as Array;
                        }
                        lodCount = lodModels?.Length ?? -1;
                        deltaCount = 0;
                        if (lodModels != null)
                        {
                            foreach (var lm in lodModels)
                            {
                                var lt = lm.GetType();
                                Array deltas = null;
                                var dp = lt.GetProperty("Deltas");
                                if (dp != null) deltas = dp.GetValue(lm) as Array;
                                if (deltas == null)
                                {
                                    var df = lt.GetField("Deltas");
                                    if (df != null) deltas = df.GetValue(lm) as Array;
                                }
                                deltaCount += deltas?.Length ?? 0;
                            }
                        }
                    }
                }
                catch (Exception e) { nm = "ERR:" + e.Message; }
                names.Add($"[{mi}] {nm} lods={lodCount} deltas={deltaCount}");
            }
            Console.WriteLine("morph names: " + string.Join(", ", names));
            if (bonesOut != null)
            {
                var morphOut = bonesOut + ".morphs.txt";
                File.WriteAllLines(morphOut, names, new UTF8Encoding(false));
                Console.WriteLine("morph 璇︽儏宸插啓鍏?" + morphOut);
            }
        }
        catch (Exception e) { Console.WriteLine("morph 璇诲彇澶辫触: " + e.Message); }
        try
        {
            var lod = mesh.LODModels;
            Console.WriteLine($"LOD count = {lod.Length}");
            for (int i = 0; i < lod.Length; i++)
                Console.WriteLine($"  LOD{i}: sections={lod[i].Sections.Length} vertices={lod[i].NumVertices}");
        }
        catch { }
        try
        {
            var rs = mesh.ReferenceSkeleton;
            Console.WriteLine($"bones = {rs.FinalRefBoneInfo.Length}");
            if (bonesOut != null)
            {
                using var w = new StreamWriter(bonesOut, false, Encoding.UTF8);
                for (int i = 0; i < rs.FinalRefBoneInfo.Length; i++)
                    w.WriteLine($"{i}\t{rs.FinalRefBoneInfo[i].Name}\t{rs.FinalRefBoneInfo[i].ParentIndex}");
            }
        }
        catch { }
    }

    static void DumpMember(object obj, string memberName, List<string> lines, string indent)
    {
        try
        {
            var t = obj.GetType();
            object v = null;
            var p = t.GetProperty(memberName);
            if (p != null) v = p.GetValue(obj);
            if (v == null)
            {
                var fld = t.GetField(memberName);
                if (fld != null) v = fld.GetValue(obj);
            }
            if (v == null) { lines.Add(indent + memberName + " = <null>"); return; }
            lines.Add(indent + memberName + " : " + v.GetType().Name);
            foreach (var fp in v.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                object fv = null;
                try { fv = fp.GetValue(v); } catch { continue; }
                if (fv == null) continue;
                string s = fv is string ? fv.ToString() : (fv.GetType().IsPrimitive ? fv.ToString() : null);
                if (s == null && fv is System.Collections.IEnumerable en && !(fv is string))
                {
                    int cnt = 0; foreach (var _ in en) cnt++;
                    s = "count=" + cnt;
                }
                if (s != null) lines.Add(indent + "  " + fp.Name + " = " + s);
            }
        }
        catch (Exception e) { lines.Add(indent + memberName + " !! " + e.Message); }
    }
    static object getMember(object o, string name)
    {
        var p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        if (p != null) return p.GetValue(o);
        var f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
        if (f != null) return f.GetValue(o);
        return null;
    }
    static bool vf0Names(string n) { return n.IndexOf("Index", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Triangle", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Bone", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Material", StringComparison.OrdinalIgnoreCase) >= 0; }
    static void DumpAllMembers(object obj, List<string> lines, string indent, int maxDepth, int depth = 0)
    {
        if (obj == null || depth > maxDepth) return;
        foreach (var mi in obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
                     .Concat(obj.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)))
        {
            object v = null;
            try { v = mi is PropertyInfo pi ? pi.GetValue(obj) : ((FieldInfo)mi).GetValue(obj); } catch { continue; }
            string tn = v == null ? "null" : v.GetType().Name;
            string sv = "";
            if (v == null) sv = "";
            else if (v.GetType().IsPrimitive || v is string) sv = " = " + v;
            else if (v is System.Collections.IEnumerable en)
            {
                int cnt = 0; foreach (var _ in en) cnt++;
                sv = " (count=" + cnt + ")";
            }
            lines.Add(indent + mi.Name + " : " + tn + sv);
            if (v != null && !v.GetType().IsPrimitive && !(v is string) && !(v is System.Collections.IEnumerable) && depth < maxDepth)
                DumpAllMembers(v, lines, indent + "    ", maxDepth, depth + 1);
        }
    }
    static void DumpProps(UObject obj, List<string> lines, int depth)
    {
        try
        {
            var props = obj.Properties;
            if (props == null) return;
            foreach (var tag in props)
            {
                var info = DescribeTag(tag);
                lines.Add(new string(' ', depth * 2) + info);
            }
        }
        catch (Exception e)
        {
            lines.Add(new string(' ', depth * 2) + "!! 璇诲彇澶辫触: " + e.Message);
        }
    }

    static string DescribeTag(object tag)
    {
        string name = null;
        string typeName = null;
        object tagData = null;
        var t = tag.GetType();
        var members = new List<string>();
        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            members.Add("P:" + p.Name);
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            members.Add("F:" + f.Name);

        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            object v = null;
            try { v = p.GetValue(tag); } catch { continue; }
            if (v == null) continue;
            switch (p.Name)
            {
                case "Name": name = v.ToString(); break;
                case "Type": typeName = v.ToString(); break;
                case "Tag": tagData = v; break;
            }
        }
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            object v = null;
            try { v = f.GetValue(tag); } catch { continue; }
            if (v == null) continue;
            switch (f.Name)
            {
                case "Name": name = v.ToString(); break;
                case "Type": typeName = v.ToString(); break;
                case "Tag": tagData = v; break;
            }
        }
        if (name == null && tagData == null)
            return "!!RAW " + t.FullName + " {" + string.Join(",", members) + "} => " + tag;
        var sb = new StringBuilder();
        sb.Append(name ?? "?");
        if (typeName != null) sb.Append(" : ").Append(typeName);
        string desc = DescribeValue(tagData, 0);
        if (desc != null) sb.Append(" = ").Append(desc);
        return sb.ToString();
    }

    static string DescribeValue(object v, int depth)
    {
        if (v == null || depth > 3) return null;
        var t = v.GetType();
        if (t.IsPrimitive || v is string) return v.ToString();
        string n = t.Name;
        if (n == "FName" || n == "FText" || n.Contains("SoftObjectPath"))
            return v.ToString();

        // 浼樺厛鍙?Value / GenericValue 鎴愬憳
        foreach (var member in new[] { "Value", "GenericValue" })
        {
            var pi = t.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
            object inner = null;
            if (pi != null) { try { inner = pi.GetValue(v); } catch { } }
            if (inner == null)
            {
                var fi = t.GetField(member, BindingFlags.Public | BindingFlags.Instance);
                if (fi != null) { try { inner = fi.GetValue(v); } catch { } }
            }
            if (inner != null)
            {
                string d = DescribeValue(inner, depth + 1);
                if (d != null) return d;
            }
        }

        if (v is IEnumerable en && !(v is string))
        {
            var items = new List<string>();
            int i = 0;
            foreach (var item in en)
            {
                if (i++ >= 8) { items.Add("..."); break; }
                items.Add(DescribeValue(item, depth + 1) ?? "?");
            }
            return "[" + items.Count + "] " + string.Join(" | ", items);
        }
        return v.ToString();
    }
}


