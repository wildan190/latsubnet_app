using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Vouchers;

public record DeleteVoucherCommand(Guid Id) : IRequest<bool>;

public class DeleteVoucherCommandHandler(AppDbContext db)
    : IRequestHandler<DeleteVoucherCommand, bool>
{
    public async Task<bool> Handle(DeleteVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await db.Vouchers.FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);
        if (voucher is null)
        {
            return false;
        }

        db.Vouchers.Remove(voucher);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
