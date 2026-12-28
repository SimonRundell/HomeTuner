using HomeTuner.App.Forms;

namespace HomeTuner.App;

/// <summary>Application entry point.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.System);
        Application.SetDefaultFont(new Font("Trebuchet MS", 9.5f));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "HomeTuner", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "HomeTuner could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
