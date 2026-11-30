using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SettVpn.Application.Localization;
using SettVpn.Application.Status;
using SettVpn.Domain.Formatting;
using SettVpn.Ui.ViewModels;
using Brush = System.Windows.Media.Brush;

namespace SettVpn.Ui;

public partial class MainWindow
{
    private static readonly Brush Green = Frozen("#3FB950");
    private static readonly Brush Red = Frozen("#DA3633");
    private static readonly Brush Gold = Frozen("#D4AF37");
    private static readonly Brush Muted = Frozen("#8A8A94");
    private static readonly Brush TextBrush = Frozen("#C5C5CC");

    private MainViewModel? _viewModel;
    private Translator? _translator;
    private string _countrySignature = string.Empty;
    private bool _countryUpdating;
    private bool _populateQueued;

    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel = DataContext as MainViewModel;
        if (_viewModel is null)
        {
            return;
        }

        _translator = _viewModel.Translator;
        _viewModel.LanguageChanged += ApplyLanguage;

        lblVersion.Text = $"v{typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "2.0.0"}";

        btnConnect.Click += async (_, _) => await _viewModel.ConnectAsync();
        btnConnectSelected.Click += async (_, _) => await _viewModel.ConnectAsync();
        btnDisconnect.Click += (_, _) => _viewModel.Disconnect();
        btnChange.Click += async (_, _) => await _viewModel.RefreshAsync();
        btnSettings.Click += (_, _) =>
        {
            try
            {
                var settings = new SettingsWindow(_viewModel) { Owner = this };
                settings.Show();
                settings.Activate();
            }
            catch (Exception ex)
            {
                _viewModel.Log($"Failed to open settings: {ex.Message}", StatusLevel.Error);
            }
        };

        btnSort.Click += (_, _) =>
        {
            _viewModel.SortDescending = !_viewModel.SortDescending;
            icoSort.Text = _viewModel.SortDescending ? "\uE70D" : "\uE70E";
            _viewModel.Log(
                _viewModel.SortDescending
                    ? "Sorted by latency: highest first"
                    : "Sorted by latency: lowest first");        };

        btnCopyLog.Click += (_, _) =>
        {
            var text = string.Join(Environment.NewLine, _viewModel.Logs.Select(entry => entry.Text));
            if (text.Length == 0)
            {
                text = lblLog.Text;
            }

            System.Windows.Clipboard.SetText(text);
            lblLog.Text = $"Activity copied ({_viewModel.Logs.Count} lines)";
        };

        txtSearch.TextChanged += (_, _) =>
        {
            lblSearchHint.Visibility = txtSearch.Text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            _viewModel.FilterText = txtSearch.Text;
            PopulateServerList();
        };

        cbCountry.SelectionChanged += (_, _) =>
        {
            if (_countryUpdating)
            {
                return;
            }

            _viewModel.SelectedCountry = cbCountry.SelectedItem as string ?? "All";
            PopulateServerList();
        };

        lstServers.SelectionChanged += (_, _) =>
        {
            if (lstServers.SelectedItem is ListBoxItem { Tag: ServerRow row })
            {
                _viewModel.SelectedServer = row;
            }
        };

        _viewModel.Servers.CollectionChanged += OnServersChanged;
        _viewModel.Logs.CollectionChanged += OnLogsChanged;
        _viewModel.PropertyChanged += OnViewModelChanged;

        foreach (var entry in _viewModel.Logs)
        {
            AppendLogItem(entry);
        }

        UpdateGuiStatus();
        PopulateServerList();
        ApplyLanguage();
    }

    private string T(string text) => _translator?.Translate(text) ?? text;

    private void ApplyLanguage()
    {
        if (_translator is null)
        {
            return;
        }

        UiTranslator.Translate(this, _translator);
        UpdateGuiStatus();
        PopulateServerList();
    }

    private void OnServersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_populateQueued)
        {
            return;
        }

        _populateQueued = true;
        Dispatcher.BeginInvoke(() =>
        {
            _populateQueued = false;
            PopulateServerList();
        });
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                foreach (var entry in e.NewItems?.OfType<LogEntry>() ?? [])
                {
                    AppendLogItem(entry);
                }

                break;
            case NotifyCollectionChangedAction.Remove:
                while (lstLog.Items.Count > 200)
                {
                    lstLog.Items.RemoveAt(0);
                }

                break;
            case NotifyCollectionChangedAction.Reset:
                lstLog.Items.Clear();
                break;
        }
    }

    private void AppendLogItem(LogEntry entry)
    {
        var item = new ListBoxItem
        {
            Content = entry.Text,
            Foreground = entry.Level switch
            {
                StatusLevel.Ok => Green,
                StatusLevel.Warn => Gold,
                StatusLevel.Error => Red,
                _ => Muted,
            },
            FontSize = 10,
        };

        lstLog.Items.Add(item);
        lstLog.ScrollIntoView(item);
        while (lstLog.Items.Count > 200)
        {
            lstLog.Items.RemoveAt(0);
        }
    }

    private void PopulateServerList()
    {
        var vm = _viewModel;
        if (vm is null)
        {
            return;
        }

        lstServers.Items.Clear();
        var style = (Style)FindResource("ServerItemStyle");

        UpdateCountryFilter();

        var servers = vm.Servers.ToList();
        var q = (txtSearch.Text ?? string.Empty).Trim().ToLowerInvariant();
        var country = cbCountry.SelectedItem as string ?? string.Empty;
        var allLabel = T("All");
        var filtering = q.Length > 0 || (country.Length > 0 && country != allLabel);
        lblCount.Text = filtering ? string.Format(T("{0} of {1}"), servers.Count, vm.AllRows.Count) : string.Empty;

        if (servers.Count == 0)
        {
            var placeholder = new ListBoxItem
            {
                Style = style,
                Foreground = Muted,
                FontSize = 12,
                IsEnabled = false,
                Opacity = 0.6,
                Content = country.Length > 0 && country != allLabel
                    ? string.Format(T("No servers in {0}"), country)
                    : q.Length > 0
                        ? string.Format(T("No servers matching '{0}'"), q)
                        : T("No servers - click REFRESH"),
            };

            lstServers.Items.Add(placeholder);
            lblLog.Text = vm.Status;
            return;
        }

        foreach (var cfg in servers)
        {
            var ping = cfg.Ping;
            var color = PingBrush(ping);

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });

            var tPing = new TextBlock
            {
                Text = cfg.PingText,
                Foreground = cfg.HasRealPing ? color : Muted,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(tPing, 0);

            var tTcp = new TextBlock
            {
                Text = cfg.TcpPing >= 9999 ? "dead" : $"{cfg.TcpPing} ms",
                Foreground = PingBrush(cfg.TcpPing),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(tTcp, 1);

            var tName = new TextBlock
            {
                Text = ServerDisplayName.Shorten(cfg.Config.Name, 34),
                Foreground = TextBrush,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(tName, 2);

            var tCountry = new TextBlock
            {
                Text = cfg.Country,
                Foreground = Muted,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Right,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            if (string.IsNullOrEmpty(cfg.Country))
            {
                tCountry.Visibility = Visibility.Collapsed;
            }

            Grid.SetColumn(tCountry, 3);

            row.Children.Add(tPing);
            row.Children.Add(tTcp);
            row.Children.Add(tName);
            row.Children.Add(tCountry);

            var item = new ListBoxItem
            {
                Style = style,
                FontSize = 12,
                Content = row,
                Tag = cfg,
                ToolTip = cfg.HasRealPing
                    ? $"TCP {cfg.TcpPing} ms | tunnel {cfg.Ping} ms"
                    : $"TCP {cfg.TcpPing} ms | tunnel latency not measured yet",
            };

            lstServers.Items.Add(item);
        }

        lblLog.Text = vm.Status;
    }

    private void UpdateCountryFilter()
    {
        var vm = _viewModel;
        if (vm is null)
        {
            return;
        }

        var countries = vm.CountryLabels();
        var signature = string.Join('|', countries) + "#" + vm.Translator.Language;
        if (signature == _countrySignature)
        {
            return;
        }

        _countrySignature = signature;
        _countryUpdating = true;
        try
        {
            var previous = cbCountry.SelectedItem as string;
            cbCountry.Items.Clear();
            cbCountry.Items.Add(T("All"));
            foreach (var country in countries)
            {
                cbCountry.Items.Add(country);
            }

            if (previous is not null && cbCountry.Items.Contains(previous))
            {
                cbCountry.SelectedItem = previous;
            }
            else
            {
                cbCountry.SelectedIndex = 0;
            }

            vm.SelectedCountry = cbCountry.SelectedItem as string ?? "All";        }
        finally
        {
            _countryUpdating = false;
        }
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.IsConnected)
            or nameof(MainViewModel.ConnectedServer)
            or nameof(MainViewModel.Status)
            or nameof(MainViewModel.ExitIp)
            or nameof(MainViewModel.Traffic)
            or nameof(MainViewModel.IsBusy)
            or nameof(MainViewModel.ProgressValue)
            or nameof(MainViewModel.ProgressText)
            or nameof(MainViewModel.IsProgressVisible)
            or nameof(MainViewModel.Servers))
        {
            UpdateGuiStatus();
            if (e.PropertyName == nameof(MainViewModel.Servers))
            {
                PopulateServerList();
            }
        }
    }

    private void UpdateGuiStatus()
    {
        var vm = _viewModel;
        if (vm is null)
        {
            return;
        }

        var cfg = vm.ConnectedServer;
        if (cfg is not null)
        {
            lblStatus.Text = T("CONNECTED");
            lblStatus.Foreground = Green;
            dotStatus.Fill = Green;

            var serverLabel = cfg.Config.Name;
            if (!string.IsNullOrEmpty(cfg.Country))
            {
                serverLabel += $"  ({cfg.Country})";
            }

            lblServer.Text = serverLabel;

            var pingLine = cfg.HasRealPing
                ? $"Ping: {cfg.Ping}ms (tcp {cfg.TcpPing}ms)"
                : $"Ping: {cfg.Ping}ms (tcp)";
            pingLine += $"  |  {cfg.Config.Protocol}  |  {cfg.Config.Host}:{cfg.Config.Port}";
            if (!string.IsNullOrEmpty(vm.ExitIp))
            {
                pingLine += $"  |  exit: {vm.ExitIp}";
            }

            lblPing.Text = pingLine;
        }
        else
        {
            lblStatus.Text = T("DISCONNECTED");
            lblStatus.Foreground = Red;
            dotStatus.Fill = Red;
            lblServer.Text = T("Not connected");
            lblPing.Text = T("Connect to hide your IP");
        }

        lblTraffic.Text = vm.Traffic;
        lblLog.Text = vm.Status;
        pnlTraffic.Visibility = cfg is not null ? Visibility.Visible : Visibility.Hidden;

        btnConnect.IsEnabled = !vm.IsBusy && vm.Servers.Count > 0;
        btnConnectSelected.IsEnabled = !vm.IsBusy && vm.Servers.Count > 0;
        btnChange.IsEnabled = !vm.IsBusy;
        btnDisconnect.IsEnabled = !vm.IsBusy && cfg is not null;

        pbScan.Value = vm.ProgressValue;
        lblProgress.Text = vm.ProgressText;
        var progressVisibility = vm.IsProgressVisible ? Visibility.Visible : Visibility.Collapsed;
        pbScan.Visibility = progressVisibility;
        pnlProgress.Visibility = progressVisibility;
    }

    private static Brush PingBrush(int milliseconds) => milliseconds switch
    {
        < 300 => Green,
        < 700 => Gold,
        _ => Red,
    };

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }
}



