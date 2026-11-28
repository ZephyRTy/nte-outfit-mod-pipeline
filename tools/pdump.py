"""极简 Windows minidump 解析：取异常记录 + 命中模块 + 栈上字符串。"""
import struct, sys, os

STREAM_NAMES = {
    3: "ThreadList", 4: "ModuleList", 5: "MemoryList", 6: "Exception",
    7: "SystemInfo", 9: "Memory64List", 11: "CommentA", 12: "CommentW",
    13: "HandleData", 15: "MiscInfo", 16: "MemoryInfoList", 17: "ThreadInfoList",
    18: "HandleOperationList", 19: "Token", 20: "JavaScriptData", 21: "SystemMemoryInfo",
    22: "ProcessVmCounters", 23: "IptTrace", 24: "ThreadNames",
}


def parse(path):
    data = open(path, "rb").read()
    sig, ver, nstreams, rva, _ = struct.unpack_from("<IIIII", data, 0)
    assert sig == 0x504D444D, hex(sig)
    streams = []
    for i in range(nstreams):
        stype, size, off = struct.unpack_from("<III", data, rva + i * 12)
        streams.append((stype, size, off))
    print("streams:", [(STREAM_NAMES.get(t, t), s) for t, s, o in streams])

    modules = []
    for t, s, o in streams:
        if t == 4:
            n = struct.unpack_from("<I", data, o)[0]
            for i in range(n):
                base = o + 4 + i * 108
                baddr = struct.unpack_from("<Q", data, base)[0]
                bsize = struct.unpack_from("<I", data, base + 4)[0]
                namelen = struct.unpack_from("<I", data, base + 20)[0]
                nameoff = struct.unpack_from("<I", data, base + 24)[0]
                nm = data[namelen:namelen + nameoff].decode("utf-16-le", "replace")
                modules.append((baddr, bsize, nm))
        elif t == 6:
            tid, _align = struct.unpack_from("<II", data, o)
            code, flags, recptr, excaddr = struct.unpack_from("<IIQQ", data, o + 8)
            nparams = struct.unpack_from("<I", data, o + 8 + 24 + 8 + 8)[0]
            info = struct.unpack_from("<15Q", data, o + 8 + 40)
            print("\n[Exception] tid=%d code=0x%08X flags=0x%X instruction=0x%016X nparams=%d" % (tid, code, flags, excaddr, nparams))
            print("   ExceptionInformation:", [hex(x) for x in info[:max(1, min(nparams, 15))]])
            loc = None
            for b, sz, nm in modules:
                if b <= excaddr < b + sz:
                    loc = (nm, excaddr - b)
            print("  命中模块:", "%s + 0x%X" % loc if loc else "<未在模块范围>")
        elif t == 3:
            n = struct.unpack_from("<I", data, o)[0]
            print("\n[Threads] count=%d" % n)
            for i in range(n):
                base = o + 4 + i * 48
                tid, sus = struct.unpack_from("<II", data, base)
                stk_start = struct.unpack_from("<Q", data, base + 24)[0]
                stk_size = struct.unpack_from("<I", data, base + 32)[0]
                stk_rva = struct.unpack_from("<I", data, base + 28)[0]
                print("  tid=%-6d stack=0x%X size=%d (rva 0x%X) suspended=%d" % (tid, stk_start, stk_size, stk_rva, sus))
                # 回收栈上的可打印字符串（找资源名线索）
                blob = data[stk_rva:stk_rva + stk_size]
                txt = blob.decode("latin1")
                hits = []
                for tok in txt.split("\x00"):
                    if 6 <= len(tok) <= 120 and all(32 <= ord(c) < 127 for c in tok):
                        low = tok.lower()
                        if any(k in low for k in ("akane", "fashion", "morph", "skin", "/game/", "player", "mesh", "asset")):
                            hits.append(tok)
                for h in dict.fromkeys(hits)[:40] if isinstance(dict.fromkeys(hits), list) else list(dict.fromkeys(hits))[:40]:
                    print("      str:", h)
    print("\nmodules(%d):" % len(modules))
    for b, sz, nm in modules[:8]:
        print("   0x%016X %-10d %s" % (b, sz, nm))


if __name__ == "__main__":
    parse(sys.argv[1])
