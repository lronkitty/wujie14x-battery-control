# 本机实际测试报告

## v1.0.1 EC version gate · EC 版本检查

- 模拟通过：支持的原厂配置识别成功。对 EC 2.08、1.32、2.13、无法读取、SMBIOS 未知标记，以及 BIOS、机型、主板或 CPU 不匹配的 9 种场景，分别构造只读与写入 EC 访问入口。均在打开 OEM 驱动前拒绝，提示同时显示检测结果和所需配置。测试未打开 EC 句柄。
- 本机只读复测识别 EC 2.12 / BIOS `N.1.14MRO50`，返回既有 80% 上限，登录自动应用关闭。

## v1.0.0 installer and language checks · 安装包与语言测试

- 2026-12-08，首次使用英文 Windows 显示语言 `en-GB` 实测显示英文。五组语言顺序用例覆盖中文优先、英文优先、跳过不支持的语言以及英文回退。Installed build selected English on first launch on this PC. Five cases covered ordered language selection and English fallback.
- 实际从 ZIP 安装，应用内手动切换到简体中文，退出并重新打开后仍显示中文。CLI 同样读到该偏好，单次 `--lang en` 未覆盖保存的选择。Installed GUI retained Simplified Chinese after closing and reopening. The CLI shared the setting and a one-invocation override left it intact.
- 安装包与证书的 SHA-256 已校验。安装和双语验证只读检查 EC，开始和结束均读到原有的 80% 上限。Installer and certificate hashes matched. Read-only EC checks reported the existing 80% limit before and after release testing.

## 2026-12-07 实机充电试验

测试主机为机械革命 WUJIE14XA、WUJIE14-GX4HRXL、Ryzen 7 8845HS、BIOS N.1.14MRO50、EC 2.12。时间使用布里斯班时区（UTC+10）。

## 只读核验

- 从 GitHub 实际克隆并阅读原始修复日志和脚本、ACPI 逆向说明、Windows 风扇项目及 mech-forza-control。对应提交为 `3dfb29e`、`371457d`、`f532cc7`、`2b39842`。
- 确认安装中的 OEM 驱动，签名检查为 Valid，哈希与风扇项目匹配。驱动读回 `07A6=28`、`07B9=00`、`0742=22`、`07C3=07`、`0770=FF`。`087F` 超出允许窗口。 [原始只读基线](evidence/baseline.json)
- 最初接入 AC，Windows 在约 98% 报告正在充电，充电功率采到 7.289 W 和 6.728 W。后续升至 100%，Windows 充电位已经清零，放弃用该样本判断停充。该历史快照取自早期构建，当时程序未正确解析 WMI 的有符号功率字段。修正后，用 WMI 和发布版 CLI 的放电功率交叉核对。 [满充状态](evidence/status-before-trial.json)
- 构建 Windows x64 单文件 GUI 与 CLI。实际打开 GUI 查看电量、EC 版本、各快捷项和自定义输入。离线点选 80% 时，预检因处于电池供电而停止。此操作没有生成可应用的计划，也没有 EC 写入。

## 硬件行为

| 检查 | 状态 | 判定口径 |
| --- | --- | --- |
| 设置上限后停止充电 | 通过 | 96% 且 AC 在线，Windows 充电功率由 24.038 W 降至 0 W，充电位由真变假。EC 的 90% 门控和停充位同时生效。 |
| 电量下降后恢复充电 | 未执行 | 用户选择暂不继续放电并保留 90%。 |
| 拔插 AC 后保留 | 通过 | 23:42:16 拔电，23:42:36 接回。96% 时读回 `07B9=DA`、`0742=26`，接电充电功率为 0 W。 [Windows 电源事件](evidence/ac-events.json) · [接回后读数](evidence/after-ac-cycle.json) |
| 重启后保留 | 通过 | Windows 启动时间从 22:47:47 变为 23:45:40。23:46:42 读到 90% 与 0 W，自动应用保持关闭。 [重启前](evidence/boot-before.json) · [重启后](evidence/boot-after.json) · [重启后读数](evidence/after-reboot.json) |
| 睡眠唤醒后保留 | 通过 | Windows 记录 Modern Standby 进入、退出事件。23:44:12 读取仍为 96%、AC 在线、90% 上限、0 W。复测期间未启用自动应用。 [睡眠事件](evidence/sleep-events.json) · [唤醒后读数](evidence/after-wake.json) |
| 官方控制中心覆盖设置 | 核对后台与重启 | 5.56.51.58 的后台服务和托盘在验证期间运行，重启后以新进程启动。90% 保留。为保留当前上限，没有在官方界面主动修改电池设置。 |
| 恢复原厂配置 | 未执行 | 用户要求保留本次设置的 90%。恢复入口已实现，以后可预览取消上限并确认恢复可见基线。 |

## 90% 试验原始读数

| 读数 | EC 写前 | 平台状态脉冲中 | 恢复后 |
| --- | --- | --- | --- |
| `07B9 / 0742 / 07C3 / 0770` | `00 / 22 / 07 / FF` | `DA / 26 / 04 / FF` | `DA / 26 / 07 / FF` |
| Windows 电量、充电功率 | 96%、24.038 W | 未查询 | 96%、0 W |
| EC 性能档、风扇接管、保护、强冷 | `00 / 00 / 00 / 00` | `00 / 00 / 00 / 00` | `00 / 00 / 00 / 00` |
| EC 功耗镜像 `046A / 046B / 046F` | `2D / 2D / 32` | `2D / 2D / 32` | `2D / 2D / 32` |
| CPU 温度与风扇转速 | 58 °C、2495 / 2167 RPM | 61 °C、2489 / 2171 RPM | 55 °C、2498 / 2171 RPM |

三次采样中的其他已记录功耗字段也一致。试验前为 23:41:10，恢复后的读数为 23:41:20，23:41:26 独立读取仍为 96%、AC 在线、0 W、90% 上限。程序已结束，登录自动应用保持关闭。 [计划](evidence/trial-90-plan.txt) · [写前](evidence/trial-90-transaction-before.json) · [脉冲中](evidence/trial-90-transaction-during.json) · [写后](evidence/trial-90-transaction-after.json) · [独立复测](evidence/trial-90-power-after.json)

重启后观察到原有风扇项目的 Login、CurveGui、CurveControl 进程运行，风扇接管位由重启前的 `00` 变为 `40`。充电程序在整个重启前后没有重新应用，也没有写入该寄存器。最终保留 90%，接电 0 W。 [交付前状态](evidence/final-status.json)
