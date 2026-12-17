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

export function formatRupiah(value: number): string {
  return new Intl.NumberFormat('id-ID', {
    style: 'currency',
    currency: 'IDR',
    maximumFractionDigits: 0
  }).format(value)
}

export function useApi() {
  const config = useRuntimeConfig()
  const { authHeaders } = useAuth()

  async function apiFetch<T>(path: string, options: Parameters<typeof $fetch<T>>[1] = {}): Promise<T> {
    const base = config.public.apiBase.replace(/\/$/, '')
    return await $fetch<T>(`${base}${path}`, {
      ...options,
      headers: {
        ...authHeaders(),
        ...(options?.headers as Record<string, string> | undefined)
      }
    })
  }

  return { apiFetch }
}
