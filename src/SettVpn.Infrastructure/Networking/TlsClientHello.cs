namespace SettVpn.Infrastructure.Networking;

/// <summary>Port of New-TlsClientHello: TLS 1.2 ClientHello without SNI.</summary>
public static class TlsClientHello
{
    public static byte[] Create()
    {
        var hello = new byte[50];
        hello[0] = 0x16; // record: handshake
        hello[1] = 0x03; // record version TLS 1.0
        hello[2] = 0x01;
        hello[5] = 0x01; // handshake: ClientHello
        hello[8] = 0x29; // handshake length 41
        hello[9] = 0x03; // client version TLS 1.2
        hello[10] = 0x03;

        Random.Shared.NextBytes(hello.AsSpan(11, 32)); // random

        hello[43] = 0x00; // session id length
        hello[44] = 0x00; // cipher suites length
        hello[45] = 0x02;
        hello[46] = 0x00; // TLS_RSA_WITH_AES_128_CBC_SHA
        hello[47] = 0x2F;
        hello[48] = 0x01; // compression methods length
        hello[49] = 0x00; // null compression

        var bodyLength = hello.Length - 5;
        hello[3] = (byte)((bodyLength >> 8) & 0xFF);
        hello[4] = (byte)(bodyLength & 0xFF);
        return hello;
    }
}
