using System.Text.Json;
using SettVpn.Infrastructure.Windows.Security;

namespace SettVpn.Infrastructure.Windows.Firewall;

public sealed record FirewallProfileState(string Name, int Action);

/// <summary>
/// Kill switch via Windows Firewall COM (no PowerShell runtime). Backs up profile
/// actions, allows xray/loopback/TUN, then blocks all other outbound traffic.
/// Restore is idempotent and also used by tools/killswitch-restore.ps1.
/// </summary>
public sealed class KillSwitchService
{
    private const string Group = "SettVPN KillSwitch";
    private static readonly int[] Profiles = [1, 2, 4]; // Domain, Private, Public

    private readonly string _backupFile;

    public KillSwitchService(string? backupFile = null)
    {
        _backupFile = backupFile ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SettVPN",
            "killswitch-backup.json");
    }

    public bool IsActive => File.Exists(_backupFile);

    public bool Enable(string xrayPath, IReadOnlyList<string> tunInterfaceIds)    {
        if (!AdminCheck.IsAdmin())
        {
            return false;
        }

        try
        {
            dynamic policy = Create("HNetCfg.FwPolicy2");
            var backup = new List<FirewallProfileState>();
            foreach (var profile in Profiles)
            {
                backup.Add(new FirewallProfileState(ProfileName(profile), (int)policy.DefaultOutboundAction[profile]));
            }

            SaveBackup(backup);
            RemoveRules(policy);
            AddProgramRule((object)policy, "SettVPN KS: xray", xrayPath);
            AddRule((object)policy, "SettVPN KS: loopback", rule => rule.RemoteAddresses = "127.0.0.1/255.255.255.255");

            var index = 0;
            foreach (var id in tunInterfaceIds)
            {
                AddRule((object)policy, $"SettVPN KS: tun {index++}", rule => rule.Interfaces = new object[] { id });
            }

            foreach (var profile in Profiles)
            {
                policy.DefaultOutboundAction[profile] = 0; // NET_FW_ACTION_BLOCK
            }

            return true;
        }
        catch (Exception ex)
        {
            try { File.WriteAllText(_backupFile + ".err", ex.ToString()); } catch (Exception) { }
            Restore();
            return false;
        }
    }

    public bool Restore()
    {
        try
        {
            dynamic policy = Create("HNetCfg.FwPolicy2");
            var backup = LoadBackup();
            if (backup is not null)
            {
                foreach (var profile in backup.Profiles)
                {
                    policy.DefaultOutboundAction[ProfileNumber(profile.Name)] = profile.Action;
                }
            }

            RemoveRules(policy);
            File.Delete(_backupFile);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static dynamic Create(string progId)
    {
        var type = Type.GetTypeFromProgID(progId) ?? throw new InvalidOperationException($"{progId} unavailable");
        return Activator.CreateInstance(type) ?? throw new InvalidOperationException($"{progId} failed");
    }

    private static void AddProgramRule(object policy, string name, string path) =>
        AddRule(policy, name, rule => rule.ApplicationName = path);

    private static void AddRule(dynamic policy, string name, Action<dynamic> configure)
    {
        dynamic rule = Create("HNetCfg.FwRule");
        rule.Name = name;
        rule.Grouping = Group;
        rule.Direction = 2; // NET_FW_RULE_DIR_OUT
        rule.Action = 1; // allow
        rule.Enabled = true;
        rule.Profiles = 0x7FFFFFFF;
        rule.Protocol = 256; // any
        configure(rule);
        policy.Rules.Add(rule);
    }

    private static void RemoveRules(dynamic policy)
    {
        var names = new List<string>();
        foreach (dynamic rule in policy.Rules)
        {
            if (rule.Grouping == Group)
            {
                names.Add((string)rule.Name);
            }
        }

        foreach (var name in names)
        {
            policy.Rules.Remove(name);
        }
    }

    private sealed record Backup(List<FirewallProfileState> Profiles);

    private void SaveBackup(List<FirewallProfileState> profiles)
    {
        var directory = Path.GetDirectoryName(_backupFile);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_backupFile, JsonSerializer.Serialize(new Backup(profiles)));
    }

    private Backup? LoadBackup()
    {
        if (!File.Exists(_backupFile))
        {
            return null;
        }

        var raw = File.ReadAllText(_backupFile);
        return string.IsNullOrWhiteSpace(raw) ? null : JsonSerializer.Deserialize<Backup>(raw);
    }

    private static string ProfileName(int profile) => profile switch
    {
        1 => "Domain",
        2 => "Private",
        _ => "Public",
    };

    private static int ProfileNumber(string profile) => profile switch
    {
        "Domain" => 1,
        "Private" => 2,
        _ => 4,
    };
}




