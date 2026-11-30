using System.Text.Json.Nodes;
using SettVpn.Domain.Servers;
using SettVpn.Protocols.Parameters;

namespace SettVpn.Xray;

/// <summary>Port of Generate-V2RayConfig (the JSON document, not the file write).</summary>
public static class XrayConfigBuilder
{
    private const int DefaultSocksPort = 10808;
    private const int DefaultHttpPort = 10809;

    public static XrayBuildResult Build(ServerConfig config, XrayOptions options)
    {
        var parameters = TransportParameters.Parse(config.Parameters);
        if (Is(parameters.Get("type", "tcp"), "xhttp"))
        {
            return XrayBuildResult.Rejected("transport xhttp not supported by this v2ray build");
        }

        var socksPort = options.SocksPort > 0 ? options.SocksPort : DefaultSocksPort;
        var httpPort = options.HttpPort > 0 ? options.HttpPort : DefaultHttpPort;

        var inbounds = new JsonArray
        {
            new JsonObject
            {
                ["listen"] = "127.0.0.1",
                ["port"] = socksPort,
                ["protocol"] = "socks",
                ["tag"] = "socks-in",
                ["settings"] = new JsonObject
                {
                    ["auth"] = "noauth",
                    ["udp"] = true,
                },
            },
            new JsonObject
            {
                ["listen"] = "127.0.0.1",
                ["port"] = httpPort,
                ["protocol"] = "http",
                ["tag"] = "http-in",
                ["settings"] = new JsonObject(),
            },
        };

        if (options.Tun)
        {
            inbounds.Add(new JsonObject
            {
                ["tag"] = "tun-in",
                ["protocol"] = "tun",
                ["settings"] = new JsonObject
                {
                    ["mtu"] = 1500,
                    ["gateway"] = Strings("10.0.0.1/16", "fc00::1/64"),
                    ["dns"] = Strings("1.1.1.1", "8.8.8.8"),
                    ["autoSystemRoutingTable"] = Strings("0.0.0.0/0", "::/0"),
                    ["autoOutboundsInterface"] = "auto",
                },
            });
        }

        var routingRules = new JsonArray();
        JsonObject? api = null;
        JsonObject? stats = null;
        JsonObject? policy = null;

        if (options.ApiPort > 0)
        {
            api = new JsonObject
            {
                ["tag"] = "api",
                ["services"] = Strings("StatsService"),
            };
            stats = new JsonObject();
            policy = new JsonObject
            {
                ["system"] = new JsonObject
                {
                    ["statsInboundUplink"] = true,
                    ["statsInboundDownlink"] = true,
                },
            };
            inbounds.Add(new JsonObject
            {
                ["listen"] = "127.0.0.1",
                ["port"] = options.ApiPort,
                ["protocol"] = "dokodemo-door",
                ["settings"] = new JsonObject { ["address"] = "127.0.0.1" },
                ["tag"] = "api",
            });
            routingRules.Add(new JsonObject
            {
                ["type"] = "field",
                ["inboundTag"] = Strings("api"),
                ["outboundTag"] = "api",
            });
        }

        if (options.Tun)
        {
            foreach (var rule in SplitRoutingRules.Build(options.SplitDirectLines))
            {
                routingRules.Add(rule!.DeepClone());
            }
        }

        var outbounds = new JsonArray();
        switch (config)
        {
            case VlessConfig vless:
            {
                var stream = StreamSettingsBuilder.Build(parameters);
                var user = new JsonObject
                {
                    ["id"] = vless.Uuid,
                    ["encryption"] = parameters.Get("encryption", "none"),
                };

                var flow = parameters.Get("flow");
                if (flow.Length > 0)
                {
                    user["flow"] = flow;
                }

                var settings = new JsonObject
                {
                    ["vnext"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["address"] = vless.Host,
                            ["port"] = vless.Port,
                            ["users"] = new JsonArray { user },
                        },
                    },
                };

                var packetEncoding = parameters.Get("packetEncoding");
                if (packetEncoding.Length > 0)
                {
                    settings["packetEncoding"] = packetEncoding;
                }

                outbounds.Add(new JsonObject
                {
                    ["protocol"] = "vless",
                    ["settings"] = settings,
                    ["streamSettings"] = stream,
                });
                break;
            }

            case ShadowsocksConfig shadowsocks:
            {
                var network = parameters.Get("type", "tcp");
                if (string.Equals(shadowsocks.Method, "unknown", StringComparison.OrdinalIgnoreCase)
                    || !Is(network, "tcp"))
                {
                    return XrayBuildResult.Rejected(
                        $"unsupported Shadowsocks config (method: {shadowsocks.Method}, transport: {network})");
                }

                outbounds.Add(new JsonObject
                {
                    ["protocol"] = "shadowsocks",
                    ["settings"] = new JsonObject
                    {
                        ["servers"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["address"] = shadowsocks.Host,
                                ["port"] = shadowsocks.Port,
                                ["method"] = shadowsocks.Method,
                                ["password"] = shadowsocks.Password,
                            },
                        },
                    },
                });
                break;
            }

            case TrojanConfig trojan:
            {
                var stream = StreamSettingsBuilder.Build(parameters);
                if (Is(stream["security"]!.GetValue<string>(), "none"))
                {
                    stream["security"] = "tls";
                }

                if (Is(stream["security"]!.GetValue<string>(), "tls"))
                {
                    var tlsSettings = stream["tlsSettings"] as JsonObject ?? new JsonObject();
                    if (!tlsSettings.ContainsKey("serverName"))
                    {
                        var sni = parameters.Get("sni", trojan.Host);
                        if (sni.Length > 0)
                        {
                            tlsSettings["serverName"] = sni;
                        }
                    }

                    stream["tlsSettings"] = tlsSettings;
                }

                outbounds.Add(new JsonObject
                {
                    ["protocol"] = "trojan",
                    ["settings"] = new JsonObject
                    {
                        ["servers"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["address"] = trojan.Host,
                                ["port"] = trojan.Port,
                                ["password"] = trojan.Password,
                            },
                        },
                    },
                    ["streamSettings"] = stream,
                });
                break;
            }

            case VmessConfig vmess:
            {
                var network = vmess.Network.Length > 0 ? vmess.Network : "tcp";
                if (!Is(network, "tcp") && !Is(network, "ws"))
                {
                    return XrayBuildResult.Rejected($"unsupported VMess transport: {network}");
                }

                var stream = new JsonObject { ["network"] = network };
                if (Is(vmess.Tls, "tls"))
                {
                    var tlsSettings = new JsonObject();
                    var sni = vmess.Sni.Length > 0 ? vmess.Sni : vmess.WebSocketHost;
                    if (sni.Length > 0)
                    {
                        tlsSettings["serverName"] = sni;
                    }

                    if (vmess.Alpn.Length > 0)
                    {
                        tlsSettings["alpn"] = Strings(vmess.Alpn.Split(','));
                    }

                    if (vmess.Fingerprint.Length > 0)
                    {
                        tlsSettings["fingerprint"] = vmess.Fingerprint;
                    }

                    stream["security"] = "tls";
                    stream["tlsSettings"] = tlsSettings;
                }

                if (Is(network, "ws"))
                {
                    var webSocket = new JsonObject();
                    if (vmess.WebSocketPath.Length > 0)
                    {
                        webSocket["path"] = vmess.WebSocketPath;
                    }

                    if (vmess.WebSocketHost.Length > 0)
                    {
                        webSocket["headers"] = new JsonObject { ["Host"] = vmess.WebSocketHost };
                    }

                    stream["wsSettings"] = webSocket;
                }

                outbounds.Add(new JsonObject
                {
                    ["protocol"] = "vmess",
                    ["settings"] = new JsonObject
                    {
                        ["vnext"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["address"] = vmess.Host,
                                ["port"] = vmess.Port,
                                ["users"] = new JsonArray
                                {
                                    new JsonObject
                                    {
                                        ["id"] = vmess.Uuid,
                                        ["alterId"] = vmess.AlterId,
                                        ["security"] = vmess.Security,
                                    },
                                },
                            },
                        },
                    },
                    ["streamSettings"] = stream,
                });
                break;
            }
        }

        if (options.Tun)
        {
            outbounds.Add(new JsonObject
            {
                ["protocol"] = "freedom",
                ["tag"] = "direct",
            });
        }

        var document = new JsonObject
        {
            ["log"] = new JsonObject
            {
                ["loglevel"] = "warning",
                ["error"] = options.LogPath,
            },
            ["inbounds"] = inbounds,
            ["outbounds"] = outbounds,
        };

        if (api is not null)
        {
            document["api"] = api;
            document["stats"] = stats;
            document["policy"] = policy;
        }

        if (routingRules.Count > 0)
        {
            document["routing"] = new JsonObject { ["rules"] = routingRules };
        }

        return XrayBuildResult.Built(document);
    }

    private static JsonArray Strings(params string[] values)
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
