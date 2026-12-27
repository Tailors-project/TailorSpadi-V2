namespace TailorSpadi.Domain.Commerce;

public sealed record CartLine(
    Guid Id, Guid StyleId, string StyleName, string Slug, decimal AcceptedPrice,
    int Quantity, Dictionary<string, string> Options, string Instructions, Guid? ProfileId,
    bool Removed = false, Guid[]? MergedLineIds = null, bool Defer = false)
{
    public CartLine Duplicate() => this with
    {
        Id = Guid.NewGuid(),
        Quantity = 1,
        ProfileId = null,
        Defer = false,
        Instructions = string.Empty,
        MergedLineIds = null
    };

    public CartLine SeparateOne() => this with { Id = Guid.NewGuid(), Quantity = 1, MergedLineIds = null };

    public bool Matches(CartLine other) =>
        StyleId == other.StyleId && ProfileId == other.ProfileId && Defer == other.Defer && Instructions == other.Instructions
        && Options.Count == other.Options.Count
        && Options.All(option => other.Options.TryGetValue(option.Key, out string? value) && value == option.Value);

    public CartLine CombineWith(CartLine incoming, decimal? livePrice)
    {
        // Preserve a pending price confirmation, including when the live price has dropped.
        decimal accepted = AcceptedPrice == livePrice ? incoming.AcceptedPrice : AcceptedPrice;
        // Guest return links still point at the guest line ID after sign-in.
        Guid[] aliases = (MergedLineIds ?? []).Append(incoming.Id).TakeLast(200).ToArray();
        return this with { Quantity = Quantity + incoming.Quantity, AcceptedPrice = accepted, MergedLineIds = aliases };
    }
}
