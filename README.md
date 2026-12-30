# 滴答待办（TickTickLite）

滴答清单风格的 Windows 原生待办应用，使用 **C# / .NET 10 / WinUI 3（Windows App SDK 1.8）** 和 **SQLite** 构建。界面清爽、本地离线，不依赖 Electron、WebView 或在线账号。

![总结视图](docs/screenshots/summary.png)

## 下载与安装

从 GitHub Releases 下载最新版：[滴答待办 Releases](https://github.com/sxhlinux/dita_todo/releases/latest)

当前版本 **v1.7.0**，安装包为单个约 59 MB 的 exe：

- 自包含 .NET 10 运行时、Windows App SDK / WinUI 3 和 SQLite，无需预装任何运行库。
- 按当前用户安装到 `%LOCALAPPDATA%\Programs\TickTickLite`，不需要管理员权限。
- 自动创建开始菜单快捷方式和桌面快捷方式，并注册到 Windows「设置 → 应用 → 安装的应用」。
- 系统要求：Windows 10 1809 及以上 / Windows 11，x64。
- 安装包未做商业代码签名，首次运行若出现 SmartScreen 提示，请选择「更多信息 → 仍要运行」。

卸载不会删除任务数据。任务保存在本机 SQLite 数据库 `%LOCALAPPDATA%\TickTickLite\tasks.db`，退出应用后复制该文件即可备份。

## 功能

### 视图

- **今天**：显示今天到期和已逾期的未完成任务，逾期项以红色提示。
- **日历**：6 周月历网格与当日议程；彩色圆点标记每天的任务，可直接在议程中完成、恢复或编辑任务。
- **看板**：待办 / 进行中 / 已完成三列，支持拖拽改变进展、每列独立排序和组合筛选。
- **全部**：所有未完成任务，有截止日期的优先，同一天内高优先级在前。
- **总结**：按指定时间范围统计每天新建与完成的任务数，并用双折线图展示趋势。

为保持界面清爽，侧栏导航、今日进度、列表/日历/看板表头均不显示任务数量；只有总结视图展示统计数字。

### 每日一诗

- 主界面标题区域右侧显示「每日一诗」，包含诗题、朝代、作者和诗句；在今天、日历、看板、全部和总结视图中都会显示。
- 诗库随应用内置，完全离线，不需要联网或额外下载。
- 按本地日期每天固定一首：同一天内始终是同一首，跨天后自动换成下一首；内置 66 首经典古诗循环展示。

### 总结视图

- 默认统计近 7 天，支持起止日期选择和「近7天 / 近30天 / 本月」预设。
- 蓝色虚线表示每天新建的任务，绿色实线表示每天完成的任务。
- 新建数按 `created_at` 的本地日期统计；重复任务自动生成的下一次待办不计入新建数。
- 完成数按 `completed_at` 的本地日期统计，包含普通任务和重复任务的每一次完成打卡。
- 支持按标签筛选，顶部总数与折线图只统计带该标签的任务。

### 重复任务与习惯打卡

- 支持 **每天 / 工作日 / 周末 / 每周 / 每月** 五种周期；未指定到期日时默认安排今天。
- 完成一次重复任务后，本次完成作为历史记录保留，同时自动生成同一系列的下一次待办，并复制标题、备注、优先级、提醒设置、标签和重复规则。
- 同一重复系列只保留一个活动待办。取消完成某次打卡时，会自动移除它生成的下一次活动待办，并恢复本次为未完成。
- 列表、日历议程和看板卡片均显示循环标识与周期。

### 任务标签与标签库

- 每个任务可添加多个标签，最多 8 个，单个标签最长 20 个字符。
- 新建任务时，在快速添加栏的标签下拉菜单中勾选标签；编辑任务弹窗同样使用下拉菜单，支持同时选择多个标签。
- 标签下拉菜单的选项来自标签库。点击快速添加栏旁的「管理标签」打开标签库：
  - 首次初始化内置「工作 / 学习 / 生活 / 健康」四个预设标签，并明确标记「预设」或「自定义」。
  - 可在标签库输入框中添加任意自定义标签；预设标签和自定义标签都可以删除。
  - 删除前会二次确认；确认后从所有任务（含已完成历史与下一次重复待办）、标签下拉菜单和所有筛选项中移除，重启后不会恢复。
  - 仅从任务上移除标签不会删除标签库中的定义；需要彻底删除请到「管理标签」。
- **按标签过滤**：总结页、看板、今天/全部列表、日历均支持；选择「全部标签」取消过滤。
  - 看板标签筛选可与到期、优先级、创建时间、搜索组合，「重置」会一并清除。
  - 看板搜索同时匹配标题、备注和标签，输入 `工作` 或 `#工作` 均可命中。
  - 今天/全部与日历的标签筛选栏仅在任务带标签时显示。

### 看板

- 默认筛选「今天到期」；可按到期时间、优先级、创建时间和标签组合筛选。
- 每列独立排序：创建时间、优先级或手动。手动模式支持 ↑ / ↓ 按钮和列内拖拽，顺序重启后保留。
- 卡片支持拖到其他列改变进展；待办可移到进行中，进行中可退回待办。
- 在看板新增任务默认到期今天并进入待办列末尾。

### 到期提醒

- 有截止日期的未完成任务默认在到期日当天 09:00 提醒；可在编辑弹窗中关闭或修改时间。
- 到点后在右下角显示应用内提醒卡片，并尽力发送 Windows 系统通知；系统通知不可用时自动降级为应用内提醒。
- 每个提醒只触发一次；修改截止日期或提醒设置后按新计划重新提醒。

### 其他

- 顶部快速添加支持今天、明天、其他日期、四档优先级、重复周期和标签下拉多选。
- 编辑任务可修改标题、备注、截止日期、优先级、重复、标签（下拉多选）和提醒设置。
- 双击今天/全部列表中的任务、日历议程中的任务、看板卡片或到期提醒条目，可打开任务详情直接编辑；卡片上的铅笔按钮仍然可用。
- 删除任务后 6 秒内可撤销。
- 每次操作立即写入 SQLite，重启后自动恢复。

## 界面预览

| 今天 | 日历 |
| --- | --- |
| ![今天视图](docs/screenshots/today.png) | ![日历视图](docs/screenshots/calendar.png) |

| 看板（全部日期 + 标签筛选） | 编辑任务 |
| --- | --- |
| ![看板视图](docs/screenshots/kanban-all.png) | ![编辑任务对话框](docs/screenshots/edit-dialog.png) |

![管理标签](docs/screenshots/manage-tags.png)

![新建任务时从下拉菜单中选择标签](docs/screenshots/tag-dropdown.png)

## 技术栈

| 部分 | 选型 |
| --- | --- |
| 语言 / 运行时 | C# / .NET 10 |
| UI 框架 | WinUI 3，Windows App SDK 1.8，非打包桌面应用 |
| 数据存储 | SQLite 3，`Microsoft.Data.Sqlite` 10.0.16 |
| 安装程序 | NSIS 3.13，简体中文界面，LZMA 固实压缩 |

## 数据存储

数据库位于 `%LOCALAPPDATA%\TickTickLite\tasks.db`，由 [TaskStore.cs](Services/TaskStore.cs) 管理，当前结构版本为 `user_version = 5`。

- `tasks` 表保存任务；`tags` 列保存 JSON 数组形式的任务标签。
- `app_meta` 表保存看板每列排序偏好、旧版 JSON 迁移标记和标签库 `tag_catalog`。
- 每次增删改都在单个 SQLite 事务中提交。
- 旧版本数据库首次启动会自动补齐新增列，不丢失已有任务；从 v1.0/v1.1 的 `tasks.json` 迁移时原文件会保留为备份。
- 损坏的数据库会被重命名为 `tasks.corrupt-时间.db` 保留，并重建空库。
- 应用不联网、不上传数据。

## 从源码构建

需要 .NET 10 SDK（使用 10.0.405 验证）和可访问 NuGet 的网络，无需 Visual Studio。

```powershell
cd ticktick-lite
dotnet restore
dotnet publish TickTickLite.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -o ..\dist\TickTickLite-win-x64
```

发布完成后可直接运行 `dist\TickTickLite-win-x64\TickTickLite.exe`。

生成单文件安装包需要 NSIS 3.13 的 `makensis.exe`：

```powershell
cd ticktick-lite
makensis installer\TickTickLite.nsi
```

输出文件为 `dist\TickTickLite-Setup-1.7.0.exe`。工程已在 `TickTickLite.csproj` 中配置自动复制 WinUI 的 XAML 编译产物，无需手动处理。

调试构建：

```powershell
dotnet build TickTickLite.csproj -c Debug -p:Platform=x64 -r win-x64 --self-contained true
.\bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\TickTickLite.exe
```

开发或测试时可将环境变量 `TICKTICK_LITE_DATA_DIR` 指向独立目录，避免读写正式数据。

## 项目结构

```text
ticktick-lite/
├─ TickTickLite.csproj        # 工程、依赖与发布配置
├─ app.manifest               # DPI 感知与系统兼容性
├─ App.xaml / App.xaml.cs     # 应用入口、主题与资源
├─ MainWindow.xaml            # 主界面与各视图
├─ MainWindow.xaml.cs         # 交互、筛选、图表、标签库与重复任务逻辑
├─ Models/TodoItem.cs         # 任务模型
├─ Models/TagDefinition.cs    # 标签库条目
├─ Services/DailyPoem.cs      # 每日一诗：内置古诗与按日期选诗
├─ Services/TaskStore.cs      # SQLite 读写与升级迁移
├─ Services/ReminderNotifier.cs # Windows 系统通知
├─ Assets/                    # 应用图标
├─ installer/TickTickLite.nsi # NSIS 安装包脚本
├─ docs/screenshots/          # 界面截图
└─ tools/make_icon.py         # 图标生成脚本
```

## 当前范围

这是一个有意保持简单的单机版：

- 不含账号登录、云同步、子任务、番茄钟、多清单分组。
- 重复任务提供五种固定周期，不含自定义 Cron、按次数或日期结束重复、连续打卡天数统计。
- 看板固定为三列，不含自定义列。
- 每个任务最多 8 个标签，通过下拉菜单多选；标签的新增与删除统一在「管理标签」中完成；筛选按单个标签进行，不含标签层级、标签重命名或自动规则。
- 总结按天统计新建与完成数量，不含按小时或按月聚合。
- 每日一诗使用内置的 66 首经典古诗按日期轮换，不含在线诗词库、收藏或手动换诗。
- 到期提醒提供应用内提醒卡片和尽力而为的系统通知，不含「稍后提醒」。
