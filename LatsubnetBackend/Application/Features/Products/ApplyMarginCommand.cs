using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record ApplyMarginCommand(decimal MarkupAmount, string? Category = null) : IRequest<int>;

public class ApplyMarginCommandValidator : AbstractValidator<ApplyMarginCommand>
{
    public ApplyMarginCommandValidator()
    {
        RuleFor(x => x.MarkupAmount).GreaterThanOrEqualTo(0).WithMessage("Margin tidak boleh negatif.");
    }
}

public class ApplyMarginCommandHandler(
    AppDbContext db,
    IRedisCacheService cache) : IRequestHandler<ApplyMarginCommand, int>
{
    public async Task<int> Handle(ApplyMarginCommand request, CancellationToken cancellationToken)
    {
        var query = db.Products.AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Category) && request.Category != "Semua")
        {
            var cat = request.Category.Trim();
            query = query.Where(p => p.Category == cat);
        }

        var updated = await query.ExecuteUpdateAsync(s => s
            .SetProperty(p => p.SellingPrice, p => p.BasePrice + request.MarkupAmount)
            .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);

        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
        return updated;
    }
}
