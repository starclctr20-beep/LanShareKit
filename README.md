# LanShareKit

Windows 局域网共享一键诊断与修复工具，面向不具备网络排障经验的办公人员。

[![build](https://github.com/starclctr20-beep/LanShareKit/actions/workflows/build.yml/badge.svg)](https://github.com/starclctr20-beep/LanShareKit/actions/workflows/build.yml)
[![release](https://img.shields.io/github/v/release/starclctr20-beep/LanShareKit)](https://github.com/starclctr20-beep/LanShareKit/releases/latest)
[![license](https://img.shields.io/github/license/starclctr20-beep/LanShareKit)](LICENSE)
![platform](https://img.shields.io/badge/platform-Windows%207%20%7C%2010%20%7C%2011-blue)

> **本仓库只存放源码与构建脚本。** 可执行文件由 GitHub Actions 编译并发布在
> [Releases](https://github.com/starclctr20-beep/LanShareKit/releases/latest)。

---

## 目录

- [项目简介](#项目简介)
- [功能](#功能)
- [系统支持](#系统支持)
- [快速开始](#快速开始)
- [命令行](#命令行)
- [从源码构建](#从源码构建)
- [工作原理](#工作原理)
- [目录结构](#目录结构)
- [已知限制](#已知限制)
- [常见问题](#常见问题)
- [安全说明](#安全说明)
- [许可](#许可)

---

## 项目简介

局域网内的共享盘连不上，常见原因并不是其中某一个点出了问题：网络发现关着、防火墙拦着 445、
Windows 把无线网判成「公用网络」、目标机是台老 NAS 只认 SMB1、Win11 24H2 强制签名导致认证失败……
这些项分散在「网络和共享中心」「高级共享设置」「防火墙」「服务」「策略」七八个地方，
按教程逐项改，改错一处反而更难恢复。

LanShareKit 把这些检查与修复收进一个程序：

- **一个窗口看结果**：逐项体检，每项给出「通过 / 待处理 / 不适用」和一句人话解释；
- **一键修复**：只修复有问题的项，已正常的项不动；
- **可回滚**：所有写操作先记入账本，一键撤销回修复前的状态；
- **离线自举**：发布版只有一个 exe，内嵌 .NET Framework 4.0 安装包，空白机器也能双击运行。

不做的事：不接管域环境策略，不替换系统 SMB 服务，不读写用户业务数据。

## 功能

| 模块 | 作用 | 涉及的系统能力 |
|---|---|---|
| 环境体检 | 逐项检查版本、服务、防火墙、共享、网络位置、SMB 配置，输出人话结论与修法 | 注册表读取、`net share`、`sc query`、`netsh` |
| 网络发现 | 打通「网络」「网上邻居」里的设备可见性 | `FDResPub`/`fdPHost`/`SSDPSRV`/`upnphost` 服务、发现类防火墙组 |
| 文件和打印机共享 | 放行 SMB 入站，按角色补齐服务 | 445/139/137/138 端口规则（绑定程序防火墙规则） |
| SMB 兼容 | 老 NAS / 老 XP 设备连不上时，按需补 SMB1、放开来宾认证、关闭强制签名 | `SMB1`、`AllowInsecureGuestAuth`、`RequireSecuritySignature` |
| 网络位置 | 修正被判成「公用网络」导致共享被自动关闭的情况 | `NetworkList\Profiles` 位置类型 |
| 新建共享 | 选目录、设共享名与权限（只读 / 读写 / 指定账号），自动配共享权限 + NTFS | `net share`、`icacls` |
| 网络凭据 | 清空 `net use` 缓存，解决「提示要密码」「凭据错误」 | `net use * /delete` |
| IP 配置 | 静态 IP / 自动获取切换 | `netsh interface ipv4`（不依赖 WMI） |
| 报告 | 体检结果落盘，便于远程指导 | 文本报告 |

三个入口覆盖同一套逻辑：**图形界面**（默认）、**命令行**（批处理/远程维护）、**只读诊断**（无需管理员）。

## 系统支持

| 系统 | 状态 | 说明 |
|---|---|---|
| Windows 10 / 11 | 主要目标 | 含 24H2 的 SMB 签名变化 |
| Windows 8 / 8.1 | 兼容 | 与 10 共用同一套服务与防火墙命令 |
| Windows 7 SP1 | 兼容（未实机验证） | 已按 7 的差异单独分支：无 `Set-NetConnectionProfile`、无 PowerShell 依赖、服务名与注册表键一致；**发布前建议在真实 7 上走一遍冒烟清单** |
| Windows XP | 不支持 | 缺 WMI 接口与 .NET 4.0 运行时 |

运行时要求：**.NET Framework 4.0 或以上**（发布版已内嵌 4.0 离线安装包，可离线安装）。
开发/构建环境见 [BUILD.md](BUILD.md)。

## 快速开始

### 1. 下载

从 [Releases](https://github.com/starclctr20-beep/LanShareKit/releases/latest) 下载
`LanShareKit-<版本>.exe`（约 48.3 MB），与同目录的 `SHA256SUMS.txt` 核对哈希后使用。

发布版是单文件自举包，内含三段：

| 段 | 大小 | 作用 |
|---|---|---|
| 原生引导器 | ≈53 KB | 不依赖 .NET；检查运行时、必要时静默安装、再拉起主程序 |
| .NET Framework 4.0 官方离线安装包 | ≈48.2 MB | 目标机缺 4.x 或运行时损坏时本地安装，不联网 |
| 主程序 | ≈185 KB | 图形界面本体 |

### 2. 运行

双击 exe。启动器会：

1. 读 `HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full\Release`，并**额外确认**
   `Framework\v4.0.30319\clr.dll` 真实存在（只查注册表无法识别「装过但损坏」）；
2. 运行时缺失或损坏 → 释放内嵌安装包，`/q /norestart` 静默安装后复检；
3. 健康 → 把主程序释放到 `%LOCALAPPDATA%\LanShareKit\` 并启动，请求管理员权限。

全过程日志：

- `%LOCALAPPDATA%\LanShareKit\launcher.log` — 引导器（解压→查运行时→启动）
- `%LOCALAPPDATA%\LanShareKit\logs\` — 主程序

### 3. 建议操作顺序

1. 打开程序，等待自动体检完成；
2. 点「一键修复」，只处理标记为「待处理」的项；
3. 在目标机上建共享（或修复后重试访问）；
4. 若结果不理想，点「回滚」撤销本次全部写入。

## 命令行

用于批处理、远程维护或无界面环境。完整参数：

```text
LanShareKit.exe                       打开图形界面（推荐）
LanShareKit.exe -safe                 打开界面但跳过启动自动诊断（排查用）
LanShareKit.exe -plain                只开最小窗口，测环境（不需要管理员）
LanShareKit.exe -safeui               使用原生控件安全界面（不加载自绘控件）
LanShareKit.exe -diag                 只诊断并打印报告（不需要管理员）
LanShareKit.exe -diagnose             诊断并把报告写入 logs\
LanShareKit.exe -report <输出目录>    诊断并存报告到指定目录
LanShareKit.exe -fix all              一键修复（发现 + 共享 + 按系统补 SMB）
LanShareKit.exe -fix discovery        只修网络发现
LanShareKit.exe -fix share            只修文件和打印机共享
LanShareKit.exe -fix guest            允许来宾访问（会关闭密码保护）
LanShareKit.exe -fix noguest          关闭来宾访问
LanShareKit.exe -fix smb1             启用 SMB1 兼容（访问老设备）
LanShareKit.exe -fix signing          关闭 SMB 强制签名（Win11 24H2 老 NAS）
LanShareKit.exe -fix netbios          启用 NetBIOS over TCP/IP
LanShareKit.exe -fix smb1 -guest      all 之外可再叠加 -guest
LanShareKit.exe -share -path <目录> [-name <共享名>] [-mode account|everyone]
                      [-user <账号> -pwd <密码|->] [-ro] [-guest]
LanShareKit.exe -delshare -name <共享名>
LanShareKit.exe -shares               列出共享
LanShareKit.exe -cleancreds           清空网络凭据缓存
LanShareKit.exe -rollback [-deleteaccounts]   撤销上一次修复
```

说明：

- `-fix` 每次只接一个子项；需要叠加其他行为时另加开关，如 `-fix smb1 -guest`；
- `-share` 的 `-pwd -` 表示从标准输入读取密码，避免密码出现在进程列表里；
- `-diag` / `-diagnose` / `-report` / `-plain` 为只读模式，不写入任何配置；
- 退出码：`0` 成功 / `1` 异常 / `2` 参数错误 / `3` 部分失败；
- 所有变更记入 `logs\journal-*.tsv`，可用 `-rollback` 还原。

## 从源码构建

三种方式（GitHub Actions 推荐，无需 Windows 机器）：

```bash
# 打 tag 即发布：CI 编译三段并拼装单文件，自动建 Release
git tag v3.x.y && git push origin v3.x.y
```

CI 三个作业：

| 作业 | 运行环境 | 产物 |
|---|---|---|
| `app` | windows-latest | 用 net40 引用程序集 + `csc /nostdlib+ /noconfig` 编译主程序 |
| `launcher` | ubuntu-latest | zig 交叉编译 32 位无 CRT 引导器 |
| `package` | ubuntu-latest | 拼接单文件、回读校验、输出 SHA256 |

本地构建（Windows）：

```bat
build.bat
```

输出 `dist\LanShareKit.exe`（裸程序，不含 .NET 安装包）。详细步骤、供应链与校验方式见
[BUILD.md](BUILD.md)。

## 工作原理

### 单文件格式

发布版 exe = `[引导器][.NET 安装包][主程序][48 字节 FOOTER]`，FOOTER 记录各段偏移与长度：

```text
struct Footer { char magic[8];  // "LSKPK001"
                uint64 netOffset, netLength;
                uint64 appOffset, appLength;
                uint32 flags, reserved; }
```

引导器按 FOOTER 定位并释放后两段，因此更新主程序无需重新打包运行时。
格式定义与回读校验脚本见 `tools/pack-single-exe.py`。

### 修复策略

- **只修有问题的项**：体检结果驱动，已正常的项不写注册表；
- **写前记账**：每处写入先记录「键 / 原值 / 新值」，回滚按记录逆向执行；
- **防火墙按端口**：不使用「程序路径」规则，避免 exe 移动后规则失效；
- **幂等**：重复执行不会累积副作用；
- **可观测**：每一步操作与结果都会落到日志。

## 目录结构

```text
.
├── build.bat                 本机编译脚本（Windows）
├── launcher/
│   ├── Launcher.c            原生引导器（C，无 CRT）
│   ├── lanshare.rc           外壳图标与版本信息（windres）
│   ├── app-shell.ico         外壳图标，7 帧（小尺寸 DIB + 大尺寸 PNG）
│   └── build-launcher.sh     zig / mingw 交叉编译脚本
├── src/                      主程序（C#，目标 .NET Framework 4.0 / C# 4）
│   ├── Program.cs            入口与命令行分发
│   ├── MainForm.cs           主界面
│   ├── Diag.cs               体检与报告
│   ├── Fixes.cs              修复动作
│   ├── Smb.cs                SMB / 网络发现配置
│   ├── Sharing.cs            共享创建、权限与账号
│   ├── Nat.cs                网络位置、IP 与凭据
│   ├── Core.cs               进程执行、注册表、服务、日志、回滚
│   ├── Journal.cs            回滚账本
│   ├── Boot.cs               启动自检与安全模式
│   ├── Compat.cs             Win7 / Win8 / Win10+ 差异适配
│   ├── OsInfo.cs             系统信息探测
│   ├── SafeForm.cs           原生控件安全界面
│   ├── Ui.cs                 自绘控件
│   ├── Power.cs              快速启动 / 电源计划修正
│   ├── AppInfo.cs            版本号与路径约定
│   ├── app.ico               程序图标，PNG 帧（给 csc /win32icon）
│   ├── app-ui.ico            窗口图标，DIB 帧（作为托管资源嵌入）
│   └── app.manifest          兼容性声明与权限声明
├── tools/
│   ├── pack-single-exe.py    单文件拼接与校验
│   ├── verify-exe.py         产物校验：图标/版本/导入表/FOOTER
│   └── build-linux.ps1       本地 CI 模拟脚本
└── .github/workflows/build.yml
```

## 已知限制

1. **未签名**：无代码签名证书，首次运行可能触发 SmartScreen 提示，需人工确认；
2. **Win7 未实机验证**：代码已按 Win7 差异分支处理，但仍建议在真实 Win7 SP1 上验证后再对外分发；
3. **SMB1 仅作兼容开关**：启用后局域网攻击面扩大，仅在访问老设备时临时开启，用完应关闭；
4. **来宾模式降低安全性**：`-fix guest` 会关闭密码保护共享，仅建议在可信内网使用；
5. **回滚范围**：只覆盖程序自身写入项；他人此前改动的配置不在账本内；
6. **不处理域策略**：若机器受组策略管控，部分项可能被策略覆盖；
7. **仅 IPv4**：IPv6 网络下的发现与共享未处理。

## 常见问题

**双击没有任何反应？**
先看 `%LOCALAPPDATA%\LanShareKit\launcher.log`：无新内容说明引导器被拦截（杀软/EDR 加白后重试）；
有内容但停在「启动主程序」说明 UAC 未通过（重新运行并允许提权）。

**提示需要 .NET Framework？**
发布版会自动离线安装；若仍失败，检查磁盘空间与安装日志 `%TEMP%\dd_*.log`。

**修复后共享仍不可见？**
确认两台机器在同一网段、同一工作组，且「网络」位置为专用网络；修改网络位置后建议重启再测。

**Win11 24H2 访问老 NAS 报认证错误？**
用 `-fix signing` 关闭强制签名（老 NAS 不支持签名），或在 NAS 侧升级 SMB 版本。

**在 Mac / Linux 上能用吗？**
仅支持 Windows。跨平台可用 Samba 反向方案，不属于本项目范围。

## 安全说明

- 所有修复动作都是本机管理员级配置变更，**执行前请阅读界面上的说明**；
- 不建议在公网或不可信网络开启来宾访问、SMB1；
- 发布产物附 `SHA256SUMS.txt`，请核对后再运行；
- 如发现安全问题，请通过 Issues 私下说明，不要公开利用细节。

## 许可

MIT License，见 [LICENSE](LICENSE)。

本项目由社区维护，与 Microsoft 无关；Windows、.NET Framework 为 Microsoft 的注册商标。
