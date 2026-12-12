#!/usr/bin/env bash
# 在 Linux 上把 launcher/Launcher.c 交叉编译成 32 位 Windows 可执行文件。
#
# 为什么要 zig：它自带 mingw-w64 头文件和 lld，一个 tarball 就能出 PE，
# 不需要装整套 mingw，也不依赖 MSVC。
#
# 关键点（踩过的坑）：
#   1. -nostdlib —— zig 默认链 UCRT，会导入 api-ms-win-crt-*.dll，
#      干净 Win7 上没有这些 DLL。所以我们不链 CRT，字符串/格式化自己实现。
#   2. -nostdlib 会把头文件路径一起去掉，必须手动 -isystem 补两个目录。
#   3. 没有 CRT 就得自己提供入口 WinMainCRTStartup，并补一个 _tls_index 符号。
#   4. -Wl,--subsystem,windows —— 否则出来是控制台程序，会弹黑框。
#   5. /safeseh:no —— 目标机是 32 位，lld-link 默认要求所有输入对象带 SEH 表，
#      windres 产出的资源对象不带，会报 "not compatible with SEH"。资源对象没有代码，
#      关掉 safeseh 不影响安全性。
#   6. 图标：外壳是 Explorer 里显示的那个文件，必须自己嵌图标资源（见 lanshare.rc），
#      用 RES=<windres 产出的 .o> 传进来；不传就不带图标（能跑，但看着是白纸）。
set -euo pipefail

ZIG="${ZIG:-/tmp/zig-linux-x86_64-0.13.0/zig}"
ZIG_ROOT="$(cd "$(dirname "$ZIG")" && pwd)"
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${1:-$HERE/../dist/launcher.exe}"
RES="${RES:-}"
EXTRA_LD="${EXTRA_LD:-}"   # 额外链接参数（safeseh 之类的探测用）
EXTRA=()
if [ -n "$RES" ]; then
    if [ ! -f "$RES" ]; then echo "找不到资源对象：$RES"; exit 1; fi
    EXTRA=("$RES")
fi

if [ ! -x "$ZIG" ]; then
    echo "找不到 zig：$ZIG"
    echo "下载: https://ziglang.org/download/0.13.0/zig-linux-x86_64-0.13.0.tar.xz"
    exit 1
fi

"$ZIG" cc \
    -target x86-windows-gnu \
    -nostdlib \
    -isystem "$ZIG_ROOT/lib/libc/include/any-windows-any" \
    -isystem "$ZIG_ROOT/lib/libc/mingw/include" \
    -O2 -s \
    -Wl,--subsystem,windows \
    -Wl,--entry,WinMainCRTStartup \
    -Wl,--dynamicbase \
    -Wl,--nxcompat \
    ${EXTRA_LD} \
    -o "$OUT" \
    "$HERE/Launcher.c" \
    "${EXTRA[@]}" \
    -lkernel32 -luser32 -lgdi32 -lshell32 -ladvapi32

echo "OK -> $OUT ($(stat -c %s "$OUT") 字节)"