using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record GetProductsQuery(
    string? Category = null,
    string? Search = null,
    bool OnlyActive = true) : IRequest<List<ProductDto>>;

public class GetProductsQueryHandler(
    AppDbContext db,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<GetProductsQuery, List<ProductDto>>
{
    // Cache menyimpan SELURUH katalog produk (aktif + nonaktif). Filter
    // (OnlyActive/Category/Search) diterapkan di memori menggunakan data cache,
    // sehingga endpoint admin (?includeInactive=true) juga memakai cache ini
    // dan tidak lagi men-scan tabel produk tiap kali dashboard dibuka.
    public const string ProductCatalogCacheKey = "ppob:products:catalog";

    public async Task<List<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var catalog = await cache.GetAsync<List<ProductDto>>(ProductCatalogCacheKey, cancellationToken);

        if (catalog is null)
        {
            var entities = await db.Products.AsNoTracking()
                .OrderBy(p => p.Category)
                .ThenBy(p => p.SellingPrice)
                .ToListAsync(cancellationToken);

            catalog = mapper.Map<List<ProductDto>>(entities);
            await cache.SetAsync(ProductCatalogCacheKey, catalog, TimeSpan.FromMinutes(5), cancellationToken);
        }

        IEnumerable<ProductDto> result = catalog;

        if (request.OnlyActive)
        {
            result = result.Where(p => p.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            var cat = request.Category.Trim();
            result = result.Where(p => p.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLower();
            result = result.Where(p =>
                p.Name.ToLower().Contains(term) ||
                p.BuyerSkuCode.ToLower().Contains(term) ||
                p.Category.ToLower().Contains(term));
        }

        return result.ToList();
    }
}
