using System.Text;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;
using SettVpn.Domain.Formatting;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Http;
using SettVpn.Infrastructure.Logging;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    PrintUsage();
    return 0;
}

if (args[0] == "--version")
{
    Console.WriteLine(typeof(Program).Assembly.GetName().Version?.ToString() ?? "dev");
    return 0;
}

if (args[0] == "--killswitch-test")
{
    var ksLog = Path.Combine(SettVpn.Infrastructure.Configuration.AppPaths.DataDirectory, "killswitch-test.log");
    Directory.CreateDirectory(Path.GetDirectoryName(ksLog)!);
    File.AppendAllText(ksLog, $"start {DateTime.Now:O}{Environment.NewLine}");
    var service = new SettVpn.Infrastructure.Windows.Firewall.KillSwitchService();
    if (!SettVpn.Infrastructure.Windows.Security.AdminCheck.IsAdmin())
    {
        File.AppendAllText(ksLog, "not admin" + Environment.NewLine);
        return 3;
    }

    var tunIds = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.Description.Contains("Wintun", StringComparison.OrdinalIgnoreCase))
        .Select(n => n.Id).ToList();

    if (!service.Enable(args.Length > 1 ? args[1] : SettVpn.Infrastructure.Configuration.AppPaths.XrayExecutable, tunIds))
    {
        File.AppendAllText(ksLog, "enable failed" + Environment.NewLine);
        return 4;
    }

    File.AppendAllText(ksLog, "blocked" + Environment.NewLine);
    Thread.Sleep(5000);
    service.Restore();
    File.AppendAllText(ksLog, "restored" + Environment.NewLine);
    return 0;
}

if (args[0] != "--catalog")
{
    PrintUsage();
    return 2;
}

var status = new StatusReporter();
var log = new AppLog(AppPaths.AppLog);
status.Published += message =>
{
    Console.WriteLine($"{Prefix(message.Level)} {message.Message}");
    log.Write(message.Message, message.Level);
};

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("SettVPN/dev");
var fetcher = new HttpContentCache(http, TimeProvider.System, status);
var loader = new ServerCatalogLoader(fetcher, status);

try
{
    var configs = await loader.LoadAsync(ServerSources.Create(AppPaths.SourceCacheDirectory));
    Console.WriteLine();
    Console.WriteLine($"Loaded {configs.Count} configs");
    foreach (var config in configs.Take(10))
    {
        Console.WriteLine($"  {config.Protocol,-12} {config.Host}:{config.Port}  {ServerDisplayName.Shorten(config.Name)}");
    }

    return 0;
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancelled.");
    return 130;
}
catch (Exception ex)
{
    status.Report(ex.Message, StatusLevel.Error);
    return 1;
}

static string Prefix(StatusLevel level) => level switch
{
    StatusLevel.Ok => "[+]",
    StatusLevel.Warn => "[*]",
    StatusLevel.Error => "[!]",
    _ => "[i]",
};

static void PrintUsage()
{
    Console.WriteLine("SettVPN console harness");
    Console.WriteLine();
    Console.WriteLine("  SettVpn.App --catalog   fetch free-server lists, parse and dedupe");
    Console.WriteLine("  SettVpn.App --version   print version");
}



