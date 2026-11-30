using System.Text.Json.Nodes;
using SettVpn.Protocols.Parameters;

namespace SettVpn.Xray;

/// <summary>Port of New-StreamSettings.</summary>
public static class StreamSettingsBuilder
{
    public static JsonObject Build(IReadOnlyDictionary<string, string> parameters)
    {
        var network = parameters.Get("type", "tcp");
        var security = parameters.Get("security", "none");

        var stream = new JsonObject
        {
            ["network"] = network,
            ["security"] = security,
        };

        if (Is(security, "tls"))
        {
            var tls = new JsonObject();
            var sni = parameters.Get("sni");
            if (sni.Length == 0)
            {
                sni = parameters.Get("host");
            }

            if (sni.Length > 0)
            {
                tls["serverName"] = sni;
            }

            var alpn = parameters.Get("alpn");
            if (alpn.Length > 0)
            {
                tls["alpn"] = ToJsonArray(alpn.Split(','));
            }

            var fingerprint = parameters.Get("fp");
            if (fingerprint.Length > 0)
            {
                tls["fingerprint"] = fingerprint;
            }

            stream["tlsSettings"] = tls;
        }
        else if (Is(security, "reality"))
        {
            var reality = new JsonObject();
            var sni = parameters.Get("sni");
            if (sni.Length > 0)
            {
                reality["serverName"] = sni;
            }

            var fingerprint = parameters.Get("fp");
            if (fingerprint.Length > 0)
            {
                reality["fingerprint"] = fingerprint;
            }

            var publicKey = parameters.Get("pbk");
            if (publicKey.Length > 0)
            {
                reality["publicKey"] = publicKey;
            }

            var shortId = parameters.Get("sid");
            if (shortId.Length > 0)
            {
                reality["shortId"] = shortId;
            }

            var spiderX = parameters.Get("spx");
            if (spiderX.Length > 0)
            {
                reality["spiderX"] = spiderX;
            }

            stream["realitySettings"] = reality;
        }

        if (Is(network, "tcp"))
        {
            if (Is(parameters.Get("headerType"), "http"))
            {
                var request = new JsonObject();
                var path = parameters.Get("path");
                if (path.Length > 0)
                {
                    request["path"] = ToJsonArray([path]);
                }

                var host = parameters.Get("host");
                if (host.Length > 0)
                {
                    request["headers"] = new JsonObject { ["Host"] = ToJsonArray([host]) };
                }

                var header = new JsonObject { ["type"] = "http" };
                if (request.Count > 0)
                {
                    header["request"] = request;
                }

                stream["tcpSettings"] = new JsonObject { ["header"] = header };
            }
        }
        else if (Is(network, "ws"))
        {
            var webSocket = new JsonObject();
            var path = parameters.Get("path");
            if (path.Length > 0)
            {
                webSocket["path"] = path;
            }

            var host = parameters.Get("host");
            if (host.Length > 0)
            {
                webSocket["headers"] = new JsonObject { ["Host"] = host };
            }

            stream["wsSettings"] = webSocket;
        }
        else if (Is(network, "grpc"))
        {
            var grpc = new JsonObject();
            var serviceName = parameters.Get("serviceName");
            if (serviceName.Length > 0)
            {
                grpc["serviceName"] = serviceName;
            }

            stream["grpcSettings"] = grpc;
        }
        else if (Is(network, "xhttp"))
        {
            var xhttp = new JsonObject();
            var path = parameters.Get("path");
            if (path.Length > 0)
            {
                xhttp["path"] = path;
            }

            var host = parameters.Get("host");
            if (host.Length > 0)
            {
                xhttp["host"] = host;
            }

            var mode = parameters.Get("mode");
            if (mode.Length > 0)
            {
                xhttp["mode"] = mode;
            }

            stream["xhttpSettings"] = xhttp;
        }

        return stream;
    }

    private static JsonArray ToJsonArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
        {
            array.Add(JsonValue.Create(value));
        }

        return array;
    }

    private static bool Is(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}

