using System.Text.Json;
using Microsoft.Win32;

namespace WujieBattery;

public sealed record Reading(DateTimeOffset Time, Firmware Firmware, Battery Battery, Registers? Ec, string? Error)
{
    public string LimitText => Ec switch
    {
        null => Language.T("充电上限未知", "Charge limit unknown"),
        { Limit: > 100 } => Language.T("EC 上限异常", "Invalid EC charge limit"),
        { Limit: > 0 and < 100, GateOpen: true } r => Language.T($"EC 上限 {r.Limit}%（门控开启）", $"EC charge limit {r.Limit}% (enabled)"),
        { Limit: > 0 and < 100 } r => Language.T($"EC 上限未生效（寄存器 {r.Limit}%，门控关闭）", $"EC limit inactive ({r.Limit}% in register, gate off)"),
        _ => Language.T("允许充至 100%（无限制低上限）", "Charging allowed up to 100%")
    };

    public string Describe() => $"{Time:yyyy-MM-dd HH:mm:ss zzz}  {Battery.Describe()}\n" +
        $"{Firmware.Model} / BIOS {Firmware.Bios} / EC {Firmware.Ec}  ｜  {LimitText}\n" +
        (Ec?.Describe() ?? Error ?? Language.T("EC 状态不可用", "EC status unavailable"));
}

public sealed record Plan(Guid Id, DateTimeOffset Time, string Machine, Firmware Firmware, Battery Battery,
    Registers Original, int Goal, bool Pulse, bool Factory, Guid? Recovering)
{
    public string Describe()
    {
        string operation = Goal == 0 ? Language.T("取消充电上限，允许充至 100%", "Disable the charge limit and allow charging to 100%") : Language.T($"设置 {Goal}% 上限", $"Set the charge limit to {Goal}%");
        if (Factory) operation = Language.T("恢复本机原厂观察值（上限字段 00）", "Restore the observed factory setting (limit field 00)");
        if (Recovering.HasValue) operation = Language.T("从中断记录恢复上限字段至 ", "Restore the limit field from the recovery record to ") + Goal;
        bool changesLimit = Original.Limit != Goal || Pulse;
        return Language.T($"{operation}\n快照编号 {Id:D}\n{Battery.Describe()}\n", $"{operation}\nSnapshot ID {Id:D}\n{Battery.Describe()}\n") +
            $"{Firmware.Model} / BIOS {Firmware.Bios} / EC {Firmware.Ec}\n{Original.Describe()}\n" +
            (changesLimit ? Language.T($"07B9[6:0]  {Original.Limit:X2} → {Goal:X2}（沿用当时的 bit 7）\n", $"07B9[6:0]  {Original.Limit:X2} → {Goal:X2} (preserve the current bit 7)\n") : Language.T("07B9 无需写入。\n", "07B9 needs no write.\n")) +
            (Pulse ? Language.T("07C3  07 → 04，约 2 秒后 → 07。依据为 w568w 的修复脚本。此字段也参与平台识别。\n", "07C3  07 → 04 → 07 after about 2 seconds, following w568w's fix. This field also identifies the platform.\n") : "") +
            (Recovering.HasValue && Original.State == 4 ? Language.T("先依中断记录恢复 07C3  04 → 07。\n", "First restore 07C3  04 → 07 from the recovery record.\n") : "") +
            Language.T("实际停充、恢复和持久化须结合 Windows 电池功率观察。", "Check Windows battery power to confirm that charging stops, resumes, and the limit persists.");
    }
}

internal sealed record Pending(Plan Plan, bool PulseArmed);
internal sealed record Preference(int? PreviousLimit, int? LoginLimit, bool Tray);

public sealed class Controller
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "Wujie14xBatteryControl";
    public static readonly string DataPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wujie14x-battery-control");
    private static readonly JsonSerializerOptions json = new() { WriteIndented = true };

    public Reading Status()
    {
        var time = DateTimeOffset.Now;
        var battery = Battery.Read();
        var firmware = Firmware.Read();
        try
        {
            using var ec = new OemEc(firmware);
            return new(time, firmware, battery, ec.Snapshot(), null);
        }
        catch (Exception ex) { return new(time, firmware, battery, null, ex.Message); }
    }

    public bool HasPending => File.Exists(Path.Combine(DataPath, "pending.json"));
    public bool Tray => Settings.Tray;
    public int PreferredLimit => Settings.PreviousLimit ?? 80;
    public int? LoginLimit
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            return run?.GetValue(RunName) is string ? Settings.LoginLimit : null;
        }
    }

    public void SetTray(bool enabled) => Locked(() =>
    {
        Save("settings.json", Settings with { Tray = enabled });
        return true;
    });

    public void SetLogin(string? executable) => Locked(() =>
    {
        if (executable is not null) Firmware.Read().RequireSupported();
        var settings = Settings;
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (executable is null)
        {
            run.DeleteValue(RunName, false);
            Save("settings.json", settings with { LoginLimit = null });
        }
        else
        {
            if (HasPending || Load<int?>("last-approved-limit.json") is not (>= 1 and <= 99) ||
                settings.PreviousLimit is not (>= 1 and <= 99) ||
                Load<int?>("last-approved-limit.json") != settings.PreviousLimit)
                throw new InvalidOperationException(Language.T("请先确认并成功应用一次低于 100% 的上限，再开启登录自动应用。", "Confirm and successfully apply a limit below 100% before enabling auto-apply at sign-in."));
            if (!Path.IsPathFullyQualified(executable) || !File.Exists(executable) || executable.Contains('"'))
                throw new ArgumentException(Language.T("登录应用程序路径无效。", "The sign-in application path is invalid."));
            Save("settings.json", settings with { LoginLimit = settings.PreviousLimit });
            run.SetValue(RunName, $"\"{executable}\" --login-apply");
        }
        return true;
    });

    public Plan Preview(int percent, bool factory = false, bool recover = false) => Locked(() =>
    {
        if (percent is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(percent), Language.T("上限须为 1–100%。", "The charge limit must be between 1% and 100%."));
        var reading = Status();
        var ec = reading.Ec ?? throw new InvalidOperationException(reading.Error);
        var pending = Load<Pending>("pending.json");
        if (recover != (pending is not null))
            throw new InvalidOperationException(pending is null ? Language.T("没有中断记录。", "There is no recovery record.") : Language.T("有未完成事务，请先预览中断恢复。", "An interrupted operation needs recovery. Review the recovery plan first."));

        string machine = Firmware.MachineKey();
        int goal = percent == 100 ? 0 : percent;
        if (pending is not null)
        {
            CheckIdentity(pending.Plan, reading.Firmware, machine);
            if (ec.State != 7 && !(ec.State == 4 && pending.PulseArmed))
                throw new InvalidOperationException(Language.T("平台状态与恢复记录不符。", "The platform state differs from the recovery record."));
            if (ec.Limit != pending.Plan.Goal && ec.Limit != pending.Plan.Original.Limit)
                throw new InvalidOperationException(Language.T("上限已被其他程序修改，已保留中断记录。", "Another program changed the limit. The recovery record has been kept."));
            goal = pending.Plan.Original.Limit;
        }
        if (factory && ec.ChargeMode != 0x28)
            throw new InvalidOperationException(Language.T("当前官方电池模式与本机原厂快照不同。请先核对官方控制中心。", "The OEM battery mode differs from this PC's factory snapshot. Check the official Control Center first."));

        bool pulse = goal > 0 && !ec.GateOpen;
        CheckPolicy(reading.Battery, ec, pulse, pending?.PulseArmed == true);
        var plan = new Plan(Guid.NewGuid(), reading.Time, machine, reading.Firmware, reading.Battery, ec,
            goal, pulse, factory, pending?.Plan.Id);
        Save("plan.json", plan);
        return plan;
    });

    public Reading Apply(Guid id) => Locked(() =>
    {
        var plan = Load<Plan>("plan.json") ?? throw new InvalidOperationException(Language.T("请先生成写入预览。", "Create a write preview first."));
        if (plan.Id != id || (DateTimeOffset.Now - plan.Time).TotalMinutes is < 0 or > 15)
            throw new InvalidOperationException(Language.T("快照已过期或编号不同，请重新生成预览。", "The snapshot expired or the ID does not match. Create a new preview."));
        using var fanLock = plan.Pulse || plan.Original.State == 4
            ? Acquire(@"Global\Mechrevo14x.Boost.WUJIE14XA") : null;
        return ApplyPlan(plan);
    });

    // Opt-in, once at login. The platform pulse always requires interactive consent.
    public string LoginApply() => Locked(() =>
    {
        var settings = Settings;
        if (LoginLimit is not (>= 1 and <= 99) || settings.LoginLimit is not int goal)
            return Language.T("登录自动应用已关闭。", "Auto-apply at sign-in is off.");
        try
        {
            if (HasPending) throw new InvalidOperationException(Language.T("存在中断恢复记录。", "An interrupted operation needs recovery."));
            var reading = Status();
            var ec = reading.Ec ?? throw new InvalidOperationException(reading.Error);
            if (ec.GateOpen && ec.Limit == goal) return Language.T("EC 已保留登录上限，无需写入。", "The EC kept the sign-in limit. No write is needed.");
            if (!ec.GateOpen) throw new InvalidOperationException(Language.T("门控关闭，须人工批准修复。", "The EC gate is off. Review and confirm the fix manually."));
            CheckPolicy(reading.Battery, ec, false, false);
            var plan = new Plan(Guid.NewGuid(), reading.Time, Firmware.MachineKey(), reading.Firmware, reading.Battery,
                ec, goal, false, false, null);
            var result = ApplyPlan(plan);
            return result.Describe();
        }
        catch (Exception ex) { return Language.T("登录应用已停止。 ", "Sign-in application stopped. ") + ex.Message; }
    });

    private Reading ApplyPlan(Plan plan)
    {
        var pending = Load<Pending>("pending.json");
        if (pending?.Plan.Id != plan.Recovering)
            throw new InvalidOperationException(Language.T("恢复记录在确认后发生变化。", "The recovery record changed after confirmation."));
        var now = Status();
        var current = now.Ec ?? throw new InvalidOperationException(now.Error);
        CheckIdentity(plan, now.Firmware, Firmware.MachineKey());
        if (plan.Goal is < 0 or > 99 || (plan.Factory && (plan.Goal != 0 || current.ChargeMode != 0x28)) ||
            plan.Pulse != (plan.Goal > 0 && !current.GateOpen) ||
            !SameConfiguration(plan.Original, current) || plan.Original.Gate != current.Gate ||
            plan.Original.State != current.State || plan.Original.Limit != current.Limit)
            throw new InvalidOperationException(Language.T("EC 状态在确认后发生变化，请重新预览。", "The EC state changed after confirmation. Create a new preview."));
        CheckPolicy(now.Battery, current, plan.Pulse, pending?.PulseArmed == true);

        using var ec = new OemEc(now.Firmware, true);
        using var awake = new KeepAwake();
        string trace = $"transaction-{plan.Id:N}";
        Save(trace + "-before.json", now);
        var fallback = pending ?? new Pending(plan, current.State == 4);
        Save("pending.json", fallback);
        try
        {
            var recheck = ec.Snapshot();
            if (!SameConfiguration(current, recheck) || current.State != recheck.State ||
                current.Gate != recheck.Gate || current.Limit != recheck.Limit || !AcAndBatteryPresent())
                throw new IOException(Language.T("写入前的最后一次读回出现变化。", "The final check before writing detected a change."));

            if (current.State == 4) ec.WritePlatform(4, 7);
            if (current.Limit != plan.Goal || plan.Pulse)
                ec.WriteLimit(current.Limit, plan.Goal);

            if (plan.Pulse)
            {
                Save("pending.json", fallback with { PulseArmed = true });
                Registers? during = null;
                try
                {
                    ec.WritePlatform(7, 4);
                    Thread.Sleep(1000);
                    during = ec.Snapshot();
                    if (!AcAndBatteryPresent() || !SameConfiguration(current, during) || during.State != 4)
                        throw new IOException(Language.T("脉冲期间供电、电池或风扇/功耗字段变化，立即恢复平台状态。", "Power, battery, fan, or power-limit fields changed during the pulse. Restoring the platform state."));
                    Thread.Sleep(1000);
                }
                finally
                {
                    int platform = ec.Read(OemEc.Platform);
                    if (platform == 4) ec.WritePlatform(4, 7);
                    else if (platform != 7) throw new IOException(Language.T("平台状态发生外部变更，请检查中断记录。", "The platform state changed externally. Check the recovery record."));
                    if (during is not null) Save(trace + "-during.json", during);
                }
            }

            // The firmware stages the threshold into an internal shadow and can defer persistence.
            Thread.Sleep(2000);
            var early = ec.Snapshot();
            VerifyResult(plan, current, early);
            Thread.Sleep(6000);
            var final = Status();
            VerifyResult(plan, current, final.Ec ?? throw new IOException(final.Error));
            if (!final.Battery.Safe)
                throw new IOException(Language.T("操作后的供电或电池状态异常。", "Power or battery status is abnormal after the operation."));
            Save(trace + "-after.json", final);
            if (plan.Recovering.HasValue || plan.Goal == 0)
            {
                SetLoginDisabled();
                Save<int?>("last-approved-limit.json", null);
            }
            else
            {
                var settings = Settings;
                if (settings.LoginLimit is int loginGoal && loginGoal != plan.Goal)
                    SetLoginDisabled();
                Save("settings.json", Settings with { PreviousLimit = plan.Goal });
                Save<int?>("last-approved-limit.json", plan.Goal);
            }
            File.Delete(Path.Combine(DataPath, "pending.json"));
            if (Load<Plan>("plan.json")?.Id == plan.Id)
                File.Delete(Path.Combine(DataPath, "plan.json"));
            return final;
        }
        catch (Exception ex)
        {
            Save(trace + "-error.json", new { time = DateTimeOffset.Now, error = ex.Message });
            throw new IOException(ex.Message + Language.T(" 中断记录已保留。", " The recovery record has been kept."), ex);
        }
    }

    private void SetLoginDisabled()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, true);
        run?.DeleteValue(RunName, false);
        if (Settings.LoginLimit is not null) Save("settings.json", Settings with { LoginLimit = null });
    }

    private static void CheckIdentity(Plan plan, Firmware firmware, string machine)
    {
        if (plan.Firmware != firmware || plan.Machine != machine)
            throw new InvalidOperationException(Language.T("快照与当前机器或固件不匹配。", "The snapshot does not match this PC or firmware."));
    }

    private static void CheckPolicy(Battery battery, Registers ec, bool pulse, bool recoveringPlatform)
    {
        if (!battery.Safe || battery.Percent is not int percent || ec.Soc > 100 || Math.Abs(ec.Soc - percent) > 3)
            throw new InvalidOperationException(Language.T("供电或电池状态异常，或当前电量低于 10%。请保持接电并先检查状态。", "AC or battery status is unsafe, or the battery is below 10%. Connect AC power and check battery status."));
        if ((ec.State != 7 && !(recoveringPlatform && ec.State == 4)) || ec.OtherState != 255 ||
            ec.Limit > 99 || (ec.Protection & 8) != 0)
            throw new InvalidOperationException(Language.T("EC 状态与前置条件不符。", "The EC state does not meet the write requirements."));
        if (pulse && (ec.PerformanceMode != 0 || (ec.FanControl & 64) != 0 || (ec.Boost & 4) != 0))
            throw new InvalidOperationException(Language.T("临时平台修复需要原厂默认性能档位，且风扇接管和强冷均已关闭。", "The temporary platform fix requires the factory performance mode with custom fan control and fan boost off."));
    }

    private static bool SameConfiguration(Registers before, Registers now) =>
        before.ChargeMode == now.ChargeMode && before.OtherState == now.OtherState &&
        before.PerformanceMode == now.PerformanceMode && before.FanControl == now.FanControl &&
        before.Protection == now.Protection && before.Boost == now.Boost && before.PowerFields == now.PowerFields;

    private static bool AcAndBatteryPresent() =>
        Native.GetSystemPowerStatus(out var power) && power.Ac == 1 &&
        (power.Flags & 132) == 0 && power.Percent is >= 10 and <= 100;

    private static void VerifyResult(Plan plan, Registers original, Registers now)
    {
        bool enabled = plan.Goal > 0;
        if (!SameConfiguration(original, now) || now.State != 7 || now.Limit != plan.Goal ||
            (enabled && !now.GateOpen) || (!enabled && now.Inhibited))
            throw new IOException(Language.T("读回与计划不一致，或风扇/性能/保护字段发生变化。", "Readback differs from the plan, or fan, performance, or protection fields changed."));
        if (plan.Factory && now.GateOpen)
            throw new IOException(Language.T("上限已清除，但门控尚未回到原厂快照的关闭状态。", "The limit was cleared, but the gate has not returned to its off state from the factory snapshot."));
    }

    private Preference Settings => Load<Preference>("settings.json") ?? new(null, null, false);

    private static T Locked<T>(Func<T> action)
    {
        using var scope = Acquire(@"Global\Wujie14x.BatteryControl");
        return action();
    }

    private static MutexScope Acquire(string name) => new(name);

    private sealed class MutexScope : IDisposable
    {
        private readonly Mutex mutex;

        internal MutexScope(string name)
        {
            mutex = new Mutex(false, name);
            try
            {
                if (!mutex.WaitOne(0)) throw new IOException(Language.T("另一项电池或风扇操作正在运行。", "Another battery or fan operation is running."));
            }
            catch (AbandonedMutexException) { }
            catch { mutex.Dispose(); throw; }
        }

        public void Dispose()
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
        }
    }

    private sealed class KeepAwake : IDisposable
    {
        internal KeepAwake()
        {
            if (Native.SetThreadExecutionState(0x80000001) == 0)
                throw new IOException(Language.T("无法在短暂的 EC 操作期间阻止空闲睡眠。", "Could not prevent idle sleep during the brief EC operation."));
        }

        public void Dispose() => Native.SetThreadExecutionState(0x80000000);
    }

    private static T? Load<T>(string file)
    {
        string path = Path.Combine(DataPath, file);
        return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), json) : default;
    }

    private static void Save<T>(string file, T value)
    {
        Directory.CreateDirectory(DataPath);
        string path = Path.Combine(DataPath, file);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                4096, FileOptions.WriteThrough))
            {
                JsonSerializer.Serialize(stream, value, json);
                stream.Flush(true);
            }
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
