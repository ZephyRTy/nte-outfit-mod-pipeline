import struct, sys

path = sys.argv[1]
WANT = int(sys.argv[2], 16) if len(sys.argv) > 2 else None
data = open(path, "rb").read()
sig, ver, nstreams, rva, _ = struct.unpack_from("<IIIII", data, 0)
streams = []
for i in range(nstreams):
    stype, size, off = struct.unpack_from("<III", data, rva + i * 12)
    streams.append((stype, size, off))

mods = []
for t, s, o in streams:
    if t == 4:
        n = struct.unpack_from("<I", data, o)[0]
        for i in range(n):
            base = o + 4 + i * 108
            baddr, bsize = struct.unpack_from("<QI", data, base)
            _t, _s = struct.unpack_from("<II", data, base + 12)
            _c, _ts = struct.unpack_from("<II", data, base + 20 - 4)
            namelen = struct.unpack_from("<I", data, base + 20)[0]
            nameoff = struct.unpack_from("<I", data, base + 24)[0]
            nm = data[namelen:namelen + nameoff].decode("utf-16-le", "replace")
            mods.append((baddr, bsize, nm))

print("modules:", len(mods))
if WANT is not None:
    hit = [m for m in mods if m[0] <= WANT < m[0] + m[1]]
    print("faulting module:", hit, "offset=0x%X" % (WANT - hit[0][0]) if hit else "NO HIT")
    # 打印地址最接近的 3 个模块
    near = sorted(mods, key=lambda m: abs(m[0] - WANT))[:4]
    for b, s, nm in near:
        print("  near 0x%X size=%-9d %s" % (b, s, nm))
    # 打印栈附近模块（HTGame 与其他）
    for b, s, nm in mods:
        if nm.lower().endswith(("htgame.exe", "nvwgf2umx.dll", "d3d12core.dll", "dxgi.dll", "ntdll.dll", "kernel32.dll")):
            print("  mod 0x%X size=%-9d %s" % (b, s, nm))
