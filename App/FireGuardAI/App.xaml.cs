using System.Windows;

namespace FireGuardAI;

public partial class App : Application
{
    public static Dictionary<string, string> CliArgs { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    protected override void OnStartup(StartupEventArgs e)
    {
        for (int i = 0; i < e.Args.Length; i++)
        {
            string arg = e.Args[i];
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                string key = arg[2..];
                if (i + 1 < e.Args.Length && !e.Args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    CliArgs[key] = e.Args[++i];
                }
                else
                {
                    CliArgs[key] = "true";
                }
            }
        }
        base.OnStartup(e);
    }
}
