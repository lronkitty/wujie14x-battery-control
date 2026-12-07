# EC 兼容性

| 设备与固件 | 工具行为 |
| --- | --- |
| WUJIE14XA / WUJIE14-GX4HRXL / Ryzen 7 8845HS / BIOS `N.1.14MRO50` / EC `2.12` | 提供读取、写入预览和显式确认入口。驱动哈希与实测配置一致，且电池和寄存器通过检查时才允许写入。以 [实际测试报告](TEST-REPORT.md) 核对硬件行为。 |
| EC `2.08` / BIOS `N.1.14MRO19` | 上游提及可能适用。Windows 工具拒绝 EC 读写。 |
| EC `1.32` / BIOS `N.1.13MRO14` / 其它 BIOS、EC、主板或处理器 | 只报告 Windows 电池和固件标识，拒绝访问 EC。 |
| 同模具跨品牌或改版固件 | 未验证。SMBIOS 标识无法独立证明固件未修改。此工具以本机原厂固件为目标。 |

OEM 驱动文件 `%SystemRoot%\System32\drivers\UWACPIDriver.sys` 的核验值是 `E9840521975E9073881A488F9E978A18C93AED44C57FE2382B1D513FD27126E2`。本机签名检查返回 `Valid`。驱动不匹配、服务不可用或设备访问失败时，界面仍可报告 Windows 电池状态，写入入口停止。发布物只包含工具及 .NET 托管依赖。

短暂平台值来自作者的 `07/FF` 分支，仅用于门控尚未启用的操作。应用时要求 AC 在线、Windows 与 EC 电池状态一致、且原厂性能档位、风扇与保护字段满足条件。程序采样相关 EC 功耗镜像，发现变化即退出脉冲并恢复临时平台值。离散采样只能提供采样时刻的证据。 [上游方案](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [平台状态和功耗关系](https://github.com/minortex/ec_reverse/blob/ef88b03b245f06d15cb851ab97d175e7fcdf51b3/docs/06-power-and-fans.md)
