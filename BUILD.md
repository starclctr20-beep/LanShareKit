# 从源码构建

这个仓库只有源码和构建脚本，**不含任何 exe、不含 48 MB 的 .NET 离线安装包**。
产物由 GitHub Actions 编译，或在本机用 .NET Framework 4.0 编译器编译。

## 一、GitHub Actions（推荐，不需要 Windows 机器）

`.github/workflows/build.yml` 里有三个 job：

| job | 运行环境 | 干什么 |
|---|---|---|
| `app` | windows-latest | 从 NuGet 取 **.NET Framework 4.0 引用程序集**，用 `csc.exe /nostdlib+` 编译 `src/*.cs` → `dist/LanShareKit.exe` |
| `launcher` | ubuntu-latest | 下载 zig 0.13.0，跑 `launcher/build-launcher.sh` 交叉编译 32 位无 CRT 引导器 → `launcher.exe` |
| `package` | ubuntu-latest | 下载微软官方 `dotNetFx40_Full_x86_x64.exe`，用 `tools/pack-single-exe.py` 拼成单文件，回读校验 MD5，算 SHA256 |

- 每次 push / PR：三个 job 都跑，产物在 Actions 页面 "Artifacts" 里下载（`single-exe`）。
- 打 tag（`v3.4.7` 这种）：自动建 Release 并挂上 `LanShareKit-v3.4.7.exe` + `SHA256SUMS.txt`。
- 手动跑：Actions → build → Run workflow。

**为什么锁 4.0 而不是 4.8**：Win7 裸机只有 4.0 安装包能离线装（48 MB），4.8 装不上；
用 4.8 引用程序集编出来的程序在只有 4.0 的机器上会绑不上。所以 CI 必须用 net40 引用集，
不能图省事用 runner 自带的 4.8 targeting pack。

## 二、本机编译（Windows 7 SP1 / 10 / 11）

```
build.bat
```

- 需要 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（装 .NET Framework 4.x 就有）。
- 源文件由脚本自己 `src\*.cs` 收集进 `dist\sources.rsp`，**新增 .cs 不用改脚本**。
- 输出 `dist\LanShareKit.exe`（裸程序，不含 .NET 安装包；目标机已装 4.x 就能直接跑）。

## 三、编单文件 exe（带 .NET 离线包）

```bash
# 1) 引导器（Linux/macOS 上交叉编译，见 launcher/build-launcher.sh）
#    脚本会自动调 windres 把 launcher/lanshare.rc 编成资源对象再链接；
#    需要 gcc-mingw-w64-i686 + binutils-mingw-w64-i686：
#      sudo apt install gcc-mingw-w64-i686 binutils-mingw-w64-i686
#    没有 windres 时脚本会明确警告，并产出一个不含图标/版本信息的外壳。
ZIG=/path/to/zig bash launcher/build-launcher.sh dist/launcher.exe

# 2) 拿微软官方的 4.0 离线安装包（约 48 MB）
curl -L -o dist/dotNetFx40_Full_x86_x64.exe \
  https://download.microsoft.com/download/9/5/A/95A9616B-7A37-4AF6-BC36-D6EA96C8DAAE/dotNetFx40_Full_x86_x64.exe

# 3) 拼接 + 回读校验
python3 tools/pack-single-exe.py dist/launcher.exe \
  dist/dotNetFx40_Full_x86_x64.exe dist/LanShareKit.exe dist/LanShareKit.exe
```

脚本会按引导器的逻辑反向读一遍，确认两段能完整还原（MD5 对得上）才写盘。
打包后建议再跑一次产物校验（图标数量、版本串、导入表、FOOTER 指向）：

```bash
python3 tools/verify-exe.py dist/LanShareKit.exe --expect-version 3.4.7.0
```

## 四、构建环境依赖（供应链）

| 东西 | 用途 | 来源 |
|---|---|---|
| .NET Framework 4.0 引用程序集 | 编译目标 | NuGet `Microsoft.NETFramework.ReferenceAssemblies.net40` 1.0.3 |
| .NET Framework 4.0 离线安装包 | 嵌进单文件，裸机自举 | download.microsoft.com（微软官方 CDN） |
| zig 0.13.0 | 交叉编译无 CRT 引导器 | ziglang.org |
| csc.exe v4.0.30319 | Windows 侧编译器 | 系统自带（装 4.x 即有） |

建议把 CI 产物和 `SHA256SUMS.txt` 一起发布，别人拿到 exe 能核对哈希。

## 五、几个已知约束

- **只在 Win7 SP1+ 上支持**：XP 不测、不支持（SMB2/防火墙 API 都不够）。
- **UI 没有自动化测试**：自绘控件（Region 圆角、owner-draw 列表、自绘滚动条）改动后必须人工过一遍
  Win7/10/11 × 100%/125%/150% 缩放，CI 只能保证编译通过。
- **产物未签名**：首次运行会被 SmartScreen 拦，提示"更多信息 → 仍要运行"。
- `tools/build-linux.ps1` 是作者原来的 Linux 侧编译脚本，依赖 `/tmp/nupkg` 里的 Roslyn 包；
  现在 CI 用 `csc + net40 引用集` 等价实现，这个脚本仅作历史参考。
