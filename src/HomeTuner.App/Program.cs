using HomeTuner.App.Forms;

namespace HomeTuner.App;

/// <summary>Application entry point.</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Two copies would both make every timed recording, so a second one just shows the first.
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HomeTuner.Show", out var first);
        if (!first)
        {
            show.Set();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.System);
        Application.SetDefaultFont(new Font("Trebuchet MS", 9.5f));
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(e.Exception.Message, "HomeTuner", MessageBoxButtons.OK, MessageBoxIcon.Error);
        try
        {
            var form = new MainForm();
            var wait = ThreadPool.RegisterWaitForSingleObject(show, (_, _) =>
            {
                if (form.IsHandleCreated && !form.IsDisposed) form.BeginInvoke(form.ShowFromTray);
            }, null, Timeout.Infinite, executeOnlyOnce: false);
            Application.Run(form);
            wait.Unregister(null);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "HomeTuner could not start", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
