using System.Text;
using System.Text.Json;
using WujieBattery;

Console.OutputEncoding = new UTF8Encoding(false);
var controller = new Controller();
try
{
    if (args is ["--lang", var requested, ..] && Language.IsSupported(requested))
    {
        Language.Initialize(requested);
        args = args[2..];
    }
    else Language.Initialize();

    switch (args)
    {
        case []:
        case ["help"]:
        case ["--help"]:
            Console.WriteLine("""
                wujie14x-battery-cli status [--json]
                wujie14x-battery-cli plan set <1–100>
                wujie14x-battery-cli plan enable [<1–99>]
                wujie14x-battery-cli plan disable
                wujie14x-battery-cli plan factory
                wujie14x-battery-cli plan recover
                wujie14x-battery-cli apply <snapshot-id>
                wujie14x-battery-cli login status|off
                wujie14x-battery-cli login on <gui-exe-path>
                wujie14x-battery-cli language [en|zh-CN]
                wujie14x-battery-cli --lang <en|zh-CN> <command>
                """);
            Console.WriteLine(Language.T("plan 保存快照。核对预览后，apply 才会尝试写入。",
                "plan saves a snapshot. Review it before using apply to write."));
            return 0;
        case ["language"]:
            Console.WriteLine(Language.Current);
            return 0;
        case ["language", var language] when Language.IsSupported(language):
            Language.Set(language);
            Console.WriteLine(Language.Current);
            return 0;
        case ["status"]:
            return PrintStatus(false);
        case ["status", "--json"]:
            return PrintStatus(true);
        case ["plan", "set", var value] when int.TryParse(value, out int percent):
            Console.WriteLine(controller.Preview(percent).Describe());
            return 0;
        case ["plan", "enable"]:
            Console.WriteLine(controller.Preview(controller.PreferredLimit).Describe());
            return 0;
        case ["plan", "enable", var value] when int.TryParse(value, out int percent) && percent is >= 1 and <= 99:
            Console.WriteLine(controller.Preview(percent).Describe());
            return 0;
        case ["plan", "disable"]:
            Console.WriteLine(controller.Preview(100).Describe());
            return 0;
        case ["plan", "factory"]:
            Console.WriteLine(controller.Preview(100, factory: true).Describe());
            return 0;
        case ["plan", "recover"]:
            Console.WriteLine(controller.Preview(100, recover: true).Describe());
            return 0;
        case ["apply", var value] when Guid.TryParse(value, out Guid id):
            Console.WriteLine(controller.Apply(id).Describe());
            return 0;
        case ["login", "status"]:
            Console.WriteLine(controller.LoginLimit is int login ? Language.T($"登录时应用 {login}%", $"Apply {login}% at sign-in") : Language.T("登录自动应用关闭", "Auto-apply at sign-in is off"));
            return 0;
        case ["login", "off"]:
            controller.SetLogin(null);
            return 0;
        case ["login", "on", var path]:
            controller.SetLogin(path);
            return 0;
        default:
            Console.Error.WriteLine(Language.T("参数无效。请运行 help。", "Invalid arguments. Run help."));
            return 2;
    }
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

int PrintStatus(bool asJson)
{
    var status = controller.Status();
    Console.WriteLine(asJson
        ? JsonSerializer.Serialize(status, new JsonSerializerOptions { WriteIndented = true })
        : status.Describe());
    return status.Ec is null ? 1 : 0;
}
