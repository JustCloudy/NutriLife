using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NutriLife.Api;

// US26 - Cene in akcijske ponudbe
// Po viziji projekta: dokler ni dostopa do podatkov trgovin, se uporablja omejena zbirka testnih podatkov.
public static class PriceEndpoints
{
    public static void MapPriceEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/prices")
            .WithTags("Prices");

        // Primerjava cen vseh izdelkov
        group.MapGet("/products", (DateOnly? date, PriceService priceService) =>
        {
            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);

            return Results.Ok(new
            {
                date = day,
                products = priceService.CompareAll(day),
                isSampleData = true,
                note = PriceService.SampleDataNote
            });
        })
        .WithName("GetProductPrices")
        .WithSummary("Primerjava cen izdelkov med trgovinami (US26)");

        // Primerjava cen enega izdelka
        group.MapGet("/products/{productId}", (string productId, DateOnly? date, PriceService priceService) =>
        {
            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var comparison = priceService.Compare(productId, day);

            return comparison is null
                ? Results.NotFound(new { message = "Izdelek ne obstaja." })
                : Results.Ok(new
                {
                    date = day,
                    comparison,
                    isSampleData = true,
                    note = PriceService.SampleDataNote
                });
        })
        .WithName("GetProductPrice")
        .WithSummary("Cene izdelka v trgovinah in najugodnejša ponudba (US26)");

        // Aktivne akcijske ponudbe
        group.MapGet("/offers", (DateOnly? date, PriceService priceService) =>
        {
            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);

            return Results.Ok(new
            {
                date = day,
                offers = priceService.GetActiveOffers(day),
                isSampleData = true,
                note = PriceService.SampleDataNote
            });
        })
        .WithName("GetActiveOffers")
        .WithSummary("Trenutne akcijske ponudbe (US26)");

        // Ocena stroska nakupovalnega seznama (US20) po trgovinah
        group.MapGet("/shopping-list", (
            DateOnly? date,
            [FromHeader(Name = "Authorization")] string? authorization,
            AuthService authService,
            ShoppingService shoppingService,
            PriceService priceService) =>
        {
            var user = GetUser(authorization, authService);
            if (user is null)
                return Results.Unauthorized();

            var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);

            return Results.Ok(new
            {
                estimate = priceService.EstimateShoppingList(shoppingService.GetAll(user.Id), day),
                note = PriceService.SampleDataNote
            });
        })
        .WithName("EstimateShoppingListCost")
        .WithSummary("Ocena stroška nakupovalnega seznama in najcenejša trgovina (US26)");
    }

    private static UserAccount? GetUser(string? authorization, AuthService authService)
    {
        if (string.IsNullOrWhiteSpace(authorization) ||
            !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization["Bearer ".Length..].Trim();
        return authService.GetUserByToken(token);
    }
}

// Cena izdelka v trgovini (na kg ali l), z neobvezno akcijo
public record StorePrice(
    string ProductId,
    string Store,
    decimal RegularPrice,
    string PriceUnit,
    decimal? DiscountPercent,
    DateOnly? PromotionFrom,
    DateOnly? PromotionTo);

public record PriceQuote(
    string Store,
    decimal RegularPrice,
    decimal CurrentPrice,
    string PriceUnit,
    bool OnPromotion,
    decimal? DiscountPercent,
    DateOnly? PromotionValidTo);

public record ProductPriceComparison(
    string ProductId,
    string ProductName,
    PriceQuote[] Quotes,
    PriceQuote? Cheapest,
    decimal? SavingsVsMostExpensive);

public record PromotionOffer(
    string ProductId,
    string ProductName,
    string Store,
    decimal RegularPrice,
    decimal PromotionPrice,
    string PriceUnit,
    decimal DiscountPercent,
    DateOnly ValidFrom,
    DateOnly ValidTo);

public record ShoppingListPriceItem(
    Guid ShoppingItemId,
    string Name,
    decimal Quantity,
    string? Unit,
    string? MatchedProductId,
    string? CheapestStore,
    decimal? EstimatedCost);

public record StoreTotal(
    string Store,
    decimal Total,
    int CoveredItems);

public record ShoppingListPriceEstimate(
    DateOnly Date,
    ShoppingListPriceItem[] Items,
    StoreTotal[] StoreTotals,
    string? CheapestSingleStore,
    decimal CheapestMixedTotal,
    int PricedItems,
    bool IsSampleData);

public sealed class PriceService
{
    public const string SampleDataNote =
        "Cene in akcije so testni podatki za prototip (Trgovina A, B in C), ne dejanske cene trgovin.";

    private readonly NutriLifeStore _store;
    private readonly List<StorePrice> _prices;

    // seedDate doloci, kdaj veljajo testne akcije (relativno na zagon aplikacije)
    public PriceService(NutriLifeStore store, DateOnly seedDate)
    {
        _store = store;
        _prices = CreateSampleData(seedDate);
    }

    public IReadOnlyList<StorePrice> GetAllPrices() => _prices;

    public ProductPriceComparison? Compare(string productId, DateOnly date)
    {
        var product = _store.GetProduct(productId);
        if (product is null)
            return null;

        var quotes = _prices
            .Where(p => p.ProductId.Equals(product.Id, StringComparison.OrdinalIgnoreCase))
            .Select(p => ToQuote(p, date))
            .OrderBy(q => q.CurrentPrice)
            .ThenBy(q => q.Store)
            .ToArray();

        if (quotes.Length == 0)
            return new ProductPriceComparison(product.Id, product.Name, quotes, null, null);

        var cheapest = quotes[0];
        var mostExpensive = quotes.Max(q => q.CurrentPrice);

        return new ProductPriceComparison(
            product.Id,
            product.Name,
            quotes,
            cheapest,
            Math.Round(mostExpensive - cheapest.CurrentPrice, 2));
    }

    public ProductPriceComparison[] CompareAll(DateOnly date)
    {
        return _store.GetProducts()
            .Select(p => Compare(p.Id, date))
            .OfType<ProductPriceComparison>()
            .Where(c => c.Quotes.Length > 0)
            .OrderBy(c => c.ProductName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public PromotionOffer[] GetActiveOffers(DateOnly date)
    {
        return _prices
            .Where(p => IsPromotionActive(p, date))
            .Select(p => new PromotionOffer(
                p.ProductId,
                _store.GetProduct(p.ProductId)?.Name ?? p.ProductId,
                p.Store,
                p.RegularPrice,
                ToQuote(p, date).CurrentPrice,
                p.PriceUnit,
                p.DiscountPercent!.Value,
                p.PromotionFrom!.Value,
                p.PromotionTo!.Value))
            .OrderByDescending(o => o.DiscountPercent)
            .ThenBy(o => o.ProductName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public ShoppingListPriceEstimate EstimateShoppingList(IEnumerable<ShoppingItem> items, DateOnly date)
    {
        var products = _store.GetProducts();
        var stores = _prices.Select(p => p.Store).Distinct().OrderBy(s => s).ToArray();
        var storeTotals = stores.ToDictionary(s => s, _ => 0m);
        var storeCoverage = stores.ToDictionary(s => s, _ => 0);

        var lines = new List<ShoppingListPriceItem>();
        var mixedTotal = 0m;

        foreach (var item in items.Where(i => !i.IsPurchased))
        {
            var product = FindProduct(products, item.Name);
            var amount = ToPriceUnits(item.Quantity, item.Unit);

            var quotes = product is null || amount is null
                ? Array.Empty<PriceQuote>()
                : _prices
                    .Where(p => p.ProductId.Equals(product.Id, StringComparison.OrdinalIgnoreCase))
                    .Select(p => ToQuote(p, date))
                    .ToArray();

            if (quotes.Length == 0)
            {
                lines.Add(new ShoppingListPriceItem(item.Id, item.Name, item.Quantity, item.Unit, product?.Id, null, null));
                continue;
            }

            foreach (var quote in quotes)
            {
                storeTotals[quote.Store] += Math.Round(quote.CurrentPrice * amount!.Value, 2);
                storeCoverage[quote.Store]++;
            }

            var best = quotes.OrderBy(q => q.CurrentPrice).ThenBy(q => q.Store).First();
            var cost = Math.Round(best.CurrentPrice * amount!.Value, 2);
            mixedTotal += cost;

            lines.Add(new ShoppingListPriceItem(item.Id, item.Name, item.Quantity, item.Unit, product!.Id, best.Store, cost));
        }

        var pricedItems = lines.Count(l => l.EstimatedCost is not null);

        var totals = stores
            .Select(s => new StoreTotal(s, Math.Round(storeTotals[s], 2), storeCoverage[s]))
            .OrderByDescending(t => t.CoveredItems)
            .ThenBy(t => t.Total)
            .ToArray();

        // Najcenejsa trgovina, ki ima vse ocenjene artikle
        var cheapestSingle = pricedItems == 0
            ? null
            : totals.FirstOrDefault(t => t.CoveredItems == pricedItems)?.Store;

        return new ShoppingListPriceEstimate(
            date,
            lines.ToArray(),
            totals,
            cheapestSingle,
            Math.Round(mixedTotal, 2),
            pricedItems,
            true);
    }

    public static bool IsPromotionActive(StorePrice price, DateOnly date)
    {
        return price.DiscountPercent is not null &&
               price.DiscountPercent.Value > 0 &&
               price.PromotionFrom is not null &&
               price.PromotionTo is not null &&
               date >= price.PromotionFrom.Value &&
               date <= price.PromotionTo.Value;
    }

    public static PriceQuote ToQuote(StorePrice price, DateOnly date)
    {
        var active = IsPromotionActive(price, date);
        var current = active
            ? Math.Round(price.RegularPrice * (1 - price.DiscountPercent!.Value / 100m), 2)
            : price.RegularPrice;

        return new PriceQuote(
            price.Store,
            price.RegularPrice,
            current,
            price.PriceUnit,
            active,
            active ? price.DiscountPercent : null,
            active ? price.PromotionTo : null);
    }

    // Kolicina iz seznama -> kg ali l (cene so na kg / l)
    public static decimal? ToPriceUnits(decimal quantity, string? unit)
    {
        return unit?.Trim().ToLowerInvariant() switch
        {
            "g" or "ml" => quantity / 1000m,
            "dag" => quantity / 100m,
            "kg" or "l" => quantity,
            _ => null
        };
    }

    private static Product? FindProduct(IReadOnlyList<Product> products, string name)
    {
        return products.FirstOrDefault(p =>
                   p.Id.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                   p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
               ?? products.FirstOrDefault(p =>
                   name.Contains(p.Name, StringComparison.OrdinalIgnoreCase) ||
                   p.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    private static List<StorePrice> CreateSampleData(DateOnly seedDate)
    {
        var promoFrom = seedDate.AddDays(-2);
        var promoTo = seedDate.AddDays(7);
        var expiredFrom = seedDate.AddDays(-14);
        var expiredTo = seedDate.AddDays(-7);

        return
        [
            new("oats", "Trgovina A", 2.49m, "kg", null, null, null),
            new("oats", "Trgovina B", 2.29m, "kg", null, null, null),
            new("oats", "Trgovina C", 2.69m, "kg", 30m, promoFrom, promoTo),

            new("milk", "Trgovina A", 1.19m, "l", null, null, null),
            new("milk", "Trgovina B", 1.09m, "l", 20m, promoFrom, promoTo),
            new("milk", "Trgovina C", 1.29m, "l", null, null, null),

            new("banana", "Trgovina A", 1.69m, "kg", null, null, null),
            new("banana", "Trgovina B", 1.79m, "kg", null, null, null),
            new("banana", "Trgovina C", 1.49m, "kg", null, null, null),

            new("chicken", "Trgovina A", 9.99m, "kg", 25m, promoFrom, promoTo),
            new("chicken", "Trgovina B", 10.49m, "kg", null, null, null),
            new("chicken", "Trgovina C", 9.49m, "kg", null, null, null),

            new("rice", "Trgovina A", 2.19m, "kg", null, null, null),
            new("rice", "Trgovina B", 1.99m, "kg", null, null, null),
            new("rice", "Trgovina C", 2.39m, "kg", 15m, promoFrom, promoTo),

            new("broccoli", "Trgovina A", 3.49m, "kg", null, null, null),
            new("broccoli", "Trgovina B", 3.29m, "kg", 40m, expiredFrom, expiredTo),
            new("broccoli", "Trgovina C", 3.99m, "kg", null, null, null)
        ];
    }
}
