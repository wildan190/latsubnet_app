using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using Mapster;

namespace LatsubnetBackend.Application.Common.Mappings;

public class MappingConfig : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<User, UserDto>();

        config.NewConfig<Product, ProductDto>()
            .Map(dest => dest.ProfitMargin, src => src.SellingPrice - src.BasePrice);

        config.NewConfig<Order, OrderDto>()
            .Map(dest => dest.Logs, src => src.TransactionLogs.Count > 0
                ? src.TransactionLogs.OrderByDescending(l => l.CreatedAt).ToList()
                : null);

        config.NewConfig<TransactionLog, TransactionLogDto>();

        config.NewConfig<WalletTransaction, WalletTransactionDto>();

        config.NewConfig<Voucher, VoucherDto>();
    }
}
