// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using TCGEngine.Core;

namespace TCGEngine.Client;

/// <summary>Owned loopback-only HTTP fixture. Never instantiated by ordinary application paths.</summary>
internal sealed class LoopbackImageHttpServer
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly CardImageKey[] _keys;
    private readonly byte[] _png;
    private readonly Dictionary<string, string> _sets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Task _worker;
    private Task? _shutdown;
    private int _requests, _images, _metadata, _firstRequested, _headers = 1;
    internal readonly TaskCompletionSource FirstRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal int Requests => Volatile.Read(ref _requests);
    internal int ImageResponses => Volatile.Read(ref _images);
    internal int MetadataResponses => Volatile.Read(ref _metadata);
    internal bool FirstRequested => Volatile.Read(ref _firstRequested) != 0;
    internal bool FirstResponseHeld => FirstRequested && !FirstRelease.Task.IsCompleted;
    internal bool HeadersPresent => Volatile.Read(ref _headers) != 0;
    internal int Port { get; }
    internal string Origin => $"http://127.0.0.1:{Port}";
    internal bool ListenerStopped { get; private set; }

    internal LoopbackImageHttpServer(CardImageKey[] keys, byte[] png)
    {
        _keys = keys.ToArray(); _png = png.ToArray();
        foreach (var key in keys.Where(key => !string.IsNullOrWhiteSpace(key.SetCode)))
            if (!_sets.ContainsKey(key.SetCode))
                _sets[key.SetCode] = IsCode(key.SetCode) ? key.SetCode : "fx" + _sets.Count;
        _listener.Start(); Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _worker = Task.Run(Serve);
    }

    private static bool IsCode(string value) => value.Length is >= 3 and <= 6
        && value.All(character => char.IsAsciiLetterOrDigit(character));

    private async Task Serve()
    {
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true);
                var request = await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false);
                if (request is null || request.Length > 8192) throw new InvalidDataException("Invalid owned HTTP request line");
                var fields = request.Split(' ');
                if (fields.Length != 3 || fields[0] != "GET" || !fields[1].StartsWith('/'))
                    throw new InvalidDataException("Unexpected owned HTTP request method");
                var userAgent = false; var accept = false; var headerBytes = request.Length;
                for (var index = 0; ; index++)
                {
                    var header = await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false);
                    if (header is null) throw new InvalidDataException("Incomplete owned HTTP headers");
                    headerBytes += header.Length;
                    if (index > 64 || headerBytes > 16384) throw new InvalidDataException("Owned HTTP header budget exceeded");
                    if (header.Length == 0) break;
                    userAgent |= header.StartsWith("User-Agent:", StringComparison.OrdinalIgnoreCase) && header.Length > 12;
                    accept |= header.StartsWith("Accept:", StringComparison.OrdinalIgnoreCase) && header.Length > 8;
                }
                if (!userAgent || !accept) Interlocked.Exchange(ref _headers, 0);
                Interlocked.Increment(ref _requests);
                var uri = new Uri(Origin + fields[1]);
                var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
                    .Select(part => part.Split('=', 2)).ToDictionary(pair => Uri.UnescapeDataString(pair[0]),
                        pair => pair.Length == 2 ? Uri.UnescapeDataString(pair[1]) : "", StringComparer.Ordinal);
                var image = false;
                byte[] body;
                if (uri.AbsolutePath == "/sets")
                    body = JsonSerializer.SerializeToUtf8Bytes(new { data = _sets.Select(pair => new { name = pair.Key, code = pair.Value }).ToArray() });
                else
                {
                    CardImageKey key;
                    if (uri.AbsolutePath == "/cards/named")
                    {
                        key = _keys.Single(candidate => string.Equals(candidate.CardName, query.GetValueOrDefault("exact"), StringComparison.OrdinalIgnoreCase));
                        image = true;
                    }
                    else
                    {
                        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
                        if (segments.Length != 3 || segments[0] != "cards") throw new InvalidDataException("Unexpected owned HTTP route");
                        key = _keys.Single(candidate => _sets.TryGetValue(candidate.SetCode, out var code)
                            && string.Equals(code, segments[1], StringComparison.OrdinalIgnoreCase) && candidate.CollectorNumber == segments[2]);
                        image = query.GetValueOrDefault("format") == "image";
                    }
                    body = image ? _png : JsonSerializer.SerializeToUtf8Bytes(new {
                        @object = "card", name = key.CardName, set = _sets[key.SetCode], collector_number = key.CollectorNumber,
                        finishes = new[] { "nonfoil" }, layout = "normal", artist = "Owned generated geometric fixture" });
                }
                if (image && ImageResponses == 0)
                {
                    Interlocked.Exchange(ref _firstRequested, 1);
                    await FirstRelease.Task.WaitAsync(_stop.Token).ConfigureAwait(false);
                }
                var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: {(image ? "image/png" : "application/json")}\r\nContent-Length: {body.Length}\r\n\r\n");
                await stream.WriteAsync(headers, _stop.Token).ConfigureAwait(false);
                await stream.WriteAsync(body, _stop.Token).ConfigureAwait(false);
                await stream.FlushAsync(_stop.Token).ConfigureAwait(false);
                if (image) Interlocked.Increment(ref _images); else Interlocked.Increment(ref _metadata);
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (SocketException) when (_stop.IsCancellationRequested) { }
        catch (IOException) when (_stop.IsCancellationRequested) { }
    }

    internal Task StopAsync() => _shutdown ??= StopCore();
    private async Task StopCore()
    {
        _stop.Cancel(); _listener.Stop();
        try { await _worker.ConfigureAwait(false); }
        finally { _stop.Dispose(); }
        ListenerStopped = !IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Any(endpoint => endpoint.Port == Port && endpoint.Address.Equals(IPAddress.Loopback));
        if (!ListenerStopped) throw new IOException("Owned loopback image listener remains active");
    }
}
