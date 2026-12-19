using FluentValidation;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Vouchers;

public record CreateVoucherCommand(
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscount,
    decimal MinPurchase,
    int? UsageLimit,
    int PerUserLimit,
    DateTime? StartAt,
    DateTime? EndAt,
    bool IsActive) : IRequest<VoucherDto>;

public class CreateVoucherCommandValidator : AbstractValidator<CreateVoucherCommand>
{
    private static readonly string[] AllowedTypes = [VoucherEvaluator.PercentageType, VoucherEvaluator.FixedType];

    public CreateVoucherCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50)
            .Matches("^[A-Za-z0-9_-]+$").WithMessage("Kode hanya boleh berisi huruf, angka, minus, dan underscore.");
        RuleFor(x => x.Description).MaximumLength(300);
        RuleFor(x => x.DiscountType).NotEmpty()
            .Must(t => AllowedTypes.Contains(t))
            .WithMessage("Tipe diskon harus Percentage atau Fixed.");
        RuleFor(x => x.DiscountValue).GreaterThan(0);
        RuleFor(x => x.DiscountValue).LessThanOrEqualTo(100)
            .When(x => x.DiscountType == VoucherEvaluator.PercentageType)
            .WithMessage("Diskon persentase maksimal 100%.");
        RuleFor(x => x.MaxDiscount).GreaterThan(0).When(x => x.MaxDiscount.HasValue);
        RuleFor(x => x.MinPurchase).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UsageLimit).GreaterThan(0).When(x => x.UsageLimit.HasValue);
        RuleFor(x => x.PerUserLimit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.EndAt).GreaterThan(x => x.StartAt)
            .When(x => x.StartAt.HasValue && x.EndAt.HasValue)
            .WithMessage("Tanggal berakhir harus setelah tanggal mulai.");
    }
}

public class CreateVoucherCommandHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<CreateVoucherCommand, VoucherDto>
{
    public async Task<VoucherDto> Handle(CreateVoucherCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Vouchers.AnyAsync(v => v.Code == code, cancellationToken))
        {
            throw new InvalidOperationException($"Kode voucher {code} sudah dipakai.");
        }

        var voucher = new Voucher
        {
            Code = code,
            Description = request.Description?.Trim(),
            DiscountType = request.DiscountType,
            DiscountValue = request.DiscountValue,
            MaxDiscount = request.DiscountType == VoucherEvaluator.PercentageType ? request.MaxDiscount : null,
            MinPurchase = request.MinPurchase,
            UsageLimit = request.UsageLimit,
            UsedCount = 0,
            PerUserLimit = request.PerUserLimit,
            StartAt = request.StartAt,
            EndAt = request.EndAt,
            IsActive = request.IsActive
        };

        db.Vouchers.Add(voucher);
        await db.SaveChangesAsync(cancellationToken);

        return mapper.Map<VoucherDto>(voucher);
    }
}
