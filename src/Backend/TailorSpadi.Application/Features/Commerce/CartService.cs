using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.Application.Features.Commerce;

public sealed class CartService(IAppDbContext db, CommerceAccess access)
{
    public async Task<CartRead> ReadAsync(string? guestHash, CancellationToken ct)
    {
        Guid? owner = access.Shopper;
        ShoppingCart? cart = await FindAsync(owner, guestHash, ct);
        var view = await CartPricing.ViewAsync(db, cart, access.TenantId, owner, ct);
        return new(view, owner is null && cart?.GuestConsumed == true);
    }

    public async Task<CartView> AddAsync(string? guestHash, AddCartItem input, CancellationToken ct)
    {
        Guid? owner = access.Shopper;
        PublicStyle? style = await LiveStyleAsync(input.StyleId, ct);
        var options = CartPricing.ValidateOptions(input.Options, style);
        await ValidateProfileAsync(input.ProfileId, owner, ct);
        var line = new CartLine(Guid.NewGuid(), input.StyleId, style!.Details.Name, style.Slug, style.Details.Price!.Value,
            input.Quantity, options, CommerceInput.Text(input.Instructions, 1000, "instructions", required: false), input.ProfileId);
        ShoppingCart cart = await CurrentOrCreateAsync(owner, guestHash, ct);
        var content = new CartContents(cart);
        content.Add(line);
        return await SaveAsync(cart, content, ct);
    }

    public async Task<CartView> UpdateAsync(string? guestHash, Guid id, UpdateCartItem input, CancellationToken ct)
    {
        Guid? owner = access.Shopper;
        ShoppingCart cart = await FindAsync(owner, guestHash, ct) ?? throw CommerceInput.NotFound();
        if (input.ExpectedRevision.HasValue && input.ExpectedRevision != cart.Revision)
        {
            throw CartChanged();
        }

        var content = new CartContents(cart);
        CartLine line = content.Find(id);
        PublicStyle? style = await LiveStyleAsync(line.StyleId, ct);
        var options = input.Options ?? [];
        bool changedOptions = line.Options.Count != options.Count || line.Options.Any(option =>
            !options.TryGetValue(option.Key, out string? selected) || selected != option.Value);
        if (changedOptions)
        {
            CartPricing.ValidateOptions(options, style);
        }

        decimal price = line.AcceptedPrice;
        if (input.AcceptPrice is { } expected)
        {
            if (style?.Details.Price != expected)
            {
                throw ProblemException.Conflict("price_changed", "The price changed again. Refresh your cart to review it.");
            }

            price = expected;
        }

        await ValidateProfileAsync(input.ProfileId, owner, ct);
        content.Replace(line with
        {
            Quantity = input.Quantity,
            ProfileId = input.ProfileId,
            Defer = input.ProfileId.HasValue && (input.Defer ?? (line.ProfileId == input.ProfileId && line.Defer)),
            Instructions = CommerceInput.Text(input.Instructions, 1000, "instructions", required: false),
            Options = options,
            AcceptedPrice = price
        });
        return await SaveAsync(cart, content, ct);
    }

    public async Task<CartView> ChangeLineAsync(string? guestHash, Guid id, CartAction action, CancellationToken ct)
    {
        ShoppingCart cart = await FindAsync(access.Shopper, guestHash, ct) ?? throw CommerceInput.NotFound();
        var content = new CartContents(cart);
        switch (action)
        {
            case CartAction.Remove:
                content.Remove(id);
                break;
            case CartAction.Restore:
                content.Restore(id);
                break;
            case CartAction.Split:
                content.Split(id);
                break;
            case CartAction.Duplicate:
                var line = content.Find(id);
                CartPricing.RequireAvailable(await LiveStyleAsync(line.StyleId, ct));
                content.Duplicate(id);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }

        return await SaveAsync(cart, content, ct);
    }

    public async Task<CartView> MergeAsync(string? guestHash, CancellationToken ct)
    {
        Guid owner = access.UserId;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return await MergeOnceAsync(owner, guestHash, ct);
            }
            catch (ProblemException problem) when (problem.Code == "cart_changed" && attempt < 2)
            {
                // Another tab may have merged or created the saved cart first. Reload the committed receipt.
                db.DiscardChanges();
            }
        }
    }

    private async Task<CartView> MergeOnceAsync(Guid owner, string? guestHash, CancellationToken ct)
    {
        // A consumed guest cart is a receipt. Retrying with the same cookie never replays its contents.
        ShoppingCart? guest = await FindAsync(null, guestHash, ct);
        if (guest is null || guest.GuestConsumed)
        {
            return (await ReadAsync(null, ct)).Cart;
        }

        ShoppingCart cart = await CurrentOrCreateAsync(owner, null, ct);
        var content = new CartContents(cart);
        var incoming = new CartContents(guest);
        Guid[] incomingStyles = incoming.Lines.Select(line => line.StyleId).Distinct().ToArray();
        var styles = await CartPricing.StylesAsync(db, access.TenantId, incomingStyles, ct);
        content.Merge(incoming, styles.ToDictionary(pair => pair.Key, pair => pair.Value.Details.Price));
        guest.GuestConsumed = true;
        guest.LinesJson = "[]";
        guest.Revision++;
        return await SaveAsync(cart, content, ct);
    }

    private async Task<ShoppingCart?> FindAsync(Guid? owner, string? guestHash, CancellationToken ct)
    {
        Guid tenant = access.TenantId;
        var carts = db.Carts.Where(cart => cart.TenantId == tenant);
        if (owner.HasValue)
        {
            return await carts.SingleOrDefaultAsync(cart => cart.UserId == owner.Value, ct);
        }

        return guestHash is null ? null : await carts.SingleOrDefaultAsync(cart => cart.GuestHash == guestHash, ct);
    }

    private async Task<ShoppingCart> CurrentOrCreateAsync(Guid? owner, string? guestHash, CancellationToken ct)
    {
        var cart = await FindAsync(owner, guestHash, ct);
        if (cart is { GuestConsumed: true })
        {
            throw ProblemException.Conflict("guest_cart_merged", "Refresh the shop to start a new guest cart.");
        }

        if (cart is not null)
        {
            return cart;
        }

        if (!owner.HasValue && guestHash is null)
        {
            throw ProblemException.BadRequest("guest_cookie_required", "Allow shop cookies to save your cart.");
        }

        cart = new ShoppingCart { TenantId = access.TenantId, UserId = owner, GuestHash = owner.HasValue ? null : guestHash };
        db.Carts.Add(cart);
        return cart;
    }

    private async Task<PublicStyle?> LiveStyleAsync(Guid id, CancellationToken ct) =>
        (await CartPricing.StylesAsync(db, access.TenantId, [id], ct)).GetValueOrDefault(id);

    private async Task ValidateProfileAsync(Guid? profileId, Guid? owner, CancellationToken ct)
    {
        if (!profileId.HasValue)
        {
            return;
        }

        if (owner is null)
        {
            throw ProblemException.Unauthorized("sign_in_required", "Sign in to select a measurement profile.");
        }

        if (!await db.MeasurementProfiles.AnyAsync(profile => profile.Id == profileId && profile.UserId == owner.Value, ct))
        {
            throw CommerceInput.NotFound();
        }
    }

    private async Task<CartView> SaveAsync(ShoppingCart cart, CartContents content, CancellationToken ct)
    {
        content.Save();
        try
        {
            // One SaveChanges atomically records both the merge receipt and the customer's cart.
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || db.IsUniqueViolation(ex))
        {
            throw CartChanged();
        }

        return await CartPricing.ViewAsync(db, cart, access.TenantId, access.Shopper, ct);
    }

    private static ProblemException CartChanged() =>
        ProblemException.Conflict("cart_changed", "Your cart changed on another device. Refresh it and try again.");
}

public enum CartAction { Remove, Restore, Duplicate, Split }
