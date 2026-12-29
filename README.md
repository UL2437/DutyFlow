![值日轮班 · DutyFlow](Preview/DutyFlow-banner.png)

# 值日轮班 · DutyFlow

把花名册粘贴进 ClassIsland，填好每天人数和起始日，值日生就能每天自动轮换。默认周日休息，放假顺延，补课照常排班。

[下载正式版](https://github.com/UL2437/DutyFlow/releases/latest/download/DutyFlow.cipx) · [使用说明](DutyFlow/README.md) · [开源许可](LICENSE)

| 值日索引 · 选人后对照新旧安排 | 主界面 · 今天和下次分别调字号 |
| --- | --- |
| ![值日索引和七天安排](Preview/week.png) | ![独立字号与实时预览](Preview/widget.png) |

### 编辑名单

![左侧粘贴姓名，右侧核对序号并调整轮换顺序](Preview/roster.png)

### 日期和节假日

| 月历 · 直接看每天的值日生 | 节假日 · 对照农历勾选放假日期 |
| --- | --- |
| ![日期格内显示当天名单和休息日](Preview/calendar.png) | ![节假日与农历](Preview/holidays.png) |

### 日常使用

- 想从第 15 位开始轮换，在「每日轮换」选日期、填 15，或直接按姓名选人。核对新旧安排后点「保存索引」。全班只有一个日期索引，新设置会替换旧索引。
- 只想换一天人选，在「日期」设置临时值日。例如 2 月 4 日临时改由林小雨和赵一负责，原定的沈清和周远就顺延至 2 月 5 日。
- 在「编辑名单」里粘贴 Excel 姓名列，或导入 XLSX、TXT、CSV、TSV 文件。重名会保留并提示。
- 在组件布局中添加「今日值日生」，在「独立字号」里可以分别设置今天和下次的标题、日期、姓名、序号、分隔符和临时标记。休息提示、状态提示也能独立设置。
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
