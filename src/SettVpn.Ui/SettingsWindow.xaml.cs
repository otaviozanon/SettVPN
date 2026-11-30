using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SettVpn.Ui.ViewModels;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;

namespace SettVpn.Ui;

public partial class SettingsWindow
{
    private static readonly Brush Green = Frozen("#3FB950");
    private static readonly Brush Gold = Frozen("#D4AF37");
    private static readonly Brush Muted = Frozen("#8A8A94");
    private static readonly Brush Border = Frozen("#2A2A30");
    private static readonly Brush TextBrush = Frozen("#C5C5CC");

    private readonly MainViewModel _viewModel;

    public SettingsWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        Loaded += OnLoaded;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        Closed += (_, _) =>
        {
            _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel.LanguageChanged -= OnLanguageChanged;
        };

        btnProxy.Click += async (_, _) =>
        {
            await _viewModel.ToggleProxyAsync();
            Refresh();
        };

        btnTun.Click += async (_, _) =>
        {
            await _viewModel.ToggleTunAsync();
            Refresh();
        };

        btnKs.Click += async (_, _) =>
        {
            await _viewModel.ToggleKillSwitchAsync();
            Refresh();
        };

        btnSplit.Click += (_, _) =>
        {
            var dialog = new SplitWindow(_viewModel.Translator) { Owner = Owner ?? this };
            dialog.ShowDialog();
            _viewModel.NotifySplitChanged();
            Refresh();
        };

        btnStartMin.Click += (_, _) =>
        {
            _viewModel.ToggleStartMinimized();
            Refresh();
        };

        btnStartWin.Click += (_, _) =>
        {
            _viewModel.ToggleStartWithWindows();
            Refresh();
        };

        btnLanguage.Click += (_, _) =>
        {
            _viewModel.ToggleLanguage();
            UiTranslator.Translate(this, _viewModel.Translator);
            Refresh();
        };

        btnInfoProxy.Click += (_, _) => ShowInfo(
            "System proxy",
            "Configures the Windows HTTP proxy (HTTP and HTTPS leave via 127.0.0.1). Only apps that respect the system proxy go through the VPN (browser, Discord text/API).\n\nApps using UDP/WebRTC (Discord voice, games) IGNORE the proxy and go direct. To route everything, use TUN mode.",
            MessageBoxImage.Information);

        btnInfoTun.Click += (_, _) => ShowInfo(
            "TUN mode",
            "Creates a virtual network adapter and routes ALL system traffic through the VPN - including Discord voice (UDP/WebRTC), games and apps that ignore proxies.\n\nDifference: the system proxy only covers apps that respect it; TUN covers everything.\n\nRequires running as administrator.",
            MessageBoxImage.Information);

        btnInfoKs.Click += (_, _) => ShowInfo(
            "Kill switch",
            "Blocks ALL Windows outbound traffic (firewall profiles) except xray, the local proxy and the tunnel interface. If the VPN drops, nothing leaks to the internet.\n\nTUN mode only. Requires admin (UAC). On disconnect the firewall is restored; if the app is killed, the next start restores it (UAC).",
            MessageBoxImage.Warning);

        btnInfoSplit.Click += (_, _) => ShowInfo(
            "Split tunneling",
            "Listed domains and IPs/CIDRs go DIRECT (outside the VPN). Use it for banks, games, sites that block VPNs or your local network.\n\nExamples: netflix.com / 10.0.0.0/8. TUN mode only; applies on reconnect.",
            MessageBoxImage.Information);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.PropertyChanged += OnViewModelChanged;
        _viewModel.LanguageChanged += OnLanguageChanged;
        UiTranslator.Translate(this, _viewModel.Translator);
        Refresh();
    }

    private void OnLanguageChanged()
    {
        UiTranslator.Translate(this, _viewModel.Translator);
        Refresh();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.UseTun)
            or nameof(MainViewModel.UseKillSwitch)
            or nameof(MainViewModel.IsConnected)
            or nameof(MainViewModel.StartMinimized)
            or nameof(MainViewModel.StartWithWindows)
            or nameof(MainViewModel.ProxyActive)
            or nameof(MainViewModel.SplitLabel))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        SetToggle(btnProxy, _viewModel.ProxyActive);
        SetToggle(btnTun, _viewModel.UseTun);
        SetToggle(btnKs, _viewModel.UseKillSwitch, goldWhenOff: _viewModel.UseKillSwitch && !_viewModel.KillSwitchActive);
        SetToggle(btnStartMin, _viewModel.StartMinimized);
        SetToggle(btnStartWin, _viewModel.StartWithWindows);

        lblKs.Text = _viewModel.KillSwitchActive
            ? T("ACTIVE - nothing leaks outside the tunnel")
            : T("blocks everything outside the tunnel · TUN only");
        lblKs.Foreground = _viewModel.KillSwitchActive ? Green : Muted;

        var rules = _viewModel.SplitRuleCount;
        lblSplit.Text = rules > 0
            ? string.Format(T("{0} direct rule(s) - TUN mode only"), rules)
            : T("no rules - TUN mode only");

        var portuguese = _viewModel.Translator.Language == "pt";
        btnLanguage.Content = portuguese ? "PORTUGUÃŠS" : "ENGLISH";
        btnLanguage.Foreground = portuguese ? Gold : TextBrush;
    }

    private string T(string text) => _viewModel.Translator.Translate(text);

    private static void SetToggle(Button button, bool on, bool goldWhenOff = false)    {
        button.Content = on ? "ON" : "OFF";
        button.Foreground = on ? (goldWhenOff ? Gold : Green) : Muted;
        button.BorderBrush = on ? (goldWhenOff ? Gold : Green) : Border;
    }

    private void ShowInfo(string title, string body, MessageBoxImage image)    {
        System.Windows.MessageBox.Show(this, body, title, MessageBoxButton.OK, image);
    }

    private static Brush Frozen(string hex)
    {
        var brush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

