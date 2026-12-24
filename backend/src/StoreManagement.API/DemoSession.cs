using Microsoft.AspNetCore.Identity;
using StoreManagement.Application;

internal record StaffSetup(string Manager, string Cashier, string? Activation = null);
internal record StaffLogin(string Role, string Password, string? Name = null);
internal record EmployeeCommand(string Action, string Name, string? Role = null, string? Password = null);
internal enum Access { Start, Login, Logout, Sale, Setup, History }

internal sealed class DemoSession(Item[] seed, bool persistent = false)
{
    private string Token => persistent ? "store-local-staff" : "store-staff";
    private readonly PasswordHasher<DemoSession> hasher = new();
    internal sealed record Employee(string Name, string Role, string Hash, bool Active = true);
    public Employee[] AccountsForStorage() => employees.Values.ToArray();
    public bool Configured => employees.Count > 0;
    public string CheckoutDrawer => persistent && Role == "cashier" ? EmployeeName! : "";
    public Dictionary<string,(int Receipts,decimal Net)> CashierSales { get; } = new(StringComparer.Ordinal);
    public SqlSales? SalesReader { get; set; }
    public int LastSavedNumber { get; set; }
    private string[] Drawers => !persistent ? [] : employees.Values
        .Where(e => e.Active && e.Role == "cashier").Select(e => e.Name).ToArray();
    public bool CanManageDrawer(CashCommand command) => command.Drawer == "" ||
        (persistent && !string.IsNullOrWhiteSpace(command.Drawer) &&
            (Drawers.Contains(command.Drawer) || (command.CashAction == "close" &&
                Store.Read().Shifts.Any(s => s.Drawer == command.Drawer && s.ClosedAt == null))));
    // The persistent store shares one transaction gate, not one staff identity.
    // Each employee can have one active sign-in. A new login replaces their previous ticket.
    private sealed record LoginTicket(Employee Employee, DateTimeOffset Until);
    private readonly Dictionary<string, LoginTicket> logins = new(StringComparer.Ordinal);
    public void Restore(Snapshot saved, Employee[] accounts, IEnumerable<AuditEntry> recent)
    {
        Store = new DemoStore(saved);
        employees.Clear();
        foreach (var user in accounts) employees.Add(user.Name, user);
        foreach (var (key, login) in logins.ToArray())
            if (login.Until <= DateTimeOffset.UtcNow || employees.GetValueOrDefault(login.Employee.Name) != login.Employee)
                logins.Remove(key);
        ClearIdentity();
        Audit.Restore(recent);
    }

    public void Revoke()
    {
        if (ticket != null) logins.Remove(ticket);
        ClearIdentity();
    }

    public void ClearIdentity()
    {
        ticket = null;
        EmployeeName = Audit.Employee = null;
        Role = "demo";
    }
    private readonly Dictionary<string, Employee> employees = new(StringComparer.OrdinalIgnoreCase);
    private const string Owner = "المدير";
    private const string Cashier = "الكاشير";
    public string? EmployeeName { get; private set; }
    private string? ticket;
    private int failures;
    private DateTimeOffset retryAfter;
    public string Role { get; private set; } = "demo";
    public DemoStore Store { get; private set; } = new(seed);
    public DemoAudit Audit { get; } = new();
    public SemaphoreSlim Gate { get; } = new(1, 1);
    public DateTimeOffset Expires { get; private set; } = DateTimeOffset.UtcNow.AddMinutes(30);
    public CookieOptions Options(HttpContext ctx) => new()
    {
        HttpOnly = true, SameSite = SameSiteMode.Strict,
        Secure = ctx.Request.IsHttps || ctx.RequestServices.GetRequiredService<IConfiguration>().GetValue("PUBLIC_DEMO", false),
        Expires = Expires, Path = persistent ? "/api/v1/store" : "/api/v1/demo"
    };

    public IResult? Check(EndpointFilterInvocationContext context)
    {
        var ctx = context.HttpContext;
        var access = ctx.GetEndpoint()?.Metadata.GetMetadata<Permission>()?.Access;
        if (persistent && !Configured)
            return access == Access.Setup ? null : Results.Json(new { setup = true }, statusCode: 401);
        if (access == Access.Login || (!persistent && Role == "demo")) return null;
        if (persistent && ctx.Request.Cookies[Token] is string key && logins.TryGetValue(key, out var login))
        {
            ticket = key;
            Expires = login.Until;
            Role = login.Employee.Role;
            EmployeeName = Audit.Employee = login.Employee.Name;
        }
        if (ticket == null || ctx.Request.Cookies[Token] != ticket)
            return Results.Json(new { locked = true }, statusCode: 401);
        var operation=context.Arguments.Select(arg=>arg switch
        {
            Order => "sale", Refund => "return", ProductCommand => "catalog", PurchaseCommand => "purchase",
            StockCountCommand or ExitCommand => "stock", CashCommand => "cash", AccountCommand => "accounts",
            StoreCommand {Control:"transfer"} => "transfer", _=>null
        }).FirstOrDefault(k=>k!=null);
        if(EmployeeName!=Owner && operation!=null && Store.Read().Operations.Rules.Any(r=>r.Employee==EmployeeName && r.Blocked.Contains(operation)))
            return Results.Json(new {code="restricted"},statusCode:422);
        if (Role == "manager" || access is Access.Start or Access.Logout or Access.History) return null;
        if (access == Access.Sale && context.Arguments.OfType<Order>().SingleOrDefault() is { AccountId: null, Card: false })
            return null;
        return Results.StatusCode(403);
    }

    private static bool Valid(string? s) => s is { Length: >= 8 and <= 128 } && !string.IsNullOrWhiteSpace(s);

    public IResult Configure(StoreCommand input)
    {
        if(Role!="demo" && EmployeeName!=Owner && input.Control!="transfer")
            return Results.Json(new {code="restricted"},statusCode:422);
        if(input.Control=="rules" && !employees.Values.Any(e=>e.Name==input.Name && e.Name!=Owner)) return Results.BadRequest();
        if(input.Version!=Store.Read().Version) return Results.Conflict();
        return Store.Configure(input,EmployeeName) is { } state ? View(state) : Results.BadRequest();
    }

    public IResult Manage(EmployeeCommand input)
    {
        if (EmployeeName != Owner || Role != "manager") return Results.StatusCode(403);
        var name = input.Name?.Trim().Normalize();
        if (name is not { Length: >= 2 and <= 36 } || name is Owner or "الديمو" ||
            name.Any(c => !char.IsLetterOrDigit(c) && c is not (' ' or '-' or '_' or '.')))
            return Results.BadRequest();
        employees.TryGetValue(name, out var employee);
        string title;
        if (input.Action == "create")
        {
            if (employee != null) return Results.Conflict();
            if (employees.Count >= 32 || !Valid(input.Password) || input.Role is not ("manager" or "cashier"))
                return Results.BadRequest();
            employee = new(name, input.Role, hasher.HashPassword(this, input.Password!));
            title = "إضافة موظف";
        }
        else
        {
            if (employee is null) return Results.BadRequest();
            switch (input.Action)
            {
                case "enable" when !employee.Active:
                case "disable" when employee.Active:
                    employee = employee with { Active = input.Action == "enable" };
                    title = employee.Active ? "تفعيل موظف" : "إيقاف موظف";
                    break;
                case "role" when name != Cashier && input.Role is ("cashier" or "manager") && input.Role != employee.Role:
                    employee = employee with { Role = input.Role };
                    title = "تغيير صلاحيات موظف";
                    break;
                case "password" when Valid(input.Password):
                    employee = employee with { Hash = hasher.HashPassword(this, input.Password!) };
                    title = "تغيير كلمة مرور موظف";
                    break;
                default: return Results.BadRequest();
            }
        }
        employees[name] = employee;
        if (persistent) Invalidate(employee.Name);
        Audit.Record(Role, "staff", title, employee.Name + " • " + (employee.Role == "manager" ? "مدير" : "كاشير"));
        return View(Store.Read());
    }

    public IResult Setup(HttpContext ctx, StaffSetup input)
    {
        if (Configured || Role != "demo") return Results.Conflict();
        if (!Valid(input.Manager) || !Valid(input.Cashier) || input.Manager == input.Cashier)
            return Results.BadRequest();
        employees[Owner] = new(Owner, "manager", hasher.HashPassword(this, input.Manager));
        employees[Cashier] = new(Cashier, "cashier", hasher.HashPassword(this, input.Cashier));
        Audit.Employee = Owner;
        Audit.Record("manager", "staff", "تفعيل الصلاحيات", "تم إعداد حسابي المدير والكاشير");
        return SignIn(ctx, employees[Owner]);
    }

    public IResult Login(HttpContext ctx, StaffLogin input)
    {
        if (employees.Count == 0) return Results.Conflict();
        if (DateTimeOffset.UtcNow < retryAfter) return Results.StatusCode(429);
        var name = input.Role switch
        {
            "manager" => Owner, "cashier" => Cashier,
            "employee" => input.Name?.Trim().Normalize(), _ => null
        };
        if (name is null || !employees.TryGetValue(name, out var employee) || !employee.Active || !Valid(input.Password)
            || hasher.VerifyHashedPassword(this, employee.Hash, input.Password) == PasswordVerificationResult.Failed)
        {
            if (++failures >= 5)
            {
                failures = 0;
                retryAfter = DateTimeOffset.UtcNow.AddSeconds(30);
            }
            return Results.Unauthorized();
        }
        return SignIn(ctx, employee);
    }

    private void Invalidate(string name)
    {
        foreach (var (key, login) in logins.ToArray())
            if (login.Employee.Name == name) logins.Remove(key);
    }

    private IResult SignIn(HttpContext ctx, Employee employee)
    {
        if (persistent)
        {
            if (ctx.Request.Cookies[Token] is string previous) logins.Remove(previous);
            Invalidate(employee.Name);
            Expires = DateTimeOffset.UtcNow.AddHours(8);
        }
        Role = employee.Role;
        EmployeeName = Audit.Employee = employee.Name;
        failures = 0;
        ticket = Guid.NewGuid().ToString("N");
        if (persistent) logins.Add(ticket, new(employee, Expires));
        ctx.Response.Cookies.Append(Token, ticket, Options(ctx));
        Audit.Record(Role, "staff", "تسجيل دخول", "بدء العمل على الجهاز");
        return View(Store.Read());
    }

    public IResult Logout(HttpContext ctx)
    {
        if (Role == "demo") return Results.BadRequest();
        if (ticket != null) logins.Remove(ticket);
        ticket = null;
        ctx.Response.Cookies.Delete(Token, Options(ctx));
        Audit.Record(Role, "staff", "تسجيل خروج", "تم قفل الجهاز");
        return Results.NoContent();
    }

    public bool MayReset => Role=="demo" || EmployeeName==Owner;

    public void Reset()
    {
        var rules=Store.Read().Operations.Rules;
        Store = new DemoStore(new Snapshot(Guid.NewGuid(),seed,0,[],[]) {Operations=new StoreOperations{Rules=rules}});
        Audit.Reset(Role);
    }

    public IResult View(Snapshot snapshot)
    {
        int receipts = snapshot.Receipts;
        if (Role == "cashier")
        {
            var invoices = snapshot.Invoices.Where(i => i.SoldBy == EmployeeName && i.SoldAs == "cashier")
                .Select(i => i with { Lines = i.Lines.Select(l => l with { UnitCost = null, Allocations = null }).ToArray() }).ToArray();
            var totals = CashierSales.GetValueOrDefault(EmployeeName!);
            var pending = invoices.Where(i => i.Number > LastSavedNumber).ToArray();
            receipts = persistent ? totals.Receipts + pending.Length : invoices.Length;
            snapshot = snapshot with
            {
                Items = snapshot.Items.Where(i => !i.Archived)
                    .Select(i => i with { LastCost = null, OpeningCost = null }).ToArray(),
                Accounts = [], Purchases = [], Exits = [], Shifts = [], StockCounts = [], Baskets = [], Invoices = invoices,
                Sales = persistent ? totals.Net + pending.Sum(i => i.Total - i.Refunded) : invoices.Sum(i => i.Total - i.Refunded)
            };
        }
        var team = EmployeeName == Owner ? employees.Values.Select(e => new
        {
            e.Name, e.Role, e.Active, owner = e.Name == Owner, builtIn = e.Name is Owner or Cashier
        }).ToArray() : null;
        if (persistent && snapshot.Invoices.Length > SqlSales.Window)
            snapshot = snapshot with { Invoices = snapshot.Invoices[^SqlSales.Window..] };
        var operations=Role=="cashier"?null:EmployeeName==Owner||Role=="demo"?snapshot.Operations:snapshot.Operations with {Rules=[]};
        return Results.Ok(new { operations, role = Role, EmployeeName, team, drawers = Role == "manager" ? Drawers : [], auditEnabled = Role != "cashier", snapshot.Version, snapshot.Items, snapshot.Sales, receipts,
            snapshot.Invoices, snapshot.Purchases, snapshot.Exits, snapshot.Accounts, snapshot.Shifts, snapshot.StockCounts, snapshot.Baskets, snapshot.DemoOpening });
    }
}

internal record Permission(Access Access);
