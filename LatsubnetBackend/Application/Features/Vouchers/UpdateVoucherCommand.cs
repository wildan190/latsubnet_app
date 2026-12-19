using FluentValidation;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Vouchers;

public record UpdateVoucherCommand(
    Guid Id,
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

public class UpdateVoucherCommandValidator : AbstractValidator<UpdateVoucherCommand>
{
    private static readonly string[] AllowedTypes = [VoucherEvaluator.PercentageType, VoucherEvaluator.FixedType];

    public UpdateVoucherCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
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

public class UpdateVoucherCommandHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<UpdateVoucherCommand, VoucherDto>
{
    public async Task<VoucherDto> Handle(UpdateVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await db.Vouchers.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("Voucher tidak ditemukan.");

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Vouchers.AnyAsync(v => v.Code == code && v.Id != voucher.Id, cancellationToken))
        {
            throw new InvalidOperationException($"Kode voucher {code} sudah dipakai.");
        }

        voucher.Code = code;
        voucher.Description = request.Description?.Trim();
        voucher.DiscountType = request.DiscountType;
        voucher.DiscountValue = request.DiscountValue;
        voucher.MaxDiscount = request.DiscountType == VoucherEvaluator.PercentageType ? request.MaxDiscount : null;
        voucher.MinPurchase = request.MinPurchase;
        voucher.UsageLimit = request.UsageLimit;
        voucher.PerUserLimit = request.PerUserLimit;
        voucher.StartAt = request.StartAt;
        voucher.EndAt = request.EndAt;
        voucher.IsActive = request.IsActive;
        voucher.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return mapper.Map<VoucherDto>(voucher);
    }
}
