using LatsubnetBackend.Application.Common.Interfaces;
using MediatR;

namespace LatsubnetBackend.Application.Features.Orders;

public record GetDigiflazzBalanceQuery : IRequest<DigiflazzBalanceResult>;

public class GetDigiflazzBalanceQueryHandler(IDigiflazzService digiflazzService)
    : IRequestHandler<GetDigiflazzBalanceQuery, DigiflazzBalanceResult>
{
    public Task<DigiflazzBalanceResult> Handle(GetDigiflazzBalanceQuery request, CancellationToken cancellationToken)
        => digiflazzService.CheckBalanceAsync(cancellationToken);
}
