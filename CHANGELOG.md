# 更新日志

## 3.4.7（2026-12-12）— 构建闸门：图标体积、自建路径与产物校验

3.4.6 的方向是对的（补 `app-ui.ico` 托管资源、对齐版本、清 WMI 残留），但留了三个坑，本版收尾。

- **外壳图标瘦身**：3.4.6 的 `launcher/app-shell.ico` 是 4 帧全 DIB，其中 256×256 未压缩独占
  270,376 字节，外壳从 43 KB 涨到约 305 KB，单文件也多背 262 KB。改成 7 帧混合——
  16/32/48 用 DIB（小尺寸保真）、24/64/128/256 用 PNG——文件 285,478 → 33,898 字节，
  外壳回到约 53 KB；
- **纠正一条错误结论**：3.4.6 的 rc 注释称「windres 对 PNG 帧支持不稳」，与 3.4.5 实测矛盾——
  3.4.5 就是用全 PNG 帧的 `src/app.ico` 编的外壳，产物 `.rsrc` = 24,000 字节、`RT_ICON ×7`、
  `RT_GROUP_ICON` ID 1，全部正确。真正必须用 DIB 的是里层 .NET 的 `app-ui.ico`
  （`System.Drawing.Icon` 不认 PNG 帧），两个文件的规则别搞反；
- **自建路径不再丢图标**：`BUILD.md` 里的 `bash launcher/build-launcher.sh` 原来没传 `RES`，
  脚本静默走 zig 无资源路径，照文档编出来的外壳是白纸。现在 `RES` 为空时脚本自动调 windres
  编资源对象；没有 windres 则**明确警告**并给出安装命令，不再静默降级；
- **CI 校验从「看起来对」改成「读得出来」**：新增 `tools/verify-exe.py`（仅标准库），解析 PE
  资源树断言 `RT_ICON ≥ 3`、`RT_GROUP_ICON` 存在、`RT_VERSION` 存在、版本串匹配、导入表不含
  `msvcrt/ucrtbase/vcruntime/api-ms-win-crt`；打包后额外核对 FOOTER 里的主程序 MD5。
  主程序的 `app-ui.ico` 断言改为 `Assembly.LoadFile` + `GetManifestResourceNames` 真读资源，
  不再用 ASCII 包含判据；
- `build.bat` 补 `/noconfig`：本机 `csc.rsp` 会重复导入 `System.*`，触发 CS1703；
- 删掉从未被任何脚本调用的 `tools/inject-icon.py`（它无条件改写资源目录，误用会顶掉 `app.manifest`）；
- README / BUILD.md 同步体积与命令（引导器 ≈53 KB、单文件 ≈48.3 MB）。

界面、诊断项、修复行为与 3.4.6 完全相同。

## 3.4.6（2026-12-12）— 构建链补齐：窗口图标资源与 WMI 残留

3.4.5 的三段式打包能跑，但三条构建路径（`build.bat`、`tools/build-linux.ps1`、CI）都漏了同一件事：
`app-ui.ico` 没有作为**托管资源**嵌进主程序。`LoadAppIcon()` 的第一优选就是读它，漏掉之后
窗口与任务栏图标只能落到第三兜底 `ExtractAssociatedIcon`，在部分机器上会退回系统默认三色方块
—— 也就是 3.4.2 修过的那个问题，从另一条路又回来了。

- 三处构建脚本都加上 `/resource:…\app-ui.ico,app-ui.ico`；CI 的 `app` 作业新增一步断言：
  产物里必须能读到 `app-ui.ico` 字样，否则作业直接失败；
- 三处一并删掉 `System.Management` 引用（3.3.6 起 WMI 已全部移除，这条引用纯属遗留）；
- `launcher/lanshare.rc` 改用 `launcher/app-shell.ico`（16/32/48/256，**BMP/DIB 帧**）。
  原来指向 `src/app.ico`，那是给 `csc /win32icon` 用的 PNG 压缩帧版本，windres 拆帧不稳；
- README 的「IP 配置」一行由 WMI `Win32_NetworkAdapterConfiguration` 更正为
  `netsh interface ipv4`（实现早已改，文档没跟）；
- 版本号 3.4.5 → 3.4.6；`app.manifest` 里滞后的 3.4.4.0 一并对齐。

界面、诊断项、修复行为与 3.4.5 完全相同，本版只有构建与文档变更。

## 3.4.5（2026-12-12）— 外壳图标与版本信息

3.4.4 的单文件 exe 在资源管理器里显示成一张白纸（默认程序图标）。原因是外壳是 zig 编译的
原生引导器，本身没有 PE 资源；`app.ico` 只嵌进了里层主程序。

- 新增 `launcher/lanshare.rc`：图标组（ID 1）+ `VS_VERSION_INFO`（文件/产品版本、描述、版权）。
- `launcher/build-launcher.sh` 支持 `RES=` 传入 windres 产出的资源对象，链接时并入。
- CI 增加 windres 步骤，并断言产物 `.rsrc` 段存在且大于 2 KB——图标丢了会直接红。
- 版本号 3.4.4 → 3.4.5。

> Explorer 有图标缓存：换新文件后若仍是白纸，把 exe 复制到另一目录或重启资源管理器。

## 3.4.4（2026-12-11）— 清掉表头右上角那块系统灰

藏掉系统滚动条以后，ListView **表头右端还留着一块灰色占位**（系统给滚动条预留的位置），
像贴了张纸条。

- 新增 `CornerMask`：按 `HDM_GETITEMRECT` 取到的**真实表头高度**盖一块卡片底色，
  底部补一条分隔线，和表头缝对齐；实现 `IThemed`，切主题自动换色。
- 自绘滚动条加宽到 12px，背景固定用卡片底色（顺带擦掉底下可能的系统残留）。

## 3.4.3（2026-12-11）— 换掉系统滚动条

体检列表右边那条灰底方角、带上下箭头的系统滚动条，跟整套圆角卡片完全不搭。

- `ShowScrollBar(hwnd, SB_VERT, false)` 把系统滚动条藏掉（滚轮、键盘翻页照旧可用）；
- 新增 `MiniScrollBar`：10px 宽、无轨道无箭头、只有一条圆角滑块，
  平时 21% 黑、悬停 35%、拖动 47%（深色主题下换成对应白色透明度）；
- 位置用 `LVM_GETTOPINDEX` / `LVM_SCROLL` 和列表联动，支持拖动、点空白翻页；
- 列宽预留 38px，滑块不会压住「建议」列文字。

## 3.4.2（2026-12-11）— 列表滚动后留白 + 图标真因

- **列表滚动后部分行只剩「通过」**：owner-draw 下 WinForms 对每列单独回调，
  滚动时只回调到一部分列，没回调的列就留白。改为在 `OnDrawItem` 里**按列宽整行一次画完**，
  不再 override `OnDrawSubItem`；`OnScroll` 时整块 `Invalidate`。
  （3.4.0 的 AddRange + 延后重绘解决了首次显示，滚动残留是另一个机制。）
- **图标一直不生效的真因**：`app.ico` 里 7 个尺寸**全是 PNG 压缩帧**，
  而 .NET 的 `System.Drawing.Icon` 只认老的 BMP/DIB 帧，读 PNG 帧直接抛异常，
  异常被兜底吞掉 → 窗口只能用系统默认图标（就是那个红黄蓝方块）。
  · 新增 `app-ui.ico`：16/24/32/48 四档、**DIB 帧**，专供窗口图标；
  · 圆角外 alpha≤8 的像素归零，去掉半透明毛边（"白色遮着"就是它）；
  · exe 图标仍用 PNG 帧（资源管理器支持，体积小）；
  · 加载三路兜底：`Icon(stream)` → `Bitmap` + `GetHicon()` → `ExtractAssociatedIcon`。

## 3.4.0（2026-12-11）— 界面收尾：空白行 + 窗口图标

- **体检列表前几行只剩「通过」**：根因是逐条 `Items.Add` 时 owner-draw 会按旧列宽先画一遍，
  等 `FitColumns` 改完列宽，前几行就再没重绘过。改为**一次性 `Items.AddRange`**，
  列宽调整完再用 `BeginInvoke` 延后一帧 `Invalidate`（不再在同一帧 `Refresh`，那样会画到还没算好的行矩形）。
- **左上角图标和 exe 图标不一致**：窗口从未设置 `Icon`，一直是 WinForms 的通用图标。
  现在把 `app.ico` 作为**托管资源**编进程序集，运行时 `new Icon(stream, 32, 32)` 读出来设给窗口，
  与 exe 用的同一份 .ico，任务栏/标题栏/Alt-Tab 全一致。
  刻意没用 `Icon.ExtractAssociatedIcon`（那是读 PE 资源，之前怀疑过杀软，走托管流更稳）。

## 3.3.9（2026-12-11）— 修掉"修完反而多两项异常"

3.3.8 一键修复后出现两个新的红项，都是判定/实现上的自伤：

- **`Function Discovery 发布` 报"自动却没在跑"**：它是**触发启动型**服务，被硬改成「自动」后
  用不上就自己停，于是每次诊断都判异常 —— 越修越红。
  · 判定分层：`Server` / `Workstation` 才算"必须常驻"，没跑就异常；
    其余（lmhosts、FDResPub、fdPHost、SSDPSRV、Dnscache、Browser）没跑最多「注意」。
  · `Svc.Ensure` 增加 keepStartMode：发现类服务只在被禁用时恢复到「手动」，
    已经是「自动」的也改回「手动」，把 3.3.8 留下的坑填掉。
- **入站 445 误判"没有放行规则"**：注册表里端口字段叫 **`LPort`**，不是 `LocalPort`，
  而且可能是 `445,139` 这种逗号列表。解析改为多字段名 + 逗号拆值匹配。

## 3.3.8（2026-12-11）— 防火墙判定改成"认端口"，不再认组名

3.3.7 服务判定已修好（两条手动服务变绿），但防火墙两条仍报「未找到该规则组」。
原因：Win11 24H2 里内置规则的 `Group=` 字段存的是资源引用（`@FirewallAPI.dll,-28502`），
不是本地化的「文件和打印机共享」，所以按名字找必然落空 —— 换语言、换版本都对不上。

- 删除「按组名找规则」的两条检查，改为：
  - **入站 445 是否放行**（共享能不能通的决定因素）：扫三个 profile 的 `FirewallRules`，
    找 `Dir=In + Action=Allow + LocalPort=445` 且未 `Enable=FALSE`/`Active=FALSE` 的规则。
  - **网络发现（UDP 3702 / TCP 5357）是否放行**：只影响"网上邻居里能不能看到我"，不影响 `\\IP` 访问。
- `一键修复 → 修复网络发现` 也补上自己的 3702/5357 放行规则，即使系统组名对不上，功能照样可用。

## 3.3.7（2026-12-11）— 体检结果的口径修正

3.3.6 的 34 项结果出来了，但有三处读数是错的：

- **服务误报**：`TCP/IP NetBIOS Helper`、`Function Discovery 发布` 是「运行中 / 手动」却被判「异常」。
  Win10/11 这两个服务默认就是「手动（触发启动）」，在跑就说明没毛病。
  新口径：跑着 → 通过；没跑但设了自动 / 被禁用 → 异常；没跑且手动 → 注意。
- **防火墙组识别失败**：`文件和打印机共享`、`网络发现` 都报「未找到该规则组」。
  病因是解析 `netsh advfirewall` 的中文输出（字段名和"是/否"各版本本地化不同，必翻车）。
  改为直接读 `SharedAccess\Parameters\FirewallPolicy\*\FirewallRules`，
  按规则的 `Group=` 字段精确匹配，看有没有 `Enable=FALSE`；
  开关组也改成就地改写注册表，不再依赖 `netsh set rule group`。
- **列表偶发空白行**：填充完补 `Invalidate/Refresh`，避免 owner-draw 下前几行只画了状态列。

## 3.3.6（2026-12-11）— 彻底拿掉 WMI / COM

3.3.5 的界面起来了，但诊断子进程退出码 **-1073741819 = 0xC0000005**（访问违例），
坐实了这是原生崩溃：进程被系统回收，托管 catch 抓不到。崩在 WMI 上。

这一版把整条链换成不需要 COM 的写法，`System.Management` 已从引用里删除，exe 内再无 WMI 字样：

| 原来 | 现在 |
| --- | --- |
| `Win32_NetworkAdapterConfiguration` 枚举网卡 | `System.Net.NetworkInformation.NetworkInterface` + 注册表 `EnableDHCP/NetbiosOptions` |
| `InvokeMethod(EnableStatic/SetGateways/SetDNSServerSearchOrder)` | `netsh interface ipv4 set address / set dns` |
| `InvokeMethod(EnableDHCP)` | `netsh interface ipv4 set address source=dhcp` |
| `InvokeMethod(SetTcpipNetbios)` | 写注册表 `NetbiosOptions` |
| `Win32_Service` 查服务 | 注册表 `Services\<名>\Start` + `sc query` |
| `Win32_UserAccount` 查 Guest | `net user Guest` 解析「帐户启用 / Account active」 |
| `Win32_UserAccount` 列账号 | `net user` 列表 + 逐个 `net user <名>` |
| `Win32_Share` 列共享 | 注册表 `LanmanServer\Shares`（Path=/Remark=） |
| NetworkListManager COM 读网络位置 | 注册表 `NetworkList\Profiles` + 签名里的 `DefaultGatewayMac` 按网卡 MAC 反查 |
| NetworkListManager COM 改"专用" | 直接写 `Profiles\<GUID>\Category = 1` |

诊断子进程隔离保留，作为双保险。

## 3.3.5（2026-12-11）— 诊断搬进子进程（真凶在这一段）

3.3.4 的弹框给出了决定性信息：上一轮最后一步是「主窗体已显示，消息循环正常」。
也就是说**窗口是起来的**，是起来之后约半秒被干掉的，而且没有托管异常 —— 原生崩溃。

那个时间点正在跑的是 `Load → RunJob("启动诊断") → Diag.Run()`。这条链里会碰
`System.Management`（WMI）和 `NetworkListManager` 这些 COM 组件（`Win32_UserAccount`、
`Win32_NetworkAdapterConfiguration`），COM 在这类机器上偶发原生访问违例，托管 catch 抓不住，
进程直接被回收，表现就是"窗口闪一下就没了"。

- 诊断改为在**子进程**里跑（`-diagout <文件>`），结果以 TSV 回传；子进程崩了、卡了，界面照活。
- 子进程 60 秒没结束就杀掉并提示"多半卡在 WMI 查询"。
- `Diag.Run` 全程加 `D0…D9` 分段面包屑，子进程崩在哪个检查项一目了然。
- 主窗体加 `J1/J2`（后台任务）、`G1`（填充列表）、`OnShown` 面包屑。

## 3.3.4（2026-12-11）— 安全界面兜底 + 上次崩溃步骤直接显示

3.3.3 之后依旧闪退，日志仍停在"策略"那一行，且没有任何错误框：
说明死在主窗体构造里，而且是不可捕获的类型（栈溢出/访问违例）。

这一版不再赌单一原因，改成"两条腿走路"：

- 启动时读上一次的 `boot.log`：如果上次没写完"进程退出"，就把**最后那一步**
  弹框念出来（"上一次启动没有正常结束，最后一步是：C7 体检卡片"），同时写进 run 日志。
- 新增 `src/SafeForm.cs`：只用系统原生控件（ListView + Button）的**安全界面**，
  不含自绘、圆角 Region、SplitContainer、自定义布局。仍然能体检、一键修复、看日志。
- 自动降级：如果上次是死在窗体构造（面包屑以 C/F 开头），本次**直接进安全界面**，
  保证工具可用；同时状态栏显示上次停在哪一步。
- 手动指定：`-safeui` 强制安全界面，`-plain` 只开一个空白窗口测环境。

## 3.3.3（2026-12-11）— 掐断 Region 递归（最可能的闪退元凶）

现场日志：`run-20261211-135407.log` 停在"系统识别 Windows 11 24H2 / 策略…"，
之后没有任何输出，也没有任何错误框 —— 说明进程是在**构造主窗体**这段被杀掉的，
而且不是托管异常（托管异常会被 catch 成弹框），只能是 StackOverflow / 访问违例。

定位到的构造：`Card` 与 `DarkBox` 在 `OnResize` 里给控件设置 `Region`（圆角），
而设置 `Region` 会再次触发尺寸/布局消息 → 没有幂等保护时就是**无限递归 → 栈溢出**。
栈溢出在 .NET 里不可捕获，进程直接消失，正是"闪一下就没"的现象。
Win7 上因为布局消息顺序不同没炸，Win11 24H2 的 DWM/布局节奏不同就炸了。

- `Card` / `DarkBox`：改为 `ApplyRoundRegion()`，加"尺寸没变直接返回 + 重入闸门"，
  并在 `OnHandleCreated` 首次应用；同时释放旧的 Region（原来每次 resize 漏一个 GDI 对象）。
- 主窗体构造全程加 `C1…C12` 面包屑，下次再出问题，boot.log 会指到具体控件。
- 新增 `-plain`：只开一个裸 WinForms 窗口（不碰任何自绘控件，且不需要管理员），
  用于区分"环境问题"与"界面代码问题"。

## 3.3.2（2026-12-11）— 查"双击闪一下就没了"

现场：裸程序（157 KB）双击后窗口闪一下即消失，无任何提示。

这一版不加功能，只做"让死因可见"：

- 新增 `src/Boot.cs`：`logs\boot.log` 面包屑日志，逐条落盘（Main 进入 / 管理员状态 /
  提权结果 / 系统识别 / 建窗体 / 窗体显示 / 消息循环结束 / 进程退出），进程被杀也留痕。
- 装三处全局兜底：`AppDomain.UnhandledException`、`Application.ThreadException`、
  `ProcessExit`，异常一律写日志并弹框（含日志路径）。
- 父进程不再"拉开子进程就撒手"：等 6 秒，子进程若秒退，弹框报**退出码**。
- 提权失败也不再退出：降级为未提权界面继续运行（能看、不能改），彻底消灭"什么都不发生"。
- `-diag` / `-diagnose` 改为**不需要管理员**（原来会先弹 UAC，把只读诊断也挡住了）。
- 新增 `-safe`：开界面但跳过启动自动诊断，用于隔离"界面问题"与"诊断代码问题"。
- 去掉 `Icon = Icon.ExtractAssociatedIcon(...)`：GDI+ 读 exe 图标在个别机器上会直接
  访问违例，托管 catch 抓不住，进程会无声消失；窗体本就用 exe 自带图标，删掉无副作用。

## 3.3.1（2026-12-11）— 让"双击没反应"变成看得见的错误

现场问题：Win11 双击单文件 exe，不弹窗口、不弹报错、任务管理器里也看不到进程。

排查结论：程序里只有**一条**路径会完全静默退出——非管理员启动时，主程序调用
`Uac.Relaunch()` 弹 UAC 把自己重启；这一步抛异常（用户点「否」、标准账号没口令、
杀软拦住 runas）时，异常被吞掉，然后 `return 0`。于是"什么都没发生"。

- 主程序：提权失败不再静默退出，改为弹框说明原因（UAC 被拒 / 标准账号 / 安全软件），
  并给出日志路径。
- 引导器：`ShellExecuteEx` 的失败码记入 `g_lastErr`；启动失败时按错误码给不同文案
  （1223 = 用户取消了 UAC）。
- 引导器：主程序启动后 5 秒内就退出时，弹"启动异常"诊断框，附两个日志的绝对路径。
- 引导器：释放主程序到 `%LOCALAPPDATA%` 失败时自动改用 `%TEMP%` 再试一次。
- 引导器：改为自己提权启动主程序（单次 UAC），不再让主程序二次提权。
- 新增 `tools/inject-res.py`（图标 + 清单一体化注入，供后续启用 requireAdministrator 用）。

## 3.3.0 — 2026-12-11（扫社区后补的五类"新系统打不开老共享"）

先把外面的真实案例扫了一遍（微软 Q&A、华为存储 KB、以及抖音上那批"局域网共享又坏了"的教程），发现漏掉的不是"怎么开共享"，而是**新版 Windows 更安全之后，把老设备挡在门外**这一类。逐条补上：

| 现象 | 真实原因 | 本版处理 |
|---|---|---|
| 访问 `\\IP\C$` 一直拒绝访问 | UAC 远程限制把管理员降权（LocalAccountTokenFilterPolicy=0） | 「老设备兼容…」放行远程管理员 |
| 24H2 用 IP 访问 Win7/ NAS 报拒绝访问或反复要密码 | 24H2 起客户端可阻止 NTLM，用 IP/工作组时没有 Kerberos 可用 | 放行 NTLM（三处：Lsa 发送、MSV1_0 接收、LanmanWorkstation 的 BlockNTLM） |
| 连共享打印机报 0x0000011b | CVE-2021-1678 补丁把打印 RPC 强制加密，两端补丁状态不一致 | `Print\RpcAuthnLevelPrivacyEnabled=0` + 重启 Spooler |
| 能看到共享名、点进去报错，Win7/XP/老 NAS 尤其明显 | 服务端开了"要求 SMB 加密" | 关掉 `LanmanServer\Parameters\EncryptData` 并重启服务 |
| 「不允许一个用户使用多个用户名与服务器建立多个连接」(1219) | 之前用别的账号连过同一台机器，映射/凭据残留 | 「清理多连接(1219)」：`net use * /delete /y` + 按服务器逐条删 cmdkey |

同时补了两条诊断：**打印共享 RPC 状态**、**本机名解析**（`\\电脑名` 打不开而 `\\IP` 能打开，就是名字解析问题，提示启用 NetBIOS 或写 hosts）。

设计上的取舍：这些开关**都不进「一键修复」**。它们本质是"用安全性换兼容性"，默认关、要人明确勾；写入仍走 `Reg.JournaledDword`，所以「回滚上次改动」能整体退回去。对话框里每一项都写了"代价"一行，不让用户糊里糊涂点下去。

界面：侧栏新增「老设备兼容」组（默认折叠），两个入口——兼容补丁…（五项勾选）、清理多连接(1219)。

## 3.2.0 — 2026-12-11（单文件引导器 + .NET 自修复）

**问题**：3.1.0 把 .NET 4.0 离线包和 `启动.bat` 放在旁边，实际发出去就是"两个东西"，用户还得先判断自己该点哪个；Win7 上 `.NET` 缺了，主程序连第一行代码都执行不到，"程序自己检测自己修"在 .NET 里根本做不到。

**做法**：加一个**原生引导器**（不依赖 .NET、不依赖 CRT），把 `.NET` 安装包和主程序一起吞进同一个 exe，尾巴上放 48 字节索引。

```
[launcher.exe 58KB][dotNetFx40 48MB][LanShareKit.exe 144KB][FOOTER 48B]
```

**引导器的体检逻辑**（两条都过才算健康，避免假阳性）：

1. `HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full\Release` ≥ 378389（64 位视图读不到就退回 32 位视图）
2. `%WINDIR%\Microsoft.NET\Framework(64)\v4.0.30319\clr.dll` 真实存在

只有第 1 条过 = "注册了但装坏"，照样重装；只有第 2 条过 = 残留目录，也重装。装完复检，日志写 `%LOCALAPPDATA%\LanShareKit\launcher.log`（UTF-16LE，记事本直开）。

**引导器本身的技术选择**

- 用 zig 交叉编译成 32 位 PE，`-nostdlib`：zig 默认链 UCRT 会导入 `api-ms-win-crt-*.dll`，干净 Win7 上没有这些 DLL（要 KB2999226），而本程序存在的意义就是救没网的 Win7。所以字符串、`printf` 风格格式化、日志写盘全部自己实现，导入表只剩 `kernel32 / user32 / gdi32 / shell32 / advapi32`
- 自己提供入口 `WinMainCRTStartup`、补 `_tls_index` 符号、显式 `--subsystem,windows`（否则是控制台程序，弹黑框）
- 安装走 `ShellExecuteEx(runas)`，取消 UAC 会被判失败并给出可读提示
- 主程序按大小判断要不要重新释放，避免每次覆盖写 144 KB

**同时**：图标注入两个 exe（引导器 + 主程序都有 7 档图标，256 里看得见）；`启动.bat` + `组件\` 保留为杀软误杀时的兜底路径。

**没做到的**：仍然没有 Windows 实机验证——引导器的注册表判断、`ShellExecuteEx` 提权、静默安装等待、Win7 上图标能否被资源管理器识别，都只有静态校验（PE 结构 / LIEF 读资源 / 打包回读 MD5）。

## 3.1.1 — 2026-12-11（应用图标）

**图标**：白文件夹 + 右上出射箭头，蓝底渐变的圆角方（`#3A7AF5 → #1C4ACD`），与程序内 `Glyph.Share` 同一套线条语言。

- 七档尺寸各画一版（16/24/32/48/64/128/256），16/24 用加粗、放大的专用几何，不是从大图缩下去
- 源码里 `src/app.ico` 已替换；Windows 上跑 `build.bat` 会自动带 `/win32icon` 嵌进去
- 本次交付的 exe 已**手工注入**图标资源：这台 Linux 机上没法跑 csc，所以直接在 PE 里补了 `RT_ICON` + `RT_GROUP_ICON` 资源树

**注入实现（记录，免得以后踩坑）**
1. 不能新增节：csc 输出的 PE 头部只剩 `SizeOfHeaders=0x200`，第 3 个节表项会越界压到 `.text` 起始处，CLR 直接 `BadImageFormatException`
2. 改用"扩展末节 `.reloc`"：资源树放在 `.reloc` 原始数据之后（节内偏移 0x200 起），只改 `VirtualSize` / `SizeOfRawData` / `SizeOfImage` 和资源目录表项
3. **资源树的所有 `OffsetToDirectory` 都是相对资源目录起点的绝对偏移**，不是相对父目录——写成父目录相对时 pefile / LIEF 都只能看到前两层，第三层（语言）是空的
4. 校验：LIEF 认出 7 个图标、CLR `Assembly.LoadFile` 通过、逐档回读 PNG 与源 ico 字节一致

## 3.1.0 — 2026-12-11（离线自足：把 .NET 装进包里，不再依赖联网）

**问题**：3.0.x 编译目标是 .NET Framework **3.5**。Win10/11 默认**不带** 3.5（它是"可选功能"），缺了就弹「需要 .NET Framework 3.5」→ 去 Windows Update 下载，网速不可控，学校断网时直接卡死。

**改动**
- 目标框架改为 **.NET Framework 4.0**：Win8/8.1/10/11 全部内置 4.5+（Win10/11 是 4.8），双击即开，零安装
- Win7 SP1 缺 4.0 时：随包附带微软官方离线安装程序 `dotNetFx40_Full_x86_x64.exe`（48 MB，`/q /norestart` 静默安装），配 `启动.bat` 自动检测 → 安装 → 启动
- `启动.bat` 的判断依据是注册表 `...\NDP\v4\Full\Release >= 378389`（4.5 起），不是看文件在不在，避免误判
- 安装返回 3010（需重启）/5100（已存在）也按成功处理；1602（用户取消）明确报出
- 体检里的运行时提示改成「安装包内已带离线安装程序，无需联网」

**为什么不用 .NET 3.5 离线包**：3.5 的离线安装包 231 MB，而且**在 Win10/11 上装不上**（只能走"启用 Windows 功能"，仍要联网）。4.0 包 48 MB，Win7 装得上，Win10/11 又本来就有——两侧都占优。

**代价（说清楚）**
- 纯净 Win7 若既没 4.0 也没有我们的包，就跑不起来；所以这次强制建议走 `启动.bat`
- 3.0.x 的 `build-net35.bat` 仍保留，源码依然保持 3.5 API 兼容，需要极老机器时可自行编 3.5 版

**顺带**：`build.bat` / `build-net35.bat` 之前漏了 `Accounts.cs`、`Power.cs`（3.0.6/3.0.7 新增文件），在 Windows 上自编译会缺类，已补。

## 3.0.7 — 2026-12-11（新增：共享期间不休眠）

**要解决的问题**：电脑一睡眠，SMB 会话就断，别人的映射盘变成红叉，共享等于没了；整天亮屏又费电、烧屏。

**做法**
- 侧栏「电源与防休眠 → 共享时保持不休眠」：睡眠超时 0、休眠超时 0、硬盘超时 0，**关闭显示器 10 分钟**（走官方 `powercfg /change`，Win7–11 通用）
- 新建共享对话框里「建好后保持不休眠」默认勾选，建完自动设好
- 会问一句「笔记本用电池时也保持不休眠吗」，台式机选否即可——电池供电时保持原样，避免掉电
- 改动前把原值备份到 `power-backup.tsv`；侧栏「恢复原电源设置」一键还原，同时写进回滚账本
- 体检新增一行「共享期间防睡眠」：睡眠超时不是 0 就报警并提示点哪里
- `powercfg` 返回非 0、或设置后复查仍是旧值时明确报错（组策略/厂商电源管理锁死的情况会被说出来，不假装成功）

**被否决的实现**：直接写 `PowerSchemes` 注册表索引再 `powercfg /setactive`。常见偏方，但索引名或权限有差异时会出现"程序说改了、系统没改"。改成官方命令改、注册表只用于备份还原。

**顺带**：侧栏「网络与恢复」默认折叠，给新增的电源分组腾位置（点标题展开）。

## 3.0.6 — 2026-12-11（新增：共享账号管理 / 覆盖密码）

**用途**：共享建好之后发现密码不合适（发错过、有人离职、想定期换），以前只能删共享重建，现在直接改。

**能做什么**
- 「共享与账号 → 共享账号…」列出本机账号，本工具建的共享账号排在前面并标注，普通账号单独提示
- **直接覆盖密码，不需要知道原密码**：管理员重置（等价于 lusrmgr.msc 的"设置密码"），底层 `NetUserSetInfo` level 1003
- 可选「禁止这个账号在登录界面登录」：写入 `SeDenyInteractiveLogonRight`，账号只用于共享，锁屏/欢迎界面不出现
- 安全闸门：当前登录账号不许改；管理员组成员勾选"禁止登录"会被拒绝并自动取消勾选（防止把自己锁在门外）；改普通账号密码要二次确认
- 可删除账号（二次确认，提示会连带失效所有用它授权的共享）
- 密码显示开关、两次输入校验、强度校验（≥8 位、不含双引号、非常见弱密码）
- 刷新按钮：新建共享后不用重开窗口

**没做的事（明确说明）**
- 不改共享的授权对象：ACL 绑的是账号 SID，换账号必须重建共享，本版没做"换授权"一键迁移
- 不动磁盘上的文件

## 3.0.5 — 2026-12-11（修复：对话框按钮点了没反应）

**症状**：点「删除共享」的删除按钮、或「新建共享」的创建按钮、或「网卡 IP」的应用按钮，界面毫无反应，对话框也不关。

**原因**：3.0.3 把原生 `Button` 换成了自绘 `FlatButton`。原生 `Button.OnClick` 里有一句隐式行为——把自己挂的 `DialogResult` 赋给所在 `Form`，模态窗口才会关闭、`ShowDialog` 才会返回。自绘按钮只实现了 `IButtonControl` 接口，接口不包含这个动作，于是点击只是走完事件、窗口不关，`ShowDialog` 永远阻塞在消息循环里，表现为"点了没反应"。

**修复**：
- `FlatButton.OnClick` 补上与原生一致的行为：`Form` 为模态且自身 `DialogResult != None` 时，先赋给 `Form.DialogResult`，再引发 `Click`（顺序与原生一致，所以"校验失败就把 `DialogResult` 改回 `None` 取消关闭"的写法仍然有效）
- 删除共享后弹出结果提示（成功/失败），不再静默
- 新增线程安全的 `Info()`：后台任务里弹提示框不再跨线程直接用 `this` 当 owner

影响面：3.0.3 / 3.0.4 的所有对话框确认按钮都不可用（这三个对话框的取消按钮、Esc 键此前同样无效，因为都走同一条路径）。


## 3.0.4 — 2026-12-11（浅色 / 深色双主题）

### 新增
- 主题系统：`Ui` 调色板从只读常量改为可切换的两套（浅色 / 深色），控件通过 `IThemed.ApplyTheme()` 响应切换，业务逻辑零改动
- 三档切换器（标题栏右上角胶囊分段控件）：**自动 / 浅色 / 深色**
  - 自动＝读 `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme` 跟随系统（Win10 1809+；Win7/8 无此键，恒为浅色）
  - 手动选择写入 `HKCU\Software\LanShareKit\Theme`，下次启动沿用
- 深色下调用 `DwmSetWindowAttribute(20/19)` 让系统标题栏一起变深（Win7/8 调用失败即忽略）
- 自绘列表 `ThemedListView`：深色下系统表头是白色，改为自行绘制表头、行分隔与选中底色

### 调整
- 浅色主题的日志区改为浅底深字（`#F6F7F9` / `#24292E`），不再在白天模式里嵌一块黑；深色主题仍是 `#0B0D11`
- 深色配色：底 `#0E1116`、卡片 `#161A20`、侧栏 `#12161C`、描边 `#262C36`、主文字 `#E6E9EF`、主色 `#3B82F6`、成功 `#4ADE80`、警示 `#FBBF24`、危险 `#F87171`

### 未变
- 全部共享/服务/防火墙/账号/账本逻辑与 CLI 参数
- 仍未在 Windows 实机验证（DPI 缩放、深色标题栏、自绘表头在 Win7 上的表现需实机看）


## 3.0.3 — 2026-12-11（界面重做）

3.0.2 的功能逻辑一行未动，只重写视觉层。原因是 Win7 上界面「丑」：浅灰平按钮 + 系统分组框 + emoji 图标，而且侧栏在 1080p 下就有 6 个按钮压进滚动区。

### 新增
- `src/Ui.cs`：色板 / 字体回退链 / `GraphicsPath` 圆角 / 12 个线条图标；自绘控件 `FlatButton`（四态 + 主按钮 + IButtonControl）、`SectionHeader`（可折叠分组）、`ChipBar`（通过/注意/异常胶囊）、`Card`（圆角 + 1px 描边，Region 裁角）、`FlatInput`（聚焦描边变主色）、`LinkText`、`HeaderBar`、`StatusBar`、`DarkBox`（圆角深色日志）
- 主窗口改为「顶部标题栏 + 左侧分组操作 + 右侧两张卡片（体检结果 / 运行日志）」；窗口 1140×760，最小 1000×700
- 三个对话框统一白底、圆角输入、主/次按钮层级；新建共享重排为「目录 → 共享名 → 访问方式 → 账号密码 → 只读」，密码旁加「生成」随机密码

### 修复
- 侧栏溢出：分组可折叠、间距收紧（组间 10 / 组内 4），默认窗口下不再出现滚动条；删掉与「导出后自动打开」重复的「打开报告目录」
- 列表列宽随窗口重算，第四列自适应，不再固定 420px 溢出
- 标题不再重复版本号
- 新建共享对话框里「说明文字」与「按钮」重叠 8px（3.0.2 遗留）
- 去掉全部 emoji 图标，Win7 不再显示方块
- 字体改为回退链探测，Win7 不再回落到宋体

### 未变（有意保留）
- 全部业务逻辑：`Fixes` / `Diag` / `Sharing` / `Nat` / `Journal` / `NetProfile` / `Smb` / `Program`（CLI 参数、账本格式、UAC 策略完全一致）
- 仍在 Win7/Win10/Win11 实机未验证


## 3.0.2 — 2026-12-11（审查后第二批修复）

3.0.1 是「能编、能起」，3.0.2 处理 3.0.1 审查里列为「未改但建议」的项，并补回客户端缺口。**仍未在 Windows 实机验证**，请在 Win7/Win10/Win11 三台机器各跑一次 `-diag` 与界面。

### 安全 / 稳健
- `Uac.Quote` 改成 MS 标准算法：引号前 N 个反斜杠输出 2N+1 个，结尾输出 2N 个（原来输出 N+1，含 `\"` 的参数会被改坏）
- CLI 新增 `-pwd -`：从标准输入读密码（真控制台逐字符读、回显 `*`；重定向时读一行），密码不再进 argv / 进程列表
- 账号名限定 `[A-Za-z0-9_.-]` 且必须以英文字母开头（中文名在 SMB 认证/凭据缓存里不稳）
- `Nat.Create` 同时设置 `UF_PASSWD_CANT_CHANGE`，与「用户不能改密码」的说明一致
- `Nat.LsaRights` 里 `MakeRight` 的 `StringToHGlobalUni` 缓冲在 finally 里释放
- 防火墙规则存在性改为以 `netsh` 退出码为准（rc==0 才算存在），不再靠输出里猜 `----`

### 功能
- 防火墙组名候选扩到简中/繁中/英/日/德/法，别在非简中系统上只打警告
- `Fixes.ClientSide` 改用 `OsInfo.ClientServices()` 矩阵；`Fixes.Sharing` 改用 `OsInfo.HostServices()`，删掉硬编码，README 的「按系统矩阵决定服务集」与实现一致
- `MainForm.Report` 的状态文字改走 `BeginInvoke`，不再跨线程直接写控件

### 工程
- 新增 `src/app.ico`（16–256 多尺寸），`build.bat` / `build-net35.bat` 加 `/win32icon`
- 版本号 3.0.1 → 3.0.2


## 3.0.1 — 2026-12-11（源码审查修复版）

**3.0.0 编不过、也起不来，这一版修掉阻断项。** 详见 `REVIEW.md`。

### 编译错误（4 处，实测）
- `Fixes.cs` 第 118 行字符串引号未转义 → 语法错误
- `Sharing.cs` / `Journal.cs` 把 `static readonly` 字段当 `out` 参数（2 处）
- `Journal.cs` 用了 .NET 4.0 才有的 `Guid.TryParse`，改为 `TryGuid()` + `new Guid()`

### 启动阻断
- `MainForm` 在控件未布局时设 `SplitterDistance = 380`，会抛 `InvalidOperationException`，界面弹「程序异常」直接退出 → 改到 `OnShown` 按实际高度计算

### 逻辑错误
- 回滚取「最新账本」时取到的是本次启动刚建的空账本，永远「处理 0 项」 → `Latest()` 跳过无记录文件
- CLI 只 `AttachConsole` 不重开 `CONOUT$`，`-diag` 等输出可能全部丢弃 → 增加 `CreateFile("CONOUT$")` + `Console.SetOut`
- `-cleancreds` 原本只打印凭据列表，并未清理 → 改为真正逐条 `cmdkey /delete`
- `IPAddress.TryParse` 会把 `192.168.1` 当成合法地址 → 改严格四段 0–255 校验

### 功能补全
- 一键修复新增第一步「客户端服务」（LanmanWorkstation / lmhosts / Dnscache）：只用别人共享、自己不共享的机器也需要这一项

### 工程
- 新增 `AssemblyInfo.cs`（产品名 / 版本 / MIT），`build-net35.bat` 同步文件列表
- 版本号 3.0.0 → 3.0.1

### 仍未验证
- 未在 Windows 实机运行；仅验证「编译通过（Roslyn + .NET 3.5 参考程序集）+ 关键逻辑字符串已进入 exe」

## 3.0.0 — 2026-12-11

**重写，不是改版。** 主要变化：

### 三系统分离适配
- 启动即识别 Win7 / Win8 / 8.1 / 10 / 11（含 24H2，build ≥ 26100），按系统矩阵决定服务集、来宾策略、SMB1 处置方式与提示。
- Win11 24H2 出现「SMB 强制签名」兼容提示；Win7 出现 SMB1 提示；Win8.1 起才处理签名注册表。
- 网络位置只改「当前已连接」的网络，不再批量改写历史 Wi-Fi 记录。

### 安全
- 账号密码改用 NetAPI（`NetUserAdd`/`NetUserSetInfo`）传递，不再出现在命令行/进程列表。
- Everyone 写权限、允许 Guest、启用 SMB1、24H2 关签名、删除共享——全部二次确认。
- 防火墙端口规则改为 `profile=private,domain`，不再对所有网络开放 445。

### 功能
- 一键修复（发现 + 共享，按系统补充 SMB1/签名）。
- 单项修复：网络发现、文件共享、来宾开关、SMB1、签名、NetBIOS。
- 共享管理：新建（账号模式/Everyone、只读）、删除、列表、访问地址提示。
- 账号：创建/改密/禁本地登录/归组，只删本工具创建的账号。
- 网络：静态 IP/DHCP 切换、凭据缓存清理。
- 诊断 24 项 + 四列 UI 表格 + 可导出报告 + 错误码人话解释。
- 账本回滚覆盖 REG/SVC/FW/GROUP/SHARE/USER/IP/PROFILE/NETBIOS/GUEST/FEATURE。

### CLI
- `-diag`、`-fix <target>`、`-share`、`-delshare`、`-shares`、`-cleancreds`、`-rollback [-deleteaccounts]`，带退出码。

### 构建
- 仅需系统自带 `csc.exe`（.NET 4.0 优先，3.5 可退），新增 `app.manifest`（asInvoker + 三系统 supportedOS + dpiAware）。

### 未验证
- 源码在 macOS 编写，未在 Windows 上编译/实机测试；首次构建若报错请反馈。

## 2.0.0
- 上一版：单文件、PowerShell/CMD 混合实现，逻辑未按系统区分。

## 1.x
- 初版：批处理 + 注册表片段。
