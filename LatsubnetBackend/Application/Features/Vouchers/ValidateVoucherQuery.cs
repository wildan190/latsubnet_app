using FluentValidation;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Vouchers;

public record ValidateVoucherQuery(Guid UserId, string Code, decimal Amount) : IRequest<VoucherValidationDto>;

public class ValidateVoucherQueryValidator : AbstractValidator<ValidateVoucherQuery>
{
    public ValidateVoucherQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Code).NotEmpty().WithMessage("Kode voucher wajib diisi.");
        RuleFor(x => x.Amount).GreaterThan(0);
    }
}

public class ValidateVoucherQueryHandler(AppDbContext db)
    : IRequestHandler<ValidateVoucherQuery, VoucherValidationDto>
{
    public async Task<VoucherValidationDto> Handle(ValidateVoucherQuery request, CancellationToken cancellationToken)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var voucher = await db.Vouchers.AsNoTracking()
            .FirstOrDefaultAsync(v => v.Code == code, cancellationToken);

        if (voucher is null)
        {
            return new VoucherValidationDto(false, code, 0m, "Kode voucher tidak ditemukan.");
        }

        var usedByUser = await db.Orders.AsNoTracking()
            .CountAsync(o => o.VoucherCode == code && o.UserId == request.UserId, cancellationToken);

        var evaluation = VoucherEvaluator.Evaluate(voucher, request.Amount, usedByUser, DateTime.UtcNow);
        return new VoucherValidationDto(evaluation.IsValid, code, evaluation.DiscountAmount, evaluation.Message);
    }
}
