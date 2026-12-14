using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using versaoCsharp.Models;

namespace versaoCsharp.Services;

public interface ISgqClient
{
    Task<SgqGrant?> RedeemAsync(string code, string verifier, CancellationToken ct = default);
    Task<SgqIdentity?> SessionAsync(string id, string stamp, CancellationToken ct = default);
    Task<IReadOnlyList<SgqPerson>> DirectoryAsync(CancellationToken ct = default);
}

public sealed class SgqClient(HttpClient http, IOptions<SgqAuthOptions> options) : ISgqClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly SgqAuthOptions config = options.Value;

    private async Task<T?> Send<T>(string path, object? body, string? id, string? stamp, CancellationToken ct)
    {
        if (!config.Configured) throw new SgqUnavailableException();
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post,
            config.BaseUrl.TrimEnd('/') + "/api/controle-interno/auth/" + path);
        request.Headers.Add("X-CI-Integration-Key", config.SharedSecret);
        if (id != null) request.Headers.Add("X-CI-User-Id", id);
        if (stamp != null) request.Headers.Add("X-CI-Security-Stamp", stamp);
        if (body != null) request.Content = JsonContent.Create(body);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(config.TimeoutSeconds));
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return default;
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 2_000_000) throw new SgqUnavailableException();
            // Bounded read also covers chunked responses. Never log bodies, grants, stamps or the integration key.
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var memory = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await input.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (memory.Length + read > 2_000_000) throw new SgqUnavailableException();
                memory.Write(buffer, 0, read);
            }
            return JsonSerializer.Deserialize<T>(memory.ToArray(), Json);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException)
        {
            throw new SgqUnavailableException();
        }
    }

    public async Task<SgqGrant?> RedeemAsync(string code, string verifier, CancellationToken ct = default)
    {
        var grant = await Send<SgqGrant>("sso/redeem", new { code, verifier, callback = config.Callback }, null, null, ct);
        return grant != null && Valid(grant.Identity) && grant.ExpiresAt > DateTimeOffset.UtcNow ? grant : null;
    }

    public async Task<SgqIdentity?> SessionAsync(string id, string stamp, CancellationToken ct = default)
    {
        var identity = await Send<SgqIdentity>("session", null, id, stamp, ct);
        return identity != null && Valid(identity) && identity.Id == id && identity.SecurityStamp == stamp ? identity : null;
    }

    public async Task<IReadOnlyList<SgqPerson>> DirectoryAsync(CancellationToken ct = default)
    {
        var people = await Send<List<SgqPerson>>("directory", null, null, null, ct) ?? throw new SgqUnavailableException();
        if (people.Count > 5000 || people.Any(p => !ValidPerson(p.Id, p.Name, p.Email))) throw new SgqUnavailableException();
        return people.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static bool Valid(SgqIdentity identity) => identity != null && ValidPerson(identity.Id, identity.Name, identity.Email)
        && !string.IsNullOrWhiteSpace(identity.SecurityStamp) && identity.SecurityStamp.Length <= 256
        && !identity.SecurityStamp.Any(char.IsControl);

    private static bool ValidPerson(string id, string name, string email) =>
        !string.IsNullOrWhiteSpace(id) && Regex.IsMatch(id, "^[A-Za-z0-9_.-]{1,128}$")
        && !string.IsNullOrWhiteSpace(name) && name.Length <= 500
        && !string.IsNullOrWhiteSpace(email) && email.Length <= 254 && email.Contains('@') && !email.Any(char.IsControl);
}
