# SignalLab

SignalLab 是一款面向控制工程与实验数据分析的 Windows 桌面工具。导入 CSV、TSV 或 TXT 后，可以联动查看多路信号、划分任务阶段、计算新数据，并批量导出适合论文和报告的图表。

**Windows x64** · **.NET Framework 4.8** · **中文界面** · **本地运行**

[下载 Windows x64 便携版](https://github.com/ylm1379239710/SignalLab/releases/latest/download/SignalLab-Windows-x64.zip) · [版本记录](https://github.com/ylm1379239710/SignalLab/releases) · [使用说明](Analysis/Resources/使用说明.txt)

![SignalLab 示例工作区，上方对照目标速度与实测速度，下方同步展示跟踪误差和累计位移](docs/SignalLab.png)

## 快速开始

1. 下载 [SignalLab-Windows-x64.zip](https://github.com/ylm1379239710/SignalLab/releases/latest/download/SignalLab-Windows-x64.zip)，将整个压缩包解压到固定目录，双击 `SignalLab.exe`。如果下载的是仓库源码，请先[从源码构建](#从源码构建)。
2. 在首页点击 **试用示例**。已有工作区时，从 **打开数据 ▾ → 打开示例** 进入。示例包含 60 秒的速度跟踪数据，采样频率为 10 Hz。
3. 按住 `Shift` 在曲线上单击两次，放置两条游标。打开图表右上角的 **读数**，查看各曲线在这两个时刻的值。
4. 按 `Ctrl+I` 比较区间统计，按 `Ctrl+E` 导出当前图，按 `Ctrl+S` 将本次分析保存为一个工程。

想直接查看带游标和标注的成品，可以打开 [巡航分析示例.csvproj](Analysis/Resources/巡航分析示例.csvproj)。修改后按 `F12` 另存一份。

## 示例 · 找出两段巡航并改变速度符号

假设试验中有两段巡航。你希望第一段保留实测速度，第二段取反，其余时间输出零。示例工程已经配置了分段规则，可以直接从第 2 步开始。

### 1. 检查巡航区间

打开 **任务分段 → 管理分段**，选中“巡航”并点击 **修改规则**。规则为目标速度大于或等于 11，且连续满足至少 3 秒。示例中识别出的两个区间分别为 **7.6–21.4 秒**和 **37.6–51.4 秒**。

分段会生成同名的编号列。区间外为 0，两个区间依次编号为 1 和 2。切换“按时间”“按条件”和“自定义条件”时，窗口会保留已经填写的内容。预览和保存只使用当前选中的方式。

<details>
<summary>查看分段规则和区间预览</summary>

![分段规则预览，两个巡航区间各包含 139 个样本](docs/stages.png)

</details>

### 2. 用界面设置三种输出

在 **数据处理 ▾ → Excel 函数** 中选择 **SWITCH 状态映射**，将状态列设为“巡航”，状态数量设为 3。

| 巡航编号 | 含义 | 对应输出 |
| --- | --- | --- |
| 0 | 巡航区间外 | 固定值 0 |
| 1 | 第一次巡航 | 速度 × 1 |
| 2 | 第二次巡航 | 速度 × −1 |

将“其他状态”设为固定值 0，给新列起名“带方向速度”。确认预览中第一段为正、第二段为负，再点击 **应用计算**。原始速度列会保留。

![SignalLab 中使用 SWITCH 配置状态和速度系数，右侧预览正负两段速度](docs/switch.png)

使用公式编辑器时，等价写法为 `=SWITCH([巡航],0,0,1,[速度],2,-[速度],0)`。状态缺失的样本会留空。

### 3. 比较两段结果并出图

按 `Ctrl+I`，选择 **分阶段对比**，比较两段的均值、均方根和极值。双击 Y 轴调整名称与显示单位，双击游标添加标注。用 **导出 ▾ → 全部图表与阶段** 按相同尺寸输出各段图表。

分段和计算可以分别撤销。撤销分段时，已被计算引用的编号列会保留。一般计算作用于整列数据，切换查看阶段不会让积分在阶段起点自动清零。

## 功能概览

| 工作 | 支持的操作 |
| --- | --- |
| 导入数据 | 自动识别分隔符和表头，预览分列，支持 UTF-8、GBK、UTF-16，也可以粘贴从 Excel 复制的表格 |
| 配置时间轴 | 使用数值时间、日期时间、分开的年月日时分秒、额外的小数秒列或样本序号 |
| 浏览信号 | 拖放创建和叠加曲线，自由布局，时序图与 XY 图，联动缩放、回放、多游标读数及差值 |
| 处理数据 | 79 个常用 Excel 数值函数，移动平均、中值、低通、高通、带通、微积分、限幅、死区和角度展开 |
| 分析控制性能 | 跟踪误差、阶跃响应、离线 PID 输出、RMSE、IAE、ISE、ITAE 和 ITSE |
| 制作图表 | 调整图例、字体、网格疏密、颜色、线型、线宽和标注位置，导出 PNG、JPEG、TIFF、SVG、EMF |
| 复用分析 | 保存独立工程或 JSON 模板，用同一套计算、分段和出图设置批处理多份数据 |

位图可按像素或物理尺寸设置大小和 DPI。SVG 和 EMF 保留矢量曲线。准备在 Word 中排版时，可直接按目标栏宽导出 EMF。

## 导入自己的数据

拖入文件或按 `Ctrl+O`。第一行建议填写列名，后续每行一个采样点。空格分隔的 TXT 可以写成下面这样。

```text
年 月 日 时 分 秒 毫秒 目标速度 速度
2026 12 18 23 59 59 900 12 11.8
2026 12 19 00 00 00 000 12 12.1
2026 12 19 00 00 00 100 12 12.0
```

- 预览分列有误时，选择 **打开数据 ▾ → 指定分隔符和时间列**，手动指定表头行、分隔符和时间列。
- 时间需要严格递增。出现重复时刻时，先检查毫秒列。没有时间信息时可用样本序号。
- 连续空格会合并成一个分隔符。用 `NaN` 表示缺失的数值，避免后面的列错位。
- 在 Excel 中复制含表头的区域，再到主窗口按 `Ctrl+V`。剪贴板导入读取文本值，工作表公式和格式不会随之导入。

可用 [时间分列示例](Analysis/Resources/时间分列示例.csv) 和 [空格分隔示例](Analysis/Resources/空格分隔示例.txt) 检查导入效果。

## 保存和迁移

| 目的 | 操作 | 保存内容 |
| --- | --- | --- |
| 下次接着分析 | 默认自动保存，或按 `Ctrl+Shift+S` | 本机工作区、图表布局、计算结果、游标和任务分段 |
| 换电脑或保留多份分析 | `Ctrl+S` 保存工程，`F12` 另存 | 单个 `.csvproj` 文件，包含已导入数据和分析状态 |
| 对另一份数据重复分析 | `Ctrl+Alt+S` 保存模板 | JSON 分析配置，使用时需提供匹配的数据列 |

本机缓存位于 `%LOCALAPPDATA%\SignalLab\Workspace`，默认每 5 秒检查一次变化。自动保存不会覆盖手动保存的工程。首次启动时，如果新工作区尚不存在，SignalLab 会复制旧版工作区并保留原缓存。升级前请先保存工程并关闭旧窗口。新版可以打开旧工程，如需继续在旧版使用原文件，请先按 `F12` 另存。

**分享工程前请检查数据。** 工程文件未经加密，可能包含原始文件名和可撤销删除的信号。仅分享出图样式和处理步骤时，可以使用模板。

## 检查更新

从 v1.1.0 开始，SignalLab 启动后会在后台检查本仓库的最新正式版。通过 **帮助 → 启动时自动检查更新** 可以关闭或重新开启，设置对当前 Windows 用户生效。关闭后仍可使用 **帮助 → 检查更新**，或按 `Ctrl+K` 搜索“更新”。检查时会向 GitHub 发送当前软件版本，不上传数据、工程或文件路径。离线时仍可分析数据。

1. 发现新版后，确认下载 Windows x64 便携包。程序会核对文件大小、GitHub 发布的 SHA-256 和程序版本。
2. 确认安装后，程序先保存当前工作区，再替换主程序并重启。关闭自动保存时，请按提示将数据保存为工程。若还要保留 `Alt+←` 可切回的上一份分析，安装前请先把它单独存为工程。
3. 原程序保留为 `SignalLab.exe.bak`。如果 Windows 无法启动新进程，程序会尝试恢复旧版。手动恢复时，请先关闭所有窗口，再将新版移到其他目录，把备份改回 `SignalLab.exe`。

自动更新只替换主程序，保留本地示例、说明和工程。**v1.0.0 用户首次升级**、安装目录只读或需要新版配套文件时，请从 [GitHub Releases](https://github.com/ylm1379239710/SignalLab/releases/latest) 下载 `SignalLab-Windows-x64.zip`，完整解压到可写的新目录后运行。

## 从源码构建

在 Windows x64 上使用 .NET Framework 4.8 和 PowerShell。脚本调用系统自带的 C# 编译器。以下命令从仓库根目录执行。

```powershell
.\Analysis\build.ps1
```

程序输出到 `SignalLab\SignalLab.exe`。构建脚本会将 `Analysis\Resources` 中的示例和使用说明复制到程序目录。自己的工程建议保存在单独的数据目录。

### 运行自动化测试

测试会在 Windows 桌面上短暂打开窗口，使用示例数据和独立的测试目录。

```powershell
$run = Join-Path 'test-output' ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$app = Start-Process -FilePath .\SignalLab\SignalLab.exe -WorkingDirectory $PWD.Path -ArgumentList "--test $run" -WindowStyle Hidden -PassThru -Wait
if ($app.ExitCode -ne 0) { throw (Get-Content "$run\error.txt" -Raw -Encoding UTF8) }
Get-Content "$run\PASS.txt"
```

### 打包 Windows 便携版

构建完成后，用 Python 3 运行打包脚本。它只收录程序、配套示例和说明文件，并校验压缩包中的内容。

```powershell
python .\Analysis\package-signallab.py
```

发布文件为 `SignalLab-Windows-x64.zip`。运行桌面程序无需安装 Python。

## 更多资料

- [完整使用说明](Analysis/Resources/使用说明.txt)
- [函数示例](Analysis/Resources/函数示例.txt)
- [游标标注模板](Analysis/Resources/游标标注示例.json)
- [自由布局模板](Analysis/Resources/自由视图示例.json)
