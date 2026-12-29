export interface ProductDto {
  id: string
  buyerSkuCode: string
  name: string
  category: string
  brand: string
  type: string
  description?: string | null
  basePrice: number
  sellingPrice: number
  profitMargin: number
  isActive: boolean
  unlimitedStock: boolean
  stock: number
  multi: boolean
  inputHint?: string | null
  inputPattern?: string | null
  isGlobal?: boolean | null
  updatedAt: string
}

export interface TransactionLogDto {
  id: string
  eventType: string
  source: string
  status: string
  message: string
  payloadJson?: string | null
  createdAt: string
}

export interface OrderDto {
  id: string
  orderCode: string
  userId?: string | null
  productId: string
  buyerSkuCode: string
  productName: string
  customerNo: string
  customerEmail: string
  customerPhone?: string | null
  basePrice: number
  amount: number
  voucherCode?: string | null
  discountAmount: number
  paymentMethod: string
  paymentGateway: string
  paymentStatus: string
  midtransSnapToken?: string | null
  midtransRedirectUrl?: string | null
  digiflazzRefId?: string | null
  digiflazzStatus: string
  digiflazzSn?: string | null
  digiflazzMessage?: string | null
  createdAt: string
  paidAt?: string | null
  completedAt?: string | null
  logs?: TransactionLogDto[] | null
}

export interface WebhookConfigDto {
  publicBaseUrl: string
  midtransPaymentNotificationUrl: string
  digiflazzWebhookUrl: string
  midtransClientKey: string
  midtransUseSandboxSimulator: boolean
  digiflazzUseSandboxSimulator: boolean
  midtransIsProduction?: boolean
}

export interface WalletTransactionDto {
  id: string
  type: 'TopUp' | 'Debit' | 'Refund' | string
  amount: number
  balanceAfter: number
  referenceCode: string
  status: string
  paymentMethod?: string | null
  midtransSnapToken?: string | null
  midtransRedirectUrl?: string | null
  description: string
  createdAt: string
}

export interface WalletSummaryDto {
  balance: number
  transactions: WalletTransactionDto[]
}

export interface CustomerDto {
  key: string
  userId?: string | null
  fullName?: string | null
  email: string
  phoneNumber?: string | null
  isRegistered: boolean
  balance?: number | null
  totalOrders: number
  totalSpent: number
  lastOrderCode?: string | null
  lastProductName?: string | null
  lastOrderAmount?: number | null
  lastOrderAt?: string | null
}

export interface VoucherDto {
  id: string
  code: string
  description?: string | null
  discountType: 'Percentage' | 'Fixed' | string
  discountValue: number
  maxDiscount?: number | null
  minPurchase: number
  usageLimit?: number | null
  usedCount: number
  perUserLimit: number
  startAt?: string | null
  endAt?: string | null
  isActive: boolean
  createdAt: string
  updatedAt: string
}

export interface VoucherValidationDto {
  valid: boolean
  code: string
  discountAmount: number
  message: string
}

export interface PartnerDto {
  id: string
  name: string
  email: string
  isActive: boolean
  activeApiKeys: number
  lastUsedAt?: string | null
  callbackUrl?: string | null
  createdAt: string
}

export interface PartnerAccountDto {
  userId: string
  name: string
  email: string
  apiKey: string
  keyPrefix: string
  callbackSecret: string
  createdAt: string
}

export interface CreateApiKeyResponseDto {
  id: string
  name: string
  keyPrefix: string
  apiKey: string
  createdAt: string
}

export interface PartnerWebhookConfigDto {
  userId: string
  callbackUrl?: string | null
  callbackSecret: string
}

export function formatRupiah(value: number): string {
  return new Intl.NumberFormat('id-ID', {
    style: 'currency',
    currency: 'IDR',
    maximumFractionDigits: 0
  }).format(value)
}

export function getCategoryIcon(name: string): string {
  const key = name.toUpperCase()
  if (key === 'SEMUA') return 'i-lucide-layout-grid'
  if (key.includes('PLN') || key.includes('LISTRIK')) return 'i-lucide-zap'
  if (key.includes('PDAM') || key.includes('AIR')) return 'i-lucide-droplets'
  if (key.includes('BPJS')) return 'i-lucide-heart-pulse'
  if (key.includes('INTERNET') || key.includes('WIFI') || key.includes('DATA')) return 'i-lucide-wifi'
  if (key.includes('TV')) return 'i-lucide-tv'
  if (key.includes('TELKOMSEL') || key.includes('XL') || key.includes('INDOSAT') || key.includes('AXIS') || key.includes('TRI') || key.includes('SMARTFREN') || key.includes('BY.U') || key.includes('PULSA')) return 'i-lucide-smartphone'
  if (key.includes('DANA') || key.includes('OVO') || key.includes('GOPAY') || key.includes('SHOPEE') || key.includes('LINKAJA') || key.includes('MONEY') || key.includes('WALLET')) return 'i-lucide-wallet'
  if (key.includes('GAME') || key.includes('MOBILE LEGENDS') || key.includes('FREE FIRE') || key.includes('VALORANT') || key.includes('PUBG') || key.includes('GENSHIN') || key.includes('STEAM') || key.includes('ROBLOX') || key.includes('HONOR')) return 'i-lucide-gamepad-2'
  return 'i-lucide-tag'
}

const OPERATOR_BRANDS = ['TELKOMSEL', 'XL', 'AXIS', 'TRI', 'THREE', 'INDOSAT', 'IM3', 'SMARTFREN', 'BY.U', 'BYU']

export function isOperatorProduct(p: Pick<ProductDto, 'brand' | 'category'>): boolean {
  const meta = `${p.brand} ${p.category}`.toUpperCase()
  return OPERATOR_BRANDS.some(b => meta.includes(b))
}

/** Warna badge untuk varian produk Mobile Legends: Global (biru) vs Lokal (kuning). */
export function getVariantBadgeColor(isGlobal?: boolean | null): 'info' | 'warning' | 'secondary' {
  if (isGlobal === true) return 'info'
  if (isGlobal === false) return 'warning'
  return 'secondary'
}

/** Teks badge varian. null berarti produk belum diberi label (tidak perlu badge). */
export function getVariantLabelText(isGlobal?: boolean | null): string | null {
  if (isGlobal === true) return 'Global'
  if (isGlobal === false) return 'Lokal'
  return null
}

/** Label varian Global/Lokal hanya relevan untuk produk Mobile Legends. */
export function isMobileLegendsProduct(p: Pick<ProductDto, 'brand' | 'category'>): boolean {
  const meta = `${p.brand} ${p.category}`.toUpperCase()
  return meta.includes('MOBILE LEGENDS') || meta.includes('MLBB')
}

export function classifyPackageSeries(p: Pick<ProductDto, 'name' | 'brand' | 'category' | 'type'>): string {
  const upperName = p.name.toUpperCase()
  const upperType = (p.type || '').trim().toUpperCase()

  // Cek seri paket populer operator Indonesia
  if (upperName.includes('HAPPY')) return 'Happy'
  if (upperName.includes('AON') || upperName.includes('ALWAYS ON') || upperName.includes('ALWAYSON')) return 'AON (AlwaysOn)'
  if (upperName.includes('GETMORE')) return 'GetMore'
  if (upperName.includes('CINTA')) return 'Cinta'

  if (upperName.includes('COMBO SAKTI')) return 'Combo Sakti'
  if (upperName.includes('INTERNET SAKTI')) return 'Internet Sakti'
  if (upperName.includes('SUPER SERU')) return 'Super Seru'
  if (upperName.includes('OMG')) return 'OMG!'
  if (upperName.includes('MAXSTREAM')) return 'Maxstream'
  if (upperName.includes('KETENGAN')) return 'Ketengan'
  if (upperName.includes('ORBIT')) return 'Orbit'
  if (upperName.includes('GAMESMAX')) return 'GamesMax'

  if (upperName.includes('XTRA COMBO') || upperName.includes('EXTRA COMBO')) return 'Xtra Combo'
  if (upperName.includes('XTRA KUOTA')) return 'Xtra Kuota'
  if (upperName.includes('AKRAB')) return 'Akrab'
  if (upperName.includes('HOTROD')) return 'HotRod'
  if (upperName.includes('BEBAS PUAS')) return 'Bebas Puas'

  if (upperName.includes('BRONET')) return 'Bronet'
  if (upperName.includes('OWSEM')) return 'Owsem'
  if (upperName.includes('WARNET')) return 'Warnet'
  if (upperName.includes('AIGO')) return 'Aigo'
  if (upperName.includes('BOOSTER')) return 'Booster'
  if (upperName.includes('SUKA-SUKA') || upperName.includes('SUKA SUKA')) return 'Suka-Suka'

  if (upperName.includes('FREEDOM INTERNET')) return 'Freedom Internet'
  if (upperName.includes('FREEDOM COMBO')) return 'Freedom Combo'
  if (upperName.includes('FREEDOM U')) return 'Freedom U'
  if (upperName.includes('YELLOW')) return 'Yellow'
  if (upperName.includes('SENSASIONAL')) return 'Sensasional'

  if (upperName.includes('GOKIL')) return 'Gokil Max'
  if (upperName.includes('NONSTOP')) return 'Nonstop'
  if (upperName.includes('UNLIMITED')) return 'Unlimited'

  if (upperName.includes('ROAMING')) return 'Roaming'
  if (upperName.includes('NELPON') || upperName.includes('TELEPON') || upperName.includes('SMS')) return 'Nelpon & SMS'
  if (upperName.includes('PULSA TRANSFER') || upperName.includes('TRANSFER PULSA')) return 'Pulsa Transfer'
  if (upperName.includes('PULSA') && !upperName.includes('DATA') && !upperName.includes('KUOTA')) return 'Pulsa Reguler'

  if (upperType && upperType !== 'UMUM' && upperType !== 'PASCABAYAR') {
    return p.type.trim()
  }

  if (isOperatorProduct(p)) {
    return /\b\d+\s?(GB|MB)\b/i.test(p.name) || upperName.includes('DATA') || upperName.includes('KUOTA')
      ? 'Paket Data Lainnya'
      : 'Lainnya'
  }

  return p.type && p.type !== 'Umum' ? p.type : 'Umum'
}

function isUnauthorizedError(err: unknown): boolean {
  const e = err as { status?: number, statusCode?: number, response?: { status?: number } }
  return e?.status === 401 || e?.statusCode === 401 || e?.response?.status === 401
}

export function useApi() {
  const config = useRuntimeConfig()
  const { authHeaders, logout } = useAuth()

  async function apiFetch<T>(path: string, options: Parameters<typeof $fetch<T>>[1] = {}): Promise<T> {
    const base = config.public.apiBase.replace(/\/$/, '')
    try {
      return await $fetch<T>(`${base}${path}`, {
        ...options,
        headers: {
          ...authHeaders(),
          ...(options?.headers as Record<string, string> | undefined)
        }
      })
    } catch (err) {
      // Sesi tidak valid/kedaluwarsa → bersihkan token agar UI tidak menampilkan
      // halaman terautentikasi (mis. Admin Panel) dengan token yang sudah mati.
      if (isUnauthorizedError(err)) logout()
      throw err
    }
  }

  return { apiFetch }
}
