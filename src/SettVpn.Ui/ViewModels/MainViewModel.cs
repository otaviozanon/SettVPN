using System.Collections.ObjectModel;
using System.IO;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using SettVpn.Application.Localization;
using SettVpn.Application.Servers;
using SettVpn.Application.Sources;
using SettVpn.Application.Status;
using SettVpn.Domain.Formatting;
using SettVpn.Infrastructure.Configuration;
using SettVpn.Infrastructure.Connection;
using SettVpn.Infrastructure.Settings;
using SettVpn.Domain.Configuration;
using SettVpn.Infrastructure.Windows.AutoStart;
using SettVpn.Infrastructure.Xray;
using SettVpn.Ui.Commands;

namespace SettVpn.Ui.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ServerCatalogLoader _loader;
    private readonly PingCoordinator _pinger;
    private readonly ConnectionService _connection;
    private readonly AutoStartService _autoStart;
    private readonly AppSettingsStore _settingsStore;
    private AppSettings _settings;
    private readonly TrafficStatsClient _stats;
    private readonly ServerScanService _scan;
    private readonly StatusReporter _statusReporter;
    private readonly Translator _translator;
    private readonly CountryResolver _countries;
    private readonly DispatcherTimer _timer;

    private string _status = "Ready";
    private bool _isBusy;
    private bool _isConnected;
    private string _exitIp = string.Empty;
    private string _traffic = "↓ 0 B   ↑ 0 B";
    private string _autoStartLabel = "Autostart: OFF";
    private string _languageLabel = "Language: EN";
    private ServerRow? _selectedServer;
    private ServerRow? _connectedServer;
    private string _selectedCountry = "All";
    private bool _useTun;
    private bool _useKillSwitch;
    private readonly List<ServerRow> _allRows = [];
    private string _filterText = string.Empty;
    private string _sortMode = "Ping";
    private bool _sortDescending;
    private double _progressValue;
    private string _progressText = string.Empty;
    private bool _isProgressVisible;

    public MainViewModel(
        ServerCatalogLoader loader,
        PingCoordinator pinger,
        ConnectionService connection,
        AutoStartService autoStart,
        AppSettingsStore settingsStore,
        AppSettings settings,
        TrafficStatsClient stats,
        ServerScanService scan,
        StatusReporter status,
        Translator translator,
        CountryResolver countries)
    {
        _loader = loader;
        _pinger = pinger;
        _connection = connection;
        _autoStart = autoStart;
        _settingsStore = settingsStore;
        _settings = settings;
        _stats = stats;
        _scan = scan;
        _statusReporter = status;
        _translator = translator;
        _countries = countries;

        _statusReporter.Published += OnStatus;
        _translator.Language = settings.Language;

        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        ConnectCommand = new AsyncRelayCommand(ConnectAsync);
        DisconnectCommand = new RelayCommand(Disconnect);
        ToggleAutoStartCommand = new AsyncRelayCommand(ToggleAutoStartAsync);
        ToggleLanguageCommand = new RelayCommand(ToggleLanguage);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += async (_, _) => await RefreshTrafficAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<ServerRow> Servers { get; } = [];

    public ObservableCollection<LogEntry> Logs { get; } = [];

    /// <summary>Full server set; Servers is the filtered/sorted view shown in the list.</summary>
    public IReadOnlyList<ServerRow> AllRows => _allRows;

    public ICommand RefreshCommand { get; }

    public ICommand ConnectCommand { get; }

    public ICommand DisconnectCommand { get; }

    public ICommand ToggleAutoStartCommand { get; }

    public ICommand ToggleLanguageCommand { get; }

    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        set => Set(ref _isBusy, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (Set(ref _isConnected, value))
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionState)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionHint)));
            }
        }
    }

    public string ConnectionState => IsConnected ? "CONNECTED" : "DISCONNECTED";

    public string ConnectionHint => IsConnected ? "Traffic protected" : "Connect to hide your IP";

    public string ExitIp
    {
        get => _exitIp;
        set => Set(ref _exitIp, value);
    }

    public string Traffic
    {
        get => _traffic;
        set => Set(ref _traffic, value);
    }

    public string AutoStartLabel
    {
        get => _autoStartLabel;
        set => Set(ref _autoStartLabel, value);
    }

    public string LanguageLabel
    {
        get => _languageLabel;
        set => Set(ref _languageLabel, value);
    }

    public bool StartMinimized
    {
        get => _settings.StartMinimized;
        set
        {
            if (_settings.StartMinimized == value) return;
            _settings = _settings with { StartMinimized = value };
            _settingsStore.Save(_settings);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartMinimized)));
        }
    }

    public bool StartWithWindows
    {
        get => _settings.StartWithWindows;
        set
        {
            if (_settings.StartWithWindows == value) return;
            _settings = _settings with { StartWithWindows = value };
            _settingsStore.Save(_settings);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartWithWindows)));
            _ = _autoStart.SetEnabledAsync(value, Environment.ProcessPath);
        }
    }

    public bool UseTun
    {
        get => _useTun;
        set => Set(ref _useTun, value);
    }

    public bool UseKillSwitch
    {
        get => _useKillSwitch;
        set => Set(ref _useKillSwitch, value);
    }

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (Set(ref _filterText, value))
            {
                ApplyFilter();
            }
        }
    }

    public string SortMode
    {
        get => _sortMode;
        set
        {
            if (Set(ref _sortMode, value))
            {
                ApplyFilter();
            }
        }
    }

    public bool SortDescending
    {
        get => _sortDescending;
        set { if (Set(ref _sortDescending, value)) ApplyFilter(); }
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => Set(ref _progressValue, value);
    }

    public string ProgressText
    {
        get => _progressText;
        set => Set(ref _progressText, value);
    }

    public bool IsProgressVisible
    {
        get => _isProgressVisible;
        set => Set(ref _isProgressVisible, value);
    }

    public ServerRow? SelectedServer
    {
        get => _selectedServer;
        set => Set(ref _selectedServer, value);
    }

    public ServerRow? ConnectedServer
    {
        get => _connectedServer;
        set => Set(ref _connectedServer, value);
    }

    public string SelectedCountry
    {
        get => _selectedCountry;
        set
        {
            var allLabel = _translator.Translate("All");
            var normalized = string.IsNullOrEmpty(value) || value == allLabel ? "All" : value;
            if (Set(ref _selectedCountry, normalized))
            {
                ApplyFilter();
            }
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            AutoStartLabel = _autoStart.IsEnabled(Environment.ProcessPath)
                ? "Autostart: ON"
                : "Autostart: OFF";
        }
        catch (Exception)
        {
            // Autostart state is informational.
        }

        Log("Ready. Refresh the server list.");
        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        Status = "Loading server lists...";

        try
        {
            var configs = await _loader.LoadAsync(ServerSources.Create(AppPaths.SourceCacheDirectory));
            Status = $"Pinging {configs.Count} servers...";

            var started = DateTime.UtcNow;
            IsProgressVisible = true;
            ProgressValue = 0;
            ProgressText = string.Empty;
            var progress = new Progress<int>(percent =>
            {
                ProgressValue = percent;
                var elapsed = (DateTime.UtcNow - started).TotalSeconds;
                var remaining = percent is > 0 and < 100
                    ? (int)Math.Round(elapsed * (100 - percent) / percent)
                    : 0;
                ProgressText = percent >= 100
                    ? "100%"
                    : percent > 0
                        ? $"{percent}% - ~{remaining}s left"
                        : string.Empty;
            });

            var reachable = await _pinger.PingAllAsync(configs, progress: progress);
            await _countries.ResolveAsync(reachable, _translator.Language);

            _allRows.Clear();
            _allRows.AddRange(reachable.Select(candidate => new ServerRow(candidate)));
            ApplyFilter();
            SelectedServer = Servers.FirstOrDefault();

            // Same pipeline as REFRESH in the PS app: ping, then test a spread sample
            // for stability and measure the real latency through the tunnel.
            var sample = Math.Min(40, reachable.Count);
            Status = $"Testing stability ({sample} sampled)...";
            ProgressValue = 0;
            ProgressText = string.Empty;
            var scanProgress = new Progress<ScanProgress>(value =>
            {
                ProgressValue = value.Percent;
                ProgressText = $"{value.Percent}% - ~{Math.Max(0, Math.Round(value.EtaSeconds))}s left";
                IsProgressVisible = true;
            });

            try
            {
                var pingByKey = reachable.ToDictionary(
                    candidate => candidate.Config.ConfigKey,
                    candidate => candidate.PingMs,
                    StringComparer.OrdinalIgnoreCase);

                var stable = await _scan.ScanAsync(
                    reachable.Select(candidate => candidate.Config).ToList(),
                    new ScanOptions { MaxToTest = 40 },
                    scanProgress);

                foreach (var candidate in stable)
                {
                    if (pingByKey.TryGetValue(candidate.Config.ConfigKey, out var tcpPing))
                    {
                        candidate.PingMs = tcpPing;
                    }
                }

                await _countries.ResolveAsync(stable, _translator.Language);
                _allRows.Clear();
                _allRows.AddRange(stable.Select(candidate => new ServerRow(candidate)));
                ApplyFilter();
                SelectedServer = Servers.FirstOrDefault();
                Status = Servers.Count > 0
                    ? $"{Servers.Count} working servers"
                    : "No working servers - click REFRESH again";
            }
            catch (Exception ex)
            {
                Log($"Stability test failed: {ex.Message}", StatusLevel.Warn);
                Status = $"{reachable.Count} reachable servers (stability test failed)";
            }
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
        finally
        {
            IsBusy = false;
            IsProgressVisible = false;
        }
    }

    public async Task ConnectAsync()
    {
        if (IsBusy)
        {
            return;
        }

        if (SelectedServer is null)
        {
            Status = "Select a server first";
            return;
        }

        await ConnectCoreAsync(SelectedServer);
    }

    private async Task ConnectCoreAsync(ServerRow row)
    {
        IsBusy = true;
        Status = $"Connecting to {row.Name}...";

        try
        {
            var result = await _connection.ConnectAsync(row.Config, UseTun, UseKillSwitch);
            IsConnected = result.Connected;
            ConnectedServer = result.Connected ? row : null;
            ExitIp = result.ExitIp ?? string.Empty;
            if (result.Connected && result.LatencyMs is > 0 and < 9999)
            {
                row.Candidate.RealPingMs = result.LatencyMs;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Servers)));
            }

            Status = result.Connected
                ? $"Connected: {result.ServerName}"
                : result.Error ?? "Connection failed";

            if (result.Connected)
            {
                _timer.Start();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReconnectIfConnectedAsync()
    {
        if (!IsConnected || ConnectedServer is null || IsBusy)
        {
            return;
        }

        var row = ConnectedServer;
        Log("Reconnecting to apply settings...", StatusLevel.Info);
        Disconnect();
        await ConnectCoreAsync(row);
    }

    public void Disconnect()
    {
        _timer.Stop();
        _connection.Disconnect();
        IsConnected = false;
        ConnectedServer = null;
        ExitIp = string.Empty;
        Traffic = "↓ 0 B   ↑ 0 B";
        Status = "Disconnected";
    }

    private async Task ToggleAutoStartAsync()
    {
        var exe = Environment.ProcessPath;
        var enabled = AutoStartLabel.EndsWith("ON", StringComparison.Ordinal);

        var ok = await _autoStart.SetEnabledAsync(!enabled, exe);
        AutoStartLabel = ok && !enabled ? "Autostart: ON" : "Autostart: OFF";
        Status = ok ? "Autostart updated" : "Failed to update autostart";
    }

    public bool ProxyActive => _connection.SystemProxyActive;

    public bool KillSwitchActive => _connection.KillSwitchActive;

    public int SplitRuleCount
    {
        get
        {
            try
            {
                return File.Exists(AppPaths.SplitDirectFile)
                    ? File.ReadAllLines(AppPaths.SplitDirectFile)
                        .Count(line => !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#'))
                    : 0;
            }
            catch (Exception)
            {
                return 0;
            }
        }
    }

    public string SplitLabel => SplitRuleCount > 0
        ? $"{SplitRuleCount} direct rule(s) - TUN mode only"
        : "no rules - TUN mode only";

    public void NotifySplitChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SplitLabel)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SplitRuleCount)));
    }

    public async Task ToggleProxyAsync()
    {
        if (!IsConnected || UseTun)
        {
            Log(UseTun
                ? "Proxy off (TUN covers the whole network)"
                : "System proxy not enabled: connect first", StatusLevel.Warn);
            return;
        }

        if (_connection.SystemProxyActive)
        {
            _connection.DisableSystemProxy();
            Log("System proxy disabled", StatusLevel.Warn);
        }
        else if (await _connection.EnableSystemProxyAsync())
        {
            Log("System proxy enabled (HTTP 127.0.0.1:10809)", StatusLevel.Ok);
        }
        else
        {
            Log("System proxy not enabled: connect first", StatusLevel.Error);
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProxyActive)));
    }

    public async Task ToggleTunAsync()
    {
        UseTun = !UseTun;
        if (!UseTun && UseKillSwitch)
        {
            UseKillSwitch = false;
            Log("Kill switch off (requires TUN mode)", StatusLevel.Warn);
        }

        Log(UseTun
            ? "TUN mode on - routes the whole network (requires admin)"
            : "TUN mode off", UseTun ? StatusLevel.Ok : StatusLevel.Warn);

        await ReconnectIfConnectedAsync();
    }

    public async Task ToggleKillSwitchAsync()
    {
        if (!UseKillSwitch)
        {
            if (!UseTun)
            {
                Log("Kill switch requires TUN mode (turn on TUN first)", StatusLevel.Warn);
                return;
            }

            UseKillSwitch = true;
            Log("Kill switch ON: all traffic outside the tunnel will be blocked", StatusLevel.Warn);
        }
        else
        {
            UseKillSwitch = false;
            Log("Kill switch OFF", StatusLevel.Warn);
        }

        await ReconnectIfConnectedAsync();
    }

    public void ToggleStartMinimized()
    {
        StartMinimized = !StartMinimized;
    }

    public void ToggleStartWithWindows()
    {
        StartWithWindows = !StartWithWindows;
    }

    public void ToggleLanguage()
    {
        _translator.Language = _translator.Language == "pt" ? "en" : "pt";
        _settings = _settings with { Language = _translator.Language };
        _settingsStore.Save(_settings);
        LanguageLabel = _translator.Language == "pt" ? "Language: PT" : "Language: EN";
        LanguageChanged?.Invoke();
    }

    public event Action? LanguageChanged;

    public Translator Translator => _translator;

    private void ApplyFilter()
    {
        var query = _allRows.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(_filterText))
        {
            query = query.Where(row =>
                row.Name.Contains(_filterText, StringComparison.OrdinalIgnoreCase)
                || row.Country.Contains(_filterText, StringComparison.OrdinalIgnoreCase)
                || row.Config.Host.Contains(_filterText, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(_selectedCountry) && _selectedCountry != "All")
        {
            query = query.Where(row =>
                string.Equals(row.Country, _selectedCountry, StringComparison.OrdinalIgnoreCase));
        }

        query = _sortMode switch
        {
            "Country" => query.OrderBy(row => row.Country).ThenBy(row => row.Ping),
            "Name" => query.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase),
            _ => query.OrderBy(row => row.Ping),
        };

        if (_sortDescending)
        {
            query = query.Reverse();
        }

        Servers.Clear();
        foreach (var row in query)
        {
            Servers.Add(row);
        }
    }

    private static string CountryLabel(ServerRow row) => row.Country ?? string.Empty;

    public IReadOnlyList<string> CountryLabels()
    {
        return _allRows
            .Select(CountryLabel)
            .Where(label => !string.IsNullOrEmpty(label))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(label => label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task RefreshTrafficAsync()
    {
        if (!IsConnected)
        {
            return;
        }

        var snapshot = await _stats.QueryAsync(10085, TimeSpan.FromSeconds(2));
        if (snapshot is not null)
        {
            Traffic = $"↓ {ByteSize.Format(snapshot.Down)}   ↑ {ByteSize.Format(snapshot.Up)}";
        }
    }

    public void Log(string message, StatusLevel level = StatusLevel.Info) =>
        OnStatus(new StatusMessage(message, level, DateTimeOffset.Now));

    private void OnStatus(StatusMessage message)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(() => OnStatus(message));
            return;
        }

        Logs.Add(new LogEntry(
            $"[{message.Timestamp:HH:mm:ss}] {message.Message}",
            message.Level));
        while (Logs.Count > 200)
        {
            Logs.RemoveAt(0);
        }
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    public void Dispose()
    {
        _timer.Stop();
        _statusReporter.Published -= OnStatus;
        _connection.Dispose();
    }
}










