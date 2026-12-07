# 充电上限寄存器

| EC XRAM | 本机只读基线 | 用途与访问 |
| --- | --- | --- |
| `0x07A6` | `0x28` | 官方电池策略位组。作者记录过 `08`、`18`、`28` 三种模式。官方资料也把同字节的其他位用于触控板相关状态。工具读取整字节并作为变更哨兵。 |
| `0x07B9[6:0]` | `0` | 实时上限。原厂控制代码把 `0` 和 UI 的 100% 对应。工具写入 `0` 或 `1..99`。 |
| `0x07B9[7]` | `0` | EC 运行期停充标志。工具读改写时沿用固件当时给出的位，运行期由固件计算。 |
| `0x087F[6:0]` | 不可见 | EC 内部上限副本。原厂主机 H2RAM 窗口在 `0800–0BFF` 留有空洞。工具不向该地址发出读写请求。 |
| `0x0742[2]` | `0`，整字节 `22` | 充电上限门控。程序读回以核对固件是否允许上限策略。 |
| `0x07C3` | `0x07` | 平台状态。仅当门控关闭且用户明确确认时，按原作者脚本暂置 `04` 约 2 秒并恢复 `07`。此状态也可被其他固件逻辑消费。 |
| `0x0770` | `0xFF` | 另一平台状态。只读取并核对为 `FF`。 |
| `0x04AB` | `0x63` | EC 相对电量百分比，用于与 Windows 电量交叉核对。 |
| `0x0751`、`0x0727`、`0x07A5`、`0x0768` | 见快照 | 性能档、风扇接管、保护、强冷状态哨兵。 |
| `0x046A/B/F`、`0x0743/45/46`、`0x0783–86`、`0x078B` | 见快照 | 记录 EC 功耗镜像与字段的原始值，比较写前、脉冲中与恢复后。 |

## Windows 路径与证据

本机的 OEM 驱动提供 `\\.\ACPIDriver`，和风扇项目使用同一个协议。读通道需要以读写访问权限打开设备句柄，程序的状态模式只调用读 IOCTL `0x9C40A488`。变更模式使用 OEM 的 `0x9C40A48C`，并且只允许对 `07B9` 和受状态限制的 `07C3` 发起写入。两次初始只读探测确认，本机的纯读权限句柄会被读 IOCTL 以 Windows 错误 5 拒绝，使用 OEM 项目相同句柄模式后返回 4 字节有效数据。 [Windows 风扇项目](https://github.com/lronkitty/wujie14x-fan-curves/blob/f532cc714af3e1987d181b90214eda73fce172f5/src/Mechrevo14x.CurveControl/Hardware.cs#L154)

该设备接口及读写操作码来自原厂驱动。minortex 在 `mech-forza-control` 的早期提交中已公开了调用同一接口的 Python 工具，并记录了官方控制中心的调用链。 [早期 Windows 实现](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py) · [原厂调用链分析](https://github.com/minortex/mech-forza-control/blob/2b39842de4199ea0d809bed37e240ddcac82cc43/docs/llm/ec-setting-controls.md#L52-L62)

原作者脚本在上限门控关闭且平台状态为 `07/FF` 时，将实时上限写入 EC，再短暂满足平台状态判定，使 EC 自己打开门控并保存上限。移植将上限参数化，沿用固件的停充状态位，并在门控已打开时避免再次切换平台状态。作者的日志提到读隐藏副本，随附脚本实际以恢复平台状态后的实时上限和门控读回作为检查。Windows 移植也照此执行，并独立记录 Windows 电池功率。 [原始修复日志与脚本](https://gist.github.com/w568w/957976b59906e0ce5d6c13ad342e1593) · [原始 ACPI 跟踪](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396)

从本机已有的 `N.1.14MRO50` OEM 升级包解出并复查的 `BIOS.bin`，SHA-256 为 `0017FC530D2B8E5C35CD77BC4E817C009910DAFA92750171EC5D220DDB72724B`。其中从容器偏移 `0x1356C04` 开始的充电代码匹配原作者描述。先检查平台 ID 4/5 或有效的内部上限，之后写门控位。后续以 `04AB` 和实时上限决定停充位，超出范围时清停充位，并沿固件分支同步内部副本。样本还包含另一段相似的固件代码，故不从容器偏移推断运行时地址。兼容性结论以本机实测为准。 [现有固件分析](https://github.com/minortex/ec_reverse/blob/ef88b03b245f06d15cb851ab97d175e7fcdf51b3/docs/05-calibration-and-limits.md)

原厂配置同步有延迟，同时从配置恢复实时上限。程序等待两次有限读回，不主动提交隐藏配置。第三方的下限迟滞控制依赖不同固件机制，工具只实现原厂的上限策略。 [mech-forza-control](https://github.com/minortex/mech-forza-control/tree/2b39842de4199ea0d809bed37e240ddcac82cc43)
