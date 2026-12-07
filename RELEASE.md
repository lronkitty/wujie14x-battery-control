# Wujie 14X Battery Control v1.0.1

## English

- The required firmware is **EC 2.12 with BIOS `N.1.14MRO50`** on the WUJIE14XA with the WUJIE14-GX4HRXL board and Ryzen 7 8845HS. The GUI and CLI show the detected and required profile when EC access is refused. An unknown EC version also blocks access. Enabling sign-in auto-apply now checks the same profile.
- The documentation links to our companion tool for editing fan curves and viewing fan speeds. [Wujie 14X Fan Curves](https://github.com/lronkitty/wujie14x-fan-curves)

## 简体中文

- 固件要求为 **EC 2.12 和 BIOS `N.1.14MRO50`**，适用于 WUJIE14XA、WUJIE14-GX4HRXL 主板及 Ryzen 7 8845HS。版本无法读取或配置不匹配时，程序会拒绝 EC 访问，并显示检测结果与所需配置。启用登录自动应用时也会先核对同一配置。
- 文档新增配套风扇曲线工具，可在该项目支持的配置上编辑曲线并查看转速。 [Wujie 14X Fan Curves](https://github.com/lronkitty/wujie14x-fan-curves)

---

# Wujie 14X Battery Control v1.0.0

## English

- First public release of the standalone Windows x64 GUI and CLI for Mechrevo WUJIE14XA, Ryzen 7 8845HS, BIOS `N.1.14MRO50`, EC `2.12`.
- On first launch, the app checks the Windows display language preference list and chooses English or Simplified Chinese. If neither matches, it uses English. It saves the result and uses your saved choice at subsequent launches. Change it with **Language** in the GUI or `language en` / `language zh-CN` in the CLI.
- A 90% trial at 96% state of charge stopped charging on AC, from 24.04 W to 0 W. The setting survived AC unplug and reconnect, Modern Standby, and a Windows restart with sign-in auto-apply off. The hardware report records what still needs verification.

Extract the Windows x64 installer ZIP and run Setup. The package includes a SHA-256 checklist, a verification script, and the public certificate for its self-signed signature. Setup runs for the current user and requires the existing OEM ACPI driver and .NET 10 Desktop Runtime. [Installation guide](https://github.com/lronkitty/wujie14x-battery-control/blob/v1.0.0/installer/INSTALL.md) · [Hardware test report](https://github.com/lronkitty/wujie14x-battery-control/blob/v1.0.0/TEST-REPORT.md)

The Windows port is based on w568w’s original fix. Its C# transport adapts the MIT-licensed `OemEc` from lronkitty’s `wujie14x-fan-curves`. The underlying OEM driver interface was publicly demonstrated earlier by minortex in `mech-forza-control`. [Original fix](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [Earlier Windows implementation](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py) · [Credits and licenses](https://github.com/lronkitty/wujie14x-battery-control/blob/main/THIRD-PARTY-NOTICES.md)

## 简体中文

- 面向机械革命 WUJIE14XA、Ryzen 7 8845HS、BIOS `N.1.14MRO50`／EC `2.12` 的首个公开 Windows x64 GUI 和 CLI。
- 首次启动按 Windows 显示语言的优先顺序选择简体中文或英文，找不到受支持的语言时使用英文。首次选择和之后的手动选择都会保存，下次启动直接读取。可以在 GUI 的「语言」菜单切换，也可以用 CLI 的 `language en` 或 `language zh-CN`。
- 90% 实机试验中，电量 96% 且接电时的充电功率从 24.04 W 降到 0 W。关闭登录自动应用后，拔插电源、现代待机唤醒和 Windows 重启均保留了该上限。其余测试状态见报告。

解压 Windows x64 安装 ZIP 后运行安装程序。ZIP 附有 SHA-256 校验和、校验脚本及自签名所用的公钥证书。安装范围是当前用户，需要已安装的 OEM ACPI 驱动和 .NET 10 桌面运行时。[安装说明](https://github.com/lronkitty/wujie14x-battery-control/blob/v1.0.0/installer/INSTALL.md) · [实际测试报告](https://github.com/lronkitty/wujie14x-battery-control/blob/v1.0.0/TEST-REPORT.md)

Windows 移植基于 w568w 的原始修复方案。C# 通信层改编自 lronkitty 的 `wujie14x-fan-curves` 中 MIT 许可的 `OemEc`。底层是原厂驱动接口，minortex 更早已在 `mech-forza-control` 中公开实现。 [原始修复](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [早期 Windows 实现](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py) · [完整署名和许可](https://github.com/lronkitty/wujie14x-battery-control/blob/main/THIRD-PARTY-NOTICES.md)
