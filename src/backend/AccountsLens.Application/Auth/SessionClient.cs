namespace AccountsLens.Application.Auth;

public sealed record SessionClient(string? Device, string? Browser)
{
    internal static SessionClient Identify(string userAgent)
    {
        if (userAgent.Length is 0 or > 1024)
        {
            return new(null, null);
        }

        bool Has(string marker) => userAgent.Contains(marker, StringComparison.OrdinalIgnoreCase);

        var device = userAgent switch
        {
            _ when Has("iPad") || (Has("Macintosh") && Has("Mobile/")) => "iPad",
            _ when Has("iPhone") => "iPhone",
            _ when Has("iPod") => "iPod",
            _ when Has("Windows Phone") => "Windows 手机",
            _ when Has("Android") => Has("Mobile") ? "Android 手机" : "Android 平板",
            _ when Has("CrOS") => "Chromebook",
            _ when Has("Windows NT") => "Windows 电脑",
            _ when Has("Macintosh") => "Mac",
            _ when Has("Linux") && !Has("Mobile") => "Linux 电脑",
            _ => null
        };

        var browser = userAgent switch
        {
            _ when Has("Edg/") || Has("EdgA/") || Has("EdgiOS/") || Has("Edge/") => "Microsoft Edge",
            _ when Has("OPR/") || Has("Opera/") || Has("OPiOS/") => "Opera",
            _ when Has("SamsungBrowser/") => "Samsung Internet",
            _ when Has("Firefox/") || Has("FxiOS/") => "Firefox",
            _ when Has("Android") && Has("; wv)") => "Android WebView",
            _ when Has("Chromium/") => "Chromium",
            _ when Has("Chrome/") || Has("CriOS/") => "Chrome",
            _ when Has("Safari/") && Has("Version/") => "Safari",
            _ => null
        };

        return new(device, browser);
    }
}
