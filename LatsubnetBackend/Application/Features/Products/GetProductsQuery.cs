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
    public const string ActiveProductsCacheKey = "ppob:products:active";

    public async Task<List<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        List<ProductDto>? products = null;

        if (request.OnlyActive && string.IsNullOrWhiteSpace(request.Category) && string.IsNullOrWhiteSpace(request.Search))
        {
            products = await cache.GetAsync<List<ProductDto>>(ActiveProductsCacheKey, cancellationToken);
        }

        if (products is null)
        {
            var query = db.Products.AsNoTracking().AsQueryable();

            if (request.OnlyActive)
            {
                query = query.Where(p => p.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(request.Category))
            {
                var cat = request.Category.Trim();
                query = query.Where(p => p.Category == cat);
            }

            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var term = request.Search.Trim().ToLower();
                query = query.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    p.BuyerSkuCode.ToLower().Contains(term) ||
                    p.Category.ToLower().Contains(term));
            }

            var entities = await query
                .OrderBy(p => p.Category)
                .ThenBy(p => p.SellingPrice)
                .ToListAsync(cancellationToken);

            products = mapper.Map<List<ProductDto>>(entities);

            if (request.OnlyActive && string.IsNullOrWhiteSpace(request.Category) && string.IsNullOrWhiteSpace(request.Search))
            {
                await cache.SetAsync(ActiveProductsCacheKey, products, TimeSpan.FromMinutes(5), cancellationToken);
            }
        }

        return products;
    }
}
