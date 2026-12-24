namespace StoreManagement.Domain;

public static class Trading
{
    public static bool Valid(decimal qty, int scale) => qty is > 0 and <= 1000000 &&
        decimal.Round(qty,Math.Clamp(scale,0,3)) == qty;
    public static decimal Money(decimal value) => decimal.Round(value,2,MidpointRounding.ToEven);
    public static decimal Portion(decimal amount,decimal cumulative,decimal original,decimal prior) =>
        Money(amount*cumulative/original)-prior;

    // Allocate only against positive outstanding balances, in the caller's posting order.
    public static IEnumerable<(T Document,decimal Amount)> Allocate<T>(decimal payment,IEnumerable<T> open,Func<T,decimal> due)
    {
        foreach(var document in open)
        {
            if(payment<=0) yield break;
            var part=Math.Min(payment,due(document));
            if(part<=0) continue;
            yield return (document,part);
            payment-=part;
        }
    }
}
