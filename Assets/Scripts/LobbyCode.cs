using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;

/// Short lobby codes (6 letters/numbers) that stand for the host's local-network address, so players don't type IPs.
/// There is no relay server, so the code only covers addresses on the same network (home Wi-Fi/LAN, or the same PC):
///   192.168.a.b, 10.a.b.c, 172.16-31.b.c and 127.0.0.1. The code is those address bits written in base 32.
/// For a public address there is no code; the host sees the plain address and the joiner can still type it in.
public static class LobbyCode
{
    // 32 characters with nothing easy to confuse (no 0/O, 1/I)
    const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const int Length = 6;

    /// The address of this machine on the local network (the adapter that has a gateway), or 127.0.0.1.
    public static string LocalIp()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                var props = nic.GetIPProperties();
                bool hasGateway = false;
                foreach (var g in props.GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) hasGateway = true;
                if (!hasGateway) continue;
                foreach (var u in props.UnicastAddresses)
                    if (u.Address.AddressFamily == AddressFamily.InterNetwork) return u.Address.ToString();
            }

            // No adapter with a gateway: any non-loopback IPv4 address
            foreach (var a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)) return a.ToString();
        }
        catch (Exception) { }
        return "127.0.0.1";
    }

    /// Turn an IPv4 address into a code. False if the address can't be covered (a public address).
    public static bool TryEncode(string ip, out string code)
    {
        code = null;
        if (!IPAddress.TryParse(ip, out var addr) || addr.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = addr.GetAddressBytes();

        uint value;
        if (b[0] == 192 && b[1] == 168) value = (0u << 28) | ((uint)b[2] << 8) | b[3];
        else if (b[0] == 10) value = (1u << 28) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        else if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) value = (2u << 28) | ((uint)(b[1] - 16) << 16) | ((uint)b[2] << 8) | b[3];
        else if (b[0] == 127 && b[1] == 0 && b[2] == 0 && b[3] == 1) value = 3u << 28;
        else return false;

        var chars = new char[Length];
        for (int i = Length - 1; i >= 0; i--) { chars[i] = Alphabet[(int)(value & 31)]; value >>= 5; }
        code = new string(chars);
        return true;
    }

    /// Turn a code back into an address. False if it isn't a valid code.
    public static bool TryDecode(string code, out string ip)
    {
        ip = null;
        if (code == null) return false;
        code = code.Replace(" ", "").Replace("-", "").ToUpperInvariant();   // tolerate "K7 QM 4X" or "K7Q-M4X"
        if (code.Length != Length) return false;

        uint value = 0;
        foreach (char c in code)
        {
            int v = Alphabet.IndexOf(c);
            if (v < 0) return false;
            value = (value << 5) | (uint)v;
        }

        uint type = value >> 28, payload = value & 0x0FFFFFFF;
        switch (type)
        {
            case 0:
                if (payload > 0xFFFF) return false;
                ip = $"192.168.{(payload >> 8) & 255}.{payload & 255}"; return true;
            case 1:
                if (payload > 0xFFFFFF) return false;
                ip = $"10.{(payload >> 16) & 255}.{(payload >> 8) & 255}.{payload & 255}"; return true;
            case 2:
                if (payload > 0xFFFFF) return false;
                ip = $"172.{16 + ((payload >> 16) & 15)}.{(payload >> 8) & 255}.{payload & 255}"; return true;
            case 3:
                if (payload != 0) return false;
                ip = "127.0.0.1"; return true;
        }
        return false;
    }

    /// What the player typed on the join screen: a lobby code, or a plain address (IP or host name with a dot).
    public static bool TryResolve(string text, out string address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (TryDecode(text, out address)) return true;
        if (text.Contains(".") || text.Contains(":") || text.Equals("localhost", StringComparison.OrdinalIgnoreCase)) { address = text; return true; }
        return false;
    }
}
