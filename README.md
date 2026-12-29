![值日轮班 · DutyFlow](Preview/DutyFlow-banner.png)

# 值日轮班 · DutyFlow

把花名册粘贴进 ClassIsland，填好每天人数和起始日，值日生就能每天自动轮换。默认周日休息，放假顺延，补课照常排班。

[下载正式版](https://github.com/UL2437/DutyFlow/releases/latest/download/DutyFlow.cipx) · [使用说明](DutyFlow/README.md) · [开源许可](LICENSE)

| 每日轮换 · 直接指定从第几位开始 | 主界面 · 同时预告下次值日 |
| --- | --- |
| ![值日索引和七天安排](Preview/weekly.png) | ![组件样式与实时预览](Preview/widget.png) |

### 1.4.0.0 功能预览

| 日期 · 查看当日名单或安排临时值日 | 节假日 · 对照农历勾选放假日期 |
| --- | --- |
| ![日期页显示临时名单和顺延后的值日生](Preview/calendar.png) | ![节假日与农历](Preview/holidays.png) |

例如，2 月 4 日原来轮到沈清和周远，临时改由林小雨和赵一负责。沈清和周远便排到 2 月 5 日。遇到连续放假，下一组继续顺延。

### 日常使用

- 从 Excel 复制姓名列，或导入 XLSX、TXT、CSV、TSV 文件。重名会保留并提示。
- 在组件布局中添加「今日值日生」，可单独调整标题、字号、高亮和名单序号。
- 设定多个提醒时间。班级名单只保存在本机，截图均使用演示姓名。

## 构建和测试

安装 .NET 8 SDK 和 PowerShell 7，在仓库根目录运行以下命令。

~~~sh
dotnet run --project Tests/Tests.csproj -c Release
dotnet build DutyFlow/DutyFlow.csproj -c Release -p:CreateCipx=true
~~~

输出为 DutyFlow/cipx/DutyFlow.cipx 和 checksums.md。已在 Windows x64 的 ClassIsland 2.1.0.1 中测试。截图均为演示名单。

## 许可

Copyright © 2026 UL2437。源码与插件采用 GPL-3.0-only。ClassIsland 由其项目维护者独立维护。
