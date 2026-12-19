using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record UpdateProductCommand(
    Guid Id,
    string Name,
    string Category,
    string Brand,
    string? Description,
    decimal BasePrice,
    decimal SellingPrice,
    bool IsActive,
    bool UnlimitedStock,
    int Stock,
    string? InputHint,
    string? InputPattern,
    string? VariantLabel = null) : IRequest<ProductDto>;

public class UpdateProductCommandValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BasePrice).GreaterThan(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(x => x.BasePrice)
            .WithMessage("Harga jual harus lebih besar atau sama dengan harga modal.");
        RuleFor(x => x.VariantLabel).MaximumLength(40);
    }
}

public class UpdateProductCommandHandler(
    AppDbContext db,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<UpdateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(UpdateProductCommand request, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Produk tidak ditemukan.");

        product.Name = request.Name.Trim();
        product.Category = request.Category.Trim();
        product.Brand = request.Brand.Trim().ToUpperInvariant();
        product.Description = request.Description?.Trim();
        product.BasePrice = request.BasePrice;
        product.SellingPrice = request.SellingPrice;
        product.IsActive = request.IsActive;
        product.UnlimitedStock = request.UnlimitedStock;
        product.Stock = request.Stock;
        product.InputHint = request.InputHint?.Trim();
        product.InputPattern = request.InputPattern?.Trim();
        product.VariantLabel = request.VariantLabel?.Trim();
        product.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);

        return mapper.Map<ProductDto>(product);
    }
}
