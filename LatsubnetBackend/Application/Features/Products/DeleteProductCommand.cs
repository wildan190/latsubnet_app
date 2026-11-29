using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record DeleteProductCommand(Guid Id) : IRequest<bool>;

public class DeleteProductCommandHandler(
    AppDbContext db,
    IRedisCacheService cache) : IRequestHandler<DeleteProductCommand, bool>
{
    public async Task<bool> Handle(DeleteProductCommand request, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);
        if (product is null)
        {
            return false;
        }

        var hasOrders = await db.Orders.AnyAsync(o => o.ProductId == product.Id, cancellationToken);
        if (hasOrders)
        {
            // Soft-disable if order history references this product
            product.IsActive = false;
            product.UpdatedAt = DateTime.UtcNow;
        }
        else
        {
            db.Products.Remove(product);
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
        return true;
    }
}
