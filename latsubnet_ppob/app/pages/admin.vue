<script setup lang="ts">
import type { OrderDto, ProductDto, TransactionLogDto, WebhookConfigDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAdmin } = useAuth()

const activeTab = ref<'products' | 'orders' | 'logs'>('products')
const products = ref<ProductDto[]>([])
const orders = ref<OrderDto[]>([])
const logs = ref<TransactionLogDto[]>([])
const webhookConfig = ref<WebhookConfigDto | null>(null)
const digiflazzBalance = ref<{ success: boolean, balance: number, message: string } | null>(null)

const loading = ref(true)
const syncing = ref(false)
const syncMarkup = ref(1500)
const syncResultMsg = ref('')
const syncErrorMsg = ref('')
const copiedMsg = ref('')

// Deposit Digiflazz state
const depositDialog = ref<HTMLDialogElement | null>(null)
const depositLoading = ref(false)
const depositForm = reactive({
  amount: 100000,
  bank: 'BCA',
  ownerName: ''
})
const depositTicket = ref<{
  success: boolean
  rc: string
  bank: string
  paymentMethod: string
  accountNo: string
  notes: string
  amount: number
  message: string
} | null>(null)

// Native <dialog> refs
const productDialog = ref<HTMLDialogElement | null>(null)
const deleteDialog = ref<HTMLDialogElement | null>(null)
const editingProduct = ref<ProductDto | null>(null)
const productToDelete = ref<ProductDto | null>(null)

const form = reactive({
  buyerSkuCode: '',
  name: '',
  category: 'Mobile Legends',
  brand: 'MOBILE LEGENDS',
  type: 'Umum',
  description: '',
  basePrice: 10000,
  sellingPrice: 11500,
  isActive: true,
  unlimitedStock: true,
  stock: 0,
  inputHint: '',
  inputPattern: ''
})

async function loadAll() {
  loading.value = true
  try {
    const [prods, ords, lgs, wh, bal] = await Promise.all([
      apiFetch<ProductDto[]>('/products?includeInactive=true'),
      apiFetch<OrderDto[]>('/admin/orders'),
      apiFetch<TransactionLogDto[]>('/admin/logs?limit=50'),
      apiFetch<WebhookConfigDto>('/webhooks/config'),
      apiFetch<{ success: boolean, balance: number, message: string }>('/admin/digiflazz-balance')
    ])
    products.value = prods
    orders.value = ords
    logs.value = lgs
    webhookConfig.value = wh
    digiflazzBalance.value = bal
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  if (isAdmin.value) {
    loadAll()
  } else {
    loading.value = false
  }
})

async function syncDigiflazz() {
  syncing.value = true
  syncResultMsg.value = ''
  syncErrorMsg.value = ''
  try {
    const res = await apiFetch<{ inserted: number, updated: number, totalFetched: number }>(
      `/products/sync-digiflazz?markup=${Math.max(0, syncMarkup.value || 0)}`,
      { method: 'POST' }
    )
    syncResultMsg.value = `Stok Digiflazz tersinkron: ${res.inserted} produk baru, ${res.updated} diperbarui (total ${res.totalFetched}).`
    await loadAll()
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    syncErrorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal sinkronisasi produk dari Digiflazz.'
  } finally {
    syncing.value = false
  }
}

function openEditModal(p: ProductDto) {
  editingProduct.value = p
  Object.assign(form, {
    buyerSkuCode: p.buyerSkuCode,
    name: p.name,
    category: p.category,
    brand: p.brand,
    type: p.type,
    description: p.description || '',
    basePrice: p.basePrice,
    sellingPrice: p.sellingPrice,
    isActive: p.isActive,
    unlimitedStock: p.unlimitedStock,
    stock: p.stock,
    inputHint: p.inputHint || '',
    inputPattern: p.inputPattern || ''
  })
  productDialog.value?.showModal()
}

async function saveProduct() {
  if (!editingProduct.value) return
  await apiFetch(`/products/${editingProduct.value.id}`, {
    method: 'PUT',
    body: { ...form, id: editingProduct.value.id }
  })
  productDialog.value?.close()
  await loadAll()
}

function confirmDelete(p: ProductDto) {
  productToDelete.value = p
  deleteDialog.value?.showModal()
}

async function executeDelete() {
  if (!productToDelete.value) return
  await apiFetch(`/products/${productToDelete.value.id}`, { method: 'DELETE' })
  deleteDialog.value?.close()
  productToDelete.value = null
  await loadAll()
}

async function requestDeposit() {
  depositLoading.value = true
  try {
    depositTicket.value = await apiFetch('/admin/digiflazz-deposit', {
      method: 'POST',
      body: { ...depositForm }
    })
  } finally {
    depositLoading.value = false
  }
}

async function markOrderRefunded(orderCode: string, forceManualMark: boolean) {
  await apiFetch(`/admin/orders/${orderCode}/refund`, {
    method: 'POST',
    body: { forceManualMark }
  })
  await loadAll()
}

async function copyUrl(label: string, url: string) {
  if (!import.meta.client) return
  await navigator.clipboard.writeText(url)
  copiedMsg.value = `${label} berhasil disalin!`
  setTimeout(() => {
    copiedMsg.value = ''
  }, 2500)
}

// Dashboard Analytics Computeds
const paidOrders = computed(() => orders.value.filter(o => o.paymentStatus === 'Paid'))
const totalRevenue = computed(() => paidOrders.value.reduce((sum, o) => sum + o.amount, 0))
const totalProfit = computed(() =>
  orders.value
    .filter(o => o.paymentStatus === 'Paid' && o.digiflazzStatus === 'Success')
    .reduce((sum, o) => sum + Math.max(0, o.amount - o.basePrice), 0)
)
const activeProductsCount = computed(() => products.value.filter(p => p.isActive).length)

// 7-day revenue & order trend
const dailyTrend = computed(() => {
  const days: Array<{ key: string, label: string, revenue: number, count: number }> = []
  const now = new Date()
  for (let i = 6; i >= 0; i--) {
    const d = new Date(now)
    d.setDate(now.getDate() - i)
    const key = d.toISOString().slice(0, 10)
    const label = d.toLocaleDateString('id-ID', { weekday: 'short', day: 'numeric' })
    days.push({ key, label, revenue: 0, count: 0 })
  }

  const map = new Map(days.map(d => [d.key, d]))
  for (const o of orders.value) {
    const key = o.createdAt.slice(0, 10)
    const bucket = map.get(key)
    if (bucket) {
      bucket.count += 1
      if (o.paymentStatus === 'Paid') {
        bucket.revenue += o.amount
      }
    }
  }

  const maxRev = Math.max(1, ...days.map(d => d.revenue))
  const maxCnt = Math.max(1, ...days.map(d => d.count))
  return days.map(d => ({
    ...d,
    heightPct: d.revenue > 0 ? Math.max(12, Math.round((d.revenue / maxRev) * 100)) : (d.count > 0 ? Math.max(10, Math.round((d.count / maxCnt) * 40)) : 4)
  }))
})

// Status distribution for Donut Chart
const statusBreakdown = computed(() => {
  const total = orders.value.length
  const success = orders.value.filter(o => o.digiflazzStatus === 'Success').length
  const failed = orders.value.filter(o => o.digiflazzStatus === 'Failed').length
  const pending = Math.max(0, total - success - failed)

  const circumference = 2 * Math.PI * 36
  const segments = [
    { label: 'Sukses', count: success, colorClass: 'text-success' },
    { label: 'Proses / Pending', count: pending, colorClass: 'text-primary' },
    { label: 'Gagal', count: failed, colorClass: 'text-error' }
  ]

  let offset = 0
  return {
    total,
    circumference,
    segments: segments.map((s) => {
      const length = total > 0 ? (s.count / total) * circumference : 0
      const item = {
        ...s,
        pct: total > 0 ? Math.round((s.count / total) * 100) : 0,
        dashArray: `${length} ${circumference}`,
        dashOffset: -offset
      }
      offset += length
      return item
    })
  }
})

// Top categories by order volume
const topCategories = computed(() => {
  const skuToCat = new Map(products.value.map(p => [p.buyerSkuCode, p.category]))
  const counts = new Map<string, { category: string, count: number, revenue: number }>()
  for (const o of orders.value) {
    const cat = skuToCat.get(o.buyerSkuCode) || 'Lainnya'
    const entry = counts.get(cat) ?? { category: cat, count: 0, revenue: 0 }
    entry.count += 1
    if (o.paymentStatus === 'Paid') entry.revenue += o.amount
    counts.set(cat, entry)
  }
  const list = Array.from(counts.values()).sort((a, b) => b.count - a.count).slice(0, 5)
  const max = Math.max(1, ...list.map(x => x.count))
  return list.map(x => ({ ...x, pct: Math.round((x.count / max) * 100) }))
})

// Admin Products Search & Pagination
const adminProductSearch = ref('')
const adminProductCategory = ref('Semua')
const adminProductPage = ref(1)
const adminPageSize = 15

const adminProductCategories = computed(() => {
  const cats = Array.from(new Set(products.value.map(p => p.category))).sort()
  return ['Semua', ...cats]
})

const filteredAdminProducts = computed(() => {
  const q = adminProductSearch.value.trim().toLowerCase()
  return products.value.filter((p) => {
    const matchCat = adminProductCategory.value === 'Semua' || p.category === adminProductCategory.value
    const matchQ = !q || p.name.toLowerCase().includes(q) || p.buyerSkuCode.toLowerCase().includes(q) || p.category.toLowerCase().includes(q)
    return matchCat && matchQ
  })
})

const adminTotalPages = computed(() => Math.max(1, Math.ceil(filteredAdminProducts.value.length / adminPageSize)))

const paginatedAdminProducts = computed(() => {
  const start = (adminProductPage.value - 1) * adminPageSize
  return filteredAdminProducts.value.slice(start, start + adminPageSize)
})

const bulkMarginLoading = ref(false)

async function applyBulkMargin() {
  bulkMarginLoading.value = true
  syncResultMsg.value = ''
  syncErrorMsg.value = ''
  try {
    const res = await apiFetch<{ updatedCount: number }>('/products/apply-margin', {
      method: 'POST',
      body: {
        markupAmount: Math.max(0, syncMarkup.value || 0),
        category: adminProductCategory.value === 'Semua' ? null : adminProductCategory.value
      }
    })
    syncResultMsg.value = `Margin +${formatRupiah(syncMarkup.value || 0)} diterapkan ke ${res.updatedCount} produk.`
    await loadAll()
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    syncErrorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menerapkan margin.'
  } finally {
    bulkMarginLoading.value = false
  }
}

watch([adminProductSearch, adminProductCategory], () => {
  adminProductPage.value = 1
})
</script>

<template>
  <UContainer class="py-8 space-y-6">
    <ClientOnly>
      <template #fallback>
        <div class="space-y-4">
          <USkeleton class="h-12 w-64 rounded-xl" />
          <USkeleton class="h-40 rounded-xl" />
        </div>
      </template>

      <div
        v-if="!isAdmin"
        class="max-w-lg mx-auto"
      >
        <UAlert
          color="warning"
          variant="subtle"
          icon="i-lucide-shield-alert"
          title="Akses Admin Diperlukan"
          description="Silakan login dengan akun Admin (contoh: admin@latsubnet.id / Admin123!) untuk mengakses panel ini."
        />
        <div class="mt-4">
          <UButton
            to="/auth"
            color="primary"
          >
            Ke Halaman Login
          </UButton>
        </div>
      </div>

      <template v-else>
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 class="text-2xl font-bold">
              Admin Panel PPOB
            </h1>
            <p class="text-sm text-muted">
              Tarik stok &amp; katalog dari Digiflazz, atur margin harga jual, pantau saldo Digiflazz, order, dan webhook URL.
            </p>
          </div>

          <div class="flex flex-wrap items-center gap-2">
            <div class="flex items-center gap-1.5 rounded-md border border-default px-2.5 py-1 text-xs">
              <label
                for="sync-markup"
                class="text-muted whitespace-nowrap"
              >Markup (Rp):</label>
              <input
                id="sync-markup"
                v-model.number="syncMarkup"
                type="number"
                min="0"
                step="100"
                class="w-20 bg-transparent font-medium focus:outline-none"
              >
            </div>
            <UButton
              color="primary"
              icon="i-lucide-refresh-cw"
              :loading="syncing"
              @click="syncDigiflazz"
            >
              Tarik Stok Digiflazz
            </UButton>
          </div>
        </div>

        <UAlert
          v-if="syncResultMsg"
          color="success"
          variant="subtle"
          :title="syncResultMsg"
          icon="i-lucide-check-circle"
        />

        <UAlert
          v-if="syncErrorMsg"
          color="error"
          variant="subtle"
          :title="syncErrorMsg"
          icon="i-lucide-alert-circle"
        />

        <!-- Summary Cards & Embedded Payment Notification URL -->
        <div class="grid grid-cols-1 lg:grid-cols-3 gap-4">
          <UCard>
            <div class="flex items-start justify-between gap-2">
              <div>
                <div class="text-xs text-muted">
                  Saldo Akun Digiflazz
                </div>
                <div class="text-2xl font-bold text-primary mt-1">
                  {{ digiflazzBalance ? formatRupiah(digiflazzBalance.balance) : '-' }}
                </div>
              </div>
              <UButton
                size="xs"
                variant="outline"
                icon="i-lucide-plus-circle"
                @click="depositTicket = null; depositDialog?.showModal()"
              >
                Tiket Deposit
              </UButton>
            </div>
            <div class="text-xs text-muted mt-1">
              {{ digiflazzBalance?.message }}
            </div>
          </UCard>

          <UCard class="lg:col-span-2">
            <div class="flex items-center justify-between mb-2">
              <h2 class="text-sm font-semibold flex items-center gap-1.5">
                <UIcon
                  name="i-lucide-webhook"
                  class="size-4 text-primary"
                />
                <span>Embedded Payment Notification &amp; Webhook URLs</span>
              </h2>
              <span
                v-if="copiedMsg"
                class="text-xs text-success font-medium"
              >{{ copiedMsg }}</span>
            </div>
            <div
              v-if="webhookConfig"
              class="space-y-2 text-xs"
            >
              <div class="flex items-center justify-between gap-2 rounded-md bg-elevated px-3 py-2">
                <div class="truncate">
                  <span class="font-semibold">Midtrans Payment Notification URL: </span>
                  <code class="text-primary">{{ webhookConfig.midtransPaymentNotificationUrl }}</code>
                </div>
                <UButton
                  size="xs"
                  variant="ghost"
                  icon="i-lucide-copy"
                  @click="copyUrl('Midtrans URL', webhookConfig.midtransPaymentNotificationUrl)"
                />
              </div>
              <div class="flex items-center justify-between gap-2 rounded-md bg-elevated px-3 py-2">
                <div class="truncate">
                  <span class="font-semibold">Digiflazz Webhook URL: </span>
                  <code class="text-primary">{{ webhookConfig.digiflazzWebhookUrl }}</code>
                </div>
                <UButton
                  size="xs"
                  variant="ghost"
                  icon="i-lucide-copy"
                  @click="copyUrl('Digiflazz URL', webhookConfig.digiflazzWebhookUrl)"
                />
              </div>
            </div>
          </UCard>
        </div>

        <!-- KPI Summary Cards -->
        <div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
          <UCard>
            <div class="text-xs text-muted">
              Total Omzet (Lunas)
            </div>
            <div class="text-xl font-bold text-primary mt-1">
              {{ formatRupiah(totalRevenue) }}
            </div>
            <div class="text-xs text-muted mt-1">
              Dari {{ paidOrders.length }} transaksi lunas
            </div>
          </UCard>

          <UCard>
            <div class="text-xs text-muted">
              Estimasi Profit
            </div>
            <div class="text-xl font-bold text-success mt-1">
              {{ formatRupiah(totalProfit) }}
            </div>
            <div class="text-xs text-muted mt-1">
              Margin transaksi sukses
            </div>
          </UCard>

          <UCard>
            <div class="text-xs text-muted">
              Total Transaksi
            </div>
            <div class="text-xl font-bold mt-1">
              {{ orders.length }}
            </div>
            <div class="text-xs text-muted mt-1">
              {{ statusBreakdown.segments[0]?.count ?? 0 }} sukses • {{ statusBreakdown.segments[2]?.count ?? 0 }} gagal
            </div>
          </UCard>

          <UCard>
            <div class="text-xs text-muted">
              Produk Aktif Digiflazz
            </div>
            <div class="text-xl font-bold mt-1">
              {{ activeProductsCount }} / {{ products.length }}
            </div>
            <div class="text-xs text-muted mt-1">
              Tersedia di etalase
            </div>
          </UCard>
        </div>

        <!-- Dashboard Charts -->
        <div class="grid grid-cols-1 lg:grid-cols-12 gap-4">
          <!-- 7-Day Revenue & Order Bar Chart -->
          <UCard class="lg:col-span-6">
            <template #header>
              <div class="flex items-center justify-between">
                <h2 class="text-sm font-semibold flex items-center gap-1.5">
                  <UIcon
                    name="i-lucide-bar-chart-3"
                    class="size-4 text-primary"
                  />
                  <span>Tren Omzet &amp; Order (7 Hari Terakhir)</span>
                </h2>
                <span class="text-xs text-muted">Harian</span>
              </div>
            </template>

            <div class="h-44 flex items-end justify-between gap-2 pt-4">
              <div
                v-for="day in dailyTrend"
                :key="day.key"
                class="flex-1 flex flex-col items-center gap-1.5 h-full justify-end group"
                :title="`${day.label}: ${day.count} order (${formatRupiah(day.revenue)})`"
              >
                <span class="text-[10px] font-medium text-muted opacity-0 group-hover:opacity-100 transition-opacity">
                  {{ day.count }}x
                </span>
                <div class="w-full max-w-10 flex items-end justify-center h-28 bg-elevated rounded-md overflow-hidden p-0.5">
                  <div
                    class="w-full rounded-sm transition-all duration-300"
                    :class="day.revenue > 0 ? 'bg-primary' : day.count > 0 ? 'bg-secondary' : 'bg-muted/30'"
                    :style="{ height: `${day.heightPct}%` }"
                  />
                </div>
                <span class="text-[11px] text-muted whitespace-nowrap">
                  {{ day.label }}
                </span>
              </div>
            </div>
          </UCard>

          <!-- Status Donut Chart -->
          <UCard class="lg:col-span-3">
            <template #header>
              <h2 class="text-sm font-semibold flex items-center gap-1.5">
                <UIcon
                  name="i-lucide-pie-chart"
                  class="size-4 text-primary"
                />
                <span>Status Transaksi</span>
              </h2>
            </template>

            <div class="flex flex-col items-center justify-center gap-4 py-1">
              <div class="relative size-28">
                <svg
                  viewBox="0 0 100 100"
                  class="size-full -rotate-90"
                >
                  <circle
                    cx="50"
                    cy="50"
                    r="36"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="12"
                    class="text-muted/20"
                  />
                  <circle
                    v-for="seg in statusBreakdown.segments"
                    :key="seg.label"
                    cx="50"
                    cy="50"
                    r="36"
                    fill="none"
                    stroke="currentColor"
                    stroke-width="12"
                    :class="seg.colorClass"
                    :stroke-dasharray="seg.dashArray"
                    :stroke-dashoffset="seg.dashOffset"
                  />
                </svg>
                <div class="absolute inset-0 flex flex-col items-center justify-center">
                  <span class="text-lg font-bold">{{ statusBreakdown.total }}</span>
                  <span class="text-[10px] text-muted">Order</span>
                </div>
              </div>

              <div class="w-full space-y-1 text-xs">
                <div
                  v-for="seg in statusBreakdown.segments"
                  :key="seg.label"
                  class="flex items-center justify-between"
                >
                  <span class="flex items-center gap-1.5">
                    <span
                      class="inline-block size-2 rounded-full bg-current"
                      :class="seg.colorClass"
                    />
                    <span>{{ seg.label }}</span>
                  </span>
                  <span class="font-semibold">{{ seg.count }} ({{ seg.pct }}%)</span>
                </div>
              </div>
            </div>
          </UCard>

          <!-- Top Product Categories -->
          <UCard class="lg:col-span-3">
            <template #header>
              <h2 class="text-sm font-semibold flex items-center gap-1.5">
                <UIcon
                  name="i-lucide-trending-up"
                  class="size-4 text-primary"
                />
                <span>Kategori Terlaris</span>
              </h2>
            </template>

            <div
              v-if="topCategories.length === 0"
              class="text-xs text-muted py-10 text-center"
            >
              Belum ada data transaksi.
            </div>
            <div
              v-else
              class="space-y-3"
            >
              <div
                v-for="cat in topCategories"
                :key="cat.category"
                class="space-y-1 text-xs"
              >
                <div class="flex items-center justify-between">
                  <span class="font-medium truncate">{{ cat.category }}</span>
                  <span class="text-muted">{{ cat.count }} order</span>
                </div>
                <div class="h-2 w-full rounded-full bg-elevated overflow-hidden">
                  <div
                    class="h-full rounded-full bg-primary transition-all duration-300"
                    :style="{ width: `${cat.pct}%` }"
                  />
                </div>
              </div>
            </div>
          </UCard>
        </div>

        <!-- Tabs -->
        <div class="flex gap-2 border-b border-default pb-2">
          <UButton
            :variant="activeTab === 'products' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'products'"
          >
            Produk ({{ products.length }})
          </UButton>
          <UButton
            :variant="activeTab === 'orders' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'orders'"
          >
            Semua Order ({{ orders.length }})
          </UButton>
          <UButton
            :variant="activeTab === 'logs' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'logs'"
          >
            Log Transaksi ({{ logs.length }})
          </UButton>
        </div>

        <!-- Products Table -->
        <UCard v-if="activeTab === 'products'">
          <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
            <div class="flex flex-wrap items-center gap-2">
              <UInput
                v-model="adminProductSearch"
                icon="i-lucide-search"
                placeholder="Cari SKU atau nama produk..."
                size="sm"
                class="w-60"
              />
              <select
                v-model="adminProductCategory"
                aria-label="Filter Kategori Produk"
                class="rounded-md border border-default bg-default px-2.5 py-1.5 text-xs"
              >
                <option
                  v-for="cat in adminProductCategories"
                  :key="cat"
                  :value="cat"
                >
                  {{ cat }}
                </option>
              </select>
              <UButton
                size="xs"
                variant="outline"
                color="primary"
                :loading="bulkMarginLoading"
                @click="applyBulkMargin"
              >
                Terapkan Margin +{{ formatRupiah(syncMarkup || 0) }} ({{ adminProductCategory }})
              </UButton>
            </div>
            <span class="text-xs text-muted">
              {{ filteredAdminProducts.length }} produk ditemukan
            </span>
          </div>

          <div
            tabindex="0"
            role="region"
            aria-label="Daftar Produk"
            class="table-wrapper"
          >
            <table class="ppob-table text-sm">
              <thead>
                <tr class="border-b border-default text-left text-xs text-muted">
                  <th class="py-2 px-3">
                    SKU
                  </th>
                  <th class="py-2 px-3">
                    Nama Produk
                  </th>
                  <th class="py-2 px-3">
                    Kategori
                  </th>
                  <th class="py-2 px-3">
                    Modal (Digiflazz)
                  </th>
                  <th class="py-2 px-3">
                    Harga Jual
                  </th>
                  <th class="py-2 px-3">
                    Margin
                  </th>
                  <th class="py-2 px-3">
                    Stok Digiflazz
                  </th>
                  <th class="py-2 px-3">
                    Status
                  </th>
                  <th class="py-2 px-3">
                    Aksi
                  </th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="p in paginatedAdminProducts"
                  :key="p.id"
                  class="border-b border-default/60"
                >
                  <td
                    data-label="SKU"
                    class="py-2 px-3 font-mono text-xs"
                  >
                    {{ p.buyerSkuCode }}
                  </td>
                  <td
                    data-label="Nama Produk"
                    class="py-2 px-3 font-medium"
                  >
                    {{ p.name }}
                  </td>
                  <td
                    data-label="Kategori"
                    class="py-2 px-3"
                  >
                    {{ p.category }}
                  </td>
                  <td
                    data-label="Modal (Digiflazz)"
                    class="py-2 px-3"
                  >
                    {{ formatRupiah(p.basePrice) }}
                  </td>
                  <td
                    data-label="Harga Jual"
                    class="py-2 px-3 font-semibold text-primary"
                  >
                    {{ formatRupiah(p.sellingPrice) }}
                  </td>
                  <td
                    data-label="Margin"
                    class="py-2 px-3 text-xs font-medium text-success"
                  >
                    +{{ formatRupiah(p.sellingPrice - p.basePrice) }}
                  </td>
                  <td
                    data-label="Stok Digiflazz"
                    class="py-2 px-3"
                  >
                    <UBadge
                      :color="p.unlimitedStock || p.stock > 0 ? 'info' : 'error'"
                      variant="subtle"
                      size="xs"
                    >
                      {{ p.unlimitedStock ? 'Unlimited' : (p.stock > 0 ? `Stok: ${p.stock}` : 'Habis') }}
                    </UBadge>
                  </td>
                  <td
                    data-label="Status"
                    class="py-2 px-3"
                  >
                    <UBadge
                      :color="p.isActive ? 'success' : 'neutral'"
                      variant="subtle"
                      size="xs"
                    >
                      {{ p.isActive ? 'Aktif' : 'Nonaktif' }}
                    </UBadge>
                  </td>
                  <td
                    data-label="Aksi"
                    class="py-2 px-3 flex gap-1"
                  >
                    <UButton
                      size="xs"
                      variant="outline"
                      @click="openEditModal(p)"
                    >
                      Edit
                    </UButton>
                    <UButton
                      size="xs"
                      variant="outline"
                      color="error"
                      @click="confirmDelete(p)"
                    >
                      Hapus
                    </UButton>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>

          <div
            v-if="adminTotalPages > 1"
            class="flex flex-wrap items-center justify-between gap-3 pt-4 mt-2 border-t border-default text-xs"
          >
            <span class="text-muted">
              Halaman {{ adminProductPage }} dari {{ adminTotalPages }} ({{ filteredAdminProducts.length }} produk)
            </span>
            <div class="flex items-center gap-1.5">
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                icon="i-lucide-chevron-left"
                :disabled="adminProductPage <= 1"
                @click="adminProductPage--"
              >
                Prev
              </UButton>
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                trailing-icon="i-lucide-chevron-right"
                :disabled="adminProductPage >= adminTotalPages"
                @click="adminProductPage++"
              >
                Next
              </UButton>
            </div>
          </div>
        </UCard>

        <!-- Orders Table -->
        <UCard v-if="activeTab === 'orders'">
          <div
            tabindex="0"
            role="region"
            aria-label="Semua Pesanan"
            class="table-wrapper"
          >
            <table class="ppob-table text-sm">
              <thead>
                <tr class="border-b border-default text-left text-xs text-muted">
                  <th class="py-2 px-3">
                    Kode
                  </th>
                  <th class="py-2 px-3">
                    Produk
                  </th>
                  <th class="py-2 px-3">
                    Tujuan
                  </th>
                  <th class="py-2 px-3">
                    Total
                  </th>
                  <th class="py-2 px-3">
                    Bayar
                  </th>
                  <th class="py-2 px-3">
                    Digiflazz
                  </th>
                  <th class="py-2 px-3">
                    Aksi
                  </th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="o in orders"
                  :key="o.id"
                  class="border-b border-default/60"
                >
                  <td
                    data-label="Kode"
                    class="py-2 px-3 font-mono text-xs"
                  >
                    {{ o.orderCode }}
                  </td>
                  <td
                    data-label="Produk"
                    class="py-2 px-3"
                  >
                    {{ o.productName }}
                  </td>
                  <td
                    data-label="Tujuan"
                    class="py-2 px-3 font-mono text-xs"
                  >
                    {{ o.customerNo }}
                  </td>
                  <td
                    data-label="Total"
                    class="py-2 px-3 font-semibold"
                  >
                    {{ formatRupiah(o.amount) }}
                  </td>
                  <td
                    data-label="Bayar"
                    class="py-2 px-3"
                  >
                    <UBadge
                      :color="o.paymentStatus === 'Paid' ? 'success' : o.paymentStatus === 'Refunded' ? 'info' : o.paymentStatus === 'Failed' || o.paymentStatus === 'Expired' ? 'error' : 'warning'"
                      variant="subtle"
                      size="xs"
                    >
                      {{ o.paymentStatus }}
                    </UBadge>
                  </td>
                  <td
                    data-label="Digiflazz"
                    class="py-2 px-3"
                  >
                    <UBadge
                      :color="o.digiflazzStatus === 'Success' ? 'success' : o.digiflazzStatus === 'Failed' ? 'error' : 'neutral'"
                      variant="subtle"
                      size="xs"
                    >
                      {{ o.digiflazzStatus }}
                    </UBadge>
                  </td>
                  <td
                    data-label="Aksi"
                    class="py-2 px-3 flex flex-wrap gap-1"
                  >
                    <UButton
                      :to="`/orders/${o.orderCode}`"
                      size="xs"
                      variant="outline"
                    >
                      Detail
                    </UButton>
                    <UButton
                      v-if="o.paymentStatus === 'RefundPending' || (o.paymentStatus === 'Paid' && o.digiflazzStatus === 'Failed')"
                      size="xs"
                      color="warning"
                      variant="subtle"
                      @click="markOrderRefunded(o.orderCode, o.paymentStatus === 'RefundPending')"
                    >
                      {{ o.paymentStatus === 'RefundPending' ? 'Tandai Refunded' : 'Refund' }}
                    </UButton>
                  </td>
                </tr>
              </tbody>
            </table>
          </div>

          <div
            v-if="adminTotalPages > 1"
            class="flex flex-wrap items-center justify-between gap-3 pt-4 mt-2 border-t border-default text-xs"
          >
            <span class="text-muted">
              Halaman {{ adminProductPage }} dari {{ adminTotalPages }} ({{ filteredAdminProducts.length }} produk)
            </span>
            <div class="flex items-center gap-1.5">
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                icon="i-lucide-chevron-left"
                :disabled="adminProductPage <= 1"
                @click="adminProductPage--"
              >
                Prev
              </UButton>
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                trailing-icon="i-lucide-chevron-right"
                :disabled="adminProductPage >= adminTotalPages"
                @click="adminProductPage++"
              >
                Next
              </UButton>
            </div>
          </div>
        </UCard>

        <!-- Logs Table -->
        <UCard v-if="activeTab === 'logs'">
          <div
            tabindex="0"
            role="region"
            aria-label="Log Transaksi"
            class="table-wrapper"
          >
            <table class="ppob-table text-sm">
              <thead>
                <tr class="border-b border-default text-left text-xs text-muted">
                  <th class="py-2 px-3">
                    Waktu
                  </th>
                  <th class="py-2 px-3">
                    Event
                  </th>
                  <th class="py-2 px-3">
                    Source
                  </th>
                  <th class="py-2 px-3">
                    Status
                  </th>
                  <th class="py-2 px-3">
                    Pesan
                  </th>
                </tr>
              </thead>
              <tbody>
                <tr
                  v-for="l in logs"
                  :key="l.id"
                  class="border-b border-default/60"
                >
                  <td
                    data-label="Waktu"
                    class="py-2 px-3 text-xs"
                  >
                    {{ new Date(l.createdAt).toLocaleString('id-ID') }}
                  </td>
                  <td
                    data-label="Event"
                    class="py-2 px-3 font-semibold"
                  >
                    {{ l.eventType }}
                  </td>
                  <td
                    data-label="Source"
                    class="py-2 px-3"
                  >
                    {{ l.source }}
                  </td>
                  <td
                    data-label="Status"
                    class="py-2 px-3"
                  >
                    <UBadge
                      size="xs"
                      variant="subtle"
                    >
                      {{ l.status }}
                    </UBadge>
                  </td>
                  <td
                    data-label="Pesan"
                    class="py-2 px-3 text-xs"
                  >
                    {{ l.message }}
                  </td>
                </tr>
              </tbody>
            </table>
          </div>

          <div
            v-if="adminTotalPages > 1"
            class="flex flex-wrap items-center justify-between gap-3 pt-4 mt-2 border-t border-default text-xs"
          >
            <span class="text-muted">
              Halaman {{ adminProductPage }} dari {{ adminTotalPages }} ({{ filteredAdminProducts.length }} produk)
            </span>
            <div class="flex items-center gap-1.5">
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                icon="i-lucide-chevron-left"
                :disabled="adminProductPage <= 1"
                @click="adminProductPage--"
              >
                Prev
              </UButton>
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                trailing-icon="i-lucide-chevron-right"
                :disabled="adminProductPage >= adminTotalPages"
                @click="adminProductPage++"
              >
                Next
              </UButton>
            </div>
          </div>
        </UCard>

        <!-- Native Product Form Dialog -->
        <dialog
          ref="productDialog"
          aria-labelledby="product-dialog-title"
          class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-lg shadow-xl"
        >
          <h1
            id="product-dialog-title"
            class="text-lg font-bold mb-1"
          >
            Atur Harga Jual Produk Digiflazz
          </h1>
          <p class="text-xs text-muted mb-4">
            Harga modal &amp; stok disinkronkan otomatis dari Digiflazz. Atur harga jual dan status di toko Anda.
          </p>
          <form
            class="space-y-3"
            @submit.prevent="saveProduct"
          >
            <div class="grid grid-cols-2 gap-3">
              <div>
                <label
                  for="p-sku"
                  class="block text-xs font-medium mb-1"
                >SKU Digiflazz</label>
                <input
                  id="p-sku"
                  v-model="form.buyerSkuCode"
                  disabled
                  class="w-full rounded-md border border-default bg-elevated px-3 py-1.5 text-sm opacity-80"
                >
              </div>
              <div>
                <label
                  for="p-cat"
                  class="block text-xs font-medium mb-1"
                >Kategori</label>
                <input
                  id="p-cat"
                  v-model="form.category"
                  required
                  class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
                >
              </div>
            </div>
            <div>
              <label
                for="p-name"
                class="block text-xs font-medium mb-1"
              >Nama Produk</label>
              <input
                id="p-name"
                v-model="form.name"
                required
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
              >
            </div>
            <div class="grid grid-cols-2 gap-3">
              <div>
                <label
                  for="p-base"
                  class="block text-xs font-medium mb-1"
                >Harga Modal Digiflazz (Rp)</label>
                <input
                  id="p-base"
                  v-model.number="form.basePrice"
                  type="number"
                  disabled
                  class="w-full rounded-md border border-default bg-elevated px-3 py-1.5 text-sm opacity-80"
                >
              </div>
              <div>
                <label
                  for="p-sell"
                  class="block text-xs font-medium mb-1"
                >Harga Jual Toko (Rp)</label>
                <input
                  id="p-sell"
                  v-model.number="form.sellingPrice"
                  type="number"
                  min="100"
                  required
                  class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
                >
              </div>
            </div>
            <div class="rounded-md bg-elevated px-3 py-2 text-xs flex items-center justify-between">
              <span class="text-muted">Estimasi Margin / Profit per Transaksi:</span>
              <span
                class="font-bold"
                :class="form.sellingPrice >= form.basePrice ? 'text-success' : 'text-error'"
              >
                {{ formatRupiah(form.sellingPrice - form.basePrice) }}
              </span>
            </div>
            <div class="flex items-center gap-2">
              <input
                id="p-active"
                v-model="form.isActive"
                type="checkbox"
              >
              <label
                for="p-active"
                class="text-sm"
              >Produk Aktif</label>
            </div>
            <div class="flex justify-end gap-2 pt-3">
              <UButton
                type="button"
                variant="outline"
                color="neutral"
                @click="productDialog?.close()"
              >
                Batal
              </UButton>
              <UButton
                type="submit"
                color="primary"
              >
                Simpan
              </UButton>
            </div>
          </form>
        </dialog>

        <!-- Native Delete Confirmation Dialog -->
        <dialog
          ref="deleteDialog"
          aria-labelledby="delete-dialog-title"
          class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-sm shadow-xl"
        >
          <h1
            id="delete-dialog-title"
            class="text-lg font-bold"
          >
            Hapus Produk?
          </h1>
          <p class="text-sm text-muted mt-2">
            Produk <strong>{{ productToDelete?.name }}</strong> akan dihapus atau dinonaktifkan jika sudah memiliki riwayat order.
          </p>
          <div class="flex justify-end gap-2 mt-5">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              autofocus
              @click="deleteDialog?.close()"
            >
              Batal
            </UButton>
            <UButton
              type="button"
              color="error"
              @click="executeDelete"
            >
              Hapus
            </UButton>
          </div>
        </dialog>

        <!-- Native Digiflazz Deposit Dialog -->
        <dialog
          ref="depositDialog"
          aria-labelledby="deposit-dialog-title"
          class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-md shadow-xl"
        >
          <h1
            id="deposit-dialog-title"
            class="text-lg font-bold mb-1"
          >
            Request Tiket Deposit Digiflazz
          </h1>
          <p class="text-xs text-muted mb-4">
            Buat tiket deposit ke Digiflazz (`POST /v1/deposit`). Transfer sesuai nominal unik &amp; berita acara.
          </p>

          <form
            class="space-y-3"
            @submit.prevent="requestDeposit"
          >
            <div>
              <label
                for="dep-amount"
                class="block text-xs font-medium mb-1"
              >Nominal Deposit (Rp)</label>
              <input
                id="dep-amount"
                v-model.number="depositForm.amount"
                type="number"
                min="10000"
                step="1000"
                required
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
              >
            </div>
            <div>
              <label
                for="dep-bank"
                class="block text-xs font-medium mb-1"
              >Bank / Metode Tujuan</label>
              <select
                id="dep-bank"
                v-model="depositForm.bank"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
                <option value="BCA">
                  BCA (Perusahaan)
                </option>
                <option value="MANDIRI">
                  MANDIRI (Perusahaan)
                </option>
                <option value="BRI">
                  BRI (Perusahaan)
                </option>
                <option value="BNI">
                  BNI (Perusahaan)
                </option>
                <option value="Flip">
                  Flip (Perorangan)
                </option>
                <option value="ShopeePay">
                  ShopeePay (Perorangan)
                </option>
              </select>
            </div>
            <div>
              <label
                for="dep-owner"
                class="block text-xs font-medium mb-1"
              >Nama Pemilik Rekening Pengirim</label>
              <input
                id="dep-owner"
                v-model="depositForm.ownerName"
                required
                placeholder="Contoh: John Doe"
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
              >
            </div>

            <UAlert
              v-if="depositTicket"
              :color="depositTicket.success ? 'success' : 'error'"
              variant="subtle"
              :title="depositTicket.success ? `${depositTicket.bank} (${depositTicket.paymentMethod}): ${depositTicket.accountNo}` : depositTicket.message"
              :description="depositTicket.success ? `Transfer tepat: ${formatRupiah(depositTicket.amount)} • Berita: ${depositTicket.notes}` : undefined"
            />

            <div class="flex justify-end gap-2 pt-3">
              <UButton
                type="button"
                variant="outline"
                color="neutral"
                @click="depositDialog?.close()"
              >
                Tutup
              </UButton>
              <UButton
                type="submit"
                color="primary"
                :loading="depositLoading"
              >
                Buat Tiket
              </UButton>
            </div>
          </form>
        </dialog>
      </template>
    </ClientOnly>
  </UContainer>
</template>
