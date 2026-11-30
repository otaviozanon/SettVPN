namespace SettVpn.Application.Sources;

public enum ServerSourceKind
{
    /// <summary>HTML/markdown table with &lt;code&gt;share-link&lt;/code&gt; entries.</summary>
    ReadmeTable,

    /// <summary>Plain text list (or a whole-body base64 subscription) with one link per line.</summary>
    LinkList,
}

public sealed record ServerSource(string Url, string CachePath, string Label, ServerSourceKind Kind);
