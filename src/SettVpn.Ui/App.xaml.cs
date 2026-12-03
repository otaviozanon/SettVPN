using System.IO;
using System.Net.Http;
using System.Windows;
using SettVpn.Application.Localization;
using SettVpn.Application.Servers;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Connection;
using SettVpn.Infrastructure.GeoIp;
using SettVpn.Infrastructure.Http;
using SettVpn.Infrastructure.Logging;
using SettVpn.Infrastructure.Networking;
using SettVpn.Infrastructure.Windows.AutoStart;
using SettVpn.Infrastructure.Windows.Proxy;
using SettVpn.Infrastructure.Xray;
using SettVpn.Ui.Lifecycle;
using SettVpn.Ui.ViewModels;
using Forms = System.Windows.Forms;

namespace SettVpn.Ui;

public partial class App : System.Windows.Application
{
    private MainViewModel? _viewModel;
    private Forms.NotifyIcon? _tray;
    private HttpClient? _http;
    private MainWindow? _window;
    private SingleInstance? _instance;

    public static bool IsExiting { get; private set; }

    public static void ExitForUpdate()
    {
        IsExiting = true;
        Current.Shutdown();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--supervise", StringComparison.OrdinalIgnoreCase))
        {
            var exitCode = SettVpn.Infrastructure.Windows.Tun.TunSupervisor.Run(e.Args[1]);
            Shutdown(exitCode);
            return;
        }

        if (e.Args.Length >= 1 && string.Equals(e.Args[0], "--cleanup-tun", StringComparison.OrdinalIgnoreCase))
        {
            SettVpn.Infrastructure.Windows.Tun.TunSupervisor.CleanupElevated();
            Shutdown(0);
            return;
        }

        if (e.Args.Length >= 1 && string.Equals(e.Args[0], "--restore-firewall", StringComparison.OrdinalIgnoreCase))
        {
            new SettVpn.Infrastructure.Windows.Firewall.KillSwitchService().Restore();
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(SettVpn.Infrastructure.Configuration.AppPaths.DataDirectory, "ui-crash.log"),
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {args.Exception}{Environment.NewLine}");
            }
            catch (Exception)
            {
                // Crash logging is best-effort.
            }
        };

        _instance = new SingleInstance("SettVPN_SingleInstance_Mutex_v2", "SettVPN_Activate_v2");
        try
        {
            Directory.CreateDirectory(SettVpn.Infrastructure.Configuration.AppPaths.DataDirectory);
            File.AppendAllText(
                Path.Combine(SettVpn.Infrastructure.Configuration.AppPaths.DataDirectory, "ui-start.log"),
                $"{DateTime.Now:HH:mm:ss} pid={Environment.ProcessId} first={_instance.IsFirstInstance}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // Diagnostic only.
        }

        if (!_instance.IsFirstInstance)
        {
            _instance.Dispose();
            _instance = null;
            Shutdown();
            return;
        }

        try
        {
            new SystemProxy().RestoreOrphan();
        }
        catch (Exception)
        {
            // Orphan proxy restore is best-effort.
        }

        SettVpn.Infrastructure.Windows.Tun.TunSupervisor.CleanupOrphan();
        SettVpn.Infrastructure.Xray.XrayStateStore.CleanupOrphans();

        _instance.ListenForActivation(() => Dispatcher.Invoke(ShowMainWindow));

        var status = new StatusReporter();
        var log = new AppLog(AppPaths.AppLog);
        status.Published += message => log.Write(message.Message, message.Level);

        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("SettVPN/0.1");

        var cache = new HttpContentCache(_http, TimeProvider.System, status);
        var loader = new ServerCatalogLoader(cache, status);
        var pinger = new PingCoordinator(new TcpPinger(), status);
        var geo = GeoIpDatabase.Load(AppPaths.GeoIpFile);
        var countries = new CountryResolver(
            new DnsHostResolver(),
            ip => geo?.GetCountryCode(ip) ?? string.Empty,
            new IpApiCountryClient(_http));

        var manager = new XrayProcessManager(
            AppPaths.XrayExecutable,
            Path.Combine(AppPaths.DataDirectory, "config.json"),
            Path.Combine(AppPaths.DataDirectory, "xray.log"));

        var killSwitch = new SettVpn.Infrastructure.Windows.Firewall.KillSwitchService();
        var connection = new ConnectionService(
            manager, new SystemProxy(), status,
            killSwitch: killSwitch);
        var stats = new TrafficStatsClient(AppPaths.XrayExecutable);
        var tester = new ServerStabilityTester(AppPaths.XrayExecutable, Path.Combine(AppPaths.DataDirectory, "scan"));
        var scan = new ServerScanService(tester, status);
        var autoStart = new AutoStartService();
        var settingsStore = new SettVpn.Infrastructure.Settings.AppSettingsStore(AppPaths.SettingsFile);
        var settings = settingsStore.Load();

        SettVpn.Infrastructure.Startup.EnvironmentInitializer.Initialize();

        _viewModel = new MainViewModel(
            loader,
            pinger,
            connection,
            autoStart,
            settingsStore,
            settings,
            stats,
            scan,
            status,
            new Translator(),
            countries);

        if (!File.Exists(AppPaths.XrayExecutable))
        {
            status.Report($"v2ray.exe not found at {AppPaths.XrayExecutable}", StatusLevel.Warn);
        }

        _window = new MainWindow { DataContext = _viewModel };
        MainWindow = _window;
        _window.Show();
        if (settings.StartMinimized)
        {
            _window.Hide();
        }

        SetupTray();
        _viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.IsConnected))
            {
                UpdateTrayState();
            }
        };
        _ = _viewModel.InitializeAsync();
        _ = UpdateWindow.CheckAsync(_window, _viewModel, _http);
    }

    public void ShowMainWindow()
    {
        if (_window is null)
        {
            return;
        }

        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    private void SetupTray()
    {
        _tray = new Forms.NotifyIcon
        {
            Text = "SETT VPN",
            Icon = LoadTrayIcon(),
            Visible = true,
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, (_, _) => Dispatcher.Invoke(ShowMainWindow));
        menu.Items.Add("Connect", null, (_, _) => Dispatcher.Invoke(() => _ = _viewModel?.ConnectAsync()));
        menu.Items.Add("Disconnect", null, (_, _) => Dispatcher.Invoke(() => _viewModel?.Disconnect()));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(ExitApplication));
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => Dispatcher.Invoke(ShowMainWindow);
    }

    /// <summary>Uses the exe icon so the tray matches the taskbar and Explorer.</summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            return Environment.ProcessPath is { } exe
                ? System.Drawing.Icon.ExtractAssociatedIcon(exe) ?? System.Drawing.SystemIcons.Application
                : System.Drawing.SystemIcons.Application;
        }
        catch (Exception)
        {
            return System.Drawing.SystemIcons.Application;
        }
    }

    private void UpdateTrayState()
    {
        if (_tray is null || _viewModel is null)
        {
            return;
        }

        _tray.Text = _viewModel.IsConnected ? "SettVPN - connected" : "SettVPN";
    }

    private void ExitApplication()
    {
        IsExiting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _viewModel?.Dispose();
        _http?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}












