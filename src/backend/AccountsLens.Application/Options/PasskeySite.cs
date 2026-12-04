using Fido2NetLib;

namespace AccountsLens.Application.Options;

internal sealed class PasskeySite
{
    public string? Origin { get; }
    public Fido2? Provider { get; }

    public PasskeySite(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin)) return;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            origin != uri.GetLeftPart(UriPartial.Authority) || uri.UserInfo.Length != 0 ||
            uri.HostNameType != UriHostNameType.Dns ||
            !(uri.Scheme == "https" || (uri.Scheme == "http" && uri.Host == "localhost")))
            throw new InvalidOperationException("Passkeys:Origin requires an HTTPS origin or HTTP localhost without a path.");
        Origin = origin;
        Provider = new Fido2(new Fido2Configuration
        {
            RPID = uri.Host, RPName = "Accounts Lens", Origins = new HashSet<string> { origin },
            Timeout = 120000
        });
    }
}
