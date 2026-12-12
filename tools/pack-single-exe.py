"""把原生引导器 + .NET 离线安装包 + 主程序拼成一个单文件 exe。

布局：
    [launcher.exe][dotNetFx40_Full_x86_x64.exe][LanShareKit.exe][FOOTER 48 字节]

FOOTER 结构（小端，pack 1）：
    char   magic[8]      "LSKPK001"
    uint64 netOff, netLen
    uint64 appOff, appLen
    uint32 flags
    uint32 reserved

引导器运行时读自身文件末尾 48 字节，按偏移把两段原样抠出来。
不压缩：安装包本身就是 cab 压缩过的，再压一遍省不了几个字节，还要背上 zlib 依赖。
"""
import struct
import sys
import hashlib

MAGIC = b"LSKPK001"
FOOTER = struct.Struct("<8sQQQQII")


def pack(launcher, net, app, out):
    lr = open(launcher, "rb").read()
    nr = open(net, "rb").read()
    ar = open(app, "rb").read()

    # 引导器自身不能带过尾数据，否则偏移对不上
    if lr[-8:] == MAGIC:
        raise SystemExit("引导器已经是打包过的文件，请用原始 launcher.exe")

    net_off = len(lr)
    app_off = net_off + len(nr)
    blob = lr + nr + ar
    blob += FOOTER.pack(MAGIC, net_off, len(nr), app_off, len(ar), 0, 0)
    open(out, "wb").write(blob)

    return dict(size=len(blob), net_off=net_off, net_len=len(nr),
                app_off=app_off, app_len=len(ar),
                launcher_md5=hashlib.md5(lr).hexdigest(),
                net_md5=hashlib.md5(nr).hexdigest(),
                app_md5=hashlib.md5(ar).hexdigest())


def verify(path):
    """按引导器的逻辑反向读一遍，确认能完整还原出两段文件。"""
    data = open(path, "rb").read()
    magic, net_off, net_len, app_off, app_len, flags, rsv = FOOTER.unpack(data[-FOOTER.size:])
    assert magic == MAGIC, "magic 不对"
    assert app_len > 0 and len(data) >= app_off + app_len, "偏移越界"
    net = data[net_off:net_off + net_len]
    app = data[app_off:app_off + app_len]
    assert app[:2] == b"MZ", "主程序不是 PE"
    assert net[:2] == b"MZ", ".NET 安装包不是 PE"
    return dict(size=len(data),
                net=len(net), app=len(app),
                net_md5=hashlib.md5(net).hexdigest(),
                app_md5=hashlib.md5(app).hexdigest())


if __name__ == "__main__":
    if len(sys.argv) != 5:
        print("用法: python3 pack-single-exe.py <launcher.exe> <net.exe> <app.exe> <out.exe>")
        raise SystemExit(2)
    info = pack(*sys.argv[1:5])
    chk = verify(sys.argv[4])
    assert info["net_md5"] == chk["net_md5"] and info["app_md5"] == chk["app_md5"], "回读校验失败"
    print("PACK OK", info)
    print("VERIFY OK", chk)