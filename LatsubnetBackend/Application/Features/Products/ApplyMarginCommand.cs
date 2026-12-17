using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record ApplyMarginCommand(
    decimal MarkupAmount = 0m,
    decimal? MarkupPercent = null,
    string? Category = null) : IRequest<int>;

public class ApplyMarginCommandValidator : AbstractValidator<ApplyMarginCommand>
{
    public ApplyMarginCommandValidator()
    {
        RuleFor(x => x.MarkupAmount).GreaterThanOrEqualTo(0).WithMessage("Margin tidak boleh negatif.");
        RuleFor(x => x.MarkupPercent)
            .GreaterThanOrEqualTo(0).When(x => x.MarkupPercent.HasValue)
            .WithMessage("Persentase margin tidak boleh negatif.");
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

        int updated;
        if (request.MarkupPercent.HasValue)
        {
            var multiplier = 1m + (request.MarkupPercent.Value / 100m);
            updated = await query.ExecuteUpdateAsync(s => s
                .SetProperty(p => p.SellingPrice, p => Math.Ceiling(p.BasePrice * multiplier))
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);
        }
        else
        {
            updated = await query.ExecuteUpdateAsync(s => s
                .SetProperty(p => p.SellingPrice, p => p.BasePrice + request.MarkupAmount)
                .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);
        }

        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
        return updated;
    }
}
