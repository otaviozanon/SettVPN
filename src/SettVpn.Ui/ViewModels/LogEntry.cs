using SettVpn.Application.Status;

namespace SettVpn.Ui.ViewModels;

public sealed record LogEntry(string Text, StatusLevel Level);
