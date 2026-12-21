using LatsubnetBackend.Application.Common.Interfaces;
using MediatR;

namespace LatsubnetBackend.Application.Features.Orders;

public record GetDigiflazzBalanceQuery : IRequest<DigiflazzBalanceResult>;

public class GetDigiflazzBalanceQueryHandler(IDigiflazzService digiflazzService, IRedisCacheService cache)
    : IRequestHandler<GetDigiflazzBalanceQuery, DigiflazzBalanceResult>
{
    public const string BalanceCacheKey = "ppob:digiflazz:balance";

    public async Task<DigiflazzBalanceResult> Handle(GetDigiflazzBalanceQuery request, CancellationToken cancellationToken)
    {
        // Cache singkat agar dashboard tidak memanggil API Digiflazz berulang kali.
        var cached = await cache.GetAsync<DigiflazzBalanceResult>(BalanceCacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var result = await digiflazzService.CheckBalanceAsync(cancellationToken);

        // Hanya cache hasil sukses; kegagalan dibiarkan agar cepat dicoba ulang.
        if (result.Success)
        {
            await cache.SetAsync(BalanceCacheKey, result, TimeSpan.FromSeconds(60), cancellationToken);
        }

        return result;
    }
}
