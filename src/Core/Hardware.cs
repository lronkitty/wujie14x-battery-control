using System.ComponentModel;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WujieBattery;

public sealed record Firmware(string Model, string Board, string Bios, int Major, int Minor, string Processor)
{
    private const string RequiredModel = "WUJIE14XA";
    private const string RequiredBoard = "WUJIE14-GX4HRXL";
    private const string RequiredProcessor = "AMD Ryzen 7 8845HS";
    private const string RequiredBios = "N.1.14MRO50";
    private const int RequiredMajor = 2;
    private const int RequiredMinor = 12;

    public string Ec => Major is >= 0 and < 255 && Minor is >= 0 and < 255
        ? $"{Major}.{Minor:D2}" : Language.T("未知", "unknown");

    public bool Supported => Model == RequiredModel && Board == RequiredBoard && Bios == RequiredBios &&
        Major == RequiredMajor && Minor == RequiredMinor &&
        Processor.Contains(RequiredProcessor, StringComparison.OrdinalIgnoreCase);

    internal void RequireSupported()
    {
        if (Supported) return;
        string expected = $"{RequiredModel} / {RequiredBoard} / {RequiredProcessor} / BIOS {RequiredBios} / EC {RequiredMajor}.{RequiredMinor:D2}";
        string detected = $"{Model} / {Board} / {Processor} / BIOS {Bios} / EC {Ec}";
        throw new InvalidOperationException(Language.T(
            $"已拒绝 EC 访问。\n要求 {expected}\n检测到 {detected}",
            $"EC access refused.\nRequired {expected}\nDetected {detected}"));
    }

    internal static Firmware Read()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        string Value(string name) => key?.GetValue(name) as string ?? "?";
        using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
        string processor = (cpu?.GetValue("ProcessorNameString") as string)?.Trim() ?? "?";
        try
        {
            using var query = new ManagementObjectSearcher("SELECT EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion FROM Win32_BIOS");
            using var results = query.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    return new(Value("SystemProductName"), Value("BaseBoardProduct"), Value("BIOSVersion"),
                        Convert.ToInt32(item["EmbeddedControllerMajorVersion"] ?? -1),
                        Convert.ToInt32(item["EmbeddedControllerMinorVersion"] ?? -1), processor);
                }
            }
        }
        catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException)
        {
            // An unreadable EC version must fail the same gate as an unsupported version.
        }
        return new(Value("SystemProductName"), Value("BaseBoardProduct"), Value("BIOSVersion"), -1, -1, processor);
    }

    internal static string MachineKey()
    {
        var id = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null) as string;
        if (!Guid.TryParse(id, out var guid)) throw new IOException(Language.T("无法确认恢复记录所属机器。", "The recovery record cannot be matched to this PC."));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(guid.ToString("D"))));
    }
}

public sealed record Battery(int? Percent, bool? Online, bool? Charging, bool? Discharging, bool? Critical,
    uint? ChargeMilliwatts, uint? DischargeMilliwatts, uint? RemainingMilliwattHours, bool Safe)
{
    public string Describe() => Language.T($"电量 {Percent?.ToString() ?? "未知"}% ｜ ", $"Battery {Percent?.ToString() ?? "unknown"}% | ") +
        (Online is true ? Language.T("已接电源", "Plugged in") : Online is false ? Language.T("电池供电", "On battery") : Language.T("供电未知", "Power source unknown")) + " ｜ " +
        (Critical is true ? Language.T("电量严重不足", "Critical battery level") : Charging is true ? Language.T("正在充电", "Charging") : Discharging is true ? Language.T("正在放电", "Discharging") :
            Charging is false ? Language.T("未充电", "Not charging") : Language.T("充电状态未知", "Charging state unknown")) +
        (Online is true && ChargeMilliwatts is uint charge ? Language.T($"（充电 {charge / 1000.0:F2} W）", $" ({charge / 1000.0:F2} W in)") :
            Discharging is true && DischargeMilliwatts is uint discharge ? Language.T($"（放电 {discharge / 1000.0:F2} W）", $" ({discharge / 1000.0:F2} W out)") : "");

    internal static Battery Read()
    {
        if (!Native.GetSystemPowerStatus(out var power)) throw new Win32Exception();
        int? percent = power.Percent <= 100 ? power.Percent : null;
        bool? ac = power.Ac <= 1 ? power.Ac == 1 : null;
        bool flagsValid = power.Flags != 255 && (power.Flags & 128) == 0;
        bool? chargingFlag = flagsValid ? (power.Flags & 8) != 0 : null;
        bool? criticalFlag = flagsValid ? (power.Flags & 4) != 0 : null;
        var fallback = new Battery(percent, ac, chargingFlag, null, criticalFlag, null, null, null, false);
        try
        {
            using var query = new ManagementObjectSearcher(@"root\wmi",
                "SELECT Active, PowerOnline, Charging, Discharging, Critical, ChargeRate, DischargeRate, RemainingCapacity FROM BatteryStatus");
            using var results = query.Get();
            Battery? active = null;
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    if (item["Active"] is not true) continue;
                    if (active is not null) return fallback;
                    var online = item["PowerOnline"] as bool?;
                    var charging = item["Charging"] as bool?;
                    var discharging = item["Discharging"] as bool?;
                    var critical = item["Critical"] as bool?;
                    uint? Rate(string property) => item[property] switch
                    {
                        int signed when signed >= 0 => (uint)signed,
                        uint unsigned when unsigned != uint.MaxValue => unsigned,
                        _ => null
                    };
                    var charge = Rate("ChargeRate");
                    var discharge = Rate("DischargeRate");
                    var remaining = Rate("RemainingCapacity");
                    bool rateConsistent = charging is true ? charge is > 0 && discharge == 0 :
                        charge is null or 0 && discharge is null or 0;
                    bool safe = flagsValid && (power.Flags & 4) == 0 && ac is true && online is true &&
                        percent is >= 10 and <= 100 && critical is false && discharging is false &&
                        charging is bool && charging == chargingFlag && remaining is > 0 && rateConsistent;
                    active = new(percent, ac, charging, discharging, critical, charge, discharge, remaining, safe);
                }
            }
            return active ?? fallback;
        }
        catch (ManagementException) { return fallback; }
        catch (UnauthorizedAccessException) { return fallback; }
        catch (COMException) { return fallback; }
    }
}

public sealed record Registers(int ChargeMode, int Live, int Gate, int State, int OtherState,
    int PerformanceMode, int FanControl, int Protection, int Boost, int Soc,
    string PowerFields, int Fan1Rpm, int Fan2Rpm, int CpuCelsius)
{
    public int Limit => Live & 127;
    public bool GateOpen => (Gate & 4) != 0;
    public bool Inhibited => (Live & 128) != 0;
    public string Describe() => $"07A6={ChargeMode:X2}  07B9={Live:X2}  0742={Gate:X2}  07C3={State:X2}  " +
        Language.T($"0770={OtherState:X2}  087F=不可见\n0751={PerformanceMode:X2}  0727={FanControl:X2}  ", $"0770={OtherState:X2}  087F=unavailable\n0751={PerformanceMode:X2}  0727={FanControl:X2}  ") +
        Language.T($"07A5={Protection:X2}  0768={Boost:X2}  04AB={Soc:X2}  功耗字段={PowerFields}\n", $"07A5={Protection:X2}  0768={Boost:X2}  04AB={Soc:X2}  Power fields={PowerFields}\n") +
        Language.T($"CPU {CpuCelsius} °C  风扇 {Fan1Rpm} / {Fan2Rpm} RPM", $"CPU {CpuCelsius} °C  Fans {Fan1Rpm} / {Fan2Rpm} RPM");
}

// OEM transport adapted from OemEc in lronkitty/wujie14x-fan-curves (MIT).
internal sealed class OemEc : IDisposable
{
    private const uint ReadCode = 0x9C40A488;
    private const uint WriteCode = 0x9C40A48C;
    private const string ExpectedDriver = "E9840521975E9073881A488F9E978A18C93AED44C57FE2382B1D513FD27126E2";
    internal const int Live = 0x07B9;
    internal const int Platform = 0x07C3;
    private readonly SafeFileHandle handle;
    private readonly bool writes;

    internal OemEc(Firmware firmware, bool writes = false)
    {
        firmware.RequireSupported();
        this.writes = writes;
        using var driver = File.OpenRead(Path.Combine(Environment.SystemDirectory, "drivers", "UWACPIDriver.sys"));
        if (Convert.ToHexString(SHA256.HashData(driver)) != ExpectedDriver)
            throw new IOException(Language.T("已安装的 OEM 驱动与核验版本不匹配。", "The installed OEM driver does not match the verified version."));
        // The read IOCTL requires both access bits in the device handle.
        handle = Native.Open(@"\\.\ACPIDriver", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            handle.Dispose();
            throw new Win32Exception(error, Language.T($"无法打开 OEM EC 驱动（Windows 错误 {error}）。", $"Could not open the OEM EC driver (Windows error {error})."));
        }
    }

    internal Registers Snapshot() => new(Read(0x07A6), Read(Live), Read(0x0742), Read(Platform),
        Read(0x0770), Read(0x0751), Read(0x0727), Read(0x07A5), Read(0x0768), Read(0x04AB),
        string.Join(" ", new[] { 0x046A, 0x046B, 0x046F, 0x0743, 0x0745, 0x0746, 0x0783, 0x0784, 0x0785, 0x0786, 0x078B }
            .Select(address => Read(address).ToString("X2"))), ReadRpm(0x0464, 0x0465),
        ReadRpm(0x046C, 0x046D), Read(0x043E));

    private int ReadRpm(int high, int low)
    {
        int first = Read(high), last = Read(low);
        return first == Read(high) ? (first << 8) | last : -1;
    }

    internal int Read(int address)
    {
        if (!Native.ReadIoctl(handle, ReadCode, ref address, 4, out int value, 4, out uint length, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), Language.T($"EC 读取失败（0x{address:X4}）。", $"EC read failed (0x{address:X4})."));
        if (length != 4 || value is < 0 or > 255)
            throw new IOException(Language.T($"EC 返回值无效（0x{address:X4}）。", $"The EC returned an invalid value (0x{address:X4})."));
        return value;
    }

    internal void WriteLimit(int previousLimit, int goal)
    {
        int current = Read(Live);
        if (!writes || goal is < 0 or > 99 || (current & 127) != previousLimit)
            throw new InvalidOperationException(Language.T("上限在确认后发生变化或目标值无效。", "The limit changed after confirmation or the requested value is invalid."));
        // Bit 7 belongs to the firmware and is recomputed by its charge routine.
        Write(Live, (current & 128) | goal);
    }

    internal void WritePlatform(int previous, int goal)
    {
        if (!writes || (previous, goal) is not ((7, 4) or (4, 7)) || Read(Platform) != previous)
            throw new InvalidOperationException(Language.T("平台状态与批准的 07↔04 操作不符。", "The platform state does not match the approved 07↔04 operation."));
        Write(Platform, goal);
        if (Read(Platform) != goal) throw new IOException(Language.T("平台状态读回失败。", "Could not verify the platform state."));
    }

    private void Write(int address, int data)
    {
        if (!Native.WriteIoctl(handle, WriteCode, [address, data], 8, out _, 4, out _, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), Language.T($"EC 写入失败（0x{address:X4}）。", $"EC write failed (0x{address:X4})."));
    }

    public void Dispose() => handle.Dispose();
}

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemPowerStatus
    {
        internal byte Ac, Flags, Percent, Saver;
        internal uint LifeTime, FullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern SafeFileHandle Open(string name, uint access, uint share, IntPtr security,
        uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    internal static extern bool ReadIoctl(SafeFileHandle handle, uint code, ref int input, int length,
        out int data, int capacity, out uint count, IntPtr overlapped);

    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    internal static extern bool WriteIoctl(SafeFileHandle handle, uint code, [In] int[] input, int length,
        out int data, int capacity, out uint count, IntPtr overlapped);

    [DllImport("kernel32.dll")]
    internal static extern uint SetThreadExecutionState(uint flags);
}
