// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net.Http.Headers;

namespace TCGEngine.Client.Net;

/// <summary>Origin-bound participant replay reads; credentials never enter URLs, cookies or redirects.</summary>
public sealed class ReplayArchiveClient : IDisposable
{
    private readonly Uri _origin;
    private readonly Func<string?> _credential;
    private readonly HttpClient _http;

    public ReplayArchiveClient(string address, Func<string?> credential, HttpMessageHandler? handler = null)
    {
        _origin = new Uri(address.TrimEnd('/') + "/", UriKind.Absolute);
        if (_origin.Scheme is not ("http" or "https") || _origin.UserInfo.Length != 0
            || _origin.Query.Length != 0 || _origin.Fragment.Length != 0
            || (_origin.Scheme == "http" && !_origin.IsLoopback))
            throw new ArgumentException("Replay credentials require HTTPS or an owned loopback server.", nameof(address));
        _credential = credential;
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(20) };
    }

    public Task<string> ListAsync(CancellationToken cancellationToken = default) => ReadAsync("replays", cancellationToken);

    public Task<string> DownloadAsync(string name, CancellationToken cancellationToken = default)
    {
        if (!TCGEngine.Core.ReplayArchive.IsReplayFile(name)) throw new ArgumentException("Invalid replay filename.", nameof(name));
        return ReadAsync("replays/" + Uri.EscapeDataString(name), cancellationToken);
    }

    private async Task<string> ReadAsync(string path, CancellationToken cancellationToken)
    {
        var token = _credential();
        if (string.IsNullOrEmpty(token)) throw new InvalidOperationException("No active participant replay session.");
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_origin, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var data = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (_credential() != token) throw new OperationCanceledException("The replay session changed while reading.");
        return data;
    }

    public void Dispose() => _http.Dispose();
}
