import struct, sys, io

sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding="utf-8", errors="replace")

path = sys.argv[1]
WANT_TID = int(sys.argv[2]) if len(sys.argv) > 2 else None
data = open(path, "rb").read()
sig, ver, nstreams, rva, _ = struct.unpack_from("<IIIII", data, 0)
streams = [struct.unpack_from("<III", data, rva + i * 12) for i in range(nstreams)]

mods = []
threads = []
for t, s, o in streams:
    if t == 4:
        n = struct.unpack_from("<I", data, o)[0]
        for i in range(n):
            base = o + 4 + i * 108
            baddr, bsize = struct.unpack_from("<QI", data, base)
            namerva = struct.unpack_from("<I", data, base + 20)[0]
            nlen = struct.unpack_from("<I", data, namerva)[0]
            nm = data[namerva + 4: namerva + 4 + nlen].decode("utf-16-le", "replace")
            mods.append((baddr, bsize, nm))
    elif t == 3:
        n = struct.unpack_from("<I", data, o)[0]
        for i in range(n):
            base = o + 4 + i * 48
            tid = struct.unpack_from("<I", data, base)[0]
            teb = struct.unpack_from("<Q", data, base + 16)[0]
            stk_start, stk_size, stk_rva = struct.unpack_from("<QII", data, base + 24)
            ctx_size, ctx_rva = struct.unpack_from("<II", data, base + 40)
            threads.append((tid, teb, stk_start, stk_size, stk_rva, ctx_rva))

print("threads=%d modules=%d" % (len(threads), len(mods)))


def mod_of(addr):
    for b, s, nm in mods:
        if b <= addr < b + s:
            return nm, addr - b
    return None, 0


def dump_thread(tid):
    th = next((x for x in threads if x[0] == tid), None)
    if th is None:
        print("tid %d not found" % tid)
        return
    _, teb, start, size, srva, crva = th
    print("\n=== thread %d stack 0x%X size=%d rva=0x%X" % (tid, start, size, srva))
    blob = data[srva:srva + size]
    # 1) 返回地址：落在模块里的 8 字节值
    seen = []
    for i in range(0, len(blob) - 8, 8):
        v = struct.unpack_from("<Q", blob, i)[0]
        nm, off = mod_of(v)
        if nm:
            seen.append((i, nm.split("\\")[-1], off))
    for i, nm, off in seen:
        print("  +0x%03X  %s+0x%X" % (i, nm, off))
    # 2) 栈上的字符串（ASCII 与 UTF-16）
    txt = blob.decode("latin1")
    hits = set()
    for tok in txt.split("\x00"):
        if 5 <= len(tok) <= 200 and all(32 <= ord(c) < 127 for c in tok):
            low = tok.lower()
            if any(k in low for k in ("akane", "fashion", "morph", "skin", "/game/", "player_057",
                                      "skeletalmesh", "lod", "asset", "package", "header", "serial")):
                hits.add(tok)
    for h in sorted(hits)[:60]:
        print("  STR:", h)
    # 3) UTF-16LE 字符串
    try:
        u = blob.decode("utf-16-le", "replace")
        uh = set()
        for tok in u.split("\x00"):
            if 5 <= len(tok) <= 120 and all(32 <= ord(c) < 127 for c in tok):
                low = tok.lower()
                if any(k in low for k in ("akane", "morph", "fashion", "/game/", "player_057")):
                    uh.add(tok)
        for h in sorted(uh)[:40]:
            print("  WSTR:", h)
    except Exception as e:
        print("  (utf16 skip %s)" % e)


if WANT_TID is not None:
    dump_thread(WANT_TID)
else:
    for tid, *_ in threads[:3]:
        dump_thread(tid)
