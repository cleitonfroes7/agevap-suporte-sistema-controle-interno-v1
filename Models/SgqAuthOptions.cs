namespace versaoCsharp.Models;

public sealed class SgqAuthOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "";
    public string PublicUrl { get; set; } = "";
    public string SharedSecret { get; set; } = "";
    public bool AllowLoopbackHttp { get; set; }
    public int TimeoutSeconds { get; set; } = 8;
    public bool Configured => !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(PublicUrl) && SharedSecret.Length >= 32;
    public string Callback
    {
        get
        {
            var uri = new Uri(PublicUrl);
            return uri.GetLeftPart(UriPartial.Authority) + uri.AbsolutePath.TrimEnd('/') + "/auth/sgq/retorno";
        }
    }

    public void Validate(bool development)
    {
        if (!Configured && !Enabled && string.IsNullOrWhiteSpace(BaseUrl) && string.IsNullOrWhiteSpace(SharedSecret)) return;
        if (!Configured || TimeoutSeconds is < 1 or > 30 || SharedSecret.Length > 512 || SharedSecret.Any(char.IsControl)
            || SharedSecret.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configure a integração SGQ: URLs, chave própria com pelo menos 32 caracteres e timeout de 1 a 30 segundos.");
        foreach (var value in new[] { BaseUrl, PublicUrl })
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)
                || !(uri.Scheme == "https" || development && AllowLoopbackHttp && uri.Scheme == "http" && uri.IsLoopback))
                throw new InvalidOperationException("A integração SGQ exige URLs HTTPS. HTTP é permitido somente em loopback de desenvolvimento/teste.");
    }
}

public sealed record SgqPerson(string Id, string Name, string Email, bool EmailVerified = false);
public sealed record SgqIdentity(string Id, string Name, string Email, string SecurityStamp, bool EmailVerified = false);
public sealed record SgqGrant(SgqIdentity Identity, DateTimeOffset ExpiresAt);
public sealed class SgqUnavailableException : Exception
{
    public SgqUnavailableException() : base("O login central do SGQ está indisponível. Tente novamente em instantes.") { }
}
