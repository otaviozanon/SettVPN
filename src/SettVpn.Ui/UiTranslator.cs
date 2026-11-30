using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using SettVpn.Application.Localization;
using Button = System.Windows.Controls.Button;

namespace SettVpn.Ui;

/// <summary>Port of Translate-UiTree: swaps static XAML text for the current language.</summary>
public static class UiTranslator
{
    public static void Translate(DependencyObject root, Translator translator)
    {
        if (root is Window window)
        {
            window.Title = translator.Translate(window.Title);
        }

        if (root is TextBlock textBlock && !string.IsNullOrEmpty(textBlock.Text))
        {
            textBlock.Text = translator.Translate(textBlock.Text);
        }
        else if (root is Button button && button.Content is string content && content.Length > 0)
        {
            button.Content = translator.Translate(content);
        }

        if (root is FrameworkElement element && element.ToolTip is string toolTip)
        {
            element.ToolTip = translator.Translate(toolTip);
        }

        foreach (var child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject dependencyObject)
            {
                Translate(dependencyObject, translator);
            }
        }
    }
}

