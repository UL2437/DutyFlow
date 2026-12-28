# 值日轮班 · DutyFlow

给 ClassIsland 2.1.0.1 的每日值日插件。粘贴姓名、设置每天人数、选定起始日即可循环轮班。需要临时调整时，输入当天第一位同学的名单序号，后续按新位置继续排。

[使用说明](DutyFlow/README.md) · [发行版](https://github.com/UL2437/DutyFlow/releases) · [开源许可](LICENSE)

| 每日排班 | 休息与补课 |
| --- | --- |
| ![值日索引和七天预览](Preview/weekly.png) | ![金色为休息日，补课日照常轮换](Preview/page1.png) |

- 支持粘贴或导入 XLSX、TXT、CSV、TSV。重名保留并提示。
- 默认周日休息。可调整每周规则，按学校实际安排勾选 2026、2027 年假期，或在月历指定其他日期。
- 提供「今日值日生」组件和可自定义多个时间的 ClassIsland 提醒。配置和备份均保存在本地。

## 主界面组件

每个组件可以单独设置显示内容、字号、高亮、标题和分隔符。支持同时预告下次值日、显示名单序号、模拟休息日和恢复默认。设置只影响显示，不改变轮换和提醒。

![组件设置实时预览](Preview/widget.png)

## 构建和测试

安装 .NET 8 SDK 和 PowerShell 7，在仓库根目录运行以下命令。

~~~sh
dotnet run --project Tests/Tests.csproj -c Release
dotnet build DutyFlow/DutyFlow.csproj -c Release -p:CreateCipx=true
~~~

输出为 DutyFlow/cipx/DutyFlow.cipx 和 checksums.md。已在 Windows x64 的 ClassIsland 2.1.0.1 中测试。截图均为演示名单。

## 许可

Copyright © 2026 UL2437。源码与插件采用 GPL-3.0-only。ClassIsland 由其项目维护者独立维护。
