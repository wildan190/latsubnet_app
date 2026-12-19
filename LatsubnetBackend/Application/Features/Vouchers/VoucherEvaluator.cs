using LatsubnetBackend.Domain.Entities;

namespace LatsubnetBackend.Application.Features.Vouchers;

/// <summary>
/// Logika tunggal untuk mengevaluasi kelayakan & besaran diskon voucher.
/// Dipakai bersama oleh validasi checkout dan pembuatan order agar konsisten.
/// </summary>
public static class VoucherEvaluator
{
    public const string PercentageType = "Percentage";
    public const string FixedType = "Fixed";

    public static VoucherEvaluation Evaluate(Voucher voucher, decimal amount, int usedByUser, DateTime nowUtc)
    {
        if (!voucher.IsActive)
        {
            return VoucherEvaluation.Invalid("Voucher sedang tidak aktif.");
        }

        if (voucher.StartAt.HasValue && nowUtc < voucher.StartAt.Value)
        {
            return VoucherEvaluation.Invalid("Voucher belum mulai berlaku.");
        }

        if (voucher.EndAt.HasValue && nowUtc > voucher.EndAt.Value)
        {
            return VoucherEvaluation.Invalid("Voucher sudah kedaluwarsa.");
        }

        if (voucher.UsageLimit.HasValue && voucher.UsedCount >= voucher.UsageLimit.Value)
        {
            return VoucherEvaluation.Invalid("Kuota voucher sudah habis.");
        }

        if (voucher.PerUserLimit > 0 && usedByUser >= voucher.PerUserLimit)
        {
            return VoucherEvaluation.Invalid("Anda sudah pernah memakai voucher ini.");
        }

        if (voucher.MinPurchase > 0 && amount < voucher.MinPurchase)
        {
            return VoucherEvaluation.Invalid($"Minimal transaksi Rp {voucher.MinPurchase:N0} untuk memakai voucher ini.");
        }

        var discount = voucher.DiscountType == PercentageType
            ? amount * voucher.DiscountValue / 100m
            : voucher.DiscountValue;

        if (voucher.MaxDiscount.HasValue && voucher.MaxDiscount.Value > 0 && discount > voucher.MaxDiscount.Value)
        {
            discount = voucher.MaxDiscount.Value;
        }

        if (discount > amount)
        {
            discount = amount;
        }

        discount = Math.Round(discount, 0, MidpointRounding.AwayFromZero);
        if (discount <= 0)
        {
            return VoucherEvaluation.Invalid("Voucher tidak menghasilkan potongan harga.");
        }

        return VoucherEvaluation.Valid(discount);
    }
}

public readonly record struct VoucherEvaluation(bool IsValid, decimal DiscountAmount, string Message)
{
    public static VoucherEvaluation Valid(decimal discount) => new(true, discount, "Voucher berhasil diterapkan.");

    public static VoucherEvaluation Invalid(string message) => new(false, 0m, message);
}
