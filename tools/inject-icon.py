"""把图标塞进已有 .reloc 节尾部（不新增节表项，避免 CLR 以 BadImageFormat 拒绝）。"""
import struct, io
import pefile
from PIL import Image

FILE_ALIGN = 0x200
SECT_ALIGN = 0x1000
PAD = 0x200          # 资源树在 .reloc 节内的起始偏移（前 0xc 字节是真正的重定位表）


def align(v, a):
    return (v + a - 1) // a * a


def icon_images(ico_path):
    data = open(ico_path, "rb").read()
    _, typ, count = struct.unpack_from("<HHH", data, 0)
    out = []
    for i in range(count):
        w, h, cc, res, planes, bpp, size, off = struct.unpack_from("<BBBBHHII", data, 6 + 16 * i)
        blob = data[off:off + size]
        px = Image.open(io.BytesIO(blob)).size[0]
        out.append(dict(w=0 if px >= 256 else px, h=0 if px >= 256 else px,
                        cc=0, planes=1, bpp=32, blob=blob))
    return out


def build_tree(images, base_rva):
    n = len(images)
    ROOT = 0
    ICON_DIR = ROOT + 16 + 2 * 8
    GROUP_DIR = ICON_DIR + 16 + n * 8
    ICON_LANG = GROUP_DIR + 16 + 1 * 8
    GROUP_LANG = ICON_LANG + (16 + 1 * 8) * n
    ENTRIES = GROUP_LANG + 16 + 1 * 8
    cursor = ENTRIES + 16 * n + 16

    icon_offs = []
    for im in images:
        icon_offs.append((cursor, im["blob"]))
        cursor = align(cursor + len(im["blob"]), 4)

    grp = bytearray(struct.pack("<HHH", 0, 1, n))
    for i, im in enumerate(images, 1):
        grp += struct.pack("<BBBBHHIH", im["w"], im["h"], im["cc"], 0, im["planes"],
                           im["bpp"], len(im["blob"]), i)
    group_off = cursor
    cursor += len(grp)

    buf = bytearray(cursor)

    def dh(off, ids):
        struct.pack_into("<IIHHHH", buf, off, 0, 0, 0, 0, 0, ids)

    def de(off, name, target, is_dir):
        struct.pack_into("<II", buf, off, name, target | (0x80000000 if is_dir else 0))

    dh(ROOT, 2)
    de(ROOT + 16, 3, ICON_DIR, True)
    de(ROOT + 24, 14, GROUP_DIR, True)

    dh(ICON_DIR, n)
    for i in range(n):
        de(ICON_DIR + 16 + i * 8, i + 1, ICON_LANG + i * 24, True)

    for i in range(n):
        b = ICON_LANG + i * 24
        dh(b, 1)
        de(b + 16, 0x0409, ENTRIES + i * 16, False)

    dh(GROUP_DIR, 1)
    de(GROUP_DIR + 16, 1, GROUP_LANG, True)
    dh(GROUP_LANG, 1)
    de(GROUP_LANG + 16, 0x0409, ENTRIES + 16 * n, False)

    for i, (off, blob) in enumerate(icon_offs):
        struct.pack_into("<IIII", buf, ENTRIES + i * 16, base_rva + off, len(blob), 0, 0)
        buf[off:off + len(blob)] = blob
    struct.pack_into("<IIII", buf, ENTRIES + 16 * n, base_rva + group_off, len(grp), 0, 0)
    buf[group_off:group_off + len(grp)] = grp
    return bytes(buf)


def inject(src, ico, dst):
    images = icon_images(ico)
    pe = pefile.PE(src)
    data = bytearray(open(src, "rb").read())
    e = pe.DOS_HEADER.e_lfanew
    opt = e + 24
    st = opt + pe.FILE_HEADER.SizeOfOptionalHeader
    nsec = pe.FILE_HEADER.NumberOfSections

    last = pe.sections[-1]
    assert last.Name.rstrip(b"\0") == b".reloc", "末节必须是 .reloc"
    off_in_sec = last.SizeOfRawData + PAD          # 资源树在节内的偏移（跳过原有重定位数据 + 对齐填充）
    base_rva = last.VirtualAddress + off_in_sec

    tree = build_tree(images, base_rva)
    tree_size = len(tree)

    # 文件里 .reloc 的原始数据必须正好在文件尾
    assert last.PointerToRawData + last.SizeOfRawData == len(data), "末节不在文件尾"

    # 在 .reloc 原始数据后追加：先补 PAD，再放资源树，最后补齐对齐
    data += b"\0" * PAD + tree + b"\0" * (align(tree_size, FILE_ALIGN) - tree_size)
    grow = PAD + align(tree_size, FILE_ALIGN)

    # 更新末节大小
    sec = st + (nsec - 1) * 40
    new_raw = last.SizeOfRawData + grow
    new_virt = off_in_sec + tree_size
    struct.pack_into("<I", data, sec + 8, new_virt)
    struct.pack_into("<I", data, sec + 16, new_raw)

    # SizeOfImage 必须覆盖末节
    struct.pack_into("<I", data, opt + 56, align(last.VirtualAddress + new_virt, SECT_ALIGN))

    # 资源目录表项
    struct.pack_into("<II", data, opt + 96 + 2 * 8, base_rva, tree_size)

    open(dst, "wb").write(bytes(data))
    return dict(size=len(data), base_rva=base_rva, tree=tree_size,
                sect_rva=last.VirtualAddress, virt=new_virt, raw=new_raw)


if __name__ == "__main__":
    import sys
    if len(sys.argv) != 4:
        print("用法: python3 inject-icon.py <src.exe> <app.ico> <out.exe>")
        raise SystemExit(2)
    print(inject(sys.argv[1], sys.argv[2], sys.argv[3]))