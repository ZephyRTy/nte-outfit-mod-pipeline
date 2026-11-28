using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets;
using CUE4Parse.UE4.Assets.Exports;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

// 探针：把 FMorphTargetVertexInfo 的字段结构打印出来，看每个入口存了什么
class Probe
{
    static readonly string Usmap = @"D:\project\mod\work\NTE_v1.3.usmap";
    static void Main(string[] args)
    {
        string containerDir = args[0];
        string packagePath = args[1].Replace('\\', '/').TrimEnd('/');
        var extra = new List<DirectoryInfo>();
        foreach (var d in new[] { @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks",
                                  @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\PatchPaks" })
            if (Directory.Exists(d)) extra.Add(new DirectoryInfo(d));
        var provider = new DefaultFileProvider(new DirectoryInfo(containerDir), extra.ToArray(),
            SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        if (File.Exists(Usmap)) provider.MappingsContainer = new FileUsmapTypeMappingsProvider(Usmap);
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey("0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7"));

        var pkg = provider.LoadPackage(packagePath);
        var mesh = pkg?.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
        if (mesh == null) { Console.WriteLine("no mesh"); return; }
        var lod = mesh.LODModels[0];
        var mb = lod.MorphTargetVertexInfoBuffers;
        Array md = null, minA = null, maxA = null, bob = null, bpm = null;
        foreach (var mi in mb.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .Concat(mb.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()))
        {
            object v = null; try { v = mi is PropertyInfo pi2 ? pi2.GetValue(mb) : ((FieldInfo)mi).GetValue(mb); } catch { continue; }
            if (v is Array arr)
            {
                if (mi.Name == "MorphData") md = arr;
                else if (mi.Name == "MinimumValuePerMorph") minA = arr;
                else if (mi.Name == "MaximumValuePerMorph") maxA = arr;
                else if (mi.Name == "BatchStartOffsetPerMorph") bob = arr;
                else if (mi.Name == "BatchesPerMorph") bpm = arr;
            }
        }
        Console.WriteLine("MorphData=" + (md?.Length ?? -1));
        var first = md?.GetValue(0);
        if (first != null)
        {
            Console.WriteLine("entry type: " + first.GetType().FullName);
            foreach (var f in first.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object v = null; try { v = f.GetValue(first); } catch { }
                Console.WriteLine("   field " + f.Name + " : " + f.FieldType.Name + " = " + (v == null ? "null" : (v.GetType().IsValueType && !(v is float) && !(v is int) ? Dump(v) : v.ToString())));
            }
        }
        // 统计：采样检查 position 是否全零 / NaN
        double nan = 0, zeros = 0; int sampled = 0;
        int step = Math.Max(1, (md?.Length ?? 1) / 20000);
        for (int i = 0; i < (md?.Length ?? 0); i += step)
        {
            var e = md.GetValue(i);
            var vals = new List<double>();
            Collect(e, vals, 0);
            sampled++;
            bool hasNaN = vals.Any(x => double.IsNaN(x) || double.IsInfinity(x));
            bool allZero = vals.All(x => Math.Abs(x) < 1e-9);
            if (hasNaN) nan++;
            if (allZero) zeros++;
        }
        Console.WriteLine("sampled=" + sampled + " NaNentries=" + nan + " allZeroEntries=" + zeros);
        for (int i = 0; i < Math.Min(3, md?.Length ?? 0); i++) Console.WriteLine("  raw[" + i + "] " + Dump(md.GetValue(i)));
        Console.WriteLine("min0=" + Dump(minA?.GetValue(0)) + " max0=" + Dump(maxA?.GetValue(0)));
        Console.WriteLine("min76=" + Dump(minA?.GetValue(Math.Min(76, (minA?.Length ?? 1) - 1))) + " max76=" + Dump(maxA.GetValue(Math.Min(76, (minA.Length) - 1))));
    }

    static void Collect(object o, List<double> vals, int depth)
    {
        if (o == null || depth > 3) return;
        if (o is float f) { vals.Add(f); return; }
        if (o is double d) { vals.Add(d); return; }
        if (o is byte b) { vals.Add(b); return; }
        if (o is sbyte sb) { vals.Add(sb); return; }
        if (o is short s) { vals.Add(s); return; }
        if (o is ushort us) { vals.Add(us); return; }
        if (o is int i) { vals.Add(i); return; }
        if (o is uint ui) { vals.Add(ui); return; }
        var t = o.GetType();
        if (!t.IsValueType) return;
        foreach (var fld in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            object v = null; try { v = fld.GetValue(o); } catch { continue; }
            Collect(v, vals, depth + 1);
        }
    }

    static string Dump(object o)
    {
        if (o == null) return "null";
        var vals = new List<double>();
        Collect(o, vals, 0);
        return "[" + string.Join(", ", vals.Select(x => x.ToString("G5"))) + "]";
    }
}