/*
 * LanShareKit 引导器 (native Win32, 单文件, 不依赖 CRT / .NET)
 * ------------------------------------------------------------------
 * 为什么要有这个东西：LanShareKit 本体是 .NET 程序，.NET 没装或装坏时
 * 本体根本起不来，所以"自己检测自己修"在 .NET 内部做不到，必须先有一个
 * 原生壳进场。
 *
 * 壳按顺序做四件事：
 *   1. 读文件尾 FOOTER，知道内嵌的两个文件在哪
 *   2. 体检 .NET Framework 4.x：注册表 Release + clr.dll 文件，双重校验
 *      （只看注册表会被"装了但装坏"骗过去，只看文件会被残留目录骗过去）
 *   3. 不健康 → 释放内嵌的 dotNetFx40_Full_x86_x64.exe，提权静默安装，复检
 *   4. 释放 LanShareKit.exe 到 %LOCALAPPDATA%\LanShareKit\ 并启动，全程写 launcher.log
 *
 * 关键取舍：不链接 CRT。
 *   用 zig/minGW 默认的 UCRT 会导入 api-ms-win-crt-*.dll，这些 DLL 在干净的
 *   Win7 上并不存在（要装 KB2999226），而本程序存在的意义恰恰是救没网的 Win7。
 *   所以 -nostdlib，字符串/格式化/写文件自己实现，只依赖
 *   kernel32 / user32 / gdi32 / shell32 / advapi32 —— Win7 一个都不缺。
 */

#define WINVER 0x0601
#define _WIN32_WINNT 0x0601
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <shellapi.h>
#include <stdarg.h>

typedef unsigned short u16;

/* mingw 内联 TLS 访问会引用它，没有 CRT 就得自己给一个 */
unsigned long _tls_index = 0;

/* ---------------- 无 CRT 的基础函数 ---------------- */

void *memset(void *d, int c, unsigned int n)
{
    unsigned char *p = (unsigned char *)d;
    while (n--) *p++ = (unsigned char)c;
    return d;
}

void *memcpy(void *d, const void *s, unsigned int n)
{
    unsigned char *a = (unsigned char *)d;
    const unsigned char *b = (const unsigned char *)s;
    while (n--) *a++ = *b++;
    return d;
}

void *memmove(void *d, const void *s, unsigned int n)
{
    unsigned char *a = (unsigned char *)d;
    const unsigned char *b = (const unsigned char *)s;
    if (a == b || n == 0) return d;
    if (a < b) { while (n--) *a++ = *b++; }
    else { a += n; b += n; while (n--) *--a = *--b; }
    return d;
}

int memcmp(const void *a, const void *b, unsigned int n)
{
    const unsigned char *x = (const unsigned char *)a, *y = (const unsigned char *)b;
    while (n--) { if (*x != *y) return (int)*x - (int)*y; x++; y++; }
    return 0;
}

static unsigned int wlen(const u16 *s)
{
    unsigned int n = 0;
    while (s && s[n]) n++;
    return n;
}

static void wcopy(u16 *d, const u16 *s, unsigned int cap)
{
    unsigned int i = 0;
    if (!cap) return;
    while (s && s[i] && i + 1 < cap) { d[i] = s[i]; i++; }
    d[i] = 0;
}

static void wcat(u16 *d, const u16 *s, unsigned int cap)
{
    unsigned int n = wlen(d);
    if (n + 1 >= cap) return;
    wcopy(d + n, s, cap - n);
}

/* 极简 printf：%s(宽) %c %d %u %x %p，支持 %0 补零和宽度 */
static void fmtv(u16 *out, unsigned int cap, const u16 *f, va_list ap)
{
    unsigned int o = 0;
    if (cap == 0) return;

    while (*f && o + 1 < cap) {
        if (*f != L'%') { out[o++] = *f++; continue; }
        f++;
        {
            int zero = 0, width = 0, nl = 0;
            u16 tmp[40];
            int t = 0, k;

            if (*f == L'0') { zero = 1; f++; }
            while (*f >= L'0' && *f <= L'9') { width = width * 10 + (*f - L'0'); f++; }
            while (*f == L'l') { nl++; f++; }

            switch (*f) {
            case L's': {
                const u16 *s = va_arg(ap, const u16 *);
                if (!s) s = L"(null)";
                while (*s && o + 1 < cap) out[o++] = *s++;
                f++;
                break;
            }
            case L'c':
                out[o++] = (u16)va_arg(ap, int);
                f++;
                break;
            case L'p': {
                unsigned int v = (unsigned int)(size_t)va_arg(ap, void *);
                for (k = 0; k < 8; k++) {
                    int d = (v >> (28 - k * 4)) & 0xF;
                    tmp[t++] = (u16)(d < 10 ? L'0' + d : L'a' + d - 10);
                }
                while (t > 1 && tmp[0] == L'0') { for (k = 1; k < t; k++) tmp[k - 1] = tmp[k]; t--; }
                for (k = 0; k < t && o + 1 < cap; k++) out[o++] = tmp[k];
                f++;
                break;
            }
            case L'd': case L'u': case L'x': {
                unsigned long long v;
                int neg = 0, base = (*f == L'x') ? 16 : 10;
                if (*f == L'd') {
                    long long sv = (nl >= 2) ? va_arg(ap, long long) : (long long)va_arg(ap, int);
                    if (sv < 0) { neg = 1; v = (unsigned long long)(-sv); } else v = (unsigned long long)sv;
                } else {
                    v = (nl >= 2) ? va_arg(ap, unsigned long long)
                                  : (unsigned long long)va_arg(ap, unsigned int);
                }
                if (v == 0) tmp[t++] = L'0';
                while (v && t < 38) {
                    unsigned int d = (unsigned int)(v % (unsigned int)base);
                    tmp[t++] = (u16)(d < 10 ? L'0' + d : L'a' + d - 10);
                    v /= (unsigned long long)base;
                }
                if (neg) tmp[t++] = L'-';
                while (t < width && t < 38) tmp[t++] = zero ? L'0' : L' ';
                for (k = t - 1; k >= 0 && o + 1 < cap; k--) out[o++] = tmp[k];
                f++;
                break;
            }
            case L'%':
                out[o++] = L'%';
                f++;
                break;
            default:
                out[o++] = L'%';
                break;
            }
        }
    }
    out[o] = 0;
}

static void fmt(u16 *out, unsigned int cap, const u16 *f, ...)
{
    va_list ap;
    va_start(ap, f);
    fmtv(out, cap, f, ap);
    va_end(ap);
}

/* ---------------- 尾部索引 ---------------- */

#pragma pack(push, 1)
typedef struct {
    char magic[8];                        /* "LSKPK001" */
    unsigned long long netOff, netLen;    /* 内嵌 .NET 离线安装包 */
    unsigned long long appOff, appLen;    /* 内嵌 LanShareKit.exe */
    unsigned int flags;
    unsigned int reserved;
} FOOTER;                                 /* 48 字节，放文件最末 */
#pragma pack(pop)

#define MAGIC "LSKPK001"

static HANDLE g_self = INVALID_HANDLE_VALUE;
static FOOTER g_foot;
static u16    g_workDir[MAX_PATH];
static u16    g_logPath[MAX_PATH];

static HWND  g_ui = NULL;
static HWND  g_txt = NULL;
static HFONT g_font = NULL;
static int   g_uiAlive = 0;

/* ---------------- 日志：UTF-16LE 追加，记事本直接可读 ---------------- */

static void logf(const u16 *f, ...)
{
    u16 msg[1600], line[1800], ts[48];
    SYSTEMTIME st;
    HANDLE h;
    DWORD put = 0;
    va_list ap;

    if (!g_logPath[0]) return;

    va_start(ap, f);
    fmtv(msg, 1600, f, ap);
    va_end(ap);

    GetLocalTime(&st);
    fmt(ts, 48, L"[%04u-%02u-%02u %02u:%02u:%02u] ", st.wYear, st.wMonth, st.wDay,
        st.wHour, st.wMinute, st.wSecond);
    wcopy(line, ts, 1800);
    wcat(line, msg, 1800);
    wcat(line, L"\r\n", 1800);

    h = CreateFileW(g_logPath, FILE_APPEND_DATA, FILE_SHARE_READ, NULL,
                    OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (h == INVALID_HANDLE_VALUE) return;
    if (GetFileSize(h, NULL) == 0) {
        static const unsigned char bom[2] = { 0xFF, 0xFE };
        WriteFile(h, bom, 2, &put, NULL);
    }
    WriteFile(h, line, wlen(line) * 2, &put, NULL);
    CloseHandle(h);
}

/* ---------------- 文件 ---------------- */

static int file_exists(const u16 *p)
{
    DWORD a = GetFileAttributesW(p);
    return (a != INVALID_FILE_ATTRIBUTES) && !(a & FILE_ATTRIBUTE_DIRECTORY);
}

static int mkdirs(const u16 *path)
{
    u16 tmp[MAX_PATH];
    unsigned int i;
    if (wlen(path) >= MAX_PATH) return 0;
    wcopy(tmp, path, MAX_PATH);
    for (i = 3; tmp[i]; i++) {
        if (tmp[i] == L'\\') {
            tmp[i] = 0;
            CreateDirectoryW(tmp, NULL);
            tmp[i] = L'\\';
        }
    }
    CreateDirectoryW(tmp, NULL);
    return GetFileAttributesW(path) != INVALID_FILE_ATTRIBUTES;
}

static const u16 *envw(const u16 *name)
{
    static u16 buf[MAX_PATH * 2];
    DWORD n = GetEnvironmentVariableW(name, buf, MAX_PATH * 2);
    if (n == 0 || n >= MAX_PATH * 2) return NULL;
    return buf;
}

static int read_footer(void)
{
    LARGE_INTEGER size, pos;
    DWORD got = 0;

    if (!GetFileSizeEx(g_self, &size)) return 0;
    if (size.QuadPart < (LONGLONG)sizeof(FOOTER)) return 0;
    pos.QuadPart = size.QuadPart - (LONGLONG)sizeof(FOOTER);
    if (!SetFilePointerEx(g_self, pos, NULL, FILE_BEGIN)) return 0;
    if (!ReadFile(g_self, &g_foot, sizeof(g_foot), &got, NULL) || got != sizeof(g_foot)) return 0;
    if (memcmp(g_foot.magic, MAGIC, 8) != 0) return 0;
    if (g_foot.appLen == 0) return 0;
    if ((unsigned long long)size.QuadPart < g_foot.appOff + g_foot.appLen) return 0;
    return 1;
}

static int extract_blob(unsigned long long off, unsigned long long len, const u16 *dst)
{
    HANDLE hOut;
    LARGE_INTEGER pos;
    static unsigned char buf[1 << 20];
    unsigned long long left = len;

    pos.QuadPart = (LONGLONG)off;
    if (!SetFilePointerEx(g_self, pos, NULL, FILE_BEGIN)) return 0;

    hOut = CreateFileW(dst, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (hOut == INVALID_HANDLE_VALUE) return 0;

    while (left > 0) {
        DWORD want = (left > sizeof(buf)) ? (DWORD)sizeof(buf) : (DWORD)left;
        DWORD got = 0, put = 0;
        if (!ReadFile(g_self, buf, want, &got, NULL) || got == 0) goto fail;
        if (!WriteFile(hOut, buf, got, &put, NULL) || put != got) goto fail;
        left -= got;
    }
    FlushFileBuffers(hOut);
    CloseHandle(hOut);
    return 1;
fail:
    CloseHandle(hOut);
    DeleteFileW(dst);
    return 0;
}

/* ---------------- .NET 体检 ---------------- */

/* 0 = 缺失, 1 = 健康, 2 = 装了但坏了 */
static int dotnet4_state(void)
{
    HKEY hk = NULL;
    DWORD rel = 0, sz = sizeof(rel), type = 0;
    u16 win[MAX_PATH], p[MAX_PATH];
    int haveClr = 0, haveReg = 0;

    if (RegOpenKeyExW(HKEY_LOCAL_MACHINE,
                      L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full",
                      0, KEY_READ | KEY_WOW64_64KEY, &hk) == ERROR_SUCCESS) {
        if (RegQueryValueExW(hk, L"Release", NULL, &type, (LPBYTE)&rel, &sz) == ERROR_SUCCESS)
            haveReg = (rel >= 378389);        /* 378389 = .NET 4.0 RTM */
        RegCloseKey(hk);
    }
    if (!haveReg) {
        if (RegOpenKeyExW(HKEY_LOCAL_MACHINE,
                          L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full",
                          0, KEY_READ | KEY_WOW64_32KEY, &hk) == ERROR_SUCCESS) {
            sz = sizeof(rel);
            if (RegQueryValueExW(hk, L"Release", NULL, &type, (LPBYTE)&rel, &sz) == ERROR_SUCCESS)
                haveReg = (rel >= 378389);
            RegCloseKey(hk);
        }
    }

    GetWindowsDirectoryW(win, MAX_PATH);
    fmt(p, MAX_PATH, L"%s\\Microsoft.NET\\Framework\\v4.0.30319\\clr.dll", win);
    haveClr = file_exists(p);
    if (!haveClr) {
        fmt(p, MAX_PATH, L"%s\\Microsoft.NET\\Framework64\\v4.0.30319\\clr.dll", win);
        haveClr = file_exists(p);
    }

    if (haveReg && haveClr) return 1;
    if (!haveReg && !haveClr) return 0;
    return 2;
}

/* ---------------- 极简状态窗 ---------------- */

static LRESULT CALLBACK WndProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
    switch (m) {
    case WM_CTLCOLORSTATIC:
        SetBkMode((HDC)w, TRANSPARENT);
        SetTextColor((HDC)w, RGB(32, 33, 36));
        return (LRESULT)GetStockObject(WHITE_BRUSH);
    case WM_DESTROY:
        g_uiAlive = 0;
        return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

static void ui_open(const u16 *title, const u16 *text)
{
    WNDCLASSEXW wc;
    int sw, sh, w = 470, hgt = 132;
    HINSTANCE hi = GetModuleHandleW(NULL);

    memset(&wc, 0, sizeof(wc));
    wc.cbSize = sizeof(wc);
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hi;
    wc.hCursor = LoadCursorW(NULL, (LPCWSTR)IDC_ARROW);
    wc.hbrBackground = (HBRUSH)GetStockObject(WHITE_BRUSH);
    wc.lpszClassName = L"LSKLauncherWnd";
    RegisterClassExW(&wc);

    sw = GetSystemMetrics(SM_CXSCREEN);
    sh = GetSystemMetrics(SM_CYSCREEN);
    g_ui = CreateWindowExW(WS_EX_TOPMOST | WS_EX_APPWINDOW, L"LSKLauncherWnd", title,
                           WS_POPUP | WS_BORDER,
                           (sw - w) / 2, (sh - hgt) / 2, w, hgt,
                           NULL, NULL, hi, NULL);
    if (!g_ui) return;

    g_font = CreateFontW(-14, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET,
                         OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY,
                         DEFAULT_PITCH | FF_DONTCARE, L"Microsoft YaHei");
    if (!g_font)
        g_font = CreateFontW(-14, 0, 0, 0, FW_NORMAL, 0, 0, 0, DEFAULT_CHARSET,
                             OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, CLEARTYPE_QUALITY,
                             DEFAULT_PITCH | FF_DONTCARE, L"SimSun");

    g_txt = CreateWindowExW(0, L"STATIC", text, WS_CHILD | WS_VISIBLE | SS_LEFT | SS_NOPREFIX,
                            24, 30, w - 48, hgt - 60, g_ui, NULL, hi, NULL);
    if (g_font && g_txt) SendMessageW(g_txt, WM_SETFONT, (WPARAM)g_font, TRUE);

    ShowWindow(g_ui, SW_SHOWNOACTIVATE);
    UpdateWindow(g_ui);
    g_uiAlive = 1;
}

static void ui_close(void)
{
    if (g_ui) DestroyWindow(g_ui);
    g_ui = NULL;
    g_txt = NULL;
    if (g_font) DeleteObject(g_font);
    g_font = NULL;
    g_uiAlive = 0;
}

static void ui_say(const u16 *text)
{
    if (g_txt) SetWindowTextW(g_txt, text);
    if (g_ui) UpdateWindow(g_ui);
}

static void pump_ms(int ms)
{
    DWORD end = GetTickCount() + (DWORD)ms;
    MSG m;
    while (g_uiAlive && (int)(GetTickCount() - end) < 0) {
        while (PeekMessageW(&m, NULL, 0, 0, PM_REMOVE)) {
            TranslateMessage(&m);
            DispatchMessageW(&m);
        }
        Sleep(20);
    }
}

/* ---------------- 外部进程 ---------------- */

static DWORD g_lastErr = 0;

static int run_wait(const u16 *file, const u16 *params, int elevate, DWORD *exitCode)
{
    SHELLEXECUTEINFOW sei;
    DWORD rc = 0;
    int ok;

    g_lastErr = 0;

    memset(&sei, 0, sizeof(sei));
    sei.cbSize = sizeof(sei);
    sei.fMask = SEE_MASK_NOCLOSEPROCESS | SEE_MASK_FLAG_NO_UI;
    sei.lpVerb = elevate ? L"runas" : L"open";
    sei.lpFile = file;
    sei.lpParameters = params;
    sei.nShow = SW_SHOWNORMAL;

    if (!ShellExecuteExW(&sei)) {
        g_lastErr = GetLastError();
        logf(L"ShellExecuteEx 失败 err=%u", g_lastErr);
        return 0;
    }
    if (!sei.hProcess) return 1;

    for (;;) {
        MSG m;
        rc = WaitForSingleObject(sei.hProcess, 100);
        if (rc == WAIT_OBJECT_0) break;
        while (PeekMessageW(&m, NULL, 0, 0, PM_REMOVE)) {
            TranslateMessage(&m);
            DispatchMessageW(&m);
        }
    }
    ok = (rc == WAIT_OBJECT_0);
    if (ok && exitCode) GetExitCodeProcess(sei.hProcess, exitCode);
    CloseHandle(sei.hProcess);
    return ok;
}

/* ---------------- 主流程 ---------------- */

static int ensure_dotnet(void)
{
    int st = dotnet4_state();
    u16 tmpDir[MAX_PATH], tmpExe[MAX_PATH], msg[1400];
    DWORD code = 0;

    logf(L".NET 初检: %d (0=缺失 1=健康 2=损坏)", st);
    if (st == 1) return 1;
    if (g_foot.netLen == 0) {
        logf(L"包内没有 .NET 安装程序，无法自动修复");
        return 0;
    }

    GetTempPathW(MAX_PATH, tmpDir);
    fmt(tmpExe, MAX_PATH, L"%sLSK_dotnet_%u.exe", tmpDir, GetCurrentProcessId());

    ui_open(L"LanShareKit 正在准备运行环境",
            st == 0
            ? L"本机缺少 .NET Framework 4.x（Windows 7 默认不自带）。\r\n正在离线安装，约需 2–5 分钟，中途请勿关机。"
            : L"检测到 .NET Framework 4.x 异常（注册信息与核心文件对不上）。\r\n正在离线修复，约需 2–5 分钟，中途请勿关机。");

    if (!extract_blob(g_foot.netOff, g_foot.netLen, tmpExe)) {
        logf(L"释放安装包失败 err=%u", GetLastError());
        ui_close();
        return 0;
    }
    logf(L"安装包已释放: %s", tmpExe);

    run_wait(tmpExe, L"/q /norestart", 1, &code);
    logf(L"安装程序退出码: %u", code);

    st = dotnet4_state();
    logf(L".NET 复检: %d", st);
    DeleteFileW(tmpExe);

    if (st == 1) {
        ui_say(L".NET Framework 4.x 已就绪，正在启动 LanShareKit…");
        pump_ms(700);
        ui_close();
        return 1;
    }

    ui_close();
    fmt(msg, 1400,
        L"自动安装 .NET Framework 4.x 没有成功（退出码 %u）。\n\n"
        L"若刚才弹出了 UAC 授权框而点了「否」，请重来一次并点「是」。\n"
        L"也可以手动运行「组件」文件夹里的 dotNetFx40_Full_x86_x64.exe 再试；"
        L"长期装不上的系统，建议先做一遍 Windows Update。\n\n诊断日志：%s",
        code, g_logPath);
    MessageBoxW(NULL, msg, L"LanShareKit 启动失败", MB_ICONERROR | MB_OK);
    return 0;
}

int APIENTRY WinMain(HINSTANCE hi, HINSTANCE hp, LPSTR cmd, int show)
{
    u16 path[MAX_PATH], app[MAX_PATH], params[MAX_PATH * 2];
    const u16 *local;
    int st, i;

    (void)hi; (void)hp; (void)cmd; (void)show;

    GetModuleFileNameW(NULL, path, MAX_PATH);
    g_self = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (g_self == INVALID_HANDLE_VALUE) {
        MessageBoxW(NULL, L"无法读取自身文件，程序可能没下载完整。", L"LanShareKit", MB_ICONERROR);
        return 1;
    }

    local = envw(L"LOCALAPPDATA");
    if (!local || !local[0]) local = envw(L"TEMP");
    if (!local || !local[0]) local = L"C:\\Windows\\Temp";
    fmt(g_workDir, MAX_PATH, L"%s\\LanShareKit", local);
    mkdirs(g_workDir);
    fmt(g_logPath, MAX_PATH, L"%s\\launcher.log", g_workDir);

    logf(L"==== 引导启动 v3.3.1 pid=%u ====", GetCurrentProcessId());
    logf(L"自身: %s", path);

    if (!read_footer()) {
        logf(L"尾部索引读取失败");
        MessageBoxW(NULL, L"程序包不完整：找不到内嵌资源索引。\n\n请重新下载，不要用会改文件的下载工具。",
                    L"LanShareKit", MB_ICONERROR);
        return 2;
    }
    logf(L"内嵌资源: .NET %llu 字节, 主程序 %llu 字节", g_foot.netLen, g_foot.appLen);

    if (!ensure_dotnet()) return 3;

    fmt(app, MAX_PATH, L"%s\\LanShareKit.exe", g_workDir);
    {
        HANDLE h;
        LARGE_INTEGER sz;
        int same = 0;
        h = CreateFileW(app, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
        if (h != INVALID_HANDLE_VALUE) {
            if (GetFileSizeEx(h, &sz) && (unsigned long long)sz.QuadPart == g_foot.appLen) same = 1;
            CloseHandle(h);
        }
        if (!same) {
            logf(L"释放主程序到 %s", app);
            if (!extract_blob(g_foot.appOff, g_foot.appLen, app)) {
                /* %LOCALAPPDATA% 也可能写不进去（组策略重定向、磁盘满、杀软），换 TEMP 再来一次 */
                const u16 *tmp = envw(L"TEMP");
                logf(L"释放到 AppData 失败 err=%u，改用 TEMP", GetLastError());
                if (tmp && tmp[0]) {
                    fmt(g_workDir, MAX_PATH, L"%s\\LanShareKit", tmp);
                    mkdirs(g_workDir);
                    fmt(app, MAX_PATH, L"%s\\LanShareKit.exe", g_workDir);
                    fmt(g_logPath, MAX_PATH, L"%s\\launcher.log", g_workDir);
                    extract_blob(g_foot.appOff, g_foot.appLen, app);
                }
            }
            if (!file_exists(app)) {
                logf(L"释放主程序仍然失败");
                MessageBoxW(NULL, L"释放主程序失败，多半是被杀毒软件拦下了。\n把本程序加入信任后重试。",
                            L"LanShareKit", MB_ICONERROR);
                return 4;
            }
        }
    }

    params[0] = 0;
    {
        const u16 *cl = GetCommandLineW();
        const u16 *p = cl;
        int quoted = 0;
        while (*p) {
            if (*p == L'"') quoted = !quoted;
            else if (*p == L' ' && !quoted) break;
            p++;
        }
        while (*p == L' ') p++;
        for (i = 0; *p && i < MAX_PATH * 2 - 1; p++, i++) params[i] = *p;
        params[i] = 0;
    }

    /* 主程序本来就要管理员权限，这里直接提权启动。
       早期版本让它自己再提权一次，用户取消 UAC 时程序会"什么都不显示就消失"，查都没法查。 */
    {
        DWORD code = 0, t0 = GetTickCount(), cost;
        int started;

        logf(L"启动主程序（提权）：%s  参数: [%s]", app, params);
        started = run_wait(app, params[0] ? params : NULL, 1, &code);
        cost = GetTickCount() - t0;
        logf(L"主程序退出：启动成功=%d 退出码=%u 用时=%u ms", started, code, cost);

        if (!started) {
            u16 msg[1200];
            if (g_lastErr == 1223) {
                fmt(msg, 1200,
                    L"你取消了管理员授权（UAC 弹窗点了「否」）。\n\n"
                    L"修改共享、开放端口、改账号密码都必须管理员权限，"
                    L"所以请重新双击本程序，并在弹窗里点「是」；"
                    L"或者右键本程序 →「以管理员身份运行」。\n\n日志：%s", g_logPath);
            } else {
                fmt(msg, 1200,
                    L"主程序没能启动（错误码 %u）。\n\n"
                    L"常见原因：被杀毒软件拦下、或 .NET Framework 仍不可用。\n"
                    L"日志里有每一阶段的记录：%s", g_lastErr, g_logPath);
            }
            MessageBoxW(NULL, msg, L"LanShareKit 启动失败", MB_ICONERROR | MB_OK);
        } else if (cost < 5000) {
            u16 msg[1200];
            fmt(msg, 1200,
                L"主程序启动后 %u 毫秒就退出了（退出码 %u），所以你没看到窗口。\n\n"
                L"这个现象通常有三种原因：\n"
                L"  · 提权没成功，或弹窗被点掉了\n"
                L"  · 安全软件拦了 LanShareKit.exe 的运行\n"
                L"  · .NET 环境异常\n\n"
                L"两个日志都在这里，把内容发出来就能定位：\n%s\n"
                L"%s\\LanShareKit.exe 所在目录下的 logs 文件夹",
                cost, code, g_logPath, g_workDir);
            MessageBoxW(NULL, msg, L"LanShareKit 启动异常", MB_ICONWARNING | MB_OK);
        }
    }
    logf(L"==== 引导结束 ====");
    CloseHandle(g_self);
    return 0;
}

/* 自备入口：-nostdlib 下没有 CRT 的启动代码 */
void __cdecl WinMainCRTStartup(void)
{
    int r = WinMain(GetModuleHandleW(NULL), NULL, NULL, SW_SHOW);
    ExitProcess((UINT)r);
}