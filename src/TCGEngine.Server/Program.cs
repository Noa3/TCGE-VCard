// Author: Noa3. Copyright (c) 2026 Noa3. SPDX-License-Identifier: LicenseRef-TCGE-1.0 (see LICENSE.md)
// No AI training, no text and data mining: rights reserved under Art. 4(3) Directive (EU) 2019/790 and section 44b(3) UrhG.

using System.Net;
using System.Net.WebSockets;
using TCGEngine.Bots;
using TCGEngine.Core;
using TCGEngine.Games.VCard;
using TCGEngine.Server;

/// <summary>
/// A server that a process can run, and that a client can start.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why this exists as a class rather than as top-level statements.</b> Top-level code in
/// <c>Program.cs</c> is a <c>Main</c> method in disguise: it cannot be called, so the only way
/// to run this server is to start the process. "Start a server from the game" therefore needed a
/// new process, a path to its binary, and a second copy of every option - and the options are
/// where the things that go wrong live.
/// </para>
/// <para>
/// <b>In-process, not a child process.</b> A child would need the server binary beside the
/// client, which is a packaging promise nobody had made, and a player who starts a server from
/// the game should not be told to install a second program first. The client already references
/// this assembly for the wire types, so running it here costs a port and a thread.
/// </para>
/// <para>
/// <b>The same code either way.</b> <see cref="Main"/> is now three lines. There is no second
/// implementation of the pipeline to drift from this one, which is the failure mode a
/// "run in-process" feature usually grows.
/// </para>
/// </remarks>
public sealed class HostedServer
{
    /// <summary>
    /// Builds and starts the server, and hands back a handle to stop it again.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>For a caller that wants a server it can shut down.</b> <see cref="Start"/> runs until
    /// something stops it, which is right for a process and useless for a client: a player who
    /// started a server from the game has to be able to stop it again, and a task that never
    /// completes is not a handle.
    /// </para>
    /// <para>
    /// <b>The application is built before it is returned.</b> A client that has this object in
    /// hand knows the port is bound and the routes are registered; anything that failed has
    /// already thrown, so a client never has to poll a port to find out whether it worked.
    /// </para>
    /// </remarks>
    /// <param name="options">What to run: the address, the port, the card and deck files.</param>
    /// <exception cref="InvalidOperationException">A module could not be registered.</exception>
    public static async Task<HostedServer> StartAsync(ServerOptions options,
        System.Security.Cryptography.X509Certificates.X509Certificate2? certificate = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var args = ToArgs(options);
        var lauf = new HostedServer(options.Host, options.Port);
        lauf._task = Start(args, lauf, certificate);

        // Readiness belongs to this instance and is raised only after successful host startup.
        // A bind/build failure completes the run task instead and must reach the caller immediately.
        var completed = await Task.WhenAny(lauf._gebaut.Task, lauf._task).WaitAsync(TimeSpan.FromSeconds(30));
        if (completed == lauf._task)
        {
            await lauf._task;
            throw new InvalidOperationException("The server stopped before becoming ready.");
        }
        await lauf._gebaut.Task;

        return lauf;
    }

    /// <summary>
    /// The options as the command line that would produce them.
    /// </summary>
    /// <remarks>
    /// <b>Round-tripping through args rather than a second code path.</b> A client that assembles
    /// its own builder would be a second implementation of the pipeline, and the two would drift
    /// exactly where nobody looks: the allowed origins, the replay directory, the bot difficulty.
    /// One implementation, reached two ways.
    /// </remarks>
    public static string[] ToArgs(ServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var args = new List<string> { "--host", options.Host.ToString(), "--port", options.Port.ToString() };

        if (options.CardFile is { } cards)
        {
            args.Add("--load-cards");
            args.Add(cards);
        }


        foreach (var deck in options.DeckFiles)
        {
            args.Add("--deck-file");
            args.Add(deck);
        }

        args.Add("--replays");
        args.Add(options.ReplayDirectory);

        // Nur wenn der Wert vom Standard abweicht. Das ist kein Kosmetikum: ToArgs wird auch
        // benutzt um einen Server zu beschreiben, und ein "--replay-limit 100" an einen, der
        // 7 eingestellt hatte, ist eine stille Aenderung an einer Einstellung die niemand
        // genannt hat.
        if (options.ReplayLimit != new ServerOptions().ReplayLimit)
        {
            args.Add("--replay-limit");
            args.Add(options.ReplayLimit.ToString());
        }

        if (options.AccountFile is { } accounts)
        {
            args.Add("--accounts");
            args.Add(accounts);
        }

        // Nur wenn der Wert vom Standard abweicht, aus demselben Grund wie beim Replay-Limit.
        if (!string.Equals(options.DeckDirectory, new ServerOptions().DeckDirectory,
                StringComparison.OrdinalIgnoreCase))
        {
            args.Add("--deck-directory");
            args.Add(options.DeckDirectory);
        }

        // The bot strength a client picked for the server it starts. Without this line every in-process server
        // played at Normal whatever its options said, because the run reads its options back from these args.
        if (options.BotDifficulty != new ServerOptions().BotDifficulty)
        {
            args.Add("--bot-difficulty");
            args.Add(options.BotDifficulty.ToString());
        }

        if (options.AllowClientSeed) args.Add("--allow-client-seed");

        var usual = new ServerOptions();
        void Number(string name, int value, int standard)
        {
            if (value == standard) return;
            args.Add(name);
            args.Add(value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        Number("--max-connections", options.MaxConnections, usual.MaxConnections);
        Number("--max-connections-per-address", options.MaxConnectionsPerAddress, usual.MaxConnectionsPerAddress);
        Number("--max-rooms", options.MaxRooms, usual.MaxRooms);
        Number("--messages-per-second", options.MessagesPerSecond, usual.MessagesPerSecond);
        Number("--hello-seconds", options.HelloSeconds, usual.HelloSeconds);
        Number("--guest-deck-hours", options.GuestDeckHours, usual.GuestDeckHours);
        if (options.CertificateFile is { } certificateFile) { args.Add("--certificate"); args.Add(certificateFile); }
        if (options.CertificateKeyFile is { } keyFile) { args.Add("--certificate-key"); args.Add(keyFile); }
        if (options.BlockedWordsFile is { } wordsFile) { args.Add("--blocked-words"); args.Add(wordsFile); }
        foreach (var operatorName in options.Operators) { args.Add("--operator"); args.Add(operatorName); }

        if (options.BotPace > TimeSpan.Zero)
        {
            args.Add("--bot-pace");
            args.Add(((int)options.BotPace.TotalMilliseconds).ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return [.. args];
    }



    private readonly TaskCompletionSource _gebaut = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private Task<int>? _task;

    private HostedServer(IPAddress host, int port)
    {
        _host = host;
        _port = port;
    }

    /// <summary>
    /// Stops the server and waits for it to have actually stopped.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>StopAsync and not a bare flag.</b> A client that sets a "should stop" and returns leaves
    /// a port bound for as long as the shutdown takes, and the next attempt to start binds a port
    /// that is still in use - reported as a failure of the new server rather than of the old one.
    /// Waiting for the run task is what makes "stopped" a fact rather than a hope.
    /// </para>
    /// <para>
    /// <b>Never throws for a server that never started.</b> Stopping something that failed to
    /// start is not an error a player caused and should not be one they have to read about.
    /// </para>
    /// </remarks>
    public async Task StopAsync()
    {

        if (_task is null)
            return;

        await _app!.StopAsync();

        // A deadline is not successful completion. Callers already distinguish stop errors from success.
        await _task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private WebApplication? _app;

    /// <summary>The address the server is listening on.</summary>
    public IPAddress Host => _host;

    /// <summary>The port the server is listening on.</summary>
    public int Port => _port;

    private readonly IPAddress _host;
    private readonly int _port;

    /// <summary>Runs the server until it stops, and returns the process exit code.</summary>
    /// <param name="args">The command line, exactly as the executable would receive it.</param>
    /// <summary>Runs the server until something stops it. The process entry point.</summary>
    public static Task<int> StartFor(string[] args) => Start(args, null);

    private static async Task<int> Start(string[] args, HostedServer? lauf,
        System.Security.Cryptography.X509Certificates.X509Certificate2? certificate = null)
    {
        ArgumentNullException.ThrowIfNull(args);

    // Godot has no managed entry assembly. Supply the real server identity and its reflection context.
    WebApplicationBuilder builder;
    using (System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(HostedServer).Assembly)!.EnterContextualReflection())
        builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(HostedServer).Assembly.GetName().Name,
        });

    // Card data first: the server loads cards and deck files before it accepts a connection, so a lobby
    // can never be created against a card pool that is not fully loaded. A pool that is half-imported
    // would fail at the first deck, in the middle of a game, with no useful message.
    var options = ServerOptions.FromArgs(args);
    CertificateFiles? certificateFiles = null;
    if (certificate is null && options.CertificateFile is { } certificateFile)
    {
        try { certificateFiles = new CertificateFiles(certificateFile, options.CertificateKeyFile, Console.WriteLine); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            // Never without TLS instead: whoever names a certificate wants no plain connection.
            Console.Error.WriteLine($"The certificate could not be read, so the server was not started: {ex.Message}");
            return 1;
        }
    }
    if (options.BlockedWordsFile is { } wordsFile)
    {
        try { new WordListFiles(wordsFile, Console.WriteLine).Install(); Console.WriteLine($"  blocked words: {wordsFile} (read again when it changes)"); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException)
        {
            // Not started with a list the operator did not get: the file is what makes his words count, and a typo is found at once.
            Console.Error.WriteLine($"The list of blocked words could not be read, so the server was not started: {(ex is FormatException ? ex.Message : ex.GetType().Name)}");
            return 1;
        }
    }
    var tls = certificate is not null || certificateFiles is not null;


    // The games this server offers. Every game is a module that registers itself;
    // nothing else in this program knows what a game is, which is what lets a second one be added
    // without editing the lobby. Declared here, filled in after the decks are loaded, because a game's
    // deck list is only complete once every deck file has been read.
    var spiele = new SpielRegistry();

    // This edition plays the cards its game module carries; it reads no card or deck files.
    if (options.CardFile is not null || options.DeckFiles.Any())
    {
        Console.Error.WriteLine("This server reads no card or deck files; its game brings its own cards.");
        return 1;
    }





    // The VCard TCG, registered the same way. It brings its own catalogue, its own two starter decks and
    // its own score system - points from zero, not a life total - so nothing about it can be served from
    // another game's pool or another game's rules.
    if (VCardOffer.RegisterIn(spiele, out var vcardFehler) is false)
    {
        Console.Error.WriteLine($"The VCard module could not be registered: {vcardFehler}");
        return 1;
    }

    var pool = spiele.PoolFuer(ServerEdition.DefaultGameId)
        ?? throw new InvalidOperationException("The edition's game module registered no card pool.");

    builder.Services.AddSingleton(pool);

    // Accounts do NOT live beside the replays any more, and the reason is worth writing down.
    //
    // They used to: the argument for it was that a file a player might delete while cleaning up should
    // not be the file holding every password on the server. True - and it put accounts.json in a
    // directory that GET /replays serves out of, which handed every account's name, salt and hash to
    // anyone who asked. The filter on the replay endpoint now stops that, but a filter is a patch on a
    // bad decision, not the decision. A credential store and a public archive should not share a
    // directory, and the reason they did was a comment arguing for it.
    // One-time move of an account store that a previous build left beside the replays. Without it, every
    // existing account would silently stop existing the day this shipped - and a server that loses its
    // users on upgrade is worse than one that has a file in the wrong place, which is a bug an operator
    // can see.
    //
    // The file is copied, not moved: if the new location turns out to be unwritable, the old one is
    // still there and the operator has not lost anything. The old copy is left behind deliberately -
    // deleting a credential file during a migration is a thing to do by hand, after it is verified.
    var alterKontosPfad = Path.Combine(options.ReplayDirectory, "accounts.json");

    if (File.Exists(alterKontosPfad)
        && !File.Exists(options.AccountFile)
        && !string.Equals(Path.GetFullPath(alterKontosPfad), Path.GetFullPath(options.AccountFile),
            StringComparison.OrdinalIgnoreCase))
    {
        try
        {
            var zielOrdner = Path.GetDirectoryName(options.AccountFile);

            if (string.IsNullOrEmpty(zielOrdner))
                throw new InvalidOperationException("No directory for the account store.");

            Directory.CreateDirectory(zielOrdner);
            File.Copy(alterKontosPfad, options.AccountFile);
            Console.WriteLine($"  accounts: moved beside the replays to {options.AccountFile}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Announced and then ignored, and the store keeps reading the old path - the server starts
            // with the accounts it had. Refusing to start would turn a recoverable problem into an
            // outage, and the replay filter already keeps the old location from being served.
            Console.Error.WriteLine($"  accounts: could not move {alterKontosPfad} ({ex.Message}); "
                + "continuing with the existing file.");
        }
    }

    builder.Services.AddSingleton(sp => new AccountStore(
        File.Exists(options.AccountFile) || !File.Exists(alterKontosPfad) ? options.AccountFile : alterKontosPfad)
    { Operators = options.Operators });

    // Die angemeldeten Spiele als Singleton. Das ist der Punkt, an dem ein Spiel vom Quelltext in
    // einen laufenden Server kommt: alles darunter sieht nur noch die Registry.
    builder.Services.AddSingleton(sp => new WebSocketSession.AccountTickets());
    builder.Services.AddSingleton(spiele);

    builder.Services.AddSingleton(sp => new LobbyRegistry(
        sp.GetRequiredService<ICardPool>(),
        options.ReplayDirectory,
        (int)options.BotDifficulty,
        options.ReplayLimit,
        // Die Registry als Singleton, damit alle Lobbys dieselbe Liste der Spiele sehen. Ein Raum, der
        // sich selbst eine Registry baut, wuerde ein Spiel anbieten, das der Server nicht kennt.
        sp.GetRequiredService<SpielRegistry>(),
        // Das Deckverzeichnis: der Produktionsserver ist damit immer im strikten Modus. Ein Server
        // ohne Verzeichnis gaebe jedem Sitz ein Standarddeck - genau das, was hier nicht passieren soll.
        options.DeckDirectory, allowClientSeed: options.AllowClientSeed) { BotPace = options.BotPace, MaxRooms = options.MaxRooms, Operators = options.Operators });

    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
        .WithOrigins(options.AllowedOrigins.ToArray())
        .AllowAnyHeader()
        .AllowAnyMethod()));

    // The WebSocket middleware is registered on the pipeline, not per listener: UseWebSockets lives on
    // IApplicationBuilder, and a ListenOptions has no such method.
    builder.WebHost.ConfigureKestrel(k =>
    {
        // The largest body any endpoint takes is a name and a password.
        k.Limits.MaxRequestBodySize = 16 * 1024;
        // A little more than the players, so that a full server still answers and says that it is full.
        if (options.MaxConnections > 0) k.Limits.MaxConcurrentConnections = options.MaxConnections + 64;
        k.Listen(options.Host, options.Port, listener =>
        {
            if (certificateFiles is { } files)
                listener.UseHttps(new Microsoft.AspNetCore.Server.Kestrel.Https.TlsHandshakeCallbackOptions
                {
                    OnConnection = _ => ValueTask.FromResult(new System.Net.Security.SslServerAuthenticationOptions { ServerCertificateContext = files.Current }),
                });
            else if (certificate is not null) listener.UseHttps(certificate);
        });
    });
    var gate = new ConnectionGate(options.MaxConnections, options.MaxConnectionsPerAddress);

    await using var app = builder.Build();
    if (lauf is not null)
        lauf._app = app;

    // Resolve the shared room authority before listening. Its persisted deck store and
    // restored decks must be usable before a host can report readiness or accept Hello.
    // Async disposal also covers construction failures before RunAsync owns the host.
    _ = app.Services.GetRequiredService<LobbyRegistry>();

    app.UseCors();

    // WebSocket support has to be in the pipeline before the endpoint that uses it. Without this the
    // upgrade request reaches the endpoint as an ordinary request and is refused.
    app.UseWebSockets();

    // ------------------------------------------------------------------ HTTP: health and a lobby list

    // A health endpoint a load balancer or a container orchestrator can poll. It answers "is the
    // process up", which is deliberately not the same question as "is any room healthy" - a server with a
    // broken room should still be reachable so somebody can look at it.
    app.MapGet("/health", (LobbyRegistry registry) => Results.Json(new
    {
        status = "ok",
        version = ServerEdition.Release,
        lobbies = registry.LobbyCount,
        decks = registry.Pool.DeckIds.Count,
    }));

    // The lobby list over plain HTTP as well, so a client can show what is open before it opens a socket.
    // It carries no hidden information by construction: a lobby has no state before it starts.
    app.MapGet("/lobbies", (LobbyRegistry registry) => Results.Json(
        registry.ListLobbies(new Session("anonymous", "anonymous"), includeFinished: false),
        WireProtocol.Options));

    app.MapGet("/decks", (ICardPool pool) => Results.Json(pool.DeckIds, WireProtocol.Options));

    // The same decks, plus what each one may legally be played as. A deck is not legal or illegal on
    // its own - 60 cards is exactly right for Constructed and exactly wrong for Limited's 40 - so a
    // list that only said "legal" leaves the client to guess and the player to be refused at the table.
    app.MapGet("/decks/details", (LobbyRegistry registry) => Results.Json(registry.DeckInfos(), WireProtocol.Options));

    // The names currently in use, so a client can say "taken" while the player types rather than after
    // a round trip. This publishes the roster, which is already public in every room view; it does not
    // publish passwords, and an account system does not change that.
    app.MapGet("/names", (LobbyRegistry registry) => Results.Json(registry.TakenNames, WireProtocol.Options));

    // ---------------------------------------------------------------- accounts

    // Registration. Open, because a closed door with no way in is not private - it is abandoned. The
    // rate limit below is what actually protects this endpoint, and it is a limit on how fast one
    // address may create accounts, not a way to make accounts only for people we already know.
    app.MapPost("/accounts", async (HttpContext http, AccountStore store) =>
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!http.Request.IsHttps)
            return Results.Json(new { error = "Account registration requires HTTPS." },
                statusCode: StatusCodes.Status403Forbidden);
        if (!RateLimit.Erlaubt("account:" + RateLimit.ClientIp(http), 5, TimeSpan.FromMinutes(10)))
            return Results.Json(new { error = "Too many accounts from this address. Try again later." },
                statusCode: StatusCodes.Status429TooManyRequests);

        KontoAnfrage? anfrage = null;
        try
        {
            anfrage = await http.Request.ReadFromJsonAsync<KontoAnfrage>(http.RequestAborted);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            return Results.BadRequest(new { error = "The request body was not readable JSON." });
        }

        if (anfrage is null)
            return Results.BadRequest(new { error = "No body." });

        if (!store.TryCreate(anfrage.Name ?? string.Empty, anfrage.Password ?? string.Empty, out var fehler))
            // "code" lets a client word the one refusal a player can fix by choosing another name; an older one reads the status.
            return Results.BadRequest(new { error = fehler, code = fehler == ChatChannel.NameNotAllowed ? "name_not_allowed" : null });

        return Results.Json(new { name = (anfrage.Name ?? string.Empty).Trim() });
    });

    // Login. The answer is deliberately the same shape whether the name or the password was wrong:
    // "name or password" and never "no such name", because the name list is public at /names and a
    // login that reports which half was right is a login that helps guess the other half.
    app.MapPost("/login", async (HttpContext http, AccountStore store, WebSocketSession.AccountTickets tickets) =>
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!http.Request.IsHttps)
            return Results.Json(new { error = "Account sign-in requires HTTPS." },
                statusCode: StatusCodes.Status403Forbidden);
        if (!RateLimit.Erlaubt("login:" + RateLimit.ClientIp(http), 20, TimeSpan.FromMinutes(5)))
            return Results.Json(new { error = "Too many attempts. Try again later." },
                statusCode: StatusCodes.Status429TooManyRequests);

        LoginAnfrage? anfrage = null;
        try
        {
            anfrage = await http.Request.ReadFromJsonAsync<LoginAnfrage>(http.RequestAborted);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            return Results.BadRequest(new { error = "The request body was not readable JSON." });
        }

        if (anfrage is null)
            return Results.BadRequest(new { error = "No body." });

        if (!store.TryAuthenticate(anfrage.Name ?? string.Empty, anfrage.Password ?? string.Empty, out var account))
            return Results.Json(new { error = "Name or password is wrong." },
                statusCode: StatusCodes.Status401Unauthorized);

        if (!tickets.TryIssue(account, out var ticket, out var expiresAt))
            return Results.Json(new { error = "Sign-in temporarily unavailable. Try again later." },
                statusCode: StatusCodes.Status503ServiceUnavailable);
        return Results.Json(new { name = account, ok = true, ticket, expiresAt, expiresInSeconds = 120 });
    });

    app.MapGet("/accounts/count", (AccountStore store) => Results.Json(new { count = store.Count }));

    // The inactivity policy, so a client can explain it and an operator can see what it is. Written
    // down rather than only configured, because "why did my room disappear" deserves an answer that is
    // not in the log file.
    app.MapGet("/retention", () => Results.Json(new
    {
        emptyRoomMinutes = LobbyRegistry.LeerraumFristMinuten,
        replayDirectory = options.ReplayDirectory,
        replayLimit = options.ReplayLimit,
        note = "Rooms with no connected player for this long are closed. Replays are kept per replayLimit.",
    }, WireProtocol.Options));

    // The written replays, so a finished game can be found and inspected without a filesystem. The list
    // is names and sizes only: a replay contains both players' full action history, which is fine for
    // the two people who played it and not fine on an unauthenticated endpoint.
    app.MapGet("/replays", (HttpContext http, LobbyRegistry registry) =>
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
        var reader = ReplayReader(http, registry);
        return reader is null ? Results.Unauthorized() : Results.Json(registry.ReplaysFor(reader), WireProtocol.Options);
    });

    // One replay by name. The name is validated against a strict pattern before it reaches the disk, so
    // the endpoint cannot be walked out of the replay directory.
    app.MapGet("/replays/{name}", (HttpContext http, LobbyRegistry registry, string name) =>
    {
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.Pragma = "no-cache";
        var reader = ReplayReader(http, registry);
        if (reader is null) return Results.Unauthorized();
        if (!IsSafeReplayName(name))
            return Results.BadRequest(new { error = "That is not a replay file name." });

        // Ueber das Archiv, nicht direkt vom Dateisystem. IsSafeReplayName erlaubt accounts.json
        // vollkommen - Buchstaben, Punkt, .json - und dieser Endpunkt hat die Kontendatei deshalb
        // vollstaendig ausgeliefert: Name, Salt und Hash jedes Kontos, an jeden, der die URL aufruft.
        // Das war kein Fehler in der Namenspruefung, sondern in der Reihenfolge: geprueft wurde, ob
        // ein Name harmlos aussieht, und nicht, ob die Datei ueberhaupt ein Replay ist.
        var inhalt = registry.ReadReplayFor(reader, name);

        return inhalt is null
            ? Results.NotFound(new { error = "That replay is not available to this participant." })
            : Results.Bytes(inhalt, "application/json");
    });

    static Session? ReplayReader(HttpContext http, LobbyRegistry registry)
    {
        // Never trust a forwarded scheme or accept credentials in a URL/cookie.
        if (!http.Request.IsHttps && (http.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))) return null;
        var headers = http.Request.Headers.Authorization;
        if (headers.Count != 1 || headers[0] is not { } header || !header.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
        return registry.ReplaySession(header["Bearer ".Length..]);
    }

    // Deliberately strict: letters, digits, dash and underscore, ending in .json. Anything else - a path
    // separator, a dot-dot, a drive letter - is refused before it is combined with the directory.
    static bool IsSafeReplayName(string name) =>
        name.Length is > 0 and <= 128
        && name.EndsWith(".json", StringComparison.Ordinal)
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    // ------------------------------------------------------------------ WebSocket: the game

    app.Map("/ws", async context =>
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            await context.Response.WriteAsync("This endpoint expects a WebSocket connection.");
            return;
        }

        using var pass = gate.TryEnter(context.Connection.RemoteIpAddress, out var refusal);
        if (pass is null)
        {
            context.Response.StatusCode = refusal;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync(new Microsoft.AspNetCore.Http.WebSocketAcceptContext
        {
            // Views shrink to a tenth. On the own device there is no line to spare, only the work.
            DangerousEnableCompression = context.Connection.RemoteIpAddress is not { } peer || !IPAddress.IsLoopback(peer),
        });
        var registry = context.RequestServices.GetRequiredService<LobbyRegistry>();

        // The connection's lifetime is the request's lifetime plus a grace period, so a client that
        // stalls mid-message is dropped rather than holding a slot open forever.
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(120));

        var session = new WebSocketSession(socket, registry,
            context.RequestServices.GetRequiredService<AccountStore>(),
            context.RequestServices.GetRequiredService<WebSocketSession.AccountTickets>(),
            context.Request.IsHttps,
            context.Connection.RemoteIpAddress is { } peerAddress && IPAddress.IsLoopback(peerAddress))
        {
            MessagesPerSecond = options.MessagesPerSecond, HelloLimit = TimeSpan.FromSeconds(options.HelloSeconds),
        };
        await session.RunAsync(timeout.Token);
    });

    var wsScheme = tls ? "wss" : "ws";
    var httpScheme = tls ? "https" : "http";
    app.Logger.LogInformation(
        ServerEdition.ServerName + " {Version} listening on {Scheme}://{Host}:{Port}/ws",
        ServerEdition.Release,
        wsScheme,
        options.Host,
        options.Port);

    Console.WriteLine($"{ServerEdition.ServerName} {ServerEdition.Release} listening on {wsScheme}://{options.Host}:{options.Port}/ws");
    if (ServerEdition.Author.Length > 0)
        Console.WriteLine($"  {ServerEdition.Author}");
    Console.WriteLine($"  decks: {string.Join(", ", pool.DeckIds)}");
    Console.WriteLine($"  health: {httpScheme}://{options.Host}:{options.Port}/health");

    // The account path is on the console because it is the one path an operator cannot change by
    // accident and cannot find by guessing. Everything else in this server writes into a directory the
    // replay endpoints serve.
    var store = app.Services.GetRequiredService<AccountStore>();
    Console.WriteLine($"  accounts: {store.StorePath}");

    // ApplicationStarted is raised after Kestrel has bound the endpoint, not merely after Build.
    // Register only the owning handle; another server must never release this instance's waiter.
    using var ready = app.Lifetime.ApplicationStarted.Register(() => lauf?._gebaut.TrySetResult());

    using var sweep = options.GuestDeckHours > 0 ? new Timer(_ => ForgetGuestDecks(app.Services, options.GuestDeckHours),
        null, TimeSpan.Zero, TimeSpan.FromHours(1)) : null;

    await app.RunAsync();
    return 0;

    // A guest is a new person with every connection, so nobody can ever ask for a guest's stored decks again.
    static void ForgetGuestDecks(IServiceProvider services, int hours)
    {
        try
        {
            var registry = services.GetRequiredService<LobbyRegistry>();
            var known = services.GetRequiredService<AccountStore>().Names.Select(name => "account:" + UserDeckStore.NormalizeAccount(name))
                .Concat(registry.Sessions.Select(UserDeckStore.PrincipalOf)).Select(UserDeckStore.OwnerHash).ToHashSet(StringComparer.Ordinal);
            if (registry.DeckStore?.RemoveOthers(known, DateTime.UtcNow.AddHours(-hours)) is > 0 and var gone)
                Console.WriteLine($"{gone} deck folder(s) of guests removed.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            Console.Error.WriteLine($"Old guest decks could not be removed: {ex.Message}");
        }
    }
    }
}

public static class Program
{
    /// <summary>
    /// The process entry point.
    /// </summary>
    /// <remarks>
    /// Three lines, and that is the point. Everything else is <see cref="HostedServer"/>, which
    /// a client can call without starting a process.
    /// </remarks>
    public static async Task<int> Main(string[] args) => await HostedServer.StartFor(args);
}

/// <summary>Command-line options, parsed by hand so the server has no extra dependency.</summary>
public sealed record ServerOptions
{
    public IPAddress Host { get; init; } = IPAddress.Loopback;

    public int Port { get; init; } = 8787;

    public string? CardFile { get; init; }


    /// <summary>
    /// Every deck file to load, in the order they were given.
    /// </summary>
    /// <remarks>
    /// A list and not a single value, because the first version took one path and every further
    /// <c>--deck-file</c> overwrote the one before it. A server could offer exactly one deck, which
    /// is not a deck list - and the second file was not reported as ignored, it simply did not
    /// exist. A deck creator that writes files and a server that loads one of them are halves of a
    /// feature that nobody can use together.
    /// </remarks>
    public IReadOnlyList<string> DeckFiles { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Where uploaded decks are stored, per owner, per game, per format.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Not nullable, and the production server always supplies it.</b> Supplying this directory is
    /// what puts the registry in strict mode: seats need an uploaded or restored deck to start and
    /// bots never get an implicit default. A registry built without one is the legacy in-memory mode
    /// the tests use, so the two behaviours are visible in one place.
    /// </para>
    /// <para>
    /// Under the user's local application data by default, for the same reason replays are: a folder
    /// beside the binary is deleted by a clean, cannot be written under Program Files, and gets
    /// committed when the server runs from a checkout.
    /// </para>
    /// </remarks>
    public string DeckDirectory { get; init; } = StandardDeckVerzeichnis();

    /// <summary>The default: <c>%LocalAppData%\TCGEngine\server-decks</c>.</summary>
    public static string StandardDeckVerzeichnis() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ServerEdition.DataFolderName,
        "server-decks");

    public BotDifficulty BotDifficulty { get; init; } = BotDifficulty.Normal;

    /// <summary>
    /// How long a bot rests after a move the table can see, so that people can follow its turn. Zero by default: a
    /// server started from the command line says so itself (<c>--bot-pace 550</c>); the client sets it for its own.
    /// </summary>
    public TimeSpan BotPace { get; init; }

    /// <summary>
    /// Where finished replays and accounts are written.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Not nullable, and that is the fix.</b> This used to be <c>string?</c> with a comment
    /// saying "null means the default" - and nothing ever supplied the default, so every consumer
    /// that trusted the comment got null and the server answered 500. The comment described an
    /// intention; the type now enforces it.
    /// </para>
    /// <para>
    /// <b>Under the user's local application data when the operator names no directory.</b> Not
    /// beside the executable: a folder next to the binary is deleted by anybody who cleans a build,
    /// cannot be written in Program Files, and gets committed when the server runs from a
    /// repository - which is where this server is developed.
    /// </para>
    /// <para>
    /// Settable because an operator, not the code, should decide where a game record lands: on a
    /// data disk, next to a backup, or somewhere the platform wipes.
    /// </para>
    /// </remarks>
    public string ReplayDirectory { get; init; } = StandardReplayVerzeichnis();

    /// <summary>
    /// Where the account store is written, which is no longer beside the replays.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A separate directory, and the reason is a security one.</b> The replays live in a directory
    /// that <c>GET /replays</c> lists and <c>GET /replays/{name}</c> serves. Accounts used to live
    /// there too, and every account's name, salt and hash was readable without authenticating. The
    /// endpoint now refuses anything that is not shaped like a replay, which closes it — but a
    /// credential store and a public archive are not things that should share a directory in the
    /// first place, and a filter is a patch on that decision rather than the decision.
    /// </para>
    /// <para>
    /// <b>An operator may still put them together.</b> If they name the same directory, the replay
    /// filter still applies — it is in the archive, not in the configuration. Setting this to a
    /// different directory is the safer choice, not a required one, and this server now makes it.
    /// </para>
    /// </remarks>
    public string AccountFile { get; init; } = StandardAccountFile();

    /// <summary>The default: <c>%LocalAppData%\TCGEngine\accounts\accounts.json</c>.</summary>
    public static string StandardAccountFile() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ServerEdition.DataFolderName,
        "accounts",
        "accounts.json");

    /// <summary>
    /// The default directory: <c>%LocalAppData%\TCGEngine\replays</c>.
    /// </summary>
    /// <remarks>
    /// A method rather than a constant because <c>Environment.GetFolderPath</c> is not a compile-time
    /// value, and an <c>init</c> accessor may call a static method but not a constructor.
    /// </remarks>
    public static string StandardReplayVerzeichnis() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ServerEdition.DataFolderName,
        "replays");

    /// <summary>
    /// How many finished replays are kept, per room.
    /// </summary>
    /// <remarks>
    /// A setting rather than a constant because the right number depends on what the server is for: a
    /// machine playing against itself wants a handful, and a dedicated one wants to be able to look
    /// back through a week. Zero keeps none, which is a real choice for a server that is not meant to
    /// be recording anything. There is deliberately no "unlimited": a replay is a whole game, so
    /// unlimited is a disk that fills, and the filling announces itself only by the writes that stop
    /// happening - including the ones a player most wanted.
    /// </remarks>
    public int ReplayLimit { get; init; } = MatchRoom.DefaultReplayLimit;

    /// <summary>
    /// Browser origins allowed to connect. A loopback default is deliberate: a match server that
    /// binds every interface by default would be reachable from the network the moment it is started,
    /// which is not what "run this locally to try it" should mean.
    /// </summary>
    public IReadOnlyList<string> AllowedOrigins { get; init; } =
        new[] { "http://localhost", "http://127.0.0.1" };

    /// <summary>The server's own TLS certificate and its key as PEM files (<see cref="CertificateFiles"/>); without them it speaks plain HTTP.</summary>
    public string? CertificateFile { get; init; }
    public string? CertificateKeyFile { get; init; }

    /// <summary>The operator's own additions and exceptions to the shipped word list (<see cref="WordListFiles"/>); read again when it changes.</summary>
    public string? BlockedWordsFile { get; init; }

    /// <summary>Account names whose signed-in sessions show as the server's operator. Never given by a name alone.</summary>
    public IReadOnlyList<string> Operators { get; init; } = Array.Empty<string>();

    /// <summary>Bounds for a server anybody can reach (<see cref="ConnectionGate"/>, <see cref="MessageAllowance"/>); 0 is none.</summary>
    public int MaxConnections { get; init; }
    public int MaxConnectionsPerAddress { get; init; }
    public int MaxRooms { get; init; }
    public int MessagesPerSecond { get; init; }

    /// <summary>A connection that has not said who it is after this many seconds is dropped.</summary>
    public int HelloSeconds { get; init; } = 30;

    /// <summary>Stored decks of guests are deleted after this many hours; 0 keeps them.</summary>
    public int GuestDeckHours { get; init; }

    /// <summary>
    /// Honour a match seed that a client sends and show it in room views. For tests and local tools only:
    /// with a known seed anybody can work out the hidden cards of a match.
    /// </summary>
    public bool AllowClientSeed { get; init; }

    public static ServerOptions FromArgs(string[] args)
    {
        static int Count(string text) => Math.Max(0, int.Parse(text, System.Globalization.CultureInfo.InvariantCulture));
        var options = new ServerOptions();

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--port" when i + 1 < args.Length:
                    options = options with { Port = int.Parse(args[++i]) };
                    break;

                case "--host" when i + 1 < args.Length:
                    options = options with { Host = IPAddress.Parse(args[++i]) };
                    break;

                case "--load-cards" when i + 1 < args.Length:
                    options = options with { CardFile = args[++i] };
                    break;


                case "--replays" when i + 1 < args.Length:
                    options = options with { ReplayDirectory = args[++i] };
                    break;

                case "--replay-limit" when i + 1 < args.Length && int.TryParse(args[i + 1], out var limit):
                    options = options with { ReplayLimit = Math.Max(0, limit) };
                    i++;
                    break;

                case "--accounts" when i + 1 < args.Length:
                    options = options with { AccountFile = args[++i] };
                    break;

                case "--deck-file" when i + 1 < args.Length:
                    options = options with
                    {
                        DeckFiles = options.DeckFiles.Append(args[++i]).ToList(),
                    };
                    break;

                case "--bot-difficulty" when i + 1 < args.Length:
                    options = options with { BotDifficulty = ParseDifficulty(args[++i]) };
                    break;

                case "--bot-pace" when i + 1 < args.Length && int.TryParse(args[i + 1], out var pace):
                    options = options with { BotPace = TimeSpan.FromMilliseconds(Math.Clamp(pace, 0, 5000)) };
                    i++;
                    break;

                case "--deck-directory" when i + 1 < args.Length:
                    options = options with { DeckDirectory = args[++i] };
                    break;

                case "--certificate" when i + 1 < args.Length:
                    options = options with { CertificateFile = args[++i] };
                    break;

                case "--certificate-key" when i + 1 < args.Length:
                    options = options with { CertificateKeyFile = args[++i] };
                    break;

                case "--blocked-words" when i + 1 < args.Length:
                    options = options with { BlockedWordsFile = args[++i] };
                    break;

                case "--operator" when i + 1 < args.Length:
                    options = options with { Operators = options.Operators.Append(args[++i].Trim()).Where(n => n.Length > 0).ToList() };
                    break;

                case "--max-connections" when i + 1 < args.Length:
                    options = options with { MaxConnections = Count(args[++i]) };
                    break;

                case "--max-connections-per-address" when i + 1 < args.Length:
                    options = options with { MaxConnectionsPerAddress = Count(args[++i]) };
                    break;

                case "--max-rooms" when i + 1 < args.Length:
                    options = options with { MaxRooms = Count(args[++i]) };
                    break;

                case "--messages-per-second" when i + 1 < args.Length:
                    options = options with { MessagesPerSecond = Count(args[++i]) };
                    break;

                case "--hello-seconds" when i + 1 < args.Length:
                    options = options with { HelloSeconds = Math.Max(1, Count(args[++i])) };
                    break;

                case "--allow-client-seed":
                    options = options with { AllowClientSeed = true };
                    break;

                case "--guest-deck-hours" when i + 1 < args.Length:
                    options = options with { GuestDeckHours = Count(args[++i]) };
                    break;

                case "--allow-origin" when i + 1 < args.Length:
                    options = options with
                    {
                        AllowedOrigins = options.AllowedOrigins.Append(args[++i]).ToList(),
                    };
                    break;

                case "--help":
                case "-h":
                    Console.WriteLine(
                        """
                        tcgengine-server

                          --port <n>                 Port to listen on (default 8787)
                          --replay-limit <n>         Replays kept per room (default 100, 0 keeps none)
                          --replays <dir>            Where replays are written
                          --accounts <file.json>     Where accounts are stored (kept out of the
                                                     replay directory: it is served over HTTP)
                          --host <ip>                Address to bind (default 127.0.0.1)
                          --load-cards <file.json>   Register cards before accepting connections
                          --deck-file <file.txt>     Register a deck list before accepting connections
                          --deck-directory <dir>     Where uploaded decks are stored (strict mode:
                                                     seats need an uploaded or restored deck)
                          --bot-difficulty <level>   Casual | Normal | Hard | Ultra (knows every card)
                          --bot-pace <ms>            Rest of a bot after each visible move (default 0)
                          --allow-origin <origin>    Extra browser origin allowed to connect

                        For a server on the internet (0 or left out: no limit):
                          --certificate <file.pem>   TLS certificate with its intermediates (fullchain.pem); players then
                                                     connect with wss://. Renewed files are taken up while the server runs
                          --certificate-key <file>   Its private key
                          --max-connections <n>      Players at a time
                          --max-connections-per-address <n>
                          --max-rooms <n>            Rooms at a time
                          --messages-per-second <n>  Per player; faster ones are slowed down
                          --hello-seconds <n>        Drop connections that never say who they are (default 30)
                          --guest-deck-hours <n>     Delete the stored decks of guests after this time

                        Names and words (insults and slurs are always held back by the list that ships with the server):
                          --blocked-words <file>     Your own additions and exceptions, same format as the shipped list
                                                     (blocked-words.txt: sections [block] [mask] [name] [reserved] [allow], one
                                                     word per line). Read again within a minute of a change, no restart; a
                                                     broken file leaves the last good list in use and is logged once
                          --operator <account>       This account, signed in, shows in gold with a badge in chat, the lobby list
                                                     and rooms. Repeat for more. Nobody else can take or imitate the name; create
                                                     the account first

                        Endpoints:
                          ws://host:port/ws          the game
                          http://host:port/health    liveness
                          http://host:port/lobbies   open games, as JSON
                        """);
                    Environment.Exit(0);
                    break;
            }
        }

        return options;
    }

    private static BotDifficulty ParseDifficulty(string value) => value.ToLowerInvariant() switch
    {
        "casual" or "random" or "beginner" => BotDifficulty.Casual,
        "normal" => BotDifficulty.Normal,
        "hard" or "advanced" => BotDifficulty.Hard,
        "ultra" => BotDifficulty.Ultra,
        _ => throw new ArgumentException(
            $"Unknown difficulty '{value}'. Use Casual, Normal, Hard or Ultra."),
    };
}
