using System.IO;
using System.Text;
using System.Windows;
using SettVpn.Application.Localization;
using SettVpn.Infrastructure.Configuration;

namespace SettVpn.Ui;

public partial class SplitWindow
{
    private readonly Translator? _translator;

    public SplitWindow(Translator? translator = null)
    {
        _translator = translator;
        InitializeComponent();
        Loaded += OnLoaded;
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);

        btnOk.Click += (_, _) =>
        {
            try
            {
                var lines = txtRules.Text
                    .Split(["\r\n", "\n"], StringSplitOptions.None)
                    .Select(line => line.Trim())
                    .Where(line => line.Length > 0 && !line.StartsWith('#'))
                    .ToArray();

                File.WriteAllLines(AppPaths.SplitDirectFile, lines, new UTF8Encoding(false));
                DialogResult = true;
            }
            catch (Exception)
            {
                DialogResult = false;
            }
        };

        btnCancel.Click += (_, _) => DialogResult = false;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_translator is not null)
        {
            UiTranslator.Translate(this, _translator);
        }

        try
        {
            txtRules.Text = File.Exists(AppPaths.SplitDirectFile)
                ? File.ReadAllText(AppPaths.SplitDirectFile).TrimEnd()
                : string.Empty;
        }
        catch (Exception)
        {
            txtRules.Text = string.Empty;
        }
    }
}
