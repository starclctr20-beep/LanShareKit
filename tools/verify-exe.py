#!/usr/bin/env python3
"""校验 PE 产物：图标资源、版本信息、导入表（不得引入 CRT DLL）。

用法：
    python3 tools/verify-exe.py dist/launcher.exe [--expect-version 3.4.7.0]
    python3 tools/verify-exe.py dist/launcher.exe --expect-main dist/LanShareKit.exe

只依赖标准库，Windows/Linux/macOS 都能跑。CI 与本地发布前都用它当闸门：
--expect-main 会再确认外壳 FOOTER 指向的里层程序确实是这一次编译出来的那个（MD5）。
"""
import argparse
import hashlib
import struct
import sys

ICON, GROUP_ICON, VERSION = 3, 14, 16
TYPE_NAMES = {1: "CURSOR", 2: "BITMAP", 3: "ICON", 4: "MENU", 5: "DIALOG",
              6: "STRING", 9: "ACCEL", 10: "RCDATA", 14: "GROUP_ICON", 16: "VERSION"}
CRT_HINTS = ("msvcrt", "ucrtbase", "vcruntime", "api-ms-win-crt")


def fail(msg):
    print("FAIL " + msg)
    sys.exit(1)


def sections(data):
    e = struct.unpack_from("<I", data, 0x3C)[0]
    if data[e:e + 4] != b"PE\0\0":
        fail("不是 PE 文件")
    nsec = struct.unpack_from("<H", data, e + 6)[0]
    optsz = struct.unpack_from("<H", data, e + 20)[0]
    opt = e + 24
    magic = struct.unpack_from("<H", data, opt)[0]
    dd = 96 if magic == 0x10B else 112
    st = opt + optsz
    out = {}
    for i in range(nsec):
        o = st + 40 * i
        name = data[o:o + 8].rstrip(b"\0").decode("ascii", "replace")
        vs, va, rs, rp = struct.unpack_from("<IIII", data, o + 8)
        out[name] = (vs, va, rs, rp)
    return out, opt, dd


def rva2off(secs, rva):
    for vs, va, rs, rp in secs.values():
        if va <= rva < va + max(vs, rs):
            return rp + (rva - va)
    fail("RVA 0x%X 不在任何节内" % rva)


def dir_entries(data, off):
    named, ids = struct.unpack_from("<HH", data, off + 12)
    out = []
    for i in range(named + ids):
        nm, target = struct.unpack_from("<II", data, off + 16 + 8 * i)
        out.append((nm, target))
    return out


def resource_types(data, secs, opt, dd):
    rsrc_rva = struct.unpack_from("<I", data, opt + dd + 16)[0]
    if not rsrc_rva:
        return {}
    base = rva2off(secs, rsrc_rva)
    found = {}
    for name, target in dir_entries(data, base):
        if not target & 0x80000000:
            continue
        sub = base + (target & 0x7FFFFFFF)
        found[name] = [nm for nm, _ in dir_entries(data, sub)]
    return found


def imports(data, secs, opt, dd):
    rva = struct.unpack_from("<I", data, opt + dd + 8)[0]
    if not rva:
        return []
    o = rva2off(secs, rva)
    out = []
    while True:
        desc = data[o:o + 20]
        if len(desc) < 20 or desc == b"\0" * 20:
            break
        name_rva = struct.unpack_from("<I", desc, 12)[0]
        if not name_rva:
            break
        n = rva2off(secs, name_rva)
        out.append(data[n:data.index(b"\0", n)].decode("ascii", "replace"))
        o += 20
    return out


def check_footer(path, main_path):
    """FOOTER 48 字节：magic[8] + netOff/netLen/appOff/appLen(uint64) + flags + reserved。"""
    blob = open(path, "rb").read()
    if len(blob) < 48:
        fail("文件太短，不可能是单文件包")
    magic = blob[-48:-40]
    if magic != b"LSKPK001":
        fail("末尾不是 LSKPK001 FOOTER（不是 pack-single-exe.py 的产物？）")
    net_off, net_len, app_off, app_len = struct.unpack_from("<QQQQ", blob, len(blob) - 40)
    if app_off + app_len != len(blob) - 48:
        fail("FOOTER 偏移对不上：app 段没有紧贴 FOOTER")
    app = blob[app_off:app_off + app_len]
    if app[:2] != b"MZ":
        fail("FOOTER 指向的主程序不是 PE")
    want = hashlib.md5(open(main_path, "rb").read()).digest()
    if hashlib.md5(app).digest() != want:
        fail("FOOTER 里的主程序 MD5 与 --expect-main 不符：外壳挂的不是这次编的主程序")
    print("OK   FOOTER：net %d 字节 / app %d 字节，主程序 MD5 与给定文件一致" % (net_len, app_len))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("exe")
    ap.add_argument("--expect-version", default="")
    ap.add_argument("--expect-main", default="")
    ap.add_argument("--no-icons", action="store_true", help="主程序 exe（图标由 /win32icon 嵌入，另查）")
    a = ap.parse_args()

    try:
        data = open(a.exe, "rb").read()
        secs, opt, dd = sections(data)
    except struct.error as e:
        fail("不是有效的 PE 文件（%s）" % e)
    print("文件 %s  %d 字节  节 %s" % (a.exe, len(data), ", ".join(secs)))

    if not a.no_icons:
        types = resource_types(data, secs, opt, dd)
        icons = types.get(ICON, [])
        groups = types.get(GROUP_ICON, [])
        vers = types.get(VERSION, [])
        print("资源类型 %s" % {TYPE_NAMES.get(k, k): len(v) for k, v in sorted(types.items(), key=lambda kv: str(kv[0]))})
        if len(icons) < 3:
            fail("RT_ICON 只有 %d 个，图标资源没进去" % len(icons))
        if not groups:
            fail("缺 RT_GROUP_ICON，Explorer 不会把图标当主图标")
        if not vers:
            fail("缺 RT_VERSION")
        group_id = min(groups)
        if group_id != 1:
            print("WARN 图标组 ID 是 %d（约定用 1）" % group_id)

    if a.expect_version:
        if a.expect_version.encode("utf-16-le") not in data:
            fail("版本串 %s 不在文件中（VERSIONINFO 没对齐）" % a.expect_version)
        print("OK   版本串 %s 存在" % a.expect_version)

    dlls = imports(data, secs, opt, dd)
    print("导入表 %s" % dlls)
    bad = [d for d in dlls if any(h in d.lower() for h in CRT_HINTS)]
    if bad:
        fail("导入了 CRT：%s（干净 Win7 上会缺 DLL）" % bad)
    print("OK   导入表无 CRT")

    if a.expect_main:
        check_footer(a.exe, a.expect_main)

    print("PASS")


if __name__ == "__main__":
    main()
