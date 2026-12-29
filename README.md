# LatSubNet PPOB — Marketplace Top-Up & Pulsa

Aplikasi PPOB (Payment Point Online Bank) berbasis web untuk top-up game, pembelian pulsa, dan token PLN.

## Arsitektur Sistem

```
┌──────────────────────────────────────────────────────────────┐
│                        CLIENT                                │
│          Nuxt 4 + Nuxt UI + Tailwind CSS v4                  │
│               http://localhost:3000                          │
└───────────────────────────┬──────────────────────────────────┘
                            │ REST API (JWT)
                            ▼
┌──────────────────────────────────────────────────────────────┐
│                      BACKEND                                 │
│        ASP.NET Core 11 · CQRS (MediatR) · Scalar            │
│               http://localhost:5000                          │
│  ┌────────────┐  ┌─────────────┐  ┌──────────────────────┐  │
│  │ Controllers│  │  MediatR    │  │  FluentValidation    │  │
│  │  (thin)    │→ │  Handlers   │  │  Pipeline Behavior   │  │
│  └────────────┘  └──────┬──────┘  └──────────────────────┘  │
│                         │                                    │
│               ┌─────────┴──────────┐                        │
│               ▼                    ▼                        │
│        ┌────────────┐      ┌──────────────┐                 │
│        │  EF Core 9 │      │    Redis      │                 │
│        │   Pomelo   │      │  (Cache 5m)   │                 │
│        └─────┬──────┘      └──────────────┘                 │
│              │                                               │
│        ┌─────▼──────┐                                       │
│        │  MySQL 8.4  │                                       │
│        └────────────┘                                       │
└──────────────────────────────────────────────────────────────┘
            │                           │
            ▼                           ▼
   ┌─────────────────┐        ┌──────────────────┐
   │   Digiflazz API  │        │  Midtrans Snap   │
   │  (Top-up, Pulsa) │        │  (Payment GW)    │
   └─────────────────┘        └──────────────────┘
```

## Tech Stack

| Layer        | Teknologi                                                   |
|-------------|-------------------------------------------------------------|
| Frontend    | Nuxt 4, Nuxt UI, Tailwind CSS v4, TypeScript                |
| Backend     | ASP.NET Core 11, C# 13, MediatR 15 (CQRS)                 |
| ORM         | EF Core 9 + Pomelo.EntityFrameworkCore.MySql 9              |
| Auth        | JWT Bearer, passwordless WhatsApp OTP (FazzPass)              |
| Cache       | Redis 7 (StackExchange.Redis)                               |
| Validasi    | FluentValidation 12 (Pipeline Behavior)                     |
| Mapping     | Mapster 10 (IRegister config)                               |
| API Docs    | Scalar 3 (`/scalar/v1` API v1, `/scalar/v2` partner)     |
| Database    | MySQL 8.4                                                   |
| Payment     | Midtrans Snap (sandbox & production)                        |
| Produk PPOB | Digiflazz API (sandbox & production)                        |
| Container   | Docker Compose (MySQL + Redis)                              |

## Struktur Proyek

```
latsubnet_app/
├── docker-compose.yml          # MySQL 8.4 + Redis 7
├── .env.example                # Template environment variables
├── README.md
│
├── LatsubnetBackend/           # ASP.NET Core 11 Web API
│   ├── Application/
│   │   ├── Common/
│   │   │   ├── Behaviors/      # ValidationBehavior (MediatR pipeline)
│   │   │   ├── Interfaces/     # IJwtTokenService, IRedisCacheService, dll
│   │   │   └── Mappings/       # MappingConfig (Mapster IRegister)
│   │   ├── DTOs/               # AuthDtos, ProductDtos, OrderDtos
│   │   └── Features/
│   │       ├── Auth/           # Register, Login, GetCurrentUser
│   │       ├── Products/       # CRUD + SyncDigiflazz
│   │       └── Orders/         # CreateOrder, ProcessPayment, Webhook
│   ├── Controllers/            # Auth, Products, Orders, Webhooks, Admin
│   ├── Domain/Entities/        # User, Product, Order, TransactionLog
│   ├── Infrastructure/
│   │   ├── Persistence/        # AppDbContext, DbSeeder, Migrations/
│   │   └── Services/           # JwtToken, Redis, Digiflazz, Midtrans
│   ├── Middleware/             # GlobalExceptionMiddleware
│   └── Program.cs              # DI, middleware, startup
│
└── latsubnet_ppob/             # Nuxt 4 Frontend
    └── app/
        ├── pages/
        │   ├── index.vue       # Halaman utama (katalog + checkout)
        │   ├── auth.vue        # Login & Register
        │   ├── admin.vue       # Dashboard admin
        │   └── orders/         # Daftar pesanan & detail
        ├── composables/
        │   ├── useApi.ts       # HTTP client + TypeScript interfaces
        │   └── useAuth.ts      # State auth + JWT management
        └── assets/css/main.css # Tailwind + custom CSS
```

## Quick Start

### 1. Prasyarat

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- [Node.js ≥ 22](https://nodejs.org/) + [pnpm](https://pnpm.io/)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (untuk MySQL & Redis)

### 2. Siapkan Environment

```bash
cp .env.example .env
```

Edit `.env` dan isi API key yang dibutuhkan:

```env
# Koneksi Database (sesuaikan jika bukan Docker)
MYSQL_ROOT_PASSWORD=ppob_root_secret
MYSQL_DATABASE=latsubnet_ppob

# JWT Secret (ganti dengan string acak ≥ 32 karakter)
JWT_SECRET_KEY=ganti-dengan-secret-key-yang-panjang-dan-aman

# Digiflazz (https://developer.digiflazz.com)
DIGIFLAZZ_USERNAME=username-digiflazz-anda
DIGIFLAZZ_API_KEY=api-key-digiflazz-anda

# Midtrans (https://dashboard.midtrans.com)
MIDTRANS_SERVER_KEY=SB-Mid-server-xxxxx   # sandbox key
MIDTRANS_CLIENT_KEY=SB-Mid-client-xxxxx   # sandbox key

# FazzPass WhatsApp OTP
Fazzpass__MerchantKey=merchant-key-fazzpass
Fazzpass__GatewayKey=gateway-key-whatsapp-fazzpass

# Nomor WhatsApp admin awal (akun dibuat saat database belum punya admin)
SeedAdmin__PhoneNumber=+62xxxxxxxxxxx
# Opsional: password awal/reset admin, simpan hanya di secret/environment server
SeedAdmin__Password=

# Mode sandbox simulator (true = tidak perlu API key asli)
USE_SANDBOX_SIMULATOR=true
```

### 3. Jalankan Database & Redis

```bash
docker compose up -d
```

Ini akan menjalankan:
- MySQL 8.4 di port `3306` (384MB RAM, 0.4 CPU)
- Redis 7 di port `6379` (96MB RAM, 0.15 CPU)

### 4. Jalankan Backend

```bash
cd LatsubnetBackend
dotnet run
```

Backend akan:
- Auto-apply database migration
- Seed admin awal hanya jika `SeedAdmin__PhoneNumber` diisi, serta sinkronisasi produk awal
- Berjalan di `http://localhost:5000`

Admin dapat masuk dengan `admin@latsubnet.id` dan password yang tersimpan dalam bentuk hash. `SeedAdmin__Password` dapat digunakan untuk mengatur atau mereset password admin saat startup; untuk mengaktifkan/memulihkan nomor WhatsApp admin, atur juga `SeedAdmin__PhoneNumber`. Login/daftar pelanggan menggunakan OTP WhatsApp melalui FazzPass. Nomor OTP dan checkout mendukung Indonesia, Malaysia, Yaman, Arab Saudi, dan Mesir; pengiriman OTP tetap bergantung pada negara yang didukung oleh gateway FazzPass.

### 5. Jalankan Frontend

```bash
cd latsubnet_ppob
pnpm install
pnpm dev
```

Frontend berjalan di `http://localhost:3000`

---

## Mode Ringan: Build di GitHub Actions, Run di Docker Lokal

Agar laptop/PC lokal tidak terbebani proses build `.NET` dan `Nuxt`, proses build Docker image dijalankan di **GitHub Actions** ([`.github/workflows/docker-build.yml`](.github/workflows/docker-build.yml)) lalu hasilnya disimpan ke **GitHub Container Registry (GHCR)** (`ghcr.io/wildan190/latsubnet-backend` & `ghcr.io/wildan190/latsubnet-frontend`) untuk arsitektur `linux/amd64` dan `linux/arm64` (Apple Silicon).

1. **Push ke branch `main`/`master`** (atau jalankan manual via tab **Actions** → *Run workflow*).
2. Jika package di GHCR masih private, login sekali di terminal lokal dengan Personal Access Token (`read:packages`):
   ```bash
   echo $GITHUB_PAT | docker login ghcr.io -u wildan190 --password-stdin
   ```
   *(Atau ubah visibility package di GitHub → Packages → Package settings menjadi **Public** agar tidak perlu login.)*
3. **Pull & jalankan semua service tanpa build lokal:**
   ```bash
   docker compose --profile app pull
   docker compose --profile app up -d
   ```

---

## Deploy ke Coolify (tanpa build di Coolify)

Strategi: **build di GitHub Actions → push ke GHCR → Coolify hanya `pull` & `up`**. Tidak ada compiler .NET/Nuxt yang berjalan di VPS, jadi CPU/RAM server tetap hemat. Compose khusus Coolify ada di [`docker-compose.coolify.yml`](docker-compose.coolify.yml) (pull-only, tanpa `build:`).

### 1. Siapkan image di GHCR
- Push ke branch `main`/`master` → workflow [`docker-build.yml`](.github/workflows/docker-build.yml) otomatis build & push image `linux/amd64` + `linux/arm64`.
- Ubah visibility package menjadi **Public**: GitHub → Packages → `latsubnet-backend` & `latsubnet-frontend` → Package settings → Change visibility → Public. (Dengan ini Coolify tidak perlu kredensial registry.)

### 2. Buat resource di Coolify
1. **New Resource** → **Docker Compose** → hubungkan ke repo `wildan190/latsubnet_app`.
2. Set **Docker Compose Location** = `/docker-compose.coolify.yml`.
3. Set domain per service:
   - `frontend` → domain publik utama (mis. `https://app.domain.com`)
   - `backend`  → subdomain API (mis. `https://api.domain.com`)
4. Isi **Environment Variables** (lihat bagian berikut), lalu **Deploy**.

### 3. Environment Variables yang perlu diisi di Coolify
```env
# Database
MYSQL_ROOT_PASSWORD=ganti-secret-root
MYSQL_DATABASE=latsubnet_ppob
MYSQL_USER=latsubnet
MYSQL_PASSWORD=ganti-password-db

# JWT (wajib diganti, ≥ 32 karakter)
Jwt__Key=ganti-dengan-secret-acak-panjang-dan-aman

# URL publik produksi (WAJIB benar — dipakai untuk webhook & CORS)
App__PublicBaseUrl=https://api.domain.com
App__FrontendUrl=https://app.domain.com
NUXT_PUBLIC_API_BASE=https://api.domain.com/api

# Digiflazz (isi jika UseSandboxSimulator=false)
Digiflazz__Username=username-digiflazz
Digiflazz__ApiKey=api-key-digiflazz
Digiflazz__WebhookSecret=webhook-secret-digiflazz
Digiflazz__UseSandboxSimulator=false

# Midtrans (IsProduction=true saat live)
Midtrans__ServerKey=Mid-server-xxxxxxxx
Midtrans__ClientKey=Mid-client-xxxxxxxx
Midtrans__IsProduction=true

# FazzPass WhatsApp OTP (wajib untuk login/daftar)
Fazzpass__MerchantKey=merchant-key-fazzpass
Fazzpass__GatewayKey=gateway-key-whatsapp-fazzpass

# Nomor WhatsApp admin yang Anda kontrol
SeedAdmin__PhoneNumber=+62xxxxxxxxxxx

# Opsional: pin ke image SHA tertentu (default: latest)
IMAGE_TAG=latest
```

Pelanggan memilih negara (Indonesia, Malaysia, Yaman, Arab Saudi, atau Mesir) lalu memasukkan nomor lokal; backend menormalisasikannya ke format internasional sebelum menyimpan atau mengirim OTP.

Jika database sudah berisi admin demo lama `admin@latsubnet.id` dengan nomor placeholder `081234567890`, akun itu dinonaktifkan sampai `SeedAdmin__PhoneNumber` disetel. Jika admin lama memakai nomor lain, perbarui nomornya ke nomor WhatsApp yang Anda kuasai sebelum login.

### 4. Auto-deploy setelah build (opsional)
Workflow sudah punya job `deploy` yang memanggil **Coolify API v1** (`/api/v1/deploy`) setelah kedua image ter-push. Tambahkan 3 repository secrets:
- `COOLIFY_API_URL` — base URL Coolify (mis. `https://coolify.domain.com`)
- `COOLIFY_API_TOKEN` — API token Coolify (menu **Keys & Tokens → API tokens**)
- `COOLIFY_RESOURCE_UUID` — UUID resource Docker Compose di Coolify

Matikan **Webhook / Auto Deploy** di Coolify agar deploy hanya dipicu dari GitHub Actions (bukan webhook Git).

Jika salah satu secret kosong, job deploy otomatis di-skip (build tetap jalan).

> **Webhook Midtrans/Digiflazz:** gunakan `App__PublicBaseUrl` (mis. `https://api.domain.com/api/webhooks/midtrans` dan `https://api.domain.com/api/webhooks/digiflazz`).

---

## Akun Awal

Admin dapat masuk dengan email/password melalui pilihan **Masuk Admin**; pelanggan masuk dan mendaftar dengan OTP WhatsApp. Untuk membuat admin awal pada database baru, isi `SeedAdmin__PhoneNumber` dan, bila perlu, `SeedAdmin__Password` di environment server. Untuk mengganti password admin yang sudah ada, set `SeedAdmin__Password` di environment server. Password disimpan sebagai hash BCrypt; jangan memasukkannya ke source control.

---

## API Documentation

Dokumentasi interaktif tersedia pada halaman terpisah setelah backend berjalan:

- [API v1 — Konsumen, Admin & Partner](http://localhost:5000/scalar/v1)
- [Partner API v2 — Integrasi Reseller](http://localhost:5000/scalar/v2)

### Endpoint Utama

| Method | Endpoint                                 | Auth    | Deskripsi                          |
|--------|------------------------------------------|---------|------------------------------------|
| POST   | `/api/auth/otp/send`                     | -       | Kirim OTP WhatsApp untuk login/daftar |
| POST   | `/api/auth/otp/verify`                   | -       | Verifikasi OTP dan terbitkan JWT   |
| GET    | `/api/auth/me`                           | Bearer  | Info user yang sedang login        |
| GET    | `/api/products`                          | -       | Daftar produk aktif (Redis cache)  |
| POST   | `/api/products`                          | Admin   | Tambah produk manual               |
| PUT    | `/api/products/{id}`                     | Admin   | Update produk                      |
| DELETE | `/api/products/{id}`                     | Admin   | Hapus produk                       |
| POST   | `/api/products/sync-digiflazz`           | Admin   | Sinkronisasi katalog dari Digiflazz|
| POST   | `/api/orders`                            | -/Bearer| Buat pesanan baru                  |
| GET    | `/api/orders/{code}`                     | -       | Cek status pesanan by kode         |
| GET    | `/api/orders/my`                         | Bearer  | Daftar pesanan milik user           |
| GET    | `/api/admin/orders`                      | Admin   | Semua pesanan                      |
| GET    | `/api/admin/digiflazz-balance`           | Admin   | Cek saldo Digiflazz                |
| GET    | `/api/admin/logs`                        | Admin   | Transaction logs                   |
| GET    | `/api/webhooks/config`                   | Admin   | URL webhook yang perlu dikonfigurasi|
| POST   | `/api/webhooks/midtrans`                 | -       | Callback Midtrans (payment)        |
| POST   | `/api/webhooks/digiflazz`               | -       | Callback Digiflazz (top-up)        |
| POST   | `/api/webhooks/simulate/midtrans`        | -       | 🧪 Simulasi pembayaran berhasil     |
| POST   | `/api/webhooks/simulate/digiflazz`       | -       | 🧪 Simulasi top-up sukses/gagal     |

---

## Konfigurasi Webhook

### Midtrans

1. Masuk ke [Midtrans Dashboard](https://dashboard.midtrans.com)
2. Settings → Configuration → **Payment Notification URL**:
   ```
   https://yourdomain.com/api/webhooks/midtrans
   ```

### Digiflazz

1. Masuk ke [Panel Digiflazz](https://member.digiflazz.com)
2. Pengaturan → Webhook → **URL Callback**:
   ```
   https://yourdomain.com/api/webhooks/digiflazz
   ```

> **Tip:** URL webhook yang perlu dikonfigurasi juga ditampilkan langsung di halaman Admin Dashboard aplikasi ini (tombol "Salin URL").

---

## Flow Pembelian

```
Buyer memilih produk → Isi ID Game + Data → Klik Beli
    ↓
Backend: Buat Order (status: PENDING) + Midtrans Snap token
    ↓
Frontend: Tampilkan Midtrans Snap popup
    ↓
Buyer bayar via transfer/e-wallet/kartu
    ↓
Midtrans callback → /api/webhooks/midtrans
    ↓
Backend: Verifikasi signature → Cek saldo Digiflazz → Kirim order ke Digiflazz
    ↓
Digiflazz callback → /api/webhooks/digiflazz
    ↓
Backend: Update order SUKSES, simpan SN (Serial Number)
    ↓
Buyer bisa cek hasil di halaman "Cek Pesanan"
```

---

## Mode Sandbox Simulator

Jika `USE_SANDBOX_SIMULATOR=true` (default), backend menggunakan simulator internal tanpa perlu API key Digiflazz/Midtrans asli:

```bash
# Simulasi pembayaran berhasil
curl -X POST http://localhost:5000/api/webhooks/simulate/midtrans \
  -H "Content-Type: application/json" \
  -d '{"orderCode": "ORD-XXXXX"}'

# Simulasi top-up berhasil dari Digiflazz
curl -X POST http://localhost:5000/api/webhooks/simulate/digiflazz \
  -H "Content-Type: application/json" \
  -d '{"orderCode": "ORD-XXXXX", "success": true}'

# Simulasi top-up gagal
curl -X POST http://localhost:5000/api/webhooks/simulate/digiflazz \
  -H "Content-Type: application/json" \
  -d '{"orderCode": "ORD-XXXXX", "success": false}'
```

Tombol simulasi juga tersedia langsung di halaman **Detail Pesanan** pada frontend.

---

## Resource Limits (RAM ≤ 1GB)

| Service   | RAM     | CPU  |
|-----------|---------|------|
| MySQL 8.4 | 384 MB  | 0.4  |
| Redis 7   | 96 MB   | 0.15 |
| .NET API  | ~300 MB | 0.45 |
| **Total** | **~780 MB** | **~1.0** |

---

## Development

### Backend

```bash
# Build
dotnet build LatsubnetBackend/LatsubnetBackend.csproj

# Tambah migration baru (setelah mengubah entity)
dotnet-ef migrations add NamaMigration --project LatsubnetBackend/LatsubnetBackend.csproj --output-dir Infrastructure/Persistence/Migrations

# Remove migration terakhir
dotnet-ef migrations remove --project LatsubnetBackend/LatsubnetBackend.csproj
```

### Frontend

```bash
cd latsubnet_ppob

# TypeScript check
pnpm typecheck

# Lint + fix
pnpm lint --fix

# Build production
pnpm build
```

---

## Lisensi

MIT © LatSubNet Team
