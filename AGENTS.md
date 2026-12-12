# GeekDesk 项目说明

Windows 桌面快速启动工具：WPF + .NET Framework 4.7.2，UI 用 HandyControl 和 XamlFlair，另集成 Everything 搜索、待办提醒、拾色器。整个解决方案只有 `GeekDesk.csproj` 一个项目，旧式 csproj，NuGet 走 `packages.config`。只在 Windows 上构建和运行。

## 构建

- 用 Visual Studio 2017 及以上打开 `GeekDesk.sln`；命令行是 `nuget restore GeekDesk.sln`，然后 `msbuild GeekDesk.sln /t:Build /p:Configuration=Release`。需要完整版 MSBuild 和 .NET Framework 4.7.2 目标包。
- 输出在 `bin\<Configuration>\`。生成后事件会把依赖 DLL 挪进 `lib\` 子目录，运行时靠 `App.config` 里的 `probing privatePath="lib;Plugins\EveryThing\lib"` 加载，拷贝输出时要连 `lib\` 一起带上。
- **新增 `.cs`、`.xaml` 或资源文件必须手动登记到 `GeekDesk.csproj`**（`<Compile>`、`<Page>`、`<Resource>`），没有自动通配。
- 仓库没有 C# 测试工程、lint 配置和 CI。命令行能跑的检查只有团队脚本：`node team/verify.mjs`（团队定义自检）和 `node team/verify.test.mjs`（改过 `team/verify.mjs` 或 `.zcode/` 下的文件后跑一次）。改了 C# 却没法编译时，如实说明没有编译验证。

## 目录

| 路径 | 内容 |
| --- | --- |
| `App.xaml.cs` | 入口：单实例互斥锁、全局异常处理、休眠唤醒后重启 |
| `MainWindow.xaml(.cs)` | 主面板，持有全局状态 `MainWindow.appData` |
| `ViewModel/` | 实际是数据模型：`AppData`、`AppConfig`（设置）、`MenuInfo`/`IconInfo`、`ToDoInfo`、`GradientBGParam`；`Temp/` 是不持久化的静态预设列表 |
| `Constant/` | `Constants`（路径、内嵌默认图片）、各种枚举、`RunTimeStatus`（跨线程共享的 `volatile` 开关） |
| `Control/` | `Windows/` 窗口、`UserControls/` 用户控件、`Other/` 对话框和通知 |
| `Converts/`、`Command/` | 值转换器、`DelegateCommand` |
| `CustomComponent/` | `VirtualizingWrapPanel`、`DraggAnimatedPanel` |
| `Util/` | P/Invoke、图标、窗口、热键、钩子等工具类 |
| `Task/`、`MyThread/` | 定时任务（备份、检查更新、待办提醒）和后台线程 |
| `Plugins/` | `EveryThing`（内置 32/64 位 Everything）、`ShowSeconds` |
| `Resource/` | `Dictionary/`（样式、几何图标）、`Iconfont/`、`Image/` |

## 状态与数据

- 全局状态是静态的 `MainWindow.appData`（`AppData`），主窗口的 `DataContext` 就是它，窗口、控件、工具类和后台线程都直接读写它。没有 IoC 或 MVVM 框架，逻辑大多在 code-behind。
- 用户数据是整个 `AppData` 对象图经 `BinaryFormatter` 序列化后的文件，放在 **exe 同目录**的 `Data`；`bak\`、`logs\`、`plugins\` 也都在 exe 目录下，所以从 `bin\Debug` 运行时用的是那里的数据。
- 每 2 小时检查一次备份，按天存到 `bak\yyyy-MM-dd.bak`，默认保留 7 天（`App.config` 的 `BakDays`）。`Data` 读不出来时自动改用最近一份能用的备份，没有备份就提示并退出。
- **每 set 一次属性就落盘一次**：这些类的 `OnPropertyChanged` 末尾都会调用 `CommonCode.SaveAppData(...)`。`AppConfig` 和 `IconInfo` 提供带 `_NoWrite` 后缀的属性，赋值时不通知也不落盘，批量赋值时用它们。
- 这些类都是 `[Serializable]`，字段布局就是用户的数据格式。默认设置的 `BinaryFormatter` 在读取旧数据时：加字段、删字段、改字段名都不报错，改名或新增的字段静默变成默认值；改字段类型会抛异常，程序会当成数据损坏去回退备份。所以改名、删字段、改类型都会让用户的设置丢失，动手前先想好迁移办法。不参与序列化的字段标 `[field: NonSerialized]`。
- 通知靠字符串：`OnPropertyChanged("属性名")` 没用 `CallerMemberName`，改属性名要同步改字符串和 XAML 绑定。

## 运行与调试

- **单实例**：按互斥锁名 `GeekDesk` 判定，第二个实例通知已有实例显示后退出。已安装版在运行时，新编译的版本启动后会直接退出，弹出来的是旧窗口。把 `Constant/Constants.cs` 里的 `DEV` 改成 `true` 可以并存：互斥锁名变成 `GeekDesk-D`，并且不注册开机自启。
- **异常是静默的**：`App.xaml.cs` 把未处理的 UI 线程异常标成 `Handled`，只写日志，不弹窗。“点了没反应”先看 exe 目录下的 `logs\error.log`；普通日志是 `logs\log.log`。没有日志框架，用 `LogUtil.WriteLog` 和 `LogUtil.WriteErrorLog`。
- 开启 Everything 集成后，启动时会以管理员权限安装或启动 Everything 服务（弹 UAC），再拉起内置的 `plugins/EveryThing/64` 或 `32` 下的 `Everything.exe`。
- 每 12 小时检查一次更新，拿线上 `Update.json` 的 `version` 和 `App.config` 的 `Version` **按字符串比较**，版本号要保证字符串顺序递增（`2.5.10` 会小于 `2.5.9`）。
- 应用是系统级 DPI 感知（`app.manifest` 里 `dpiAware=true`），多显示器混合缩放下的坐标换算出过多次 bug（鼠标跟随、拾色器）。

## 编码

- `.cs` 和 `.xaml` 几乎都是带 BOM 的 UTF-8、CRLF 换行，改现有文件时保持原样。
- 有三个文件是混合编码，不是合法 UTF-8：`Util/IconHelper.cs`、`Util/ListBoxDragDropManager.cs`、`Util/ShellContextMenu.cs`。它们绝大部分是 ASCII，夹杂少量 GBK 编码的行（注释和两条界面提示）。
  - `grep` 会把它们当成二进制跳过，要加 `-a`。
  - 用 Edit 改没问题，它只动目标行并保留该行原有编码；不要整文件重写，也不要顺手转码。
- `Constant/Constants.cs` 有 655 KB（内嵌 base64 图片，单行最长 328 KB），Read 工具打不开整个文件，用 `grep` 或 `cut -c1-220` 分段看。

## 约定

- 注释和界面文案用中文，标识符用英文。UI 优先用 HandyControl 的 `hc:` 控件和 `Resource/Dictionary/CommonStyle.xaml` 里的现有样式（`MyBtnStyle`、`MyTextBoxStyle` 等），几何图标在 `Geometry.xaml`，值转换器放 `Converts/`。
- 版本号以 `App.config` 的 `appSettings/Version` 为准，关于页和更新检查读的都是它；`Update.json` 是线上更新清单，发版时一起改。`Properties/AssemblyInfo.cs` 里的 `2.5.1.5` 没有跟着更新，不要以它为准。
- 提交信息是 gitmoji 加中文说明（`:bug: 修复…`、`:sparkles: 增加…`），版本分支以版本号命名（如 `2.5.15`）。

# Tool
## CodeGraph

In repositories indexed by CodeGraph (a `.codegraph/` directory exists at the repo root), reach for it BEFORE grep/find or reading files when you need to understand or locate code:

* **MCP tool** (when available): `codegraph_explore` answers most code questions in one call — the relevant symbols' verbatim source plus the call paths between them, including dynamic-dispatch hops grep can't follow. Name a file or symbol in the query to read its current line-numbered source. If it's listed but deferred, load it by name via tool search.
* **Shell** (always works): `codegraph explore "<symbol names or question>"` prints the same output.

If there is no `.codegraph/` directory, skip CodeGraph entirely — indexing is the user's decision.
