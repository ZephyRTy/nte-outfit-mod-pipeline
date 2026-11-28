using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.MappingsProvider.Usmap;
using CUE4Parse.UE4.Assets.Exports.SkeletalMesh;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;

// Export a rigged glTF (mesh + skeleton + skin weights) from a NTE IoStore container.
// usage: skingltf <packagePath> <out.gltf> [lod] [modDir]
// NOTE: keep this file ASCII-only. PowerShell 5.1 mangles UTF-8 CJK on read/write.
class Program
{
    const string GamePaks = @"G:\Neverness To Everness\Client\WindowsNoEditor\HT\Content\Paks";
    const string Usmap = @"D:\project\mod\work\NTE_v1.3.usmap";
    const string AesKey = "0x370E80AA7DCA90A938A4D85013C5A16129AB3079902532B3325CA5B72B740FC7";

    // Global basis change R = +90 deg about X: (x,y,z)_UE -> (x,z,-y)
    static readonly double S = Math.Sqrt(0.5);
    static readonly double[] QR = { S, 0, 0, S }; // x,y,z,w

    static void Main(string[] args)
    {
        string path = args[0];
        string outGltf = args[1];
        int lod = args.Length > 2 && args[2] != "-" ? int.Parse(args[2]) : 0;
        string modDir = args.Length > 3 && args[3] != "-" ? args[3] : null;
        // 4th optional flag: "rawbone" = skip the per-section BoneMap remap (diagnostic)
        bool useBoneMap = !(args.Length > 4 && args[4] == "rawbone");
        Console.WriteLine("useBoneMap=" + useBoneMap);

        DefaultFileProvider provider;
        if (modDir != null)
            provider = new DefaultFileProvider(new DirectoryInfo(modDir), new[] { new DirectoryInfo(GamePaks) },
                SearchOption.TopDirectoryOnly, false, new VersionContainer(EGame.GAME_UE5_6));
        else
            provider = new DefaultFileProvider(GamePaks, SearchOption.TopDirectoryOnly, true,
                new VersionContainer(EGame.GAME_UE5_6));
        provider.MappingsContainer = new FileUsmapTypeMappingsProvider(Usmap);
        provider.Initialize();
        provider.SubmitKey(new FGuid(), new FAesKey(AesKey));

        var pkg = provider.LoadPackage(path);
        if (pkg == null) { Console.WriteLine("!! load failed: " + path); return; }
        var mesh = pkg.GetExports().OfType<USkeletalMesh>().FirstOrDefault();
        if (mesh == null) { Console.WriteLine("!! no SkeletalMesh: " + path); return; }

        var skel = mesh.ReferenceSkeleton;
        var refBones = skel.FinalRefBoneInfo;
        var refPose = skel.FinalRefBonePose;
        int boneCount = refBones.Length;
        Console.WriteLine("bones=" + boneCount + " lods=" + mesh.LODModels.Length);

        int[] requiredBones = null;
        // optional 5th flag "keeptwist" keeps Biped twist helper bones;
        // by default their weights are merged into the parent bone, because Blender
        // cannot represent these helper bones' rest matrices correctly (they produce
        // extreme vertex displacement when the arm rotates).
        bool mergeTwist = !(args.Length > 5 && args[5] == "keeptwist");
        // "raw" = keep UE space for bones/IBM (vertices still converted) - diagnostic
        bool rawSpace = args.Length > 6 && args[6] == "raw";
        Console.WriteLine("rawSpace=" + rawSpace);
        try
        {
            var rb = getMember(mesh, "RequiredBones");
            if (rb is Array rba && rba.Length > 0)
                requiredBones = rba.Cast<object>().Select(o => Convert.ToInt32(o)).ToArray();
        }
        catch { }
        if (requiredBones == null)
        {
            try
            {
                var rb2 = getMember(mesh.LODModels[lod], "RequiredBones");
                if (rb2 is Array rba2 && rba2.Length > 0)
                    requiredBones = rba2.Cast<object>().Select(o => Convert.ToInt32(o)).ToArray();
            }
            catch { }
        }
        Console.WriteLine("requiredBones=" + (requiredBones == null ? "null" : requiredBones.Length.ToString()));

        var model = mesh.LODModels[lod];
        var verts = model.VertexBufferGPUSkin.VertsFloat;
        var idx = model.Indices.Buffer;
        var sections = model.Sections;
        int n = verts.Length;
        Console.WriteLine("verts=" + n + " idxLen=" + idx.Length + " sections=" + sections.Length);

        // vertex -> section (for BoneMap lookup)
        var vertSection = new int[n];
        for (int i = 0; i < n; i++) vertSection[i] = -1;
        for (int si = 0; si < sections.Length; si++)
        {
            int start = Convert.ToInt32(getMember(sections[si], "BaseVertexIndex"));
            int count = Convert.ToInt32(getMember(sections[si], "NumVertices"));
            for (int k = start; k < start + count && k < n; k++)
                if (vertSection[k] < 0) vertSection[k] = si;
        }

        var boneMaps = new Dictionary<int, int[]>();
        for (int si = 0; si < sections.Length; si++)
        {
            try
            {
                var bm = getMember(sections[si], "BoneMap");
                if (bm is Array bma) boneMaps[si] = bma.Cast<object>().Select(o => Convert.ToInt32(o)).ToArray();
            }
            catch { }
        }

        var pos = new double[n * 3];
        var uv = new double[n * 2];
        var joints = new ushort[n * 4];
        var weights = new float[n * 4];
        var usedBones = new HashSet<int>();
        int noInf = 0, badMap = 0;

        for (int i = 0; i < n; i++)
        {
            var v = verts[i];
            var p = getMember(v, "Pos");
            pos[i * 3 + 0] = Convert.ToDouble(getMember(p, "X"));
            pos[i * 3 + 1] = Convert.ToDouble(getMember(p, "Y"));
            pos[i * 3 + 2] = Convert.ToDouble(getMember(p, "Z"));

            var uvs = getMember(v, "UVs") as Array;
            if (uvs != null && uvs.Length > 0)
            {
                uv[i * 2 + 0] = Convert.ToDouble(getMember(uvs.GetValue(0), "U"));
                uv[i * 2 + 1] = Convert.ToDouble(getMember(uvs.GetValue(0), "V"));
            }

            var infs = getMember(v, "Infs");
            if (infs == null) { noInf++; continue; }
            var bi = getMember(infs, "BoneIndex") as Array;
            var bw = getMember(infs, "BoneWeight") as Array;
            if (bi == null || bw == null) { noInf++; continue; }

            var pairs = new List<(int bone, int w)>();
            for (int k = 0; k < bi.Length && k < bw.Length; k++)
            {
                int wv = Convert.ToInt32(bw.GetValue(k));
                if (wv <= 0) continue;
                int si = vertSection[i];
                int raw = Convert.ToInt32(bi.GetValue(k));
                int boneIdx = raw;
                try
                {
                    if (useBoneMap && si >= 0 && boneMaps.TryGetValue(si, out var bm) && raw < bm.Length)
                    {
                        boneIdx = bm[raw];
                        if (requiredBones != null && boneIdx < requiredBones.Length) boneIdx = requiredBones[boneIdx];
                    }
                }
                catch { badMap++; boneIdx = raw; }
                if (boneIdx < 0 || boneIdx >= boneCount) { badMap++; continue; }
                pairs.Add((boneIdx, wv));
            }
            pairs.Sort((a, b) => b.w.CompareTo(a.w));
            int sum = 0;
            for (int k = 0; k < 4 && k < pairs.Count; k++) sum += pairs[k].w;
            if (sum <= 0) { noInf++; continue; }
            for (int k = 0; k < 4; k++)
            {
                if (k < pairs.Count)
                {
                    joints[i * 4 + k] = (ushort)pairs[k].bone;
                    weights[i * 4 + k] = (float)pairs[k].w / sum;
                    usedBones.Add(pairs[k].bone);
                }
                else { joints[i * 4 + k] = 0; weights[i * 4 + k] = 0; }
            }
        }
        Console.WriteLine("weights done noInf=" + noInf + " badMap=" + badMap + " usedBones=" + usedBones.Count);

        // sanity check: dominant bone per section (hair verts must not be bound to leg bones)
        {
            var dom = new Dictionary<int, Dictionary<string, int>>();
            for (int i = 0; i < n; i++)
            {
                if (verts[i] == null) continue;
                int si2 = vertSection[i];
                if (si2 < 0) continue;
                int best = -1; float bw2 = 0;
                for (int k = 0; k < 4; k++)
                {
                    if (weights[i * 4 + k] > bw2) { bw2 = weights[i * 4 + k]; best = joints[i * 4 + k]; }
                }
                if (best < 0) continue;
                var nm2 = (getMember(refBones[best], "Name")?.ToString() ?? ("?" + best));
                var key = nm2.Length > 12 ? nm2.Substring(0, 12) : nm2;
                if (!dom.TryGetValue(si2, out var d)) { d = new Dictionary<string, int>(); dom[si2] = d; }
                d[key] = d.TryGetValue(key, out var c2) ? c2 + 1 : 1;
            }
            foreach (var kv in dom.OrderBy(k => k.Key))
            {
                var top = kv.Value.OrderByDescending(x => x.Value).Take(3)
                    .Select(x => x.Key + ":" + x.Value);
                Console.WriteLine("  dominant sec" + kv.Key + " -> " + string.Join("  ", top));
            }
        }

        // bone local transforms + names + parents
        var local = new Mat4[boneCount];
        var parent = new int[boneCount];
        var names = new string[boneCount];
        for (int i = 0; i < boneCount; i++)
        {
            var info = refBones[i];
            names[i] = getMember(info, "Name")?.ToString() ?? ("bone" + i);
            parent[i] = Convert.ToInt32(getMember(info, "ParentIndex"));
            var t = refPose[i];
            var tr = getMember(t, "Translation");
            var ro = getMember(t, "Rotation");
            var sc = getMember(t, "Scale3D");
            var tv = new double[] { Convert.ToDouble(getMember(tr, "X")), Convert.ToDouble(getMember(tr, "Y")), Convert.ToDouble(getMember(tr, "Z")) };
            var q = new double[] { Convert.ToDouble(getMember(ro, "X")), Convert.ToDouble(getMember(ro, "Y")), Convert.ToDouble(getMember(ro, "Z")), Convert.ToDouble(getMember(ro, "W")) };
            var sv = new double[] { Convert.ToDouble(getMember(sc, "X")), Convert.ToDouble(getMember(sc, "Y")), Convert.ToDouble(getMember(sc, "Z")) };
            local[i] = Mat4.FromTRS(tv, q, sv);
        }

        // Merge Biped twist helper bones into their parent: Blender misinterprets their
        // rest matrices, which makes shoulder vertices fly metres away when the arm bends.
        if (mergeTwist)
        {
            var resolve = new int[boneCount];
            for (int i = 0; i < boneCount; i++)
            {
                int j = i, guard2 = 0;
                while (guard2++ < 64 &&
                       names[j].IndexOf("twist", StringComparison.OrdinalIgnoreCase) >= 0 &&
                       parent[j] >= 0 && parent[j] < boneCount)
                    j = parent[j];
                resolve[i] = j;
            }
            int remapped = Enumerable.Range(0, boneCount).Count(i => resolve[i] != i);
            for (int i = 0; i < n; i++)
            {
                var accm = new Dictionary<int, float>();
                for (int k = 0; k < 4; k++)
                {
                    float w = weights[i * 4 + k];
                    if (w <= 0) continue;
                    int r2 = resolve[joints[i * 4 + k]];
                    accm[r2] = (accm.TryGetValue(r2, out var cur) ? cur : 0f) + w;
                }
                var top = accm.OrderByDescending(x => x.Value).Take(4).ToList();
                float sum2 = top.Sum(x => x.Value);
                if (sum2 <= 0) continue;
                for (int k = 0; k < 4; k++)
                {
                    if (k < top.Count) { joints[i * 4 + k] = (ushort)top[k].Key; weights[i * 4 + k] = top[k].Value / sum2; }
                    else { joints[i * 4 + k] = 0; weights[i * 4 + k] = 0f; }
                }
            }
            Console.WriteLine("mergeTwist: remapped twist bones=" + remapped);
        }

        // component space = accumulate up the parent chain
        var comp = new Mat4[boneCount];
        for (int i = 0; i < boneCount; i++)
        {
            var m = local[i];
            int p = parent[i];
            int guard = 0;
            while (p >= 0 && p < boneCount && guard++ < 512) { m = local[p] * m; p = parent[p]; }
            comp[i] = m;
        }

        var R = Mat4.FromTRS(new double[] { 0, 0, 0 }, QR, new double[] { 1, 1, 1 });
        var Rinv = R.Transposed();

        // diagnostic: mirrored bones (negative determinant) - Blender cannot represent
        // negative scale on bone rest matrices, so vertices bound to them deform badly.
        {
            var mirrored = new HashSet<int>();
            for (int i = 0; i < boneCount; i++)
            {
                var m = local[i];
                double det =
                    m.M[0] * (m.M[5] * m.M[10] - m.M[6] * m.M[9]) -
                    m.M[1] * (m.M[4] * m.M[10] - m.M[6] * m.M[8]) +
                    m.M[2] * (m.M[4] * m.M[9] - m.M[5] * m.M[8]);
                if (det < 0) mirrored.Add(i);
            }
            int domMirrored = 0;
            for (int i = 0; i < n; i++)
            {
                int best = -1; float bw4 = 0;
                for (int k = 0; k < 4; k++) if (weights[i * 4 + k] > bw4) { bw4 = weights[i * 4 + k]; best = joints[i * 4 + k]; }
                if (best >= 0 && mirrored.Contains(best)) domMirrored++;
            }
            Console.WriteLine("mirrored bones (det<0)=" + mirrored.Count + " / " + boneCount +
                              "  vertices dominated by them=" + domMirrored + " / " + n);
            foreach (var mi2 in mirrored.Take(6))
                Console.WriteLine("   mirrored: " + names[mi2]);
        }

        {
            int far30 = 0, far50 = 0, far80 = 0;
            var ex = new List<string>();
            for (int i = 0; i < n; i++)
            {
                int best = -1; float bw3 = 0;
                for (int k = 0; k < 4; k++) if (weights[i * 4 + k] > bw3) { bw3 = weights[i * 4 + k]; best = joints[i * 4 + k]; }
                if (best < 0) continue;
                var c = comp[best];
                double dx = pos[i * 3] - c.M[3], dy = pos[i * 3 + 1] - c.M[7], dz = pos[i * 3 + 2] - c.M[11];
                double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (d > 30) far30++;
                if (d > 50)
                {
                    far50++;
                    if (ex.Count < 5)
                        ex.Add(string.Format(CultureInfo.InvariantCulture, "v{0} pos=({1:F1},{2:F1},{3:F1}) sec={4} bone={5} d={6:F1}",
                            i, pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2], vertSection[i], names[best], d));
                }
                if (d > 80) far80++;
            }
            Console.WriteLine("dominant-bone distance: >30cm=" + far30 + " >50cm=" + far50 + " >80cm=" + far80 + " of " + n);
            foreach (var s in ex) Console.WriteLine("   " + s);
        }

        // debug: print component-space translation of a few landmark bones
        foreach (var i in Enumerable.Range(0, boneCount))
        {
            string nm = names[i];
            if (nm.IndexOf("Head", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nm.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nm.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0 ||
                nm.IndexOf("Pelvis", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var c = comp[i];
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  bone[{0}] {1} parent={2} compT=({3:F2},{4:F2},{5:F2})",
                    i, nm, parent[i], c.M[3], c.M[7], c.M[11]));
            }
        }
        {
            var c0 = comp[0];
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  bone[0] {0} compT=({1:F2},{2:F2},{3:F2}) local={4}",
                names[0], c0.M[3], c0.M[7], c0.M[11], local[0].M[3]));
        }

        // smooth normals (area weighted)
        var nrm = new double[n * 3];
        for (long t = 0; t + 2 < idx.Length; t += 3)
        {
            int a = (int)idx[t], b = (int)idx[t + 1], c = (int)idx[t + 2];
            if (a >= n || b >= n || c >= n) continue;
            double ax = pos[a * 3], ay = pos[a * 3 + 1], az = pos[a * 3 + 2];
            double e1x = pos[b * 3] - ax, e1y = pos[b * 3 + 1] - ay, e1z = pos[b * 3 + 2] - az;
            double e2x = pos[c * 3] - ax, e2y = pos[c * 3 + 1] - ay, e2z = pos[c * 3 + 2] - az;
            double fx = e1y * e2z - e1z * e2y, fy = e1z * e2x - e1x * e2z, fz = e1x * e2y - e1y * e2x;
            foreach (int vi in new[] { a, b, c })
            {
                nrm[vi * 3] += fx; nrm[vi * 3 + 1] += fy; nrm[vi * 3 + 2] += fz;
            }
        }
        for (int i = 0; i < n; i++)
        {
            double x = nrm[i * 3], y = nrm[i * 3 + 1], z = nrm[i * 3 + 2];
            double len = Math.Sqrt(x * x + y * y + z * z);
            if (len < 1e-12) { x = 0; y = 0; z = 1; len = 1; }
            nrm[i * 3] = x / len; nrm[i * 3 + 1] = y / len; nrm[i * 3 + 2] = z / len;
        }

        // convert to glTF space
        var gpos = new double[n * 3];
        var gnrm = new double[n * 3];
        for (int i = 0; i < n; i++)
        {
            gpos[i * 3] = pos[i * 3];
            gpos[i * 3 + 1] = pos[i * 3 + 2];
            gpos[i * 3 + 2] = -pos[i * 3 + 1];
            gnrm[i * 3] = nrm[i * 3];
            gnrm[i * 3 + 1] = nrm[i * 3 + 2];
            gnrm[i * 3 + 2] = -nrm[i * 3 + 1];
        }
        var ginv = new Mat4[boneCount];
        var glocal = new Mat4[boneCount];
        for (int i = 0; i < boneCount; i++)
        {
            // Vertices are written as R^-1 * p (UE -> glTF Y-up). Bone node matrices must
            // use the SAME frame change, i.e. R^-1 * L * R, so the hierarchy accumulates
            // to R^-1 * comp * R. Using R * L * R^-1 instead keeps the rest pose
            // self-consistent (identity) but places bones at a mirrored position, which
            // makes them sweep vertices metres away as soon as they rotate.
            glocal[i] = rawSpace ? local[i] : Rinv * local[i] * R;
            ginv[i] = (rawSpace ? comp[i] : (Rinv * comp[i] * R)).Inverse();
        }

        // debug: verify translation chain for a couple of bones
        foreach (var nm3 in new[] { "Bip001-Head", "Bip001-Pelvis", "Bip001-L-UpperArm", "Bip001-L-Hand", "Bip001-Spine2" })
        {
            int bi2 = Array.FindIndex(names, s => s == nm3);
            if (bi2 < 0) continue;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  CHK {0}: localT=({1:F2},{2:F2},{3:F2}) glocalT=({4:F2},{5:F2},{6:F2}) compT=({7:F2},{8:F2},{9:F2})",
                nm3,
                local[bi2].M[3], local[bi2].M[7], local[bi2].M[11],
                glocal[bi2].M[3], glocal[bi2].M[7], glocal[bi2].M[11],
                comp[bi2].M[3], comp[bi2].M[7], comp[bi2].M[11]));
        }

        // binary buffer
        using var ms = new MemoryStream();
        var bv = new List<(int offset, int length, int? target)>();
        int addBuffer(byte[] data, int? target)
        {
            while (ms.Position % 4 != 0) ms.WriteByte(0);
            int off = (int)ms.Position;
            ms.Write(data, 0, data.Length);
            bv.Add((off, data.Length, target));
            return bv.Count - 1;
        }
        byte[] f3(double[] arr)
        {
            var f = arr.Select(v => (float)v).ToArray();
            var b = new byte[f.Length * 4];
            Buffer.BlockCopy(f, 0, b, 0, b.Length);
            return b;
        }

        int bvPos = addBuffer(f3(gpos), 34962);
        int bvNrm = addBuffer(f3(gnrm), 34962);
        int bvUv = addBuffer(f3(uv), 34962);
        int bvJoint = addBuffer(joints.SelectMany(x => BitConverter.GetBytes(x)).ToArray(), 34962);
        int bvWeight = addBuffer(weights.SelectMany(x => BitConverter.GetBytes(x)).ToArray(), 34962);
        int bvInv = addBuffer(ginv.SelectMany(m => m.ColMajor()).Select(v => (float)v).SelectMany(v => BitConverter.GetBytes(v)).ToArray(), null);

        var secIdx = new List<(int bv, int count, int mat)>();
        for (int si = 0; si < sections.Length; si++)
        {
            int baseIdx = Convert.ToInt32(getMember(sections[si], "BaseIndex"));
            int numTri = Convert.ToInt32(getMember(sections[si], "NumTriangles"));
            var buf = new byte[numTri * 3 * 4];
            for (int t = 0; t < numTri * 3; t++)
            {
                uint val = idx[baseIdx + t];
                Buffer.BlockCopy(BitConverter.GetBytes(val), 0, buf, t * 4, 4);
            }
            int b = addBuffer(buf, 34963);
            int mat = Convert.ToInt32(getMember(sections[si], "MaterialIndex"));
            secIdx.Add((b, numTri * 3, mat));
            Console.WriteLine("  sec" + si + " mat=" + mat + " tris=" + numTri);
        }

        var acc = new List<string>();
        string accJson(int bvIdx, int compType, int count, string type, double[] minv, double[] maxv)
        {
            var s = "{\"bufferView\":" + bvIdx + ",\"componentType\":" + compType + ",\"count\":" + count + ",\"type\":\"" + type + "\"";
            if (minv != null)
            {
                s += ",\"min\":[" + string.Join(",", minv.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "]";
                s += ",\"max\":[" + string.Join(",", maxv.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "]";
            }
            s += "}";
            acc.Add(s);
            return (acc.Count - 1).ToString();
        }

        var minP = new double[] { double.MaxValue, double.MaxValue, double.MaxValue };
        var maxP = new double[] { double.MinValue, double.MinValue, double.MinValue };
        for (int i = 0; i < n; i++)
            for (int k = 0; k < 3; k++)
            {
                if (gpos[i * 3 + k] < minP[k]) minP[k] = gpos[i * 3 + k];
                if (gpos[i * 3 + k] > maxP[k]) maxP[k] = gpos[i * 3 + k];
            }

        string aPos = accJson(bvPos, 5126, n, "VEC3", minP, maxP);
        string aNrm = accJson(bvNrm, 5126, n, "VEC3", null, null);
        string aUv = accJson(bvUv, 5126, n, "VEC2", null, null);
        string aJ = accJson(bvJoint, 5123, n, "VEC4", null, null);
        string aW = accJson(bvWeight, 5126, n, "VEC4", null, null);
        string aInv = accJson(bvInv, 5126, boneCount, "MAT4", null, null);
        var aIdx = new List<string>();
        foreach (var s in secIdx) aIdx.Add(accJson(s.bv, 5125, s.count, "SCALAR", null, null));

        var pal = new (double r, double g, double b)[]
        {
            (0.90,0.28,0.28),(0.25,0.70,0.90),(0.95,0.62,0.22),(0.62,0.35,0.90),
            (0.35,0.80,0.42),(0.95,0.35,0.68),(0.30,0.45,0.95),(0.92,0.85,0.25),
            (0.25,0.75,0.62),(0.70,0.70,0.72),(0.95,0.50,0.40),(0.55,0.55,0.90)
        };
        var matJson = new List<string>();
        for (int si = 0; si < sections.Length; si++)
        {
            int mi = secIdx[si].mat;
            string slot = "slot" + mi;
            try { slot = mesh.SkeletalMaterials[mi].MaterialSlotName.ToString().Trim(); } catch { }
            string nm = "sec" + si + "_" + new string(slot.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());
            var c = pal[si % pal.Length];
            matJson.Add("{\"name\":" + JsonSerializer.Serialize(nm) + ",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" +
                c.r.ToString("R", CultureInfo.InvariantCulture) + "," + c.g.ToString("R", CultureInfo.InvariantCulture) + "," +
                c.b.ToString("R", CultureInfo.InvariantCulture) + ",1],\"metallicFactor\":0.0,\"roughnessFactor\":0.75},\"doubleSided\":true}");
        }

        var children = new List<int>[boneCount];
        for (int i = 0; i < boneCount; i++) children[i] = new List<int>();
        var roots = new List<int>();
        for (int i = 0; i < boneCount; i++)
        {
            if (parent[i] >= 0 && parent[i] < boneCount) children[parent[i]].Add(i);
            else roots.Add(i);
        }

        var nodeJson = new List<string>();
        for (int i = 0; i < boneCount; i++)
        {
            // Use an explicit matrix node: no TRS decomposition, no convention ambiguity.
            // glTF matrices are column-major; ColMajor() converts from our row-major storage.
            var cm = glocal[i].ColMajor();
            var sbv = new System.Text.StringBuilder();
            sbv.Append("{\"name\":").Append(JsonSerializer.Serialize(names[i]));
            sbv.Append(",\"matrix\":[").Append(string.Join(",", cm.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))).Append("]");
            if (children[i].Count > 0) sbv.Append(",\"children\":[").Append(string.Join(",", children[i])).Append("]");
            sbv.Append("}");
            nodeJson.Add(sbv.ToString());
        }
        int meshNode = boneCount;
        nodeJson.Add("{\"name\":\"mesh\",\"mesh\":0,\"skin\":0}");
        var sceneRoots = new List<int>(roots) { meshNode };

        var bin = ms.ToArray();
        var bvJson = bv.Select(b => "{\"buffer\":0,\"byteOffset\":" + b.offset + ",\"byteLength\":" + b.length +
                                    (b.target.HasValue ? ",\"target\":" + b.target : "") + "}").ToList();
        var prims = new List<string>();
        for (int si = 0; si < sections.Length; si++)
        {
            prims.Add("{\"attributes\":{\"POSITION\":" + aPos + ",\"NORMAL\":" + aNrm + ",\"TEXCOORD_0\":" + aUv +
                      ",\"JOINTS_0\":" + aJ + ",\"WEIGHTS_0\":" + aW + "},\"indices\":" + aIdx[si] +
                      ",\"material\":" + si + ",\"mode\":4}");
        }

        var json = new System.Text.StringBuilder();
        json.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"skingltf\"},\"scene\":0,");
        json.Append("\"scenes\":[{\"nodes\":[").Append(string.Join(",", sceneRoots)).Append("]}],");
        json.Append("\"nodes\":[").Append(string.Join(",", nodeJson)).Append("],");
        json.Append("\"skins\":[{\"joints\":[").Append(string.Join(",", Enumerable.Range(0, boneCount))).Append("]");
        json.Append(",\"skeleton\":").Append(roots.Count > 0 ? roots[0] : 0);
        json.Append(",\"inverseBindMatrices\":").Append(aInv).Append("}],");
        json.Append("\"meshes\":[{\"name\":\"mesh\",\"primitives\":[").Append(string.Join(",", prims)).Append("]}],");
        json.Append("\"materials\":[").Append(string.Join(",", matJson)).Append("],");
        json.Append("\"accessors\":[").Append(string.Join(",", acc)).Append("],");
        json.Append("\"bufferViews\":[").Append(string.Join(",", bvJson)).Append("],");
        json.Append("\"buffers\":[{\"uri\":").Append(JsonSerializer.Serialize(Path.GetFileNameWithoutExtension(outGltf) + ".bin"));
        json.Append(",\"byteLength\":").Append(bin.Length).Append("}]}");

        File.WriteAllBytes(Path.ChangeExtension(outGltf, ".bin"), bin);
        File.WriteAllText(outGltf, json.ToString());

        Console.WriteLine("GLTF=" + outGltf);
        Console.WriteLine("verts=" + n + " bones=" + boneCount + " materials=" + matJson.Count + " primitives=" + prims.Count);
        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "bbox min=({0:F2},{1:F2},{2:F2}) max=({3:F2},{4:F2},{5:F2})",
            minP[0], minP[1], minP[2], maxP[0], maxP[1], maxP[2]));
    }

    static object getMember(object o, string name)
    {
        if (o == null) return null;
        var t = o.GetType();
        var p = t.GetProperty(name);
        if (p != null) return p.GetValue(o);
        var f = t.GetField(name);
        if (f != null) return f.GetValue(o);
        return null;
    }
}

struct Mat4
{
    public double[] M; // row-major 4x4

    public static Mat4 Identity()
    {
        var m = new Mat4 { M = new double[16] };
        m.M[0] = m.M[5] = m.M[10] = m.M[15] = 1;
        return m;
    }

    public static Mat4 FromTRS(double[] t, double[] q, double[] s)
    {
        double x = q[0], y = q[1], z = q[2], w = q[3];
        double len = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (len > 1e-12) { x /= len; y /= len; z /= len; w /= len; }
        double xx = x * x, yy = y * y, zz = z * z;
        double xy = x * y, xz = x * z, yz = y * z;
        double wx = w * x, wy = w * y, wz = w * z;

        var m = new Mat4 { M = new double[16] };
        m.M[0] = (1 - 2 * (yy + zz)) * s[0];
        m.M[1] = (2 * (xy - wz)) * s[1];
        m.M[2] = (2 * (xz + wy)) * s[2];
        m.M[3] = t[0];
        m.M[4] = (2 * (xy + wz)) * s[0];
        m.M[5] = (1 - 2 * (xx + zz)) * s[1];
        m.M[6] = (2 * (yz - wx)) * s[2];
        m.M[7] = t[1];
        m.M[8] = (2 * (xz - wy)) * s[0];
        m.M[9] = (2 * (yz + wx)) * s[1];
        m.M[10] = (1 - 2 * (xx + yy)) * s[2];
        m.M[11] = t[2];
        m.M[12] = 0; m.M[13] = 0; m.M[14] = 0; m.M[15] = 1;
        return m;
    }

    public static Mat4 operator *(Mat4 a, Mat4 b)
    {
        var r = new Mat4 { M = new double[16] };
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
            {
                double sum = 0;
                for (int k = 0; k < 4; k++) sum += a.M[i * 4 + k] * b.M[k * 4 + j];
                r.M[i * 4 + j] = sum;
            }
        return r;
    }

    public Mat4 Transposed()
    {
        var r = new Mat4 { M = new double[16] };
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) r.M[i * 4 + j] = M[j * 4 + i];
        return r;
    }

    public Mat4 Inverse()
    {
        var inv = new double[16];
        inv[0] = M[5] * M[10] * M[15] - M[5] * M[11] * M[14] - M[9] * M[6] * M[15] + M[9] * M[7] * M[14] + M[13] * M[6] * M[11] - M[13] * M[7] * M[10];
        inv[4] = -M[4] * M[10] * M[15] + M[4] * M[11] * M[14] + M[8] * M[6] * M[15] - M[8] * M[7] * M[14] - M[12] * M[6] * M[11] + M[12] * M[7] * M[10];
        inv[8] = M[4] * M[9] * M[15] - M[4] * M[11] * M[13] - M[8] * M[5] * M[15] + M[8] * M[7] * M[13] + M[12] * M[5] * M[11] - M[12] * M[7] * M[9];
        inv[12] = -M[4] * M[9] * M[14] + M[4] * M[10] * M[13] + M[8] * M[5] * M[14] - M[8] * M[6] * M[13] - M[12] * M[5] * M[10] + M[12] * M[6] * M[9];
        inv[1] = -M[1] * M[10] * M[15] + M[1] * M[11] * M[14] + M[9] * M[2] * M[15] - M[9] * M[3] * M[14] - M[13] * M[2] * M[11] + M[13] * M[3] * M[10];
        inv[5] = M[0] * M[10] * M[15] - M[0] * M[11] * M[14] - M[8] * M[2] * M[15] + M[8] * M[3] * M[14] + M[12] * M[2] * M[11] - M[12] * M[3] * M[10];
        inv[9] = -M[0] * M[9] * M[15] + M[0] * M[11] * M[13] + M[8] * M[1] * M[15] - M[8] * M[3] * M[13] - M[12] * M[1] * M[11] + M[12] * M[3] * M[9];
        inv[13] = M[0] * M[9] * M[14] - M[0] * M[10] * M[13] - M[8] * M[1] * M[14] + M[8] * M[2] * M[13] + M[12] * M[1] * M[10] - M[12] * M[2] * M[9];
        inv[2] = M[1] * M[6] * M[15] - M[1] * M[7] * M[14] - M[5] * M[2] * M[15] + M[5] * M[3] * M[14] + M[13] * M[2] * M[7] - M[13] * M[3] * M[6];
        inv[6] = -M[0] * M[6] * M[15] + M[0] * M[7] * M[14] + M[4] * M[2] * M[15] - M[4] * M[3] * M[14] - M[12] * M[2] * M[7] + M[12] * M[3] * M[6];
        inv[10] = M[0] * M[5] * M[15] - M[0] * M[7] * M[13] - M[4] * M[1] * M[15] + M[4] * M[3] * M[13] + M[12] * M[1] * M[7] - M[12] * M[3] * M[5];
        inv[14] = -M[0] * M[5] * M[14] + M[0] * M[6] * M[13] + M[4] * M[1] * M[14] - M[4] * M[2] * M[13] - M[12] * M[1] * M[6] + M[12] * M[2] * M[5];
        inv[3] = -M[1] * M[6] * M[11] + M[1] * M[7] * M[10] + M[5] * M[2] * M[11] - M[5] * M[3] * M[10] - M[9] * M[2] * M[7] + M[9] * M[3] * M[6];
        inv[7] = M[0] * M[6] * M[11] - M[0] * M[7] * M[10] - M[4] * M[2] * M[11] + M[4] * M[3] * M[10] + M[8] * M[2] * M[7] - M[8] * M[3] * M[6];
        inv[11] = -M[0] * M[5] * M[11] + M[0] * M[7] * M[9] + M[4] * M[1] * M[11] - M[4] * M[3] * M[9] - M[8] * M[1] * M[7] + M[8] * M[3] * M[5];
        inv[15] = M[0] * M[5] * M[10] - M[0] * M[6] * M[9] - M[4] * M[1] * M[10] + M[4] * M[2] * M[9] + M[8] * M[1] * M[6] - M[8] * M[2] * M[5];

        double det = M[0] * inv[0] + M[1] * inv[4] + M[2] * inv[8] + M[3] * inv[12];
        if (Math.Abs(det) < 1e-20) return Identity();
        det = 1.0 / det;
        var r2 = new Mat4 { M = new double[16] };
        for (int i = 0; i < 16; i++) r2.M[i] = inv[i] * det;
        return r2;
    }

    // glTF requires column-major order
    public double[] ColMajor()
    {
        var o = new double[16];
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                o[j * 4 + i] = M[i * 4 + j];
        return o;
    }

    public (double[] t, double[] q, double[] s) Decompose()
    {
        // row-major storage, column-vector semantics: element (r,c) is at M[r*4+c]
        var t = new[] { M[3], M[7], M[11] };
        double m00 = M[0], m01 = M[1], m02 = M[2];
        double m10 = M[4], m11 = M[5], m12 = M[6];
        double m20 = M[8], m21 = M[9], m22 = M[10];
        double sx = Math.Sqrt(m00 * m00 + m10 * m10 + m20 * m20);
        double sy = Math.Sqrt(m01 * m01 + m11 * m11 + m21 * m21);
        double sz = Math.Sqrt(m02 * m02 + m12 * m12 + m22 * m22);
        double r00 = sx > 1e-12 ? m00 / sx : 1, r10 = sx > 1e-12 ? m10 / sx : 0, r20 = sx > 1e-12 ? m20 / sx : 0;
        double r01 = sy > 1e-12 ? m01 / sy : 0, r11 = sy > 1e-12 ? m11 / sy : 1, r21 = sy > 1e-12 ? m21 / sy : 0;
        double r02 = sz > 1e-12 ? m02 / sz : 0, r12 = sz > 1e-12 ? m12 / sz : 0, r22 = sz > 1e-12 ? m22 / sz : 1;
        double tr = r00 + r11 + r22;
        double qx, qy, qz, qw;
        if (tr > 0)
        {
            double S2 = Math.Sqrt(tr + 1.0) * 2;
            qw = 0.25 * S2; qx = (r21 - r12) / S2; qy = (r02 - r20) / S2; qz = (r10 - r01) / S2;
        }
        else if (r00 > r11 && r00 > r22)
        {
            double S2 = Math.Sqrt(1.0 + r00 - r11 - r22) * 2;
            qw = (r21 - r12) / S2; qx = 0.25 * S2; qy = (r01 + r10) / S2; qz = (r02 + r20) / S2;
        }
        else if (r11 > r22)
        {
            double S2 = Math.Sqrt(1.0 + r11 - r00 - r22) * 2;
            qw = (r02 - r20) / S2; qx = (r01 + r10) / S2; qy = 0.25 * S2; qz = (r12 + r21) / S2;
        }
        else
        {
            double S2 = Math.Sqrt(1.0 + r22 - r00 - r11) * 2;
            qw = (r10 - r01) / S2; qx = (r02 + r20) / S2; qy = (r12 + r21) / S2; qz = 0.25 * S2;
        }
        return (t, new[] { qx, qy, qz, qw }, new[] { sx, sy, sz });
    }
}
