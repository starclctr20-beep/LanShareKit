#!/usr/bin/env bash
# 在 Linux 上把 launcher/Launcher.c 交叉编译成 32 位 Windows 可执行文件。
#
# 两种编译器：
#   * zig cc（默认）—— 自带 mingw 头文件和 lld，一个 tarball 就能出 PE。
#   * i686-w64-mingw32-gcc —— 需要 apt 的 gcc-mingw-w64-i686；**嵌图标时必须用它**，
#     原因见下面第 5 条。
#
# 关键点（踩过的坑）：
#   1. -nostdlib —— 默认链 UCRT，会导入 api-ms-win-crt-*.dll，
#      干净 Win7 上没有这些 DLL。所以我们不链 CRT，字符串/格式化自己实现。
#   2. -nostdlib 会把头文件路径一起去掉，zig 必须手动 -isystem 补两个目录。
#   3. 没有 CRT 就得自己提供入口 WinMainCRTStartup，并补一个 _tls_index 符号。
#   4. -Wl,--subsystem,windows —— 否则出来是控制台程序，会弹黑框。
#   5. -lgcc —— gcc 生成的 64 位除法（__udivmoddi4）和大栈帧探针（__chkstk_ms）
#      在 libgcc 里；-nostdlib 连它也不链，得显式补上（静态库，不引入 CRT DLL）。
#   6. 图标：外壳是 Explorer 里显示的那个文件，必须自己嵌图标资源（见 lanshare.rc）。
#      资源对象由 windres 产出，不含 SEH 表；zig 的链接器内置 /safeseh 且**不接受**
#      任何 -Wl 形式的关闭参数（-safeseh:no / --no-safeseh / --no-seh 全部报
#      "unsupported linker arg"），所以带资源对象时改用 mingw 的 gcc/ld。
set -euo pipefail

ZIG="${ZIG:-/tmp/zig-linux-x86_64-0.13.0/zig}"
HERE="$(cd "$(dirname "$0")" && pwd)"
OUT="${1:-$HERE/../dist/launcher.exe}"
RES="${RES:-}"
GCC="${GCC:-i686-w64-mingw32-gcc}"
WINDRES="${WINDRES:-i686-w64-mingw32-windres}"

if [ -n "$RES" ] && [ ! -f "$RES" ]; then
    echo "找不到资源对象：$RES"
    exit 1
fi

# 没给 RES 时自己编一份：否则照着文档直接跑这一行，出来的外壳没有图标资源，
# Explorer 里又变回一张白纸（3.4.5 修过的问题会绕一圈回来）。
if [ -z "$RES" ] && [ -f "$HERE/lanshare.rc" ]; then
    if command -v "$WINDRES" >/dev/null 2>&1; then
        mkdir -p "$HERE/../build"
        "$WINDRES" -I "$HERE" --codepage=65001 -O coff \
            -i "$HERE/lanshare.rc" -o "$HERE/../build/lanshare.res.o"
        RES="$HERE/../build/lanshare.res.o"
        echo "自动生成资源对象：$RES"
    else
        echo "警告：找不到 $WINDRES，外壳将不含图标与版本信息。" >&2
        echo "      装 gcc-mingw-w64-i686 / binutils-mingw-w64-i686 后可自动补上。" >&2
    fi
fi

# ---- 有资源对象：走 mingw gcc（ld 对 safeseh 只警告不报错）----
if [ -n "$RES" ]; then
    if ! command -v "$GCC" >/dev/null 2>&1; then
        echo "嵌图标需要 $GCC（apt install gcc-mingw-w64-i686）"
        exit 1
    fi
    "$GCC" -m32 -nostdlib -O2 -s \
        -Wl,--subsystem,windows \
        -Wl,--entry,WinMainCRTStartup \
        -Wl,--dynamicbase \
        -Wl,--nxcompat \
        -o "$OUT" \
        "$HERE/Launcher.c" "$RES" \
        -lkernel32 -luser32 -lgdi32 -lshell32 -ladvapi32 -lgcc
    echo "OK(gcc) -> $OUT ($(stat -c %s "$OUT") 字节)"
    exit 0
fi

# ---- 无资源对象：zig 单文件工具链 ----
ZIG_ROOT="$(cd "$(dirname "$ZIG")" && pwd)"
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
    -o "$OUT" \
    "$HERE/Launcher.c" \
    -lkernel32 -luser32 -lgdi32 -lshell32 -ladvapi32

echo "OK(zig) -> $OUT ($(stat -c %s "$OUT") 字节)"
