using RetailBalancer;

namespace Dashboard;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            using var form = new MainForm(Options.Load(args.FirstOrDefault()));
            Application.Run(form);
            return Environment.ExitCode;
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "TCP Load Balancer", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
