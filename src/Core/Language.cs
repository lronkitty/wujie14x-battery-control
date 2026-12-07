using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace WujieBattery;

public static class Language
{
    public const string English = "en";
    public const string Chinese = "zh-CN";
    private const string Key = @"Software\Wujie14xBatteryControl";
    private const string Value = "Language";

    public static string Current { get; private set; } = English;
    public static string T(string chinese, string english) => Current == Chinese ? chinese : english;
    public static bool IsSupported(string? value) => value is English or Chinese;

    public static void Initialize(string? sessionOverride = null)
    {
        if (IsSupported(sessionOverride))
        {
            Current = sessionOverride!;
            return;
        }

        using (var key = Registry.CurrentUser.OpenSubKey(Key))
        {
            if (key?.GetValue(Value) is string saved && IsSupported(saved))
            {
                Current = saved;
                return;
            }
        }

        uint size = 0;
        const uint languageNames = 8;
        string[] preferred = [];
        if (GetUserPreferredUILanguages(languageNames, out _, null, ref size) && size > 1)
        {
            var buffer = new char[size];
            if (GetUserPreferredUILanguages(languageNames, out _, buffer, ref size))
                preferred = new string(buffer, 0, (int)size).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }

        var detected = Select(preferred.Length == 0 ? [CultureInfo.CurrentUICulture.Name] : preferred);
        using var destination = Registry.CurrentUser.CreateSubKey(Key);
        if (destination.GetValue(Value) is string existing && IsSupported(existing))
            Current = existing;
        else
        {
            destination.SetValue(Value, detected);
            Current = detected;
        }
    }

    public static void Set(string language)
    {
        if (!IsSupported(language)) throw new ArgumentException("Use 'en' or 'zh-CN'.", nameof(language));
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        key.SetValue(Value, language);
        Current = language;
    }

    internal static string Select(IEnumerable<string> preferred)
    {
        foreach (string name in preferred)
        {
            string code = name.Split('-', 2)[0];
            if (code.Equals("zh", StringComparison.OrdinalIgnoreCase)) return Chinese;
            if (code.Equals("en", StringComparison.OrdinalIgnoreCase)) return English;
        }

        return English;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetUserPreferredUILanguages(uint flags, out uint count,
        [Out] char[]? languages, ref uint length);
}
