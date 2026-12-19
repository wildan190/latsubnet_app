using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Products;

public record CreateProductCommand(
    string BuyerSkuCode,
    string Name,
    string Category,
    string Brand,
    string Type,
    string? Description,
    decimal BasePrice,
    decimal SellingPrice,
    bool IsActive,
    bool UnlimitedStock,
    int Stock,
    string? InputHint,
    string? InputPattern,
    string? VariantLabel = null) : IRequest<ProductDto>;

public class CreateProductCommandValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductCommandValidator()
    {
        RuleFor(x => x.BuyerSkuCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Category).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Brand).NotEmpty().MaximumLength(100);
        RuleFor(x => x.BasePrice).GreaterThan(0);
        RuleFor(x => x.SellingPrice).GreaterThanOrEqualTo(x => x.BasePrice)
            .WithMessage("Harga jual harus lebih besar atau sama dengan harga modal.");
        RuleFor(x => x.VariantLabel).MaximumLength(40);
    }
}

public class CreateProductCommandHandler(
    AppDbContext db,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<CreateProductCommand, ProductDto>
{
    public async Task<ProductDto> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var sku = request.BuyerSkuCode.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(p => p.BuyerSkuCode == sku, cancellationToken))
        {
            throw new InvalidOperationException($"SKU {sku} sudah ada.");
        }

        var product = new Product
        {
            BuyerSkuCode = sku,
            Name = request.Name.Trim(),
            Category = request.Category.Trim(),
            Brand = request.Brand.Trim().ToUpperInvariant(),
            Type = string.IsNullOrWhiteSpace(request.Type) ? "Umum" : request.Type.Trim(),
            Description = request.Description?.Trim(),
            BasePrice = request.BasePrice,
            SellingPrice = request.SellingPrice,
            IsActive = request.IsActive,
            UnlimitedStock = request.UnlimitedStock,
            Stock = request.Stock,
            InputHint = request.InputHint?.Trim(),
            InputPattern = request.InputPattern?.Trim(),
            VariantLabel = request.VariantLabel?.Trim()
        };

        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);

        return mapper.Map<ProductDto>(product);
    }
}
