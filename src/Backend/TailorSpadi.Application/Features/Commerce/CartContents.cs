using System.Text.Json;
using TailorSpadi.Application.Common;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

/// <summary>Keeps one recently removed line for Undo. Repeated merges compare garment selections by value.</summary>
internal sealed class CartContents(ShoppingCart cart)
{
    private const int MaxQuantity = 999;
    public List<CartLine> Lines { get; } = JsonSerializer.Deserialize<List<CartLine>>(cart.LinesJson)!;

    public CartLine Find(Guid id) => Lines.FirstOrDefault(line => line.Id == id && !line.Removed) ?? throw CommerceInput.NotFound();

    public void Replace(CartLine line)
    {
        int index = Lines.FindIndex(existing => existing.Id == line.Id);
        if (index < 0)
        {
            throw CommerceInput.NotFound();
        }

        Lines[index] = line;
    }

    public void Add(CartLine line) => Lines.Add(line);

    public void Duplicate(Guid id)
    {
        CartLine line = Find(id);
        Add(line.Duplicate());
    }

    public void Split(Guid id)
    {
        CartLine line = Find(id);
        if (line.Quantity < 2)
        {
            throw ProblemException.BadRequest("cannot_split", "Choose an item with at least two garments.");
        }

        Replace(line with { Quantity = line.Quantity - 1 });
        Add(line.SeparateOne());
    }

    public void Remove(Guid id)
    {
        CartLine line = Find(id);
        Lines.RemoveAll(item => item.Removed);
        Replace(line with { Removed = true });
    }

    public void Restore(Guid id)
    {
        CartLine line = Lines.FirstOrDefault(item => item.Id == id && item.Removed) ?? throw CommerceInput.NotFound();
        Replace(line with { Removed = false });
    }

    public void Merge(CartContents guest, IReadOnlyDictionary<Guid, decimal?> livePrices)
    {
        foreach (CartLine incoming in guest.Lines.Where(line => !line.Removed))
        {
            // Keep the guest line intact if combining it would exceed the per-line limit.
            CartLine? match = Lines.FirstOrDefault(line => !line.Removed
                && line.Quantity + incoming.Quantity <= MaxQuantity && line.Matches(incoming));
            if (match is null)
            {
                Add(incoming);
            }
            else
            {
                livePrices.TryGetValue(match.StyleId, out decimal? current);
                Replace(match.CombineWith(incoming, current));
            }
        }
    }

    public void Save()
    {
        if (Lines.Count(line => !line.Removed) > 200 || Lines.Any(line => line.Quantity is < 1 or > MaxQuantity))
        {
            throw ProblemException.BadRequest("cart_limit", "Use up to 200 cart lines with up to 999 garments per line.");
        }

        cart.LinesJson = JsonSerializer.Serialize(Lines);
        cart.Revision++;
    }
}
