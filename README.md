# LanShareKit 3.4.4 — 局域网共享修复工具

> 本仓库只放源码。产物（裸程序 / 单文件 exe）由 CI 编译，见 [BUILD.md](BUILD.md)。

### 双击后完全没反应怎么办（3.3.1 起）

先看这两个位置，文件有没有、里面写了什么：

1. `%LOCALAPPDATA%\LanShareKit\launcher.log` —— 引导器日志，记录"解压→查 .NET→启动主程序"每一步。
2. `%LOCALAPPDATA%\LanShareKit\logs\` —— 主程序日志。

日志里没有新内容 = 引导器根本没被执行（多半被杀软拦了，把 exe 加入信任再试）。
日志有内容但停在"启动主程序" = UAC 那一步没过，重启程序并在弹窗里点「是」。

也可以先双击 `LanShareKit-3.4.4-裸程序.exe`（不带 .NET 安装包的小体积主程序）：
它能开窗，说明机器环境没问题，问题在引导器；它也开不了窗，就是主程序或 .NET 的问题。

## 怎么启动（先看这段）

**只双击一个文件：`LanShareKit-3.4.4.exe`（约 48 MB）。**

这个 exe 里同时装了三样东西：

| 内嵌内容 | 大小 | 干什么 |
|---|---|---|
| 原生引导器 | 58 KB | 不依赖 .NET，负责体检/修环境/拉起主程序 |
| .NET Framework 4.0 官方离线安装包 | 48 MB | 本机缺 4.x 或装坏了，直接静默装，**不联网** |
| LanShareKit 主程序 | 144 KB | 真正干活的界面程序 |

启动流程：引导器先看注册表 `NDP\v4\Full\Release` ≥ 378389，**再**确认 `Framework\v4.0.30319\clr.dll` 真实存在（两个都对上才算健康，光看注册表会被"装了但装坏"骗过去）。不健康就释放内嵌安装包、`/q /norestart` 静默装一遍，装完复检；健康就直接把主程序释放到 `%LOCALAPPDATA%\LanShareKit\` 并启动。全过程日志在 `%LOCALAPPDATA%\LanShareKit\launcher.log`。

- **Win8 / 8.1 / 10 / 11**：本来就有 4.8，引导器 0.1 秒就过，等于没它。
- **Win7 SP1**：默认没有 4.x，第一次双击会自动装（2–5 分钟，期间有进度提示窗），之后每次都是秒开。
- **杀软拦了引导器**（少见，会被报"未知发布者"）：退回老办法，用同目录 `启动.bat` + `组件\dotNetFx40_Full_x86_x64.exe`，效果一样。

> 单文件版为什么要写 `%LOCALAPPDATA%`：exe 可能放在只读目录（Program Files、U 盘），主程序得有个可写地方落盘。

> 3.1.0 起目标框架统一为 **.NET Framework 4.0**（原来编译的是 3.5）。原因：Win10/11 默认**不含** .NET 3.5（属可选功能，缺了会弹框让你从 Windows Update 下载），而 4.x 是系统内置；Win7 侧 4.0 的离线包只有 48 MB，3.5 的离线包要 231 MB 且在 Win10 上装不上。

一个绿色、免安装、单文件的 Windows 局域网共享修复工具。**只处理 Windows 自带的网络/共享/防火墙/服务/注册表**，不碰文件、不装驱动、不常驻。

> 适用：Windows 7 SP1 / 8 / 8.1 / 10 / 11（含 11 24H2）。
> 不适用：Windows XP / Vista（见文末说明）。

---

## 0. 界面：一套视觉，四个系统长得一样

3.0.3 把界面从「系统默认样式拼起来」改成**全自绘**：所有按钮、卡片、输入框、标题栏、状态条都由 `src/Ui.cs` 自己画，不用 `FlatStyle.System`、不用系统主题色、不依赖 emoji。因此 Win7 SP1 到 Win11 24H2 上外观一致，DPI 缩放不会出现两套肤色。

- **色板**：底 `#F2F4F7`、卡片白 `#FFFFFF`、描边 `#E3E6EB`、主文字 `#1F2328`、次文字 `#6B7280`、主色 `#2563EB`、成功 `#15803D`、警示 `#B45309`、危险 `#B91C1C`、日志底 `#0F1115`
- **字体回退链**：`Microsoft YaHei UI` → `Microsoft YaHei` → `Segoe UI` → `Tahoma` → 系统消息字体。Win7 只有「微软雅黑」，没有「Microsoft YaHei UI」，直接写后者会回落成宋体、行高字宽全变
- **圆角**：卡片 10、按钮 8、输入框 8、徽标/胶囊全圆。圆角由 `GraphicsPath` 绘制，不做整窗圆角（系统标题栏由 DWM 管，Win7 没有）
- **图标**：16×16 网格、1.5px 描边的手绘线条（`Glyph` 枚举），不用 ⚡🔍📄↩ 这类字符——Win7 的 Segoe UI 没有这些码位，会渲染成方块
- **层级**：每个视图只有一个主操作（侧栏顶部的「一键修复」蓝底实心），其余为描边按钮；侧栏按「单项修复 / 共享与账号 / 网络与恢复」三组折叠，组间 10px、组内 4px，用留白分组不用分割线

顺带修掉 3.0.2 的三个布局缺陷：

| 缺陷 | 3.0.2 | 3.0.3 |
|---|---|---|
| 侧栏按钮溢出 | 4 组 18 个按钮总高 887px，可视 639px，约 6 个按钮被挤进滚动区（「回滚」「打开日志」恰在最底） | 三组折叠 + 收紧间距，默认 760px 窗口下总高 560px，不溢出；最小窗口 700px 仍完整 |
| 诊断列表列宽 | 四列固定 52/210/300/420=982px，超出可视 834px，「建议」列看不全 | 按可用宽度分配前三列固定、第四列自适应，窗口缩放时重算 |
| 标题重复版本 | 标题栏显示「3.0.1 3.0.1」 | 标题「局域网共享助手」，版本只出现在右上角徽标 |


### 主题：跟随系统 + 手动三档

标题栏右侧是「自动 / 浅色 / 深色」分段开关。默认**自动**：读系统 `AppsUseLightTheme` 决定用哪套（Win10 1809 起才有这个键，Win7/8 没有，恒为浅色）。手动选择会记住，写进 `HKCU\Software\LanShareKit\Theme`。

| | 浅色 | 深色 |
|---|---|---|
| 窗口底 | `#F2F4F7` | `#0E1116` |
| 卡片 / 标题栏 | `#FFFFFF` | `#161A20` |
| 侧栏 | `#FAFBFC` | `#12161C` |
| 描边 | `#E3E6EB` | `#262C36` |
| 主文字 | `#1F2328` | `#E6E9EF` |
| 主色 | `#2563EB` | `#3B82F6` |
| 日志区 | `#F6F7F9` 底 / `#24292E` 字 | `#0B0D11` 底 / `#C9D1D9` 字 |

深色模式用 `DwmSetWindowAttribute` 把系统标题栏也变深；Win7/8 上该 API 不存在，调用失败直接忽略，不影响使用。为避免深色下出现一条白表头，诊断列表改成自绘（表头、行线、选中底色都由 `Ui` 画）。

---

## 0.1 先说清楚：它解决什么、不解决什么

**解决（都是 Windows 自己的共享链路上的坑）：**

| 常见现象 | 本工具的处理 |
|---|---|
| 局域网里「看不到」别的电脑 | 开网络发现（FDResPub/fdPHost/SSDPSRV/Dnscache + 防火墙「网络发现」组 + 把当前网络改成「专用」） |
| `\\IP` 打不开、报 0x80070035 | 开文件和打印机共享（LanmanServer/lmhosts + 防火墙「文件和打印机共享」组 + 445/139/137/138 端口规则） |
| Win10/11 访问 Win7 提示「不允许来宾访问」 | 一键配置「账号模式」（专用账号 + 只读/读写授权），比开 Guest 安全 |
| 老 NAS/老打印机只支持 SMB1 | 按需启用 SMB1（先讲风险，再改注册表 + DISM 组件 + 客户端 mrxsmb10） |
| Win11 24H2 连老 NAS 报 SMB 签名错误 | 关「强制签名」（仅 24H2 提示，可选） |
| 能看到但点不开、报 0x80070005 | 共享权限 + NTFS 权限一起设（net share /grant + icacls） |
| 网络位置又是「公用网络」 | 只把**当前已连接**的网络改成专用（不动历史 Wi-Fi 记录） |
| 改完想反悔 | 所有注册表/服务/防火墙/账号/共享/网络位置改动都写账本，一键回滚 |

**不解决：** 路由器/交换机/网线故障、企业域策略强制下发（域内机器以组策略为准）、第三方防火墙/杀软拦截（如火绒/360 的「局域网防护」需手工放行）、跨网段 VLAN 隔离、以及「对方电脑没开机」这类问题。

---

## 1. 三个系统的差异（本工具怎么分开处理）

| 项目 | Windows 7 | Windows 8 / 8.1 | Windows 10 / 11 |
|---|---|---|---|
| 网络发现服务 | FDResPub、fdPHost、SSDPSRV、upnphost、**Browser** | FDResPub、fdPHost、SSDPSRV、upnphost | FDResPub、fdPHost、SSDPSRV、upnphost |
| 文件共享服务 | LanmanServer、lmhosts | 同左 | 同左 |
| 密码保护共享 | `LimitBlankPasswordUse` + `everyoneincludesanonymous` | 同左 | 同左（**默认开**，Win10/11 关闭后 Guest 才可用） |
| 来宾访问 | 默认就允许 | 默认允许 | 1803 起默认禁止；注册表 `AllowInsecureGuestAuth` 两处都要写 |
| SMB1 | 默认可用 | 默认可用 | Win10 1709 起默认**未安装**，需 DISM 装组件；Win11 家庭版不保证有 |
| SMB2 | 系统支持 | 支持 | 支持（Win11 24H2 起服务端默认强制签名） |
| 网络位置（公用/专用） | 无此概念，不改 | 有；改完可能要重启才生效 | 有；改 `Category=1` 立即生效 |
| 账号「禁止本地登录」 | 支持 SeDenyInteractiveLogonRight | 同左 | 同左 |
| 推荐共享方式 | 账号模式或 Guest 都行 | 账号模式 | **账号模式**（Guest 越来越难用） |
| 回滚支持 | 全支持 | 全支持 | 全支持（IP 还原需重启网卡） |

工具启动时会自动识别系统（`OsInfo.Detect`），只显示/执行对该系统有意义的分支；例如 Win7 上不会出现「24H2 签名兼容」提示，Win10/11 上不会去装 Browser 服务。

---

## 2. 使用

### 2.1 图形界面（推荐给非技术用户）

1. 右键 `LanShareKit.exe` →「以管理员身份运行」（程序也会自己弹 UAC）。
2. 先看左上的诊断表：绿色通过、橙色注意、红色异常，最后一列是建议。
3. 不确定点哪个，就点 **⚡ 一键修复**：
   - 修网络发现 → 修文件共享 →（Win11 24H2 才问签名）→（Win7 才问 SMB1）
4. 换机器再点「重新诊断」；想留证据点「导出诊断报告」（`reports\report-<时间>.txt`）。
5. 出问题点 **↩ 回滚上次改动**，可选是否连账号一起删。

「新建共享…」对话框里：
- **账号模式（默认，推荐）**：自动建一个专用账号、禁止它本地登录，只授权这个共享目录；读/写权限在共享权限和 NTFS 权限上同时设置。
- **Everyone 模式**：给同网段任何人开权限，会二次确认——只在完全可信的内网用。

### 2.2 命令行（给 IT / 批处理 / 远程）

双击运行即 GUI；带参数运行则**不弹窗、直接在控制台输出**（自动附加到父控制台）：

```bat
LanShareKit.exe -diag                          :: 诊断，打印报告
LanShareKit.exe -diag -report D:\tmp           :: 额外把报告写到 D:\tmp
LanShareKit.exe -fix all                       :: 一键修复（网络发现+文件共享）
LanShareKit.exe -fix all -guest                :: 额外放开来宾（有风险，慎用）
LanShareKit.exe -fix discovery                 :: 只修网络发现
LanShareKit.exe -fix share                     :: 只修文件共享/445
LanShareKit.exe -fix smb1                      :: SMB1 兼容
LanShareKit.exe -fix signing                   :: 关闭 SMB 强制签名（Win8.1+）
LanShareKit.exe -fix netbios                   :: 启用 NetBIOS over TCP/IP
LanShareKit.exe -share -path D:\报表 -name 报表 -mode account -user share_rpt -pwd "Abc12345!" -ro
LanShareKit.exe -share -path D:\临时 -name temp -mode everyone
LanShareKit.exe -shares                        :: 列出当前共享
LanShareKit.exe -delshare -name 报表           :: 删除共享（不动文件）
LanShareKit.exe -cleancreds                    :: 清空网络凭据缓存（cmdkey）
LanShareKit.exe -rollback                      :: 回滚最近一次改动（保留账号）
LanShareKit.exe -rollback -deleteaccounts      :: 回滚并删除本工具创建的账号
```

退出码：`0` 成功 / `1` 失败 / `2` 参数错误 / `3` 部分项失败（能修的已修，失败的见日志）。

> 说明：程序以 `asInvoker` 清单运行，检测到非管理员会自动 `runas` 重启自己（会再弹一次 UAC），这样普通双击也能用；CLI 场景建议直接在管理员 cmd 里运行，避免二次窗口。

---

## 3. 它到底改了什么（透明清单）

| 类别 | 具体位置 |
|---|---|
| 服务启动类型 | LanmanServer、LanmanWorkstation、lmhosts、FDResPub、fdPHost、SSDPSRV、upnphost、Browser(Win7) |
| 防火墙 | 规则 `LanShareKit-SMB-TCP445/139/UDP137/138`（仅专用/域网络）；打开/关闭系统组「文件和打印机共享」「网络发现」 |
| 注册表 | `LanmanServer\Parameters`、`LanmanWorkstation\Parameters`、`Policies\...\LanmanWorkstation`、`Lsa`、`Tcpip\Parameters`（NetBIOS）、`NetworkList\Profiles\*`（仅当前连接） |
| 共享 | `net share` 建/删；`icacls` 给账号授权 |
| 账号 | `NetUserAdd` 建号（禁本地登录、密码永不过期）、改密、`NetLocalGroupAddMembers` 归组；只删**本工具建的**账号 |
| 网络 | 静态 IP / DHCP 切换（记账，可还原）；`mrxsmb10` 客户端 SMB1 |
| 系统功能 | 仅在 `-fix smb1` 时 `dism /online /enable-feature /featurename:SMB1Protocol` |

**账本**：每次运行在 `journal\journal-<时间>.tsv` 记录「动作+旧值」，回滚按倒序重放；只保留最近 20 个。日志在 `logs\run-<时间>.log`。

**不做的事**：不写用户文档目录、不改 IE/浏览器设置、不装服务、不联网、不上传任何数据、不留后台进程。

---

## 4. 三系统验证清单（拿到机器后照着点一遍）

Win7 SP1：
- [ ] `-diag` 里「网络发现服务」「文件和打印机共享」显示通过
- [ ] 另一台机器 `\\这台IP` 能进，能看到新建的共享
- [ ] 账号模式下输入账号密码能读写；`-share … -ro` 的目录只能读
- [ ] `-fix smb1` 后 `-diag` 里 SMB1 显示启用
- [ ] 回滚后服务/防火墙组/共享/账号回到原状（重启后确认）

Win10（21H2/22H2）：
- [ ] 关「密码保护共享」后 Guest 能进（默认禁止来宾的系统会提示要改）
- [ ] 账号模式访问不出现「不允许来宾访问」
- [ ] 网络位置从「公用」变「专用」后能看到邻居
- [ ] 445 被占用时诊断能指出占用进程

Win11 24H2：
- [ ] 连老 NAS 报签名错误时提示条出现，`-fix signing` 后能连
- [ ] 其余同上

> ⚠️ 本源码在 macOS 上编写，**尚未在 Windows 上编译验证**（开发机没有 C# 编译器）。第一次 `build.bat` 若报错，把错误贴给我，我按报错改。

---

## 5. 构建

环境：任意 Windows + .NET Framework 4.x（Win7 需 SP1；只靠系统自带 `csc.exe`，不需要 Visual Studio）。

```bat
build.bat
:: 产物 dist\LanShareKit.exe（约 100–150KB，无外部依赖）
:: 冒烟：dist\LanShareKit.exe -diag
```

`build.bat` 优先找 `Framework64\v4.0.30319\csc.exe`，没有则退 `v3.5`。纯净 Win7（只有 .NET 3.5）可改跑：

```bat
C:\Windows\Microsoft.NET\Framework\v3.5\csc.exe /nologo /target:winexe /codepage:65001 /out:dist\LanShareKit.exe /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll src\*.cs
```

（3.5 版不再引用 `System.Core`；代码未用 LINQ。）

文件：
```
src\AppInfo.cs    常量/版本
src\OsInfo.cs     系统识别、服务矩阵、错误码解释
src\Core.cs       Log/Shell/Reg/Svc/Fw/Dism
src\Nat.cs        账号创建（NetAPI + LSA）
src\NetProfile.cs 网络位置（NetworkList COM）
src\Journal.cs    账本与回滚
src\Smb.cs        SMB/签名/来宾/密码保护共享
src\Sharing.cs    网卡/共享/账号/凭据
src\Fixes.cs      各修复动作
src\Diag.cs       诊断与报告
src\MainForm.cs   GUI
src\Program.cs    CLI 入口
```

---

## 6. 安全与回滚

- 高危项全部二次确认：Everyone 写权限、允许 Guest、SMB1、24H2 签名、删除共享、回滚。
- 密码只在内存里传给 `NetUserSetInfo`，**不出现在命令行**（旧版用 `net user` 明文传密码，容易被进程列表看到）。
- 回滚是「尽力而为」：防火墙组规则无法精确还原（记了原状态，回滚时按记录恢复开/关），IP 还原在网络位置还原之后需要重启网卡。
- 不建议在域控/域成员机器上跑（组策略会覆盖）；不建议在公网/VPN 直通环境开 Guest 或 445。

---

## 7. 与 2.0 的差别（为什么重写）

| | 2.0 | 3.0 |
|---|---|---|
| 系统适配 | 一套逻辑硬套三系统 | 启动即识别 Win7/8/8.1/10/11-24H2，按矩阵分支 |
| 账号密码 | `net user` 命令明文 | NetAPI 直调，密码不上命令行 |
| 网络位置 | 把所有历史网络都改成专用 | 只改当前连接的网络 |
| SMB1 | 只改注册表 | 注册表 + DISM 组件 + 客户端 mrxsmb10，并按系统提示缺失 |
| 防火墙 | `localport=445 profile=any` | 仅 `private,domain`，端口/协议分组规则 |
| 回滚 | 部分项 | 账本覆盖 REG/SVC/FW/GROUP/SHARE/USER/IP/PROFILE/NETBIOS/GUEST/FEATURE |
| 诊断 | 日志文字 | 四列表格 + 导出报告 + 错误码人话解释 |
| CLI | 少 | diag/fix/share/delshare/rollback/cleancreds，退出码可判 |
| 编译 | 需 VS | 系统自带 csc 即可 |

---

## 8. 参考

- Microsoft Learn: SMB 安全加固（签名、来宾访问、24H2 默认变更）
- Microsoft Learn: `AllowInsecureGuestAuth`、`LimitBlankPasswordUse`、`RestrictNullSessAccess`
- Microsoft Learn: 关闭 SMB1 / `SMB1Protocol` 可选功能
- Microsoft Learn: `NetworkList\Profiles` 的 Category（0 公用 / 1 专用 / 2 域）
- GitHub: qiubo-god/printer-share-fix（同类单文件工具，思路参考）
- 错误码 0x80070035 / 0x80004005 / 0x800704CF / 0x8007052E / 0x800705B4 / 0x80070005 / 0xA000001 的公开成因整理

## 9. 许可

MIT。可自由修改分发，风险自担。改共享/注册表前请先备份或至少留一个可回滚的账本。

---

## 0.05 怎么重新打包（想自己改）

三个产物，三步：

1. **主程序**：Windows 上 `build.bat`（`csc` + `/win32icon:src\app.ico`），或用 Linux 侧 `tools/build-linux.ps1`（Roslyn 交叉编译，需 pwsh + NuGet 参考程序集）。
2. **引导器**：`launcher/build-launcher.sh`（zig 交叉编译；脚本里写死了为什么必须 `-nostdlib`、为什么手动补 `-isystem`）。
3. **合体**：`python3 tools/pack-single-exe.py launcher.exe dotNetFx40_Full_x86_x64.exe LanShareKit.exe 输出.exe`，脚本会回读校验两段 MD5。

图标要嵌进 exe 又不想重编时，用 `python3 tools/inject-icon.py a.exe app.ico out.exe`——它把资源树塞进末节 `.reloc` 尾部，不改节表项（改节表会触发 CLR `BadImageFormatException`）。注意 PE 资源树里所有 `OffsetToDirectory` 都是**相对资源目录起点的绝对偏移**，写成父目录相对会让 pefile / LIEF 只看得到前两层。

---

## 0.06 老设备兼容（3.3.0 新增）

侧栏「老设备兼容」组里两个入口。**这些开关默认全关，因为它们是拿安全性换兼容性**，不进一键修复。

| 开关 | 什么时候用 | 代价 |
|---|---|---|
| 允许远程管理员访问 | 要访问 `\\IP\C$`、ADMIN$，一直拒绝访问 | 管理员口令可被远程尝试 |
| 放行 NTLM | Win11 24H2 用 IP 访问 Win7 / 工作组 / NAS，报拒绝访问或反复要密码 | 抗中间人不如 Kerberos，域里不要开 |
| 打印共享兼容 | 连共享打印机报 **0x0000011b** | 重开 CVE-2021-1678 缺口 |
| 服务端不强制加密 | Win7/XP/老 NAS 能 ping 通、能看到共享名、点进去报错 | 局域网抓包可读文件 |
| 清理多连接(1219) | 「不允许一个用户使用多个用户名与服务器建立多个连接」 | 会断开全部映射（动作） |

每一项都写了"代价"再让你勾；写入统一走账本，**「回滚上次改动」能一起退回去**。

另外诊断里多了两条容易误判的：**打印共享 RPC 状态**、**本机名解析**——`\\电脑名` 打不开而 `\\IP` 能打开，问题在名字解析，不在共享。

