using System.Net;
using System.Net.Sockets;
using AccountsLens.Contracts.Auth;

namespace AccountsLens.Application.Events;

public sealed record LoginEventSource(LoginMethod Method, string? Network)
{
    internal static LoginEventSource From(LoginMethod method, IPAddress? address)
    {
        if (address is null)
        {
            return new(method, null);
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var prefixLength = address.AddressFamily == AddressFamily.InterNetwork ? 24 : 64;
        var bytes = address.GetAddressBytes();
        bytes.AsSpan(prefixLength / 8).Clear();
        return new(method, new IPNetwork(new IPAddress(bytes), prefixLength).ToString());
    }
}
