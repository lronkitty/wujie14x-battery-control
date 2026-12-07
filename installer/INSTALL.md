# Windows x64 installation · 安装

## English

1. Install the [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0#runtime-desktop) if needed. The tool also uses the OEM ACPI driver already installed with Mechrevo Control Center.
2. Extract the full ZIP. Run `Verify-Installer.ps1` from PowerShell to compare the installer and public certificate against the checksums. The installer uses a project self-signed signature, so Windows may report an untrusted publisher. The verifier does not add the certificate to the Windows trust store.
3. Run `Wujie14X-BatteryControl-Setup-x64.exe`. Setup installs for the current Windows user. Open **Wujie 14X Battery Control** from Start. The CLI is next to the GUI under the installation directory.

On first launch, the app chooses English or Simplified Chinese from the Windows display language preferences. Open the **Language** selector to change the saved choice. Installation and removal do not modify the EC charge limit.

## 简体中文

1. 按需安装 [Windows x64 的 .NET 10 桌面运行时](https://dotnet.microsoft.com/en-us/download/dotnet/10.0#runtime-desktop)。工具还需要机械革命控制中心已经安装的 OEM ACPI 驱动。
2. 解压整个 ZIP。在 PowerShell 运行 `Verify-Installer.ps1`，核对安装程序与公开证书的校验和。安装程序使用项目自签名证书，Windows 可能显示发布者未受信任。校验脚本不会把证书导入 Windows 信任库。
3. 运行 `Wujie14X-BatteryControl-Setup-x64.exe`，为当前 Windows 用户安装。随后从开始菜单打开 **无界 14X 电池充电控制**。CLI 位于同一安装目录。

首次打开时从 Windows 显示语言首选列表中选择简体中文或英文。使用「语言」可以更改并保存偏好。安装及卸载不修改 EC 充电上限。
