# 无界 14X 电池充电控制

[English](README.md) · 简体中文

本工具的 Windows 限充修复基于 w568w 提出的无界 14XA 修复方案。固件行为参考了 Minortex 的 EC 分析和充电阈值文档。 [原始修复](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [完整署名和许可](THIRD-PARTY-NOTICES.md)

适用于机械革命无界 14X AMD 8845HS（WUJIE14XA）的一次性 Windows 充电上限工具。GUI 和 CLI 共用一个 EC 后端，复用本机已安装的机械革命 OEM 驱动。开发与测试状态见 [实际测试报告](TEST-REPORT.md)，设备范围见 [兼容性](COMPATIBILITY.md)。

**固件要求**：WUJIE14XA、WUJIE14-GX4HRXL 主板和 Ryzen 7 8845HS，且 BIOS 为 **`N.1.14MRO50`**、EC 为 **2.12**。工具从 Windows SMBIOS 读取实际 EC 版本，版本无法读取或任何一项不匹配时，拒绝全部 EC 读写。GUI 仍显示 Windows 电池信息，CLI 的 `status` 显示检测结果与要求并返回退出码 1。设置、禁用、恢复和登录自动应用均受同一固件检查约束。

## 启动

在 [GitHub Releases](https://github.com/lronkitty/wujie14x-battery-control/releases/latest) 下载安装 ZIP。解压后运行安装程序，或直接使用本地构建出的两个 EXE。 [安装说明](installer/INSTALL.md)

使用 Windows x64、.NET 10 Desktop Runtime，以及由机械革命控制中心安装的 OEM ACPI 驱动。

- 双击 `dist\wujie14x-battery-control.exe`。界面打开时读取状态，在需要时点「重新读取」。
- 首次启动跟随 Windows 显示语言的优先顺序，支持简体中文和英文，无匹配时使用英文。以后读取已保存的选择，可随时在「语言」菜单切换。
- 通过 60%、70%、80%、90%、100% 快捷键或 1–100% 自定义上限生成预览。确认对话框中的原值、目标值及临时操作后才会写入。
- 「禁用限制」和 100% 使用同一原厂编码，保留最近设置的低上限供之后重新启用。「恢复原厂」额外核对本机基线的官方电池模式和门控状态。
- 「关闭窗口后留在系统托盘」默认关闭。登录自动应用默认关闭，可在成功应用一次低上限后启用。登录时只检查一次，EC 已保留上限时直接退出。门控关闭时停止并记录结果，临时平台修复需要再次人工确认。
- 睡眠唤醒与拔插电源后可手动重新读取。两项功能默认关闭时退出程序即可，无需后台服务。

## CLI

在项目根目录的 PowerShell 中执行。

```powershell
.\dist\wujie14x-battery-cli.exe status
.\dist\wujie14x-battery-cli.exe status --json
.\dist\wujie14x-battery-cli.exe language zh-CN
.\dist\wujie14x-battery-cli.exe --lang en status
.\dist\wujie14x-battery-cli.exe plan set 80
.\dist\wujie14x-battery-cli.exe apply <预览显示的快照编号>
.\dist\wujie14x-battery-cli.exe plan enable
.\dist\wujie14x-battery-cli.exe plan disable
.\dist\wujie14x-battery-cli.exe plan factory
.\dist\wujie14x-battery-cli.exe plan recover
.\dist\wujie14x-battery-cli.exe login status
.\dist\wujie14x-battery-cli.exe login off
```

每个 `plan` 命令只读取硬件并保存一份本机快照。预览有效期为 15 分钟，新预览替换旧编号。应用前重新核对设备、EC 字段和供电。变更需要接入稳定的电源、电量至少 10%，且 Windows 电池状态、EC 电量和保护位都通过检查。正在脱离 AC、确认对话框打开过久、或原厂控制中心在预览后变更相关状态时，需要重新预览。

## 配套风扇曲线工具

想查看双风扇转速或编辑风扇曲线，可以使用 **Wujie 14X Fan Curves**。请以该项目自己的固件要求为准。本工具的 Windows EC 通信层也改编自其 C# `OemEc` 封装。 [风扇曲线工具](https://github.com/lronkitty/wujie14x-fan-curves) · [C# EC 通信源码](https://github.com/lronkitty/wujie14x-fan-curves/blob/f532cc714af3e1987d181b90214eda73fce172f5/src/Mechrevo14x.CurveControl/Hardware.cs#L154)

## 恢复

每次变更先把精确原始字节与计划写入 `%LOCALAPPDATA%\wujie14x-battery-control`。恢复记录绑定本机、主板及 BIOS/EC 配置。程序用 `finally` 恢复临时平台状态，独立的中断记录覆盖异常进程退出后的恢复。应用后保留前后读数。若出现中断，请重新接好电源，打开 GUI 的「中断恢复」或运行 `plan recover`，核对预览后确认。若平台状态或上限被外部程序改成了记录之外的值，工具保留现场并停止，以免覆盖外部变化。

「恢复原厂」以本机首次观察到的 `07A6=28`、`07B9[6:0]=00`、`0742.bit2=0` 作为验证目标。用户如果改变了官方电池模式，需先通过官方界面核对模式。工具无法读取隐藏的保存阈值 `087F`，因此恢复范围是可见配置与普通满充行为。恢复行为的实测状态见测试报告。

## 编译

在 Windows 上用 .NET 10 SDK 构建。

```powershell
.\build.ps1
# SDK 安装在其它位置时
.\build.ps1 -Dotnet 'C:\path\to\dotnet.exe'
# 安装 ZIP 另需 Inno Setup 6.5 或更新版本
.\build-installer.ps1 -InnoSetup 'C:\path\to\ISCC.exe'
# 编译后运行固件检查测试，无需访问 EC
.\tests\firmware-gate.ps1
```

`dist` 下生成独立的 GUI 和 CLI 单文件程序及校验和。两份 EXE 复用已安装的 Runtime 和 OEM 驱动。源码分别在 `src/Gui`、`src/Cli` 和 `src/Core`。寄存器定义、证据口径与出处见 [寄存器映射](REGISTER-MAP.md)。OEM 通信代码改编自 MIT 许可的 [wujie14x-fan-curves](https://github.com/lronkitty/wujie14x-fan-curves/tree/f532cc714af3e1987d181b90214eda73fce172f5)，许可见 [LICENSE](LICENSE)。
