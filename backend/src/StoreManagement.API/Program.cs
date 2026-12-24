using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using StoreManagement.Application;

var builder = WebApplication.CreateBuilder(args);
var port = builder.Configuration.GetValue("DEMO_API_PORT", 5186);
builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 65536);
var sql = builder.Configuration["STORE_WEB_SQL"];
var publicDemo = builder.Configuration.GetValue("PUBLIC_DEMO", false);
if (publicDemo && !string.IsNullOrWhiteSpace(sql))
    throw new InvalidOperationException("Public demo cannot connect to a store database.");
if (publicDemo)
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddFixedWindowLimiter("demo", window =>
        {
            window.PermitLimit = 600;
            window.Window = TimeSpan.FromMinutes(1);
        });
    });
var workspace = string.IsNullOrWhiteSpace(sql) ? null : new SqlWorkspace(sql);
if (workspace != null) await workspace.Initialize();
var seed = workspace != null ? Array.Empty<Item>() : DemoStore.ValidateSeed(JsonSerializer.Deserialize<Item[]>(
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")))!);
using var sessions = new MemoryCache(new MemoryCacheOptions { SizeLimit = 200 });
var app = builder.Build();
app.Use(async (http,next)=>
{
    var started=System.Diagnostics.Stopwatch.GetTimestamp();
    http.Response.Headers["X-Content-Type-Options"]="nosniff";
    http.Response.Headers["X-Request-Id"]=http.TraceIdentifier;
    try { await next(http); }
    catch(OperationCanceledException) when(http.RequestAborted.IsCancellationRequested){http.Response.StatusCode=499;}
    catch(Exception ex) when(!http.Response.HasStarted)
    {
        app.Logger.LogError(ex,"Unhandled store operation {RequestId}",http.TraceIdentifier);
        http.Response.StatusCode=500;
        await http.Response.WriteAsJsonAsync(new { code="failed",requestId=http.TraceIdentifier });
    }
    finally
    {
        var elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(started);
        if(elapsed.TotalSeconds>2 || http.Response.StatusCode>=500)
            app.Logger.LogWarning("Store endpoint {Endpoint} request {RequestId} status {Status} took {Elapsed} ms",
                http.GetEndpoint()?.DisplayName,http.TraceIdentifier,http.Response.StatusCode,elapsed.TotalMilliseconds);
    }
});
const string cookie = "store-demo";
var api = app.MapGroup(workspace == null ? "/api/v1/demo" : "/api/v1/store");
if (publicDemo)
{
    app.UseRouting();
    app.UseRateLimiter();
    api.RequireRateLimiting("demo");
    app.MapGet("/api/health", (HttpContext ctx) =>
    {
        ctx.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new { status = "ready", mode = "demo" });
    });
}
api.AddEndpointFilter(async (ctx, next) =>
{
    var http = ctx.HttpContext;
    http.Response.Headers.CacheControl = "no-store";
    if (!HttpMethods.IsGet(http.Request.Method) && http.Request.Headers["X-Store-Demo"] != "1")
        return Results.BadRequest();
    var session = workspace?.Session;
    if (session == null && (!http.Request.Cookies.TryGetValue(cookie, out var id) || (session = sessions.Get<DemoSession>(id)) == null))
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<Permission>()?.Access != Access.Start)
            return Results.Unauthorized();
        id = Guid.NewGuid().ToString("N");
        session = new DemoSession(seed);
        sessions.Set(id, session, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpiration = session.Expires });
        if (sessions.Get(id) is null) return Results.StatusCode(503);
        http.Response.Cookies.Append(cookie, id, session.Options(http));
    }
    // Serialize role changes with store mutations and response projection.
    await session.Gate.WaitAsync(http.RequestAborted);
    async Task<object?> Execute()
    {
        if (workspace == null && session.Expires <= DateTimeOffset.UtcNow) return Results.Unauthorized();
        if (session.Check(ctx) is { } denied) return denied;
        http.Items[typeof(DemoSession)] = session;
        var store = session.Store;
        var before = store.Read();
        var result = await next(ctx);
        var after = store.Read();
        // Only a committed business command advances this store's revision.
        if (before.Version != after.Version)
            foreach (var argument in ctx.Arguments)
                session.Audit.Track(session.Role, argument, before, after);
        return result;
    }
    try
    {
        return workspace == null ? await Execute() : await workspace.Run(ctx, Execute);
    }
    catch (CashRejectedException ex) { return Results.UnprocessableEntity(new { code = ex.Message }); }
    catch (CreditLimitExceededException) { return Results.UnprocessableEntity(new { code = "credit_limit" }); }
    catch (ExpiredStockException) { return Results.UnprocessableEntity(new { code = "expired_stock" }); }
    catch (Exception ex) when (workspace != null)
    {
        session.Revoke();
        http.Response.Headers.Remove("Set-Cookie");
        app.Logger.LogError(ex, "Store request failed. Reload before retrying.");
        return Results.StatusCode(503);
    }
    finally
    {
        if (workspace != null)
        {
            session.SalesReader = null;
            session.ClearIdentity();
        }
        session.Gate.Release();
    }
});

static DemoSession Current(HttpContext ctx) => (DemoSession)ctx.Items[typeof(DemoSession)]!;

if (workspace != null)
    api.MapPost("/sales/summary", async Task<IResult> (HttpContext ctx, ReportRequest input) =>
    {
        var session = Current(ctx);
        if (session.Store.Read().Version != input.Version) return Results.Conflict();
        return await session.SalesReader!.Summary();
    });

if (workspace != null)
    api.MapPost("/invoices/page", async Task<IResult> (HttpContext ctx, InvoicePage input) =>
    {
        var session = Current(ctx);
        if (input.Limit is < 1 or > 100 || input.Before < 1 || input.Search is null or { Length: > 120 }
            || input.Mode is not ("all" or "cash" or "card" or "credit" or "due")) return Results.BadRequest();
        if (session.Store.Read().Version != input.Version) return Results.Conflict();
        var rows = await session.SalesReader!.Page(input,session.Role == "cashier" ? session.EmployeeName : null);
        return Results.Ok(rows);
    }).WithMetadata(new Permission(Access.History));

api.MapPost("/operations", (HttpContext ctx, StoreCommand input) => Current(ctx).Configure(input));
api.MapPost("/audit", (HttpContext ctx) => Results.Ok(Current(ctx).Audit.Read()));

api.MapPost("/start", (HttpContext ctx) => Current(ctx).View(Current(ctx).Store.Read()))
    .WithMetadata(new Permission(Access.Start));
api.MapPost("/staff/setup", (HttpContext ctx, StaffSetup input) => Current(ctx).Setup(ctx, input))
    .WithMetadata(new Permission(Access.Setup));
api.MapPost("/staff/employees", (HttpContext ctx, EmployeeCommand input) => Current(ctx).Manage(input));
api.MapPost("/staff/login", (HttpContext ctx, StaffLogin input) => Current(ctx).Login(ctx, input))
    .WithMetadata(new Permission(Access.Login));
api.MapPost("/staff/logout", (HttpContext ctx) => Current(ctx).Logout(ctx))
    .WithMetadata(new Permission(Access.Logout));
if (workspace == null) api.MapPost("/reset", (HttpContext ctx) =>
{
    if(!Current(ctx).MayReset) return Results.Json(new {code="restricted"},statusCode:422);
    Current(ctx).Reset();
    return Results.NoContent();
});
api.MapPost("/baskets", (HttpContext ctx, BasketCommand command) =>
{
    var session = Current(ctx);
    if (session.Store.ChangeBasket(command) is { } snapshot) return session.View(snapshot);
    return session.Store.Read().Version == command.Version ? Results.BadRequest() : Results.Conflict();
});
api.MapPost("/sales", (HttpContext ctx, Order order) =>
{
    var session = Current(ctx);
    if (session.Store.Checkout(order, session.EmployeeName, session.Role, session.CheckoutDrawer) is not { } snapshot)
        return Results.Conflict();
    if (workspace != null && order.ChangedItemsOnly)
    {
        var changed = order.Lines.Select(l => l.Sku).ToHashSet();
        return session.View(snapshot with { Items = snapshot.Items.Where(i => changed.Contains(i.Sku)).ToArray() });
    }
    return session.View(snapshot);
}).WithMetadata(new Permission(Access.Sale));
api.MapPost("/returns", (HttpContext ctx, Refund refund) =>
{
    var store = Current(ctx).Store;
    return store.ReturnSale(refund) is { } snapshot ? Current(ctx).View(snapshot) : Results.Conflict();
});
api.MapPost("/accounts", (HttpContext ctx, AccountCommand command) =>
{
    var store = Current(ctx).Store;
    if (store.Read().Version != command.Version) return Results.Conflict();
    return store.UpdateAccount(command) is { } snapshot ? Current(ctx).View(snapshot) : Results.BadRequest();
});
api.MapPost("/products", (HttpContext ctx, ProductCommand command) =>
{
    var store = Current(ctx).Store;
    if (store.UpdateProduct(command) is { } snapshot) return Current(ctx).View(snapshot);
    return store.Read().Version != command.Version ? Results.Conflict() : Results.BadRequest();
});
api.MapPost("/stock-counts", (HttpContext ctx, StockCountCommand command) =>
{
    var session = Current(ctx);
    if (session.Store.CountStock(command) is { } snapshot) return session.View(snapshot);
    return session.Store.Read().Version != command.Version ? Results.Conflict() : Results.BadRequest();
});
api.MapPost("/stock-exits", (HttpContext ctx, ExitCommand command) =>
{
    var session = Current(ctx);
    if (session.Store.Exit(command) is { } snapshot) return session.View(snapshot);
    return session.Store.Read().Version != command.Version ? Results.Conflict() : Results.BadRequest();
});
api.MapPost("/purchases", (HttpContext ctx, PurchaseCommand command) =>
{
    var store = Current(ctx).Store;
    if (store.Receive(command) is { } snapshot) return Current(ctx).View(snapshot);
    return store.Read().Version != command.Version ? Results.Conflict() : Results.BadRequest();
});
api.MapPost("/cash", (HttpContext ctx, CashCommand command) =>
{
    if (!Current(ctx).CanManageDrawer(command)) return Results.BadRequest();
    var store = Current(ctx).Store;
    if (store.UpdateCash(command) is { } snapshot) return Current(ctx).View(snapshot);
    return store.Read().Version != command.Version ? Results.Conflict() : Results.BadRequest();
});
app.Run();
