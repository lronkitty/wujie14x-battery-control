# Third-party notices · 第三方声明

## Research and implementation credits · 研究与实现署名

- **w568w** identified the charge-limit gate issue and published the workaround and Linux test script that informed this Windows implementation. The ACPI reverse-engineering notes also informed the OEM access path. w568w 发现充电上限门控问题并发表修复方案和 Linux 验证脚本，Windows 版本沿用其修复原理，并参考了其 ACPI 逆向记录。项目未分发原 Bash 脚本。 [Original fix and script](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [ACPI notes](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396)
- **minortex** documented the firmware’s charge-limit logic and persistence path in `ec_reverse`. The `mech-forza-control` CLI reference helped cross-check the live threshold and distinguish stock behavior from the modified firmware’s hysteresis support. 固件上限和保存路径参考 `ec_reverse`，并用 `mech-forza-control` 的文档交叉核对实时上限及改版固件的迟滞行为。 [EC firmware analysis](https://github.com/minortex/ec_reverse/blob/ef88b03b245f06d15cb851ab97d175e7fcdf51b3/docs/05-calibration-and-limits.md) · [Charge-limit CLI reference](https://github.com/minortex/mech-forza-control/blob/2b39842de4199ea0d809bed37e240ddcac82cc43/docs/cli-reference.md)

## Adapted code and bundled components · 改编代码与随包组件

- The OEM EC transport adapts the `OemEc` code from lronkitty’s `wujie14x-fan-curves`. This code is covered by the original MIT notice retained in [LICENSE](LICENSE). OEM EC 通信代码改编自该项目的 `OemEc`，保留原始 MIT 许可和版权。 [Upstream source](https://github.com/lronkitty/wujie14x-fan-curves/blob/f532cc714af3e1987d181b90214eda73fce172f5/src/Mechrevo14x.CurveControl/Hardware.cs#L154)
- The compiled executables use Microsoft .NET library assemblies, including System.Management 10.0.2. Their MIT license and third-party notices accompany the installer payload. 发布包附有 .NET 库的 MIT 许可与第三方声明。 [License](licenses/DOTNET-LICENSE.txt) · [Notices](licenses/DOTNET-THIRD-PARTY-NOTICES.txt)
- The installer uses Inno Setup and includes Simplified Chinese messages maintained by Zhenghan Yang (Kira). 安装包使用 Inno Setup 及 Zhenghan Yang（Kira）维护的简体中文翻译。 [Inno Setup](https://jrsoftware.org/isinfo.php) · [Pinned translation](https://github.com/jrsoftware/issrc/blob/fa7ef7b755340281c0052f780239d94d4d26438b/Files/Languages/ChineseSimplified.isl)
- The program uses Mechrevo's existing OEM driver. No OEM binaries are included in the download. 下载包不附带 OEM 驱动或固件。
