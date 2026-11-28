// Realm world-map load generator (replaces the PowerShell ForEach-Object -Parallel generator, which needs
// PowerShell 7 and created a new HttpClient + TCP connection for every request).
//
// Usage: dotnet run -c Release --project tools/RealmLoadTest -- [options]
//   --base-url URL         default $REALM_LOAD_BASE_URL or http://127.0.0.1:5087
//   --players N            Scenario A simulated accounts (default 1000)
//   --duration S           Scenario A seconds (default 60)
//   --client-mode MODE     shared (one pooled handler, default) | per-worker | per-request (legacy, one TCP connection per request)
//   --pg-conn CONN         PostgreSQL connection string (default $REALM_LOAD_PG_CONN); enables --seed and the connection-count line
//   --seed                 seed bases, a legal march target and a Delivered cargo per player so march/claim do real work
//   --scenarios LIST       subset of A,B,C (default A,B,C); C needs --pg-conn and a service started with REALM_TEST_AVATAR_LEVEL=30
//   --calls LIST           Scenario A calls to send, subset of chunks,overview,march (default all); isolates one call type
//   --out FILE             also write the raw summary as JSON
// REALM_SERVICE_KEY must be set in the environment.
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Npgsql;

namespace RealmLoadTest;

internal sealed record Sample(string Call, string Account, double Ms, string Outcome, string Detail, int Bytes, DateTime StartUtc, DateTime EndUtc);

internal static class Program
{
    private static string baseUrl = "";
    private static string serviceKey = "";
    private static string clientMode = "shared";
    private static string? pgConn;
    private static string[] calls = Array.Empty<string>();
    private static HttpClient? sharedClient;

    private static async Task<int> Main(string[] args)
    {
        var opt = ParseArgs(args);
        serviceKey = Environment.GetEnvironmentVariable("REALM_SERVICE_KEY") ?? "";
        if (string.IsNullOrWhiteSpace(serviceKey)) { Console.Error.WriteLine("REALM_SERVICE_KEY is required."); return 2; }
        baseUrl = (opt.GetValueOrDefault("base-url") ?? Environment.GetEnvironmentVariable("REALM_LOAD_BASE_URL") ?? "http://127.0.0.1:5087").TrimEnd('/');
        var players = int.Parse(opt.GetValueOrDefault("players") ?? "1000");
        var duration = int.Parse(opt.GetValueOrDefault("duration") ?? "60");
        clientMode = opt.GetValueOrDefault("client-mode") ?? "shared";
        pgConn = opt.GetValueOrDefault("pg-conn") ?? Environment.GetEnvironmentVariable("REALM_LOAD_PG_CONN");
        var seed = opt.ContainsKey("seed");
        calls = (opt.GetValueOrDefault("calls") ?? "chunks,overview,march").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var scenarios = (opt.GetValueOrDefault("scenarios") ?? "A,B,C").ToUpperInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries);
        var report = new List<object>();
        if (clientMode == "shared") sharedClient = NewClient();
        Console.WriteLine($"RealmLoadTest base={baseUrl} players={players} duration={duration}s clientMode={clientMode} seed={seed} cpu={Environment.ProcessorCount}");
        await WarmUpAsync();

        if (scenarios.Contains("A")) report.AddRange(await ScenarioAAsync(players, duration, seed));
        if (scenarios.Contains("B")) report.AddRange(await ScenarioBAsync());
        var failed = false;
        if (scenarios.Contains("C")) { var (rows, ok) = await ScenarioCAsync(); report.AddRange(rows); failed |= !ok; }
        if (opt.TryGetValue("out", out var outFile)) File.WriteAllText(outFile, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        return failed ? 1 : 0;
    }

    // ---------------------------------------------------------------- scenarios

    private static async Task<List<object>> ScenarioAAsync(int players, int duration, bool seed)
    {
        Console.WriteLine($"Scenario A: {players} accounts for {duration} seconds");
        if (seed) { RequirePg(); await SeedPlayersAsync(players); }
        var chunks = Enumerable.Range(0, 3).SelectMany(x => Enumerable.Range(0, 3).Select(y => new { chunkX = x, chunkY = y })).ToArray();
        var all = new List<Sample>();
        var gate = new object();
        var sampler = StartConnectionSampler("A");
        var tasks = Enumerable.Range(1, players).Select(i => Task.Run(async () =>
        {
            var account = "load-player-" + i;
            var local = new List<Sample>();
            using var worker = clientMode == "per-worker" ? NewClient() : null;
            var until = DateTime.UtcNow.AddSeconds(duration);
            var nextOverview = DateTime.UtcNow;
            var sentMutation = false;
            var rng = new Random(i);
            while (DateTime.UtcNow < until)
            {
                if (calls.Contains("chunks")) local.Add(await PostAsync(worker, account, "/v1/worldmap/chunks", "chunks", JsonSerializer.Serialize(new { chunks })));
                if (calls.Contains("overview") && DateTime.UtcNow >= nextOverview) { local.Add(await PostAsync(worker, account, "/v1/worldmap/overview", "overview", "{}")); nextOverview = DateTime.UtcNow.AddSeconds(30); }
                if (calls.Contains("march") && !sentMutation)
                {
                    local.Add(await PostAsync(worker, account, "/v1/worldmap/march/start", "march-start", JsonSerializer.Serialize(new { cargoId = "load-cargo-" + account, locationId = seed ? targetLocationId : "load-location", requestId = "load-start-" + account, slot = 1, kind = "hotspot" })));
                    local.Add(await PostAsync(worker, account, "/v1/worldmap/march/claim", "march-claim", JsonSerializer.Serialize(new { cargoId = (seed ? "load-delivered-" : "load-cargo-") + account, requestId = "load-claim-" + account })));
                    sentMutation = true;
                }
                await Task.Delay(rng.Next(2000, 6000));
            }
            lock (gate) all.AddRange(local);
        })).ToArray();
        await Task.WhenAll(tasks);
        var connections = await sampler.StopAsync();
        var rows = new List<object>();
        foreach (var g in all.GroupBy(s => s.Call).OrderBy(g => g.Key)) rows.Add(Summarize(g.ToList(), g.Key));
        Console.WriteLine(connections);
        return rows;
    }

    private static async Task<List<object>> ScenarioBAsync()
    {
        Console.WriteLine("Scenario B: 50 accounts deliberately exceed the 120 reads/minute map limit");
        var work = Enumerable.Range(1, 50).SelectMany(a => Enumerable.Range(1, 121).Select(_ => "limit-player-" + a)).ToList();
        var results = new List<Sample>();
        var gate = new object();
        var sampler = StartConnectionSampler("B");
        await Parallel.ForEachAsync(work, new ParallelOptions { MaxDegreeOfParallelism = 300 }, async (account, ct) =>
        {
            var s = await PostAsync(null, account, "/v1/worldmap/chunks", "chunks-limit", "{\"chunks\":[]}");
            lock (gate) results.Add(s);
        });
        var rows = new List<object> { Summarize(results, "chunks-limit") };
        PrintPerAccountTiming(results, rows);
        var normal = new List<Sample>();
        await Parallel.ForEachAsync(Enumerable.Range(1, 10), new ParallelOptions { MaxDegreeOfParallelism = 10 }, async (i, ct) =>
        {
            var s = await PostAsync(null, "normal-player-" + i, "/v1/worldmap/chunks", "normal-chunks", "{\"chunks\":[]}");
            lock (gate) normal.Add(s);
        });
        rows.Add(Summarize(normal, "normal-chunks"));
        Console.WriteLine(await sampler.StopAsync());
        return rows;
    }

    private static readonly string[] RealmResultNames = { "Success", "Conflict", "Occupied", "StaleVersion", "CooldownActive", "Unavailable", "StorageFailure", "EmergencyDisabled", "Locked", "Expired", "AlreadyClaimed" };

    /// <summary>
    /// 100 accounts relocate to ONE seeded target cell at the same instant, then 100 claims of ONE seeded Delivered reward
    /// are fired at once (10 from the owning account with distinct request ids, 90 from other accounts). Pass means exactly one
    /// relocation wins, exactly one claim wins, the database holds exactly one owner / one grant, and PostgreSQL reports no deadlock.
    /// All ids are read from the database or generated per run; nothing is invented.
    /// </summary>
    private static async Task<(List<object> Rows, bool Ok)> ScenarioCAsync()
    {
        Console.WriteLine("Scenario C: 100 concurrent relocations to one cell, then 100 concurrent claims of one reward");
        if (string.IsNullOrWhiteSpace(pgConn)) { Console.WriteLine("Scenario C: NOT_CONFIGURED (--pg-conn / REALM_LOAD_PG_CONN is required to seed the target cell and the Delivered cargo and to verify the result; no IDs are invented.)"); return (new List<object>(), false); }
        var run = Guid.NewGuid().ToString("N")[..8];
        var failures = new List<string>();
        await using var db = new NpgsqlConnection(pgConn);
        await db.OpenAsync();
        async Task<object?> Scalar(string sql, params (string, object)[] ps) { await using var c = new NpgsqlCommand(sql, db); foreach (var (n, v) in ps) c.Parameters.AddWithValue(n, v); return await c.ExecuteScalarAsync(); }
        async Task Exec(string sql, params (string, object)[] ps) { await using var c = new NpgsqlCommand(sql, db); foreach (var (n, v) in ps) c.Parameters.AddWithValue(n, v); await c.ExecuteNonQueryAsync(); }

        var mapVersion = (long)(await Scalar("SELECT map_version FROM realm_state WHERE realm_id='proof-realm-300'"))!;
        var target = (string?)await Scalar("SELECT location_id FROM realm_cell WHERE legal_placement AND owner_account_id IS NULL ORDER BY md5(location_id || @run) LIMIT 1", ("run", run));
        var rewardLocation = (string?)await Scalar("SELECT location_id FROM realm_cell WHERE zone='Outer' ORDER BY md5(location_id || @run) LIMIT 1", ("run", run));
        if (target is null || rewardLocation is null) { Console.WriteLine("Scenario C: no legal empty cell / Outer cell in the database."); return (new List<object>(), false); }
        var startVersion = (long)(await Scalar("SELECT occupancy_version FROM realm_cell WHERE location_id=@l", ("l", target)))!;
        var deadlocksBefore = Convert.ToInt64(await Scalar("SELECT deadlocks FROM pg_stat_database WHERE datname=current_database()"));
        Console.WriteLine($"Seeded: relocation target {target} (mapVersion {mapVersion}, occupancyVersion {startVersion}); reward location {rewardLocation}; run {run}");

        // ---- 100 concurrent relocations to one cell
        var gate = new TaskCompletionSource();
        var relocations = Enumerable.Range(1, 100).Select(i => Task.Run(async () =>
        {
            var account = $"race-player-{run}-{i}";
            await gate.Task;
            var body = JsonSerializer.Serialize(new { accountId = account, targetLocationId = target, expectedMapVersion = mapVersion, requestId = $"relocate-{run}-{i}", payloadHash = $"relocate-{run}-{i}" });
            var sample = await PostAsync(null, account, "/v1/realm/place-or-relocate", "relocate", body);
            return sample.Outcome == "OK" && int.TryParse(sample.Detail, out var code) && code >= 0 && code < RealmResultNames.Length ? sample with { Detail = RealmResultNames[code] } : sample;
        })).ToArray();
        gate.SetResult();
        var relocated = (await Task.WhenAll(relocations)).ToList();
        var rows = new List<object> { Summarize(relocated, "relocate") };
        var wins = relocated.Where(s => s.Outcome == "OK" && s.Detail == "Success").Select(s => s.Account).ToList();
        var owner = (string?)await Scalar("SELECT owner_account_id FROM realm_cell WHERE location_id=@l", ("l", target));
        var endVersion = (long)(await Scalar("SELECT occupancy_version FROM realm_cell WHERE location_id=@l", ("l", target)))!;
        var receipts = Convert.ToInt32(await Scalar("SELECT count(*) FROM realm_receipt WHERE account_id LIKE @p", ("p", $"race-player-{run}-%")));
        Console.WriteLine($"relocate check: wins={wins.Count} dbOwner={owner ?? "-"} occupancyVersion {startVersion}->{endVersion} receipts={receipts}");
        if (wins.Count != 1) failures.Add($"relocation winners={wins.Count} (expected 1)");
        if (owner is null || (wins.Count == 1 && owner != wins[0])) failures.Add($"cell owner '{owner}' does not match the single winner");
        if (endVersion != startVersion + 1) failures.Add($"occupancy_version moved by {endVersion - startVersion} (expected exactly 1)");
        if (receipts != 1) failures.Add($"relocation receipts={receipts} (expected 1)");
        var unexpected = relocated.Where(s => !(s.Outcome == "OK" && (s.Detail == "Success" || s.Detail == "Occupied"))).GroupBy(s => s.Outcome + "/" + s.Detail).Select(g => $"{g.Key}:{g.Count()}").ToList();
        if (unexpected.Count > 0) failures.Add("relocation outcomes other than Success/Occupied: " + string.Join(",", unexpected));

        // ---- 100 concurrent claims of ONE reward id
        var cargo = $"race-cargo-{run}";
        var claimOwner = $"race-owner-{run}";
        await Exec("INSERT INTO realm_march_lock(cargo_id,owner_account_id,expires_utc,location_id,march_slot,state,start_utc,end_utc) VALUES(@c,@o,now() + interval '1 day',@l,1,'Delivered',now() - interval '1 hour',now() - interval '30 minutes')", ("c", cargo), ("o", claimOwner), ("l", rewardLocation));
        var claimGate = new TaskCompletionSource();
        var claims = Enumerable.Range(1, 100).Select(i => Task.Run(async () =>
        {
            // 10 attempts by the owning account (the strict claim limit is a 10-token bucket per account) + 90 by other accounts
            var account = i <= 10 ? claimOwner : $"race-claimer-{run}-{i}";
            await claimGate.Task;
            return await PostAsync(null, account, "/v1/worldmap/march/claim", "claim", JsonSerializer.Serialize(new { cargoId = cargo, requestId = $"claim-{run}-{i}" }));
        })).ToArray();
        claimGate.SetResult();
        var claimed = (await Task.WhenAll(claims)).ToList();
        rows.Add(Summarize(claimed, "claim"));
        var claimWins = claimed.Where(s => s.Outcome == "OK" && s.Detail == "Success").ToList();
        var grants = Convert.ToInt32(await Scalar("SELECT count(*) FROM realm_grant_receipt WHERE kind='hotspot' AND (account_id=@o OR account_id LIKE @p)", ("o", claimOwner), ("p", $"race-claimer-{run}-%")));
        var state = (string?)await Scalar("SELECT state FROM realm_march_lock WHERE cargo_id=@c", ("c", cargo));
        Console.WriteLine($"claim check: wins={claimWins.Count} grantRows={grants} cargoState={state}");
        if (claimWins.Count != 1) failures.Add($"claim winners={claimWins.Count} (expected 1)");
        if (claimWins.Count == 1 && claimWins[0].Account != claimOwner) failures.Add($"claim won by '{claimWins[0].Account}', not the owner");
        if (grants != 1) failures.Add($"grant rows for the reward={grants} (expected exactly 1; more than 1 would be a duplicate grant)");
        if (state != "Claimed") failures.Add($"cargo state='{state}' (expected Claimed)");
        var badClaims = claimed.Where(s => !(s.Outcome == "RATE_LIMITED" || (s.Outcome == "OK" && (s.Detail == "Success" || s.Detail == "CONFLICT")))).GroupBy(s => s.Outcome + "/" + s.Detail).Select(g => $"{g.Key}:{g.Count()}").ToList();
        if (badClaims.Count > 0) failures.Add("claim outcomes other than Success/CONFLICT/RATE_LIMITED: " + string.Join(",", badClaims));

        var deadlocks = Convert.ToInt64(await Scalar("SELECT deadlocks FROM pg_stat_database WHERE datname=current_database()")) - deadlocksBefore;
        Console.WriteLine($"deadlocks reported by PostgreSQL during Scenario C: {deadlocks}");
        if (deadlocks != 0) failures.Add($"PostgreSQL deadlocks={deadlocks}");
        Console.WriteLine(failures.Count == 0 ? "Scenario C RESULT: PASS" : "Scenario C RESULT: FAIL - " + string.Join("; ", failures));
        return (rows, failures.Count == 0);
    }

    /// <summary>
    /// One line per account: when its first request left the client and when its last response arrived (milliseconds from the
    /// first request of the scenario), plus how many requests were accepted / rate limited. Shows whether the 120/min limit tripped
    /// because the account really sent more than 120 requests inside the refill window, or not.
    /// </summary>
    private static void PrintPerAccountTiming(IReadOnlyList<Sample> samples, List<object> rows)
    {
        if (samples.Count == 0) return;
        var t0 = samples.Min(s => s.StartUtc);
        var perAccount = samples.GroupBy(s => s.Account).Select(g => new
        {
            account = g.Key,
            requests = g.Count(),
            ok = g.Count(s => s.Outcome == "OK"),
            rateLimited = g.Count(s => s.Outcome == "RATE_LIMITED"),
            errors = g.Count(s => s.Outcome.StartsWith("ERROR_") || s.Outcome.StartsWith("HTTP_")),
            firstStartMs = Math.Round((g.Min(s => s.StartUtc) - t0).TotalMilliseconds, 1),
            lastEndMs = Math.Round((g.Max(s => s.EndUtc) - t0).TotalMilliseconds, 1),
        }).Select(a => new { a.account, a.requests, a.ok, a.rateLimited, a.errors, a.firstStartMs, a.lastEndMs, spanMs = Math.Round(a.lastEndMs - a.firstStartMs, 1) })
          .OrderBy(a => int.TryParse(a.account.Split('-').Last(), out var n) ? n : 0).ToList();
        Console.WriteLine("Scenario B per-account timing (ms from the scenario's first request): account requests ok rateLimited errors firstStartMs lastEndMs spanMs");
        foreach (var a in perAccount) Console.WriteLine($"  {a.account} {a.requests} {a.ok} {a.rateLimited} {a.errors} {a.firstStartMs} {a.lastEndMs} {a.spanMs}");
        var spans = perAccount.Select(a => a.spanMs).OrderBy(x => x).ToList();
        var limited = perAccount.Count(a => a.rateLimited > 0);
        Console.WriteLine($"Scenario B per-account summary: accounts={perAccount.Count} accountsRateLimited={limited} spanMs min={spans[0]} median={spans[spans.Count / 2]} max={spans[^1]} firstStartMs max={perAccount.Max(a => a.firstStartMs)}");
        rows.Add(new { call = "chunks-limit-per-account", accounts = perAccount.Count, accountsRateLimited = limited, spanMsMin = spans[0], spanMsMedian = spans[spans.Count / 2], spanMsMax = spans[^1], perAccount });
    }

    // ---------------------------------------------------------------- http

    private static HttpClient NewClient() => new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), MaxConnectionsPerServer = int.MaxValue, UseProxy = false }) { Timeout = TimeSpan.FromSeconds(120) };

    private static async Task WarmUpAsync()
    {
        // one throwaway request so JIT/connection setup is not counted in the first sample
        await PostAsync(null, "warmup-player", "/v1/worldmap/chunks", "warmup", "{\"chunks\":[]}");
    }

    private static async Task<Sample> PostAsync(HttpClient? worker, string account, string route, string call, string json)
    {
        var perRequest = clientMode == "per-request";
        var client = perRequest ? NewClient() : worker ?? sharedClient ?? (sharedClient = NewClient());
        var started = DateTime.UtcNow;
        var clock = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + route) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            request.Headers.Add("X-Service-Key", serviceKey);
            request.Headers.Add("X-Account-Id", account);
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsByteArrayAsync();
            clock.Stop();
            var status = (int)response.StatusCode;
            var outcome = status == 429 ? "RATE_LIMITED" : response.IsSuccessStatusCode ? "OK" : "HTTP_" + status;
            return new Sample(call, account, clock.Elapsed.TotalMilliseconds, outcome, BodyCode(body), body.Length, started, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            var root = ex.InnerException ?? ex;
            return new Sample(call, account, 0, "ERROR_" + ex.GetType().Name, root.GetType().Name + ": " + root.Message, 0, started, DateTime.UtcNow);
        }
        finally { if (perRequest) client.Dispose(); }
    }

    /// <summary>The application-level code in a 200 body (errorCode or code), so "OK" is not mistaken for "did the work".</summary>
    private static string BodyCode(byte[] body)
    {
        if (body.Length == 0 || body.Length > 4096) return body.Length > 4096 ? "payload" : "";
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return "";
            foreach (var name in new[] { "errorCode", "code", "Code" })
                if (doc.RootElement.TryGetProperty(name, out var v)) return v.ToString();
            return "payload";
        }
        catch { return "nonjson"; }
    }

    // ---------------------------------------------------------------- reporting

    private static double? P(IReadOnlyList<double> sorted, double percent) => sorted.Count == 0 ? null : Math.Round(sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(sorted.Count * percent) - 1)], 2);

    private static object Summarize(IReadOnlyList<Sample> rows, string name)
    {
        var valid = rows.Where(r => r.Ms > 0).Select(r => r.Ms).OrderBy(x => x).ToList();
        var outcomes = string.Join(",", rows.GroupBy(r => r.Outcome).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}:{g.Count()}"));
        var details = string.Join(",", rows.Where(r => r.Outcome == "OK" || r.Outcome == "RATE_LIMITED").GroupBy(r => r.Detail).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{(g.Key == "" ? "-" : g.Key)}:{g.Count()}"));
        var errors = string.Join(" | ", rows.Where(r => r.Outcome.StartsWith("ERROR_")).GroupBy(r => r.Detail).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Count()}x {g.Key}"));
        var avgBytes = rows.Count == 0 ? 0 : (int)rows.Average(r => r.Bytes);
        var summary = new { call = name, requests = rows.Count, p50Ms = P(valid, 0.50), p95Ms = P(valid, 0.95), p99Ms = P(valid, 0.99), maxMs = valid.Count == 0 ? (double?)null : Math.Round(valid[^1], 2), outcomes, bodyCodes = details, avgResponseBytes = avgBytes, errors };
        Console.WriteLine($"call={summary.call} requests={summary.requests} p50Ms={summary.p50Ms} p95Ms={summary.p95Ms} p99Ms={summary.p99Ms} maxMs={summary.maxMs} outcomes={summary.outcomes} bodyCodes={summary.bodyCodes} avgResponseBytes={summary.avgResponseBytes}{(errors.Length > 0 ? " errors=" + errors : "")}");
        return summary;
    }

    // ---------------------------------------------------------------- database (optional)

    private static void RequirePg() { if (string.IsNullOrWhiteSpace(pgConn)) throw new InvalidOperationException("--pg-conn / REALM_LOAD_PG_CONN is required for --seed."); }

    private static async Task SeedPlayersAsync(int players)
    {
        await using var db = new NpgsqlConnection(pgConn);
        await db.OpenAsync();
        async Task Exec(string sql, params (string, object)[] ps) { await using var c = new NpgsqlCommand(sql, db); foreach (var (n, v) in ps) c.Parameters.AddWithValue(n, v); await c.ExecuteNonQueryAsync(); }
        await Exec("UPDATE realm_cell SET owner_account_id=NULL WHERE owner_account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_base WHERE account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_march_lock WHERE owner_account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_grant_receipt WHERE account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_receipt WHERE account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_fog WHERE account_id LIKE 'load-player-%'");
        await Exec("DELETE FROM realm_frontier_action WHERE account_id LIKE 'load-player-%'");
        // one distinct legal home cell per player, ordered so homes spread over the whole map
        await Exec("""
            WITH homes AS (SELECT location_id, row_number() OVER (ORDER BY md5(location_id)) AS n FROM realm_cell WHERE legal_placement AND owner_account_id IS NULL LIMIT @p)
            INSERT INTO realm_base(account_id, location_id) SELECT 'load-player-' || n, location_id FROM homes
            """, ("p", players));
        await Exec("UPDATE realm_cell c SET owner_account_id=b.account_id FROM realm_base b WHERE b.location_id=c.location_id AND b.account_id LIKE 'load-player-%'");
        // a real, existing Outer-zone cell used as every player's march target (the id is read from the database, not invented)
        await using (var target = new NpgsqlCommand("SELECT location_id FROM realm_cell WHERE zone='Outer' AND owner_account_id IS NULL ORDER BY location_id LIMIT 1", db))
        {
            var id = (string)(await target.ExecuteScalarAsync())!;
            targetLocationId = id;
        }
        await Exec("""
            INSERT INTO realm_march_lock(cargo_id, owner_account_id, expires_utc, location_id, march_slot, state, start_utc, end_utc)
            SELECT 'load-delivered-' || account_id, account_id, now() + interval '1 day', @loc, 2, 'Delivered', now() - interval '1 hour', now() - interval '30 minutes'
            FROM realm_base WHERE account_id LIKE 'load-player-%'
            """, ("loc", targetLocationId!));
        Console.WriteLine($"Seeded {players} bases, march target {targetLocationId} and a Delivered cargo per player.");
    }

    private static string? targetLocationId;

    private sealed class ConnectionSampler
    {
        private readonly CancellationTokenSource stop = new();
        private Task? loop;
        private int max, samples; private long total; private int last;
        public string Label = "";
        public static ConnectionSampler Start(string label, string? conn)
        {
            var s = new ConnectionSampler { Label = label };
            if (!string.IsNullOrWhiteSpace(conn)) s.loop = Task.Run(() => s.RunAsync(conn));
            return s;
        }
        private async Task RunAsync(string conn)
        {
            // Connect before load starts and keep the connection; reconnect (and count the failure) if it drops.
            var cs = new NpgsqlConnectionStringBuilder(conn) { Pooling = false, ApplicationName = "realm-load-sampler" }.ConnectionString;
            NpgsqlConnection? db = null;
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    if (db is null) { db = new NpgsqlConnection(cs); await db.OpenAsync(); }
                    await using var cmd = new NpgsqlCommand("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid() AND application_name<>'realm-load-sampler'", db);
                    var n = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                    max = Math.Max(max, n); last = n; total += n; samples++;
                }
                catch (Exception ex)
                {
                    failures++; error = ex is PostgresException pg ? pg.SqlState + " " + pg.MessageText : ex.GetType().Name;
                    if (db is not null) { await db.DisposeAsync(); db = null; }
                }
                try { await Task.Delay(100, stop.Token); } catch (OperationCanceledException) { }
            }
            if (db is not null) await db.DisposeAsync();
        }
        private int failures;
        private string? error;
        public async Task<string> StopAsync()
        {
            stop.Cancel();
            if (loop is not null) await loop;
            if (loop is null) return $"DB connections ({Label}): NOT_MEASURED (no --pg-conn)";
            if (samples == 0) return $"DB connections ({Label}): NOT_MEASURED ({error ?? "no samples"})";
            return $"DB connections ({Label}): max={max} avg={(samples == 0 ? 0 : Math.Round((double)total / samples, 1))} last={last} samples={samples} sampleFailures={failures}{(failures > 0 ? " lastError=" + error : "")} (pg_stat_activity, this database, excluding sampler)";
        }
    }

    private static ConnectionSampler StartConnectionSampler(string label) => ConnectionSampler.Start(label, pgConn);

    // ---------------------------------------------------------------- args

    private static Dictionary<string, string> ParseArgs(string[] args)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("--")) continue;
            var key = args[i][2..];
            map[key] = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "true";
        }
        return map;
    }
}
