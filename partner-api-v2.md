# Latsubnet Partner API v2 — Panduan Integrasi

API untuk aplikasi client (partner) yang **sudah punya user & sistem saldo sendiri**.
Di sini partner bertindak sebagai reseller: kami melempar produk dengan **harga jual**,
dan pembayaran ke end-user (saldo/Midtrans) **sepenuhnya di sisi aplikasi partner**.
Partner **tidak ditagih** oleh Latsubnet.

- Base URL: `{{BASE_URL}}` (mis. `http://localhost:5000` saat lokal, atau domain produksi Anda)
- Autentikasi: header `X-Api-Key: lsub_live_...`
- Content-Type: `application/json`

> API v1 (`/api/v1/open/*`) tetap tersedia untuk kompatibilitas. Untuk integrasi baru gunakan **v2**.

---

## 1. Autentikasi

Setiap request wajib menyertakan API Key:

```
X-Api-Key: lsub_live_contohkeyrahasia1234567890
```

API Key dibuat oleh admin Latsubnet saat onboarding partner
(`POST /api/partners`). Simpan key dengan aman — key asli hanya ditampilkan sekali.

---

## 2. Endpoint

### 2.1 Cek Akun Partner

`GET /api/v2/open/balance`

Response `200`:

```json
{
  "userId": "9f1b6d5a-1c2e-4b3a-8f77-0a1b2c3d4e5f",
  "email": "partner@example.com",
  "fullName": "PT Contoh Partner",
  "balance": 0
}
```

### 2.2 Daftar Produk & Harga

`GET /api/v2/open/products?category=&search=&page=1&pageSize=50`

Parameter (opsional): `category`, `search`, `page` (default 1), `pageSize` (default 50, maks 200).

Response `200`:

```json
{
  "page": 1,
  "pageSize": 50,
  "totalItems": 2,
  "items": [
    {
      "sku": "TSEL10",
      "name": "Pulsa Telkomsel 10.000",
      "category": "Pulsa",
      "brand": "TELKOMSEL",
      "type": "Umum",
      "price": 10150,
      "isActive": true,
      "unlimitedStock": true,
      "stock": 0,
      "multi": true,
      "description": "Pulsa reguler Telkomsel",
      "inputHint": "Masukkan nomor HP",
      "inputPattern": "^08\\d{8,12}$",
      "isGlobal": null,
      "updatedAt": "2026-12-24T01:30:00Z"
    }
  ]
}
```

> `price` adalah **harga jual** ke partner. Harga modal/margin tidak pernah ditampilkan.

### 2.3 Validasi ID Pelanggan PLN

`POST /api/v2/open/inquiry-pln`

Request:

```json
{ "customerNo": "530000000001" }
```

Response `200`:

```json
{
  "success": true,
  "status": "Sukses",
  "rc": "00",
  "message": "Transaksi Sukses",
  "customerNo": "530000000001",
  "meterNo": "530000000001",
  "subscriberId": "523300817840",
  "name": "NAMA PELANGGAN",
  "segmentPower": "R1 /000001300",
  "rawJson": null
}
```

### 2.4 Cek Tagihan Pascabayar

`POST /api/v2/open/inquiry-postpaid`

Request:

```json
{ "sku": "PLN", "customerNo": "530000000001" }
```

Response `200`:

```json
{
  "success": true,
  "refId": "INQ-20261224013000-1234",
  "customerNo": "530000000001",
  "customerName": "NAMA PELANGGAN",
  "buyerSkuCode": "PLN",
  "admin": 2500,
  "price": 10000,
  "sellingPrice": 11000,
  "status": "Sukses",
  "rc": "00",
  "message": "Transaksi Sukses",
  "periode": "202612",
  "desc": { "tarif": "R1", "daya": 1300, "lembar_tagihan": 1 },
  "rawJson": null
}
```

### 2.5 Buat Transaksi

`POST /api/v2/open/orders`

Request:

```json
{
  "sku": "TSEL10",
  "customerNo": "081234567890",
  "refId": "INV-2026-000123",
  "customerEmail": "enduser@example.com",
  "customerPhone": "081234567890",
  "testing": false
}
```

| Field | Wajib | Keterangan |
|---|---|---|
| `sku` | ya | `buyer_sku_code` produk |
| `customerNo` | ya | Nomor tujuan (HP / ID game / meter PLN / dll) |
| `refId` | disarankan | **Kunci idempotency**. Kirim ID unik dari sistem Anda; retry dengan `refId` sama tidak akan membuat order dobel |
| `customerEmail` | tidak | Default: email akun partner |
| `customerPhone` | tidak | Default: nomor HP akun partner |
| `testing` | tidak | `true` = mode sandbox (lihat bagian 3) |

Response `201`:

```json
{
  "id": "0b6f2c11-2c3d-4a55-9f10-112233445566",
  "orderCode": "API-20261224013000-1234",
  "userId": "9f1b6d5a-1c2e-4b3a-8f77-0a1b2c3d4e5f",
  "productId": "3a2b1c00-0000-0000-0000-000000000000",
  "buyerSkuCode": "TSEL10",
  "productName": "Pulsa Telkomsel 10.000",
  "customerNo": "081234567890",
  "customerEmail": "enduser@example.com",
  "customerPhone": "081234567890",
  "basePrice": 10000,
  "amount": 10150,
  "voucherCode": null,
  "discountAmount": 0,
  "paymentMethod": "PARTNER",
  "paymentGateway": "Partner (No Charge)",
  "paymentStatus": "Paid",
  "midtransSnapToken": null,
  "midtransRedirectUrl": null,
  "partnerRefId": "INV-2026-000123",
  "digiflazzRefId": "API-20261224013000-1234",
  "digiflazzStatus": "Processing",
  "digiflazzSn": null,
  "digiflazzMessage": "Pesanan diteruskan ke Digiflazz",
  "createdAt": "2026-12-24T01:30:00Z",
  "paidAt": "2026-12-24T01:30:00Z",
  "completedAt": null,
  "logs": []
}
```

Nilai `digiflazzStatus`: `Processing` (menunggu), `Success` (berhasil), `Failed` (gagal — stok dikembalikan).

### 2.6 Cek Status Order

`GET /api/v2/open/orders/{refId}`

`{refId}` boleh diisi **`refId` partner** ATAU **`orderCode`** internal. Response sama seperti pada 2.5.

### 2.7 Re-sync Status ke Digiflazz

`POST /api/v2/open/orders/{orderCode}/check-status`

Memaksa pengecekan status terbaru ke Digiflazz. Batas 1 menit antar cek untuk order yang sama.

### 2.8 Info Test Case Sandbox

`GET /api/v2/open/sandbox/test-cases`

Response `200`:

```json
{
  "mode": "sandbox",
  "note": "Kirim \"testing\": true pada POST /api/v2/open/orders. Status ditentukan oleh digit terakhir CustomerNo.",
  "rules": [
    { "customerNoPattern": "*0", "expectedStatus": "Success", "description": "Nomor tujuan berakhiran angka 0 => transaksi Sukses." },
    { "customerNoPattern": "*2", "expectedStatus": "Failed", "description": "Nomor tujuan berakhiran angka 2 => transaksi Gagal (stok dikembalikan)." },
    { "customerNoPattern": "*3", "expectedStatus": "Pending", "description": "Nomor tujuan berakhiran angka 3 => transaksi Pending (menunggu callback)." },
    { "customerNoPattern": "* lainnya", "expectedStatus": "Success", "description": "Selain pola di atas => transaksi Sukses." }
  ],
  "examples": [
    { "sku": "TSEL10", "customerNo": "081234567890", "expectedStatus": "Success", "note": "Diakhiri 0 => Sukses." },
    { "sku": "TSEL10", "customerNo": "081234567892", "expectedStatus": "Failed", "note": "Diakhiri 2 => Gagal (stok dikembalikan)." },
    { "sku": "TSEL10", "customerNo": "081234567893", "expectedStatus": "Pending", "note": "Diakhiri 3 => Pending." }
  ]
}
```

---

## 3. Mode Sandbox (Uji Coba Tanpa Uang Nyata)

Tambahkan `"testing": true` pada `POST /api/v2/open/orders`. Order diproses memakai
simulator (tidak menembak Digiflazz), namun **seluruh alur tetap dijalankan**: idempotency
`refId`, pemotongan stok, log transaksi, dan **webhook callback**.

Status hasil ditentukan oleh **digit terakhir `customerNo`**:

| Digit terakhir | Hasil |
|---|---|
| `0` | Success |
| `2` | Failed (stok dikembalikan) |
| `3` | Pending |
| lainnya | Success |

Contoh:

```bash
curl -X POST "{{BASE_URL}}/api/v2/open/orders" \
  -H "X-Api-Key: lsub_live_xxx" \
  -H "Content-Type: application/json" \
  -d '{"sku":"TSEL10","customerNo":"081234567893","refId":"TEST-0001","testing":true}'
```

---

## 4. Webhook Callback ke Partner

Saat status order mencapai kondisi **final (Success / Failed)**, kami mengirim `POST`
ke `CallbackUrl` milik partner (diatur admin via `PUT /api/partners/{userId}/webhook`).

Header yang dikirim:

| Header | Keterangan |
|---|---|
| `Content-Type` | `application/json` |
| `X-Callback-Event` | `order.success` atau `order.failed` |
| `X-Callback-OrderCode` | `orderCode` internal |
| `X-Callback-Signature` | `sha256=<HMAC-SHA256(body, CallbackSecret)>` |

Body:

```json
{
  "event": "order.success",
  "refId": "INV-2026-000123",
  "orderCode": "API-20261224013000-1234",
  "sku": "TSEL10",
  "customerNo": "081234567890",
  "status": "Success",
  "sn": "SN-1234567890",
  "message": "Transaksi Sukses",
  "amount": 10150,
  "timestamp": "2026-12-24T01:30:05Z"
}
```

### Verifikasi Signature (contoh Node.js)

```js
const crypto = require('crypto');

function verify(rawBody, signatureHeader, callbackSecret) {
  const expected = 'sha256=' + crypto
    .createHmac('sha256', callbackSecret)
    .update(rawBody) // body mentah (string), sebelum di-parse
    .digest('hex');
  return crypto.timingSafeEqual(Buffer.from(expected), Buffer.from(signatureHeader));
}
```

> Gunakan **body mentah** untuk verifikasi, bukan objek JSON yang sudah di-parse ulang.
> Balas `HTTP 200` secepat mungkin; kegagalan callback tidak mengubah status order di sisi kami.

---

## 5. Format Error

Error mengikuti Problem Details:

```json
{
  "status": 400,
  "title": "Permintaan tidak valid",
  "detail": "Stok produk sedang habis."
}
```

| Status | Arti |
|---|---|
| `400` | Permintaan tidak valid (validasi / stok habis / produk nonaktif) |
| `401` | API Key tidak valid/nonaktif |
| `404` | Produk atau order tidak ditemukan |
| `429` | Terlalu banyak request (rate limit) |
| `500` | Kesalahan server |

---

## 6. Alur Integrasi Singkat

1. `GET /api/v2/open/products` → sinkronkan katalog + harga ke sistem Anda.
2. End-user membeli di aplikasi Anda → potong saldo / charge Midtrans **milik Anda**.
3. `POST /api/v2/open/orders` (kirim `refId`) → kami proses ke Digiflazz.
4. Terima **webhook** `order.success` / `order.failed` ke `CallbackUrl` Anda,
   atau polling `GET /api/v2/open/orders/{refId}`.
5. Uji dulu dengan `"testing": true` sebelum transaksi nyata.
