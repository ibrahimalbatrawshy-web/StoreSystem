namespace StoreManagement.Application;

public record CashCommand(Guid Version, string CashAction, decimal Amount, string? Note = null, string Drawer = "");
public record CashMovement(string Kind, decimal Amount, string Reference, DateTimeOffset At);
public record DemoShift(int Number, decimal Opening, DateTimeOffset OpenedAt, CashMovement[] Movements,
    DateTimeOffset? ClosedAt = null, decimal? Counted = null, string Drawer = "")
{
    public decimal Inflow => Movements.Where(m => m.Amount > 0).Sum(m => m.Amount);
    public decimal Outflow => -Movements.Where(m => m.Amount < 0).Sum(m => m.Amount);
    public decimal Expected => Opening + Inflow - Outflow;
    public decimal? Difference => Counted - Expected;
}

public sealed class CashRejectedException(string code) : Exception(code);

public sealed partial class DemoStore
{
    // Called only under gate. Publish cash and the related document in one revision.
    private Snapshot CommitCash(Snapshot next, string kind, decimal amount, string reference, string drawer = "")
    {
        if (amount == 0) return state = next;
        if (state.Shifts.Length == 0 && state.DemoOpening == 0m)
            throw new CashRejectedException("closed");
        var now = DateTimeOffset.UtcNow;
        var shifts = state.Shifts;
        var current = shifts.LastOrDefault(s => s.Drawer == drawer);
        if (current == null && shifts.Length == 0 && drawer == "") current = new DemoShift(1, state.DemoOpening, now, []);
        if (current == null || current.ClosedAt != null) throw new CashRejectedException("closed");
        if (current.Expected + amount < 0) throw new CashRejectedException("insufficient");
        var updated = current with { Movements = [.. current.Movements, new(kind, amount, reference, now)] };
        return state = next with { Shifts = shifts.Length == 0 ? [updated] : ReplaceShift(shifts, updated) };
    }

    private static DemoShift[] ReplaceShift(DemoShift[] shifts, DemoShift updated)
    {
        var copy = shifts.ToArray();
        copy[updated.Number - 1] = updated;
        return copy;
    }

    public Snapshot? UpdateCash(CashCommand command)
    {
        lock (gate)
        {
            var amount = command.Amount;
            if (command.Version != state.Version || amount is < 0 or > 9999999999999.99m
                || (command.CashAction != "close" && amount > 999999999.99m)
                || decimal.Round(amount, 2) != amount) return null;
            var next = state with { Version = Guid.NewGuid() };
            var shifts = state.Shifts;
            var current = shifts.LastOrDefault(s => s.Drawer == command.Drawer);
            if (command.CashAction == "open")
            {
                if (current is { ClosedAt: null }) return null;
                var opened = new DemoShift(shifts.Length + 1, amount, DateTimeOffset.UtcNow, [], Drawer: command.Drawer);
                return state = next with { Shifts = [.. shifts, opened] };
            }
            if (current is null || current.ClosedAt != null) return null;
            if (command.CashAction == "close")
            {
                var closed = current with { Counted = amount, ClosedAt = DateTimeOffset.UtcNow };
                return state = next with { Shifts = ReplaceShift(shifts, closed) };
            }
            var note = command.Note?.Trim();
            if (command.CashAction is not ("expense" or "deposit") || amount == 0
                || string.IsNullOrEmpty(note) || note.Length > 120 || note.Any(char.IsControl)) return null;
            return CommitCash(next, command.CashAction, command.CashAction == "expense" ? -amount : amount, note, command.Drawer);
        }
    }
}
