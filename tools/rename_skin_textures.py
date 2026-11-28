# -*- coding: utf-8 -*-
"""把作者 mod 的 cooked 贴图从 fashion3 目录"字节级等长改名"到 fashion2 目录。

背景（HANDOFF 6.2）：
- cooked 贴图包内只有纯 ASCII 的名称/路径字符串，PackageName 常为空 → 可重定位
- `fashion3` 与 `fashion2` 长度相同 → 可做字节级等长替换（不能走字符串解码再编码，
  否则 >0x7F 的字节会变成 '?' 直接损坏文件头，retoc 会报 Package file magic mismatch）

用法: python rename_skin_textures.py <作者贴图目录> <输出目录>
"""
import io
import os
import sys

SUFFIXES = ["d", "id", "m", "n"]
SRC_PAT = b"T_player_057_Akane_fashion3_01_"
DST_PAT = b"T_player_057_Akane_fashion2_01_"
SRC_DIR = b"057_Akane_fashion3"
DST_DIR = b"057_Akane_fashion2"


def main():
    src_dir = sys.argv[1]
    out_dir = sys.argv[2]
    os.makedirs(out_dir, exist_ok=True)
    for suf in SUFFIXES:
        base = "T_player_057_Akane_fashion3_01_" + suf
        for ext in (".uasset", ".uexp", ".ubulk"):
            src = os.path.join(src_dir, base + ext)
            if not os.path.isfile(src):
                print("SKIP (no %s)" % src)
                continue
            data = open(src, "rb").read()
            n1 = data.count(SRC_PAT)
            n2 = data.count(SRC_DIR)
            patched = data.replace(SRC_PAT, DST_PAT).replace(SRC_DIR, DST_DIR)
            assert len(patched) == len(data), "等长替换被破坏"
            dst = os.path.join(out_dir, "T_player_057_Akane_fashion2_01_" + suf + ext)
            with open(dst, "wb") as f:
                f.write(patched)
            print("WROTE %-52s %9d bytes (names %d, paths %d)" % (os.path.basename(dst), len(patched), n1, n2))


if __name__ == "__main__":
    main()
