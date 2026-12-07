using WujieBattery;

namespace WujieBattery.Gui;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var controller = new Controller();
        if (args is ["--login-apply"])
        {
            try
            {
                Language.Initialize();
                string result = controller.LoginApply();
                Directory.CreateDirectory(Controller.DataPath);
                File.WriteAllText(Path.Combine(Controller.DataPath, "last-login.txt"), $"{DateTimeOffset.Now:O}\n{result}");
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceError(ex.ToString()); }
            return;
        }

        ApplicationConfiguration.Initialize();
        try
        {
            Language.Initialize();
            bool reload;
            do
            {
                using var window = new BatteryWindow(controller);
                Application.Run(window);
                reload = window.ReloadLanguage;
            } while (reload);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, Language.T("无界 14X 电池充电控制", "Wujie 14X Battery Control"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}
