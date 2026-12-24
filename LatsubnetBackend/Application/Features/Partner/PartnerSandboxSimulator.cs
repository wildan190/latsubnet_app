using System.Text.Json;
using LatsubnetBackend.Application.Common.Interfaces;

namespace LatsubnetBackend.Application.Features.Partner;

public record SandboxScenario(
    string CustomerNoPattern,
    string ExpectedStatus,
    string Description);

/// <summary>
/// Simulator sandbox untuk partner: dipakai saat request order mengirim <c>testing = true</c>
/// sehingga partner bisa mencoba seluruh alur integrasi tanpa transaksi/uang nyata ke Digiflazz.
/// Status hasil ditentukan oleh digit terakhir nomor tujuan.
/// </summary>
internal static class PartnerSandboxSimulator
{
    public const string RuleNote =
        "Kirim \"testing\": true pada POST /api/v2/open/orders. Status ditentukan oleh digit terakhir CustomerNo.";

    public static readonly IReadOnlyList<SandboxScenario> Scenarios =
    [
        new("*0", "Success", "Nomor tujuan berakhiran angka 0 => transaksi Sukses."),
        new("*2", "Failed", "Nomor tujuan berakhiran angka 2 => transaksi Gagal (stok dikembalikan)."),
        new("*3", "Pending", "Nomor tujuan berakhiran angka 3 => transaksi Pending (menunggu callback)."),
        new("* lainnya", "Success", "Selain pola di atas => transaksi Sukses.")
    ];

    public static DigiflazzOrderResult SimulatePrepaid(string buyerSkuCode, string customerNo, string refId)
    {
        var lastChar = customerNo.Length > 0 ? customerNo[^1] : '0';

        if (lastChar == '2')
        {
            var failJson = JsonSerializer.Serialize(new
            {
                data = new
                {
                    ref_id = refId,
                    customer_no = customerNo,
                    buyer_sku_code = buyerSkuCode,
                    message = "Transaksi Gagal (Sandbox)",
                    status = "Gagal",
                    rc = "02"
                }
            });
            return new DigiflazzOrderResult(false, "Gagal", null, "Transaksi Gagal (Sandbox).", "02", null, null, failJson);
        }

        if (lastChar == '3')
        {
            var pendingJson = JsonSerializer.Serialize(new
            {
                data = new
                {
                    ref_id = refId,
                    customer_no = customerNo,
                    buyer_sku_code = buyerSkuCode,
                    message = "Transaksi Pending (Sandbox)",
                    status = "Pending",
                    rc = "03"
                }
            });
            return new DigiflazzOrderResult(true, "Pending", null, "Transaksi Pending (Sandbox) — menunggu callback.", "03", null, null, pendingJson);
        }

        var sn = $"SN-SBX-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var successJson = JsonSerializer.Serialize(new
        {
            data = new
            {
                ref_id = refId,
                customer_no = customerNo,
                buyer_sku_code = buyerSkuCode,
                message = "Transaksi Sukses",
                status = "Sukses",
                rc = "00",
                sn
            }
        });
        return new DigiflazzOrderResult(true, "Sukses", sn, "Transaksi Sukses (Sandbox).", "00", null, null, successJson);
    }
}
