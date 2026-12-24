<script setup lang="ts">
import type { OrderDto, ProductDto, VoucherValidationDto, WebhookConfigDto } from '~/composables/useApi'
import { classifyPackageSeries, formatRupiah, getCategoryIcon, getVariantBadgeColor, getVariantLabelText, isOperatorProduct } from '~/composables/useApi'
import { splitInternationalWhatsAppNumber, supportedWhatsAppCountries, toInternationalWhatsAppNumber } from '~/utils/whatsappPhone'

const { apiFetch } = useApi()
const { user, isAuthenticated, refreshProfile } = useAuth()
const { openModal: openTopUpModal } = useTopUpModal()
const { payWithPopup } = useMidtransSnap()

const products = ref<ProductDto[]>([])
const webhookConfig = ref<WebhookConfigDto | null>(null)
const loading = ref(true)
const errorMsg = ref('')

const selectedCategory = ref('Semua')
const selectedPackageSeries = ref('Semua')
const searchQuery = ref('')
const selectedProduct = ref<ProductDto | null>(null)

const customerNo = ref('')
const gameUserId = ref('')
const gameZoneId = ref('')
const customerEmail = ref('')
const customerPhoneCountryCode = ref('62')
const customerPhone = ref('')
const paymentMethod = ref<'WALLET' | 'QRIS' | 'BCA_VA' | 'BNI_VA' | 'BRI_VA' | 'GOPAY' | 'SHOPEEPAY'>('QRIS')
const submitting = ref(false)
const submitError = ref('')

const midtransMethods = [
  { code: 'QRIS' as const, label: 'QRIS', icon: 'i-lucide-qr-code' },
  { code: 'BCA_VA' as const, label: 'BCA VA', icon: 'i-lucide-landmark' },
  { code: 'BNI_VA' as const, label: 'BNI VA', icon: 'i-lucide-landmark' },
  { code: 'BRI_VA' as const, label: 'BRI VA', icon: 'i-lucide-landmark' },
  { code: 'GOPAY' as const, label: 'GoPay', icon: 'i-lucide-wallet' },
  { code: 'SHOPEEPAY' as const, label: 'ShopeePay', icon: 'i-lucide-wallet' }
]

// Inquiry PLN & Pascabayar
const checkingInquiry = ref(false)
const plnInfo = ref<{ name?: string, segmentPower?: string, meterNo?: string, subscriberId?: string, message?: string, success: boolean } | null>(null)
const pascaInfo = ref<{ customerName?: string, periode?: string, admin: number, price: number, sellingPrice: number, message?: string, success: boolean } | null>(null)

const isPlnPrepaid = computed(() => {
  if (!selectedProduct.value) return false
  return selectedProduct.value.type !== 'Pascabayar'
    && (selectedProduct.value.category.toUpperCase().includes('PLN') || selectedProduct.value.brand.toUpperCase().includes('PLN'))
})

const isPostpaid = computed(() => selectedProduct.value?.type === 'Pascabayar')
const needsZoneId = computed(() => {
  if (!selectedProduct.value) return false
  const meta = `${selectedProduct.value.brand} ${selectedProduct.value.category} ${selectedProduct.value.name} ${selectedProduct.value.inputHint ?? ''}`.toUpperCase()
  return meta.includes('MOBILE LEGENDS')
    || meta.includes('MLBB')
    || meta.includes('MAGIC CHESS')
    || meta.includes('ZONE ID')
})
const resolvedCustomerNo = computed(() => {
  if (needsZoneId.value) {
    return `${gameUserId.value.trim()}${gameZoneId.value.trim()}`
  }
  return customerNo.value.trim()
})
const userBalance = computed(() => user.value?.balance ?? 0)
const orderAmount = computed(() => {
  if (!selectedProduct.value) return 0
  if (isPostpaid.value && pascaInfo.value?.success) {
    return pascaInfo.value.sellingPrice || pascaInfo.value.price
  }
  return selectedProduct.value.sellingPrice
})

// Voucher diskon (khusus pembayaran Saldo Akun)
const voucherCode = ref('')
const voucherApplied = ref<VoucherValidationDto | null>(null)
const voucherError = ref('')
const applyingVoucher = ref(false)
const discountAmount = computed(() => (voucherApplied.value?.valid ? voucherApplied.value.discountAmount : 0))
const payableAmount = computed(() => Math.max(0, orderAmount.value - discountAmount.value))

const hasEnoughBalance = computed(() => isAuthenticated.value && userBalance.value >= payableAmount.value)
const effectivePaymentMethod = computed(() => {
  if (!isAuthenticated.value && paymentMethod.value === 'WALLET') return 'QRIS'
  return paymentMethod.value
})
const canSubmitOrder = computed(() => {
  if (!selectedProduct.value) return false
  if (effectivePaymentMethod.value === 'WALLET') return hasEnoughBalance.value
  return true
})

watch(isAuthenticated, (loggedIn) => {
  if (loggedIn) {
    paymentMethod.value = 'WALLET'
  } else if (paymentMethod.value === 'WALLET') {
    paymentMethod.value = 'QRIS'
  }
}, { immediate: true })

watch([selectedProduct, customerNo], () => {
  plnInfo.value = null
  pascaInfo.value = null
})

// Voucher hanya berlaku untuk pembayaran Saldo Akun; reset saat konteks berubah
watch([selectedProduct, effectivePaymentMethod], () => {
  voucherApplied.value = null
  voucherError.value = ''
})

async function applyVoucher() {
  const code = voucherCode.value.trim().toUpperCase()
  voucherError.value = ''
  voucherApplied.value = null
  if (!code) {
    voucherError.value = 'Masukkan kode voucher terlebih dahulu.'
    return
  }
  if (effectivePaymentMethod.value !== 'WALLET') {
    voucherError.value = 'Voucher hanya berlaku untuk pembayaran Saldo Akun.'
    return
  }
  if (orderAmount.value <= 0) {
    voucherError.value = 'Pilih produk terlebih dahulu.'
    return
  }
  applyingVoucher.value = true
  try {
    const result = await apiFetch<VoucherValidationDto>('/vouchers/validate', {
      method: 'POST',
      body: { code, amount: orderAmount.value }
    })
    if (result.valid) {
      voucherApplied.value = result
    } else {
      voucherError.value = result.message || 'Kode voucher tidak valid.'
    }
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    voucherError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal memvalidasi voucher.'
  } finally {
    applyingVoucher.value = false
  }
}

function clearVoucher() {
  voucherCode.value = ''
  voucherApplied.value = null
  voucherError.value = ''
}

async function checkInquiry() {
  if (!selectedProduct.value || !customerNo.value.trim()) return
  checkingInquiry.value = true
  plnInfo.value = null
  pascaInfo.value = null
  try {
    if (isPlnPrepaid.value) {
      plnInfo.value = await apiFetch('/digiflazz/inquiry-pln', {
        method: 'POST',
        body: { customerNo: customerNo.value.trim() }
      })
    } else if (isPostpaid.value) {
      pascaInfo.value = await apiFetch('/digiflazz/inquiry-postpaid', {
        method: 'POST',
        body: { productId: selectedProduct.value.id, customerNo: customerNo.value.trim() }
      })
    }
  } finally {
    checkingInquiry.value = false
  }
}

const categories = computed(() => {
  const counts = new Map<string, number>()
  for (const p of products.value) {
    counts.set(p.category, (counts.get(p.category) ?? 0) + 1)
  }
  const sorted = Array.from(counts.entries())
    .sort((a, b) => b[1] - a[1])
    .map(([name, count]) => ({ name, count }))
  return [{ name: 'Semua', count: products.value.length }, ...sorted]
})

const categoryScopedProducts = computed(() => {
  return products.value.filter((p) => {
    const matchCat = selectedCategory.value === 'Semua' || p.category === selectedCategory.value
    const q = searchQuery.value.trim().toLowerCase()
    const matchSearch = !q || p.name.toLowerCase().includes(q) || p.category.toLowerCase().includes(q) || p.buyerSkuCode.toLowerCase().includes(q) || p.brand.toLowerCase().includes(q)
    return matchCat && matchSearch
  })
})

const packageSeriesList = computed(() => {
  if (selectedCategory.value === 'Semua') return []
  const counts = new Map<string, number>()
  for (const p of categoryScopedProducts.value) {
    const series = classifyPackageSeries(p)
    counts.set(series, (counts.get(series) ?? 0) + 1)
  }
  if (counts.size <= 1) return []
  const sorted = Array.from(counts.entries())
    .sort((a, b) => b[1] - a[1])
    .map(([name, count]) => ({ name, count }))
  return [{ name: 'Semua', count: categoryScopedProducts.value.length }, ...sorted]
})

const filteredProducts = computed(() => {
  if (selectedPackageSeries.value === 'Semua' || packageSeriesList.value.length === 0) {
    return categoryScopedProducts.value
  }
  return categoryScopedProducts.value.filter(p => classifyPackageSeries(p) === selectedPackageSeries.value)
})

const pageSize = 12
const currentPage = ref(1)
const showAllCategories = ref(false)

const visibleCategories = computed(() =>
  showAllCategories.value ? categories.value : categories.value.slice(0, 10)
)

const totalPages = computed(() => Math.max(1, Math.ceil(filteredProducts.value.length / pageSize)))

const paginatedProducts = computed(() => {
  const start = (currentPage.value - 1) * pageSize
  return filteredProducts.value.slice(start, start + pageSize)
})

const visiblePageNumbers = computed(() => {
  const total = totalPages.value
  const cur = currentPage.value
  const start = Math.max(1, cur - 2)
  const end = Math.min(total, start + 4)
  const adjustedStart = Math.max(1, end - 4)
  const pages: number[] = []
  for (let i = adjustedStart; i <= end; i++) pages.push(i)
  return pages
})

watch(selectedCategory, () => {
  selectedPackageSeries.value = 'Semua'
  currentPage.value = 1
})

watch([selectedPackageSeries, searchQuery], () => {
  currentPage.value = 1
})

function scrollToCheckout() {
  if (!import.meta.client) return
  document.getElementById('checkout-panel')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
}

onMounted(async () => {
  if (user.value?.email) {
    customerEmail.value = user.value.email ?? ''
  }
  if (user.value?.phoneNumber) {
    const parsedPhone = splitInternationalWhatsAppNumber(user.value.phoneNumber)
    if (parsedPhone) {
      customerPhoneCountryCode.value = parsedPhone.callingCode
      customerPhone.value = parsedPhone.localNumber
    } else {
      customerPhone.value = user.value.phoneNumber
    }
  }

  try {
    const [prodList, whConfig] = await Promise.all([
      apiFetch<ProductDto[]>('/products'),
      apiFetch<WebhookConfigDto>('/webhooks/config').catch(() => null)
    ])
    products.value = prodList
    webhookConfig.value = whConfig
    if (prodList.length > 0) {
      selectedProduct.value = prodList[0] ?? null
    }
  } catch (err: unknown) {
    errorMsg.value = err instanceof Error ? err.message : 'Gagal memuat katalog produk. Pastikan backend aktif.'
  } finally {
    loading.value = false
  }
})

async function submitOrder() {
  if (!selectedProduct.value) {
    submitError.value = 'Pilih produk terlebih dahulu.'
    return
  }

  const internationalCustomerPhone = toInternationalWhatsAppNumber(
    customerPhoneCountryCode.value,
    customerPhone.value
  )
  if (!internationalCustomerPhone) {
    submitError.value = 'Masukkan nomor WhatsApp yang valid.'
    return
  }

  submitError.value = ''
  submitting.value = true
  try {
    const order = await apiFetch<OrderDto>('/orders', {
      method: 'POST',
      body: {
        productId: selectedProduct.value.id,
        customerNo: resolvedCustomerNo.value,
        customerEmail: customerEmail.value.trim() || null,
        customerPhone: internationalCustomerPhone,
        paymentMethod: effectivePaymentMethod.value,
        voucherCode: effectivePaymentMethod.value === 'WALLET' && voucherApplied.value?.valid
          ? voucherApplied.value.code
          : null
      }
    })
    await refreshProfile()

    if (
      effectivePaymentMethod.value !== 'WALLET'
      && !webhookConfig.value?.midtransUseSandboxSimulator
      && order.midtransSnapToken
    ) {
      await payWithPopup(order.midtransSnapToken, webhookConfig.value, order.midtransRedirectUrl, () => {
        navigateTo(`/orders/${order.orderCode}`)
      })
      return
    }

    await navigateTo(`/orders/${order.orderCode}`)
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    submitError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal membuat pesanan. Periksa input Anda.'
  } finally {
    submitting.value = false
  }
}
</script>

<template>
  <UContainer class="py-8 space-y-8">
    <!-- Hero Banner -->
    <section class="rounded-2xl border border-default bg-elevated/60 p-6 md:p-8 flex flex-col md:flex-row md:items-center md:justify-between gap-6">
      <div class="space-y-2.5 max-w-2xl">
        <UBadge
          color="primary"
          variant="subtle"
        >
          Proses Otomatis 24/7 • Instant Delivery
        </UBadge>
        <h1 class="text-2xl md:text-3xl font-bold tracking-tight">
          Top-Up Game, Pulsa &amp; Tagihan Digital Instan
        </h1>
        <p class="text-sm md:text-base text-muted">
          Pilih produk favorit Anda, masukkan ID tujuan, bayar dengan QRIS atau Virtual Account, dan pesanan langsung diproses otomatis.
        </p>
      </div>

      <div class="grid grid-cols-2 gap-3 shrink-0">
        <div class="rounded-xl border border-default bg-default px-4 py-3 text-center">
          <div class="text-lg font-bold text-primary">
            {{ products.length }}
          </div>
          <div class="text-[11px] text-muted">
            Produk Aktif
          </div>
        </div>
        <div class="rounded-xl border border-default bg-default px-4 py-3 text-center">
          <div class="text-lg font-bold text-primary">
            1–5 dtk
          </div>
          <div class="text-[11px] text-muted">
            Proses Otomatis
          </div>
        </div>
      </div>
    </section>

    <UAlert
      v-if="errorMsg"
      color="error"
      variant="subtle"
      icon="i-lucide-alert-circle"
      :title="errorMsg"
    />

    <div class="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
      <!-- Left: Product Catalog -->
      <section class="lg:col-span-7 space-y-4">
        <div class="flex flex-col sm:flex-row gap-3 sm:items-center sm:justify-between">
          <h2 class="text-lg font-semibold">
            1. Pilih Produk &amp; Nominal
          </h2>
          <UInput
            v-model="searchQuery"
            icon="i-lucide-search"
            placeholder="Cari game, pulsa, SKU..."
            size="sm"
            class="sm:w-64"
          />
        </div>

        <!-- Category Icon Menu Grid -->
        <div class="grid grid-cols-3 sm:grid-cols-4 md:grid-cols-5 gap-2.5">
          <button
            v-for="cat in visibleCategories"
            :key="cat.name"
            type="button"
            class="group flex flex-col items-center justify-center gap-1.5 rounded-xl border p-3 text-center transition-all cursor-pointer focus-visible:outline-3 outline-primary/40"
            :class="selectedCategory === cat.name
              ? 'border-primary bg-primary/10 text-primary ring-1 ring-primary shadow-sm'
              : 'border-default bg-default hover:border-primary/50 hover:bg-elevated/60'"
            @click="selectedCategory = cat.name"
          >
            <div
              class="size-9 rounded-lg flex items-center justify-center transition-colors"
              :class="selectedCategory === cat.name
                ? 'bg-primary text-inverted'
                : 'bg-elevated text-primary group-hover:bg-primary/15'"
            >
              <UIcon
                :name="getCategoryIcon(cat.name)"
                class="size-5"
              />
            </div>
            <span class="text-xs font-semibold leading-tight line-clamp-1 w-full">
              {{ cat.name }}
            </span>
            <span class="text-[10px] text-muted leading-none">
              {{ cat.count }} item
            </span>
          </button>

          <button
            v-if="categories.length > 10"
            type="button"
            class="flex flex-col items-center justify-center gap-1.5 rounded-xl border border-dashed border-default bg-elevated/40 p-3 text-center transition-colors hover:border-primary/50 cursor-pointer"
            @click="showAllCategories = !showAllCategories"
          >
            <div class="size-9 rounded-lg bg-default flex items-center justify-center text-primary">
              <UIcon
                :name="showAllCategories ? 'i-lucide-chevron-up' : 'i-lucide-grid-2x2-plus'"
                class="size-5"
              />
            </div>
            <span class="text-xs font-semibold leading-tight">
              {{ showAllCategories ? 'Ringkas' : 'Lainnya' }}
            </span>
            <span class="text-[10px] text-muted leading-none">
              {{ showAllCategories ? 'Tutup' : `+${categories.length - 10} menu` }}
            </span>
          </button>
        </div>

        <!-- Package Series Classification (e.g. Happy, AON, Bronet, Combo Sakti, Pulsa Reguler) -->
        <div
          v-if="packageSeriesList.length > 0"
          class="rounded-xl border border-default bg-elevated/40 p-3 space-y-2"
        >
          <div class="text-xs font-semibold text-muted flex items-center gap-1.5">
            <UIcon
              name="i-lucide-layers"
              class="size-3.5 text-primary"
            />
            <span>Klasifikasi Paket {{ selectedCategory }}</span>
          </div>
          <div class="flex flex-wrap gap-1.5">
            <UButton
              v-for="series in packageSeriesList"
              :key="series.name"
              size="xs"
              :variant="selectedPackageSeries === series.name ? 'solid' : 'outline'"
              :color="selectedPackageSeries === series.name ? 'primary' : 'neutral'"
              @click="selectedPackageSeries = series.name"
            >
              {{ series.name }} ({{ series.count }})
            </UButton>
          </div>
        </div>

        <div
          v-if="loading"
          class="grid grid-cols-1 sm:grid-cols-2 gap-3"
        >
          <USkeleton
            v-for="i in 4"
            :key="i"
            class="h-28 rounded-xl"
          />
        </div>

        <div
          v-else-if="filteredProducts.length === 0"
          class="rounded-xl border border-default p-8 text-center text-muted"
        >
          Tidak ada produk yang cocok dengan filter.
        </div>

        <div
          v-else
          class="space-y-4"
        >
          <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <button
              v-for="product in paginatedProducts"
              :key="product.id"
              type="button"
              :disabled="!product.unlimitedStock && product.stock <= 0"
              class="text-left rounded-xl border p-4 transition-all focus-visible:outline-3 outline-primary/40"
              :class="[
                !product.unlimitedStock && product.stock <= 0
                  ? 'border-default bg-elevated opacity-55 cursor-not-allowed'
                  : selectedProduct?.id === product.id
                    ? 'border-primary bg-primary/5 ring-1 ring-primary cursor-pointer'
                    : 'border-default bg-default hover:border-primary/50 cursor-pointer'
              ]"
              @click="selectedProduct = product"
            >
              <div class="flex items-start justify-between gap-2">
                <div class="flex flex-wrap items-center gap-1.5">
                  <span class="text-xs font-medium text-primary">{{ product.category }}</span>
                  <UBadge
                    v-if="isOperatorProduct(product)"
                    color="secondary"
                    variant="subtle"
                    size="xs"
                  >
                    {{ classifyPackageSeries(product) }}
                  </UBadge>
                  <UBadge
                    v-if="getVariantLabelText(product.isGlobal)"
                    :color="getVariantBadgeColor(product.isGlobal)"
                    variant="solid"
                    size="xs"
                  >
                    {{ getVariantLabelText(product.isGlobal) }}
                  </UBadge>
                </div>
                <UBadge
                  color="neutral"
                  variant="subtle"
                  size="xs"
                >
                  {{ product.buyerSkuCode }}
                </UBadge>
              </div>
              <div class="font-semibold text-sm mt-1 line-clamp-2">
                {{ product.name }}
              </div>
              <div class="mt-2.5 flex items-center justify-between">
                <span class="text-base font-bold text-primary">
                  {{ formatRupiah(product.sellingPrice) }}
                </span>
                <UBadge
                  v-if="!product.unlimitedStock && product.stock <= 0"
                  color="error"
                  variant="subtle"
                  size="xs"
                >
                  Stok Habis
                </UBadge>
                <span
                  v-else
                  class="text-xs text-muted"
                >
                  {{ product.unlimitedStock ? 'Stok Tersedia' : `Stok: ${product.stock}` }}
                </span>
              </div>
            </button>
          </div>

          <!-- Pagination Bar -->
          <div
            v-if="totalPages > 1"
            class="flex flex-wrap items-center justify-between gap-3 pt-2 border-t border-default text-xs"
          >
            <span class="text-muted">
              Menampilkan {{ (currentPage - 1) * pageSize + 1 }}–{{ Math.min(currentPage * pageSize, filteredProducts.length) }} dari {{ filteredProducts.length }} produk
            </span>
            <div class="flex items-center gap-1">
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                icon="i-lucide-chevron-left"
                :disabled="currentPage <= 1"
                @click="currentPage--"
              />
              <UButton
                v-for="p in visiblePageNumbers"
                :key="p"
                size="xs"
                :variant="currentPage === p ? 'solid' : 'ghost'"
                :color="currentPage === p ? 'primary' : 'neutral'"
                @click="currentPage = p"
              >
                {{ p }}
              </UButton>
              <UButton
                size="xs"
                variant="outline"
                color="neutral"
                icon="i-lucide-chevron-right"
                :disabled="currentPage >= totalPages"
                @click="currentPage++"
              />
            </div>
          </div>
        </div>
      </section>

      <!-- Right: Sticky Checkout Form -->
      <section
        id="checkout-panel"
        class="lg:col-span-5 lg:sticky lg:top-20 lg:self-start"
      >
        <UCard>
          <template #header>
            <h2 class="text-lg font-semibold">
              2. Data Tujuan &amp; Pembayaran
            </h2>
          </template>

          <form
            class="space-y-4"
            @submit.prevent="submitOrder"
          >
            <div
              v-if="selectedProduct"
              class="rounded-lg bg-elevated p-3 text-sm space-y-1"
            >
              <div class="text-xs text-muted">
                Produk Dipilih
              </div>
              <div class="font-semibold flex items-center gap-1.5 flex-wrap">
                {{ selectedProduct.name }}
                <UBadge
                  v-if="getVariantLabelText(selectedProduct.isGlobal)"
                  :color="getVariantBadgeColor(selectedProduct.isGlobal)"
                  variant="solid"
                  size="xs"
                >
                  {{ getVariantLabelText(selectedProduct.isGlobal) }}
                </UBadge>
              </div>
              <div class="text-primary font-bold">
                {{ formatRupiah(selectedProduct.sellingPrice) }}
              </div>
            </div>

            <!-- Game User ID + Zone ID (separated) -->
            <div
              v-if="needsZoneId"
              class="space-y-2"
            >
              <div class="grid grid-cols-12 gap-2.5">
                <div class="col-span-7">
                  <label
                    for="game-user-id"
                    class="block text-sm font-medium mb-1"
                  >
                    User ID
                  </label>
                  <input
                    id="game-user-id"
                    v-model="gameUserId"
                    name="gameUserId"
                    type="text"
                    inputmode="numeric"
                    required
                    minlength="4"
                    pattern="\d{4,12}"
                    placeholder="Contoh: 12345678"
                    class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
                  >
                  <div class="ppob-error-msg">
                    Masukkan User ID (4–12 digit angka).
                  </div>
                </div>
                <div class="col-span-5">
                  <label
                    for="game-zone-id"
                    class="block text-sm font-medium mb-1"
                  >
                    Zone ID
                  </label>
                  <input
                    id="game-zone-id"
                    v-model="gameZoneId"
                    name="gameZoneId"
                    type="text"
                    inputmode="numeric"
                    required
                    minlength="2"
                    pattern="\d{2,6}"
                    placeholder="Contoh: 1234"
                    class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
                  >
                  <div class="ppob-error-msg">
                    Masukkan Zone ID (2–6 digit).
                  </div>
                </div>
              </div>
              <p class="text-xs text-muted">
                Masukkan User ID &amp; Zone ID tanpa tanda kurung.
                <span v-if="resolvedCustomerNo">
                  ID dikirim: <code class="text-primary font-semibold">{{ resolvedCustomerNo }}</code>
                </span>
              </p>
            </div>

            <!-- Standard Single Target Input -->
            <div v-else>
              <label
                for="customer-no"
                class="block text-sm font-medium mb-1"
              >
                ID Game / Nomor Tujuan
              </label>
              <span
                v-if="selectedProduct?.inputHint"
                id="customer-no-hint"
                class="block text-xs text-muted mb-1.5"
              >
                {{ selectedProduct.inputHint }}
              </span>
              <input
                id="customer-no"
                v-model="customerNo"
                name="customerNo"
                type="text"
                required
                minlength="4"
                :pattern="selectedProduct?.inputPattern || undefined"
                aria-describedby="customer-no-hint"
                placeholder="Contoh: 123456781234"
                class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
              >
              <div class="ppob-error-msg">
                Format ID tujuan tidak sesuai. {{ selectedProduct?.inputHint || 'Minimal 4 karakter.' }}
              </div>

              <div
                v-if="isPlnPrepaid || isPostpaid"
                class="mt-2 space-y-2"
              >
                <UButton
                  type="button"
                  size="xs"
                  variant="outline"
                  color="primary"
                  icon="i-lucide-search-check"
                  :loading="checkingInquiry"
                  :disabled="!customerNo.trim()"
                  @click="checkInquiry"
                >
                  {{ isPlnPrepaid ? 'Cek Nama Pelanggan PLN' : 'Cek Tagihan Pascabayar' }}
                </UButton>

                <UAlert
                  v-if="plnInfo"
                  :color="plnInfo.success ? 'success' : 'error'"
                  variant="subtle"
                  :title="plnInfo.success ? `${plnInfo.name} (${plnInfo.segmentPower})` : (plnInfo.message || 'ID PLN tidak valid')"
                />

                <UAlert
                  v-if="pascaInfo"
                  :color="pascaInfo.success ? 'info' : 'error'"
                  variant="subtle"
                  :title="pascaInfo.success ? `Tagihan ${pascaInfo.customerName || ''} — ${formatRupiah(pascaInfo.sellingPrice || pascaInfo.price)}` : (pascaInfo.message || 'Tagihan tidak ditemukan')"
                  :description="pascaInfo.success ? `Periode: ${pascaInfo.periode || '-'} • Admin: ${formatRupiah(pascaInfo.admin)}` : undefined"
                />
              </div>
            </div>

            <div>
              <label
                for="customer-email"
                class="block text-sm font-medium mb-1"
              >
                Email Notifikasi (Opsional)
              </label>
              <span
                id="email-hint"
                class="block text-xs text-muted mb-1"
              >
                Boleh dikosongkan. Jika diisi, gunakan format nama@domain.com.
              </span>
              <input
                id="customer-email"
                v-model="customerEmail"
                name="customerEmail"
                type="email"
                autocomplete="email"
                spellcheck="false"
                aria-describedby="email-hint"
                placeholder="gamer@example.com"
                class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
              >
              <div class="ppob-error-msg">
                Masukkan alamat email yang valid.
              </div>
            </div>

            <div>
              <label
                for="customer-phone"
                class="block text-sm font-medium mb-1"
              >
                Nomor WhatsApp (Wajib)
              </label>
              <div class="flex gap-2">
                <select
                  v-model="customerPhoneCountryCode"
                  aria-label="Kode negara WhatsApp"
                  class="rounded-md border border-default bg-default px-2 py-2 text-sm"
                  required
                >
                  <option
                    v-for="country in supportedWhatsAppCountries"
                    :key="country.callingCode"
                    :value="country.callingCode"
                  >
                    {{ country.name }} (+{{ country.callingCode }})
                  </option>
                </select>
                <input
                  id="customer-phone"
                  v-model="customerPhone"
                  name="customerPhone"
                  type="tel"
                  inputmode="tel"
                  required
                  autocomplete="tel-national"
                  maxlength="16"
                  placeholder="Nomor lokal, contoh 0812..."
                  class="ppob-input min-w-0 flex-1 rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
                >
              </div>
              <p class="mt-1 text-[11px] text-muted">
                Pilih negara, lalu masukkan nomor lokal. Boleh diawali 0.
              </p>
            </div>

            <!-- Payment Method Box (Guest: Midtrans, Member: Saldo / Midtrans) -->
            <ClientOnly>
              <div class="rounded-lg border border-default bg-elevated/60 p-3.5 space-y-3 text-xs">
                <div class="flex items-center justify-between">
                  <span class="font-semibold flex items-center gap-1.5">
                    <UIcon
                      name="i-lucide-credit-card"
                      class="size-4 text-primary"
                    />
                    <span>Metode Pembayaran</span>
                  </span>
                  <UBadge
                    v-if="!isAuthenticated"
                    color="info"
                    variant="subtle"
                    size="xs"
                  >
                    Guest Checkout
                  </UBadge>
                  <UButton
                    v-else
                    type="button"
                    size="xs"
                    variant="link"
                    color="primary"
                    @click="openTopUpModal"
                  >
                    Top-Up Saldo
                  </UButton>
                </div>

                <!-- Member Wallet Option -->
                <div
                  v-if="isAuthenticated"
                  class="space-y-2"
                >
                  <button
                    type="button"
                    class="w-full flex items-center justify-between rounded-lg border px-3 py-2.5 text-left cursor-pointer transition-colors"
                    :class="effectivePaymentMethod === 'WALLET'
                      ? 'border-primary bg-primary/10 text-primary'
                      : 'border-default bg-default hover:border-primary/40'"
                    @click="paymentMethod = 'WALLET'"
                  >
                    <span class="flex items-center gap-2 font-semibold">
                      <UIcon
                        name="i-lucide-wallet"
                        class="size-4"
                      />
                      <span>Saldo Akun</span>
                    </span>
                    <span class="font-bold">{{ formatRupiah(userBalance) }}</span>
                  </button>

                  <div
                    v-if="effectivePaymentMethod === 'WALLET' && selectedProduct && !hasEnoughBalance"
                    class="rounded-md bg-error/10 text-error p-2 flex items-center justify-between gap-2"
                  >
                    <span>Saldo kurang {{ formatRupiah(orderAmount - userBalance) }}</span>
                    <UButton
                      type="button"
                      size="xs"
                      color="error"
                      variant="solid"
                      @click="openTopUpModal"
                    >
                      Top-Up
                    </UButton>
                  </div>

                  <!-- Voucher Diskon (khusus Saldo Akun) -->
                  <div
                    v-if="effectivePaymentMethod === 'WALLET'"
                    class="rounded-lg border border-default bg-default p-2.5 space-y-2"
                  >
                    <div class="flex items-center justify-between">
                      <span class="font-semibold flex items-center gap-1.5">
                        <UIcon
                          name="i-lucide-ticket-percent"
                          class="size-3.5 text-primary"
                        />
                        <span>Kode Voucher</span>
                      </span>
                      <UButton
                        v-if="voucherApplied?.valid"
                        type="button"
                        size="xs"
                        variant="link"
                        color="neutral"
                        @click="clearVoucher"
                      >
                        Hapus
                      </UButton>
                    </div>

                    <div class="flex gap-2">
                      <input
                        v-model="voucherCode"
                        type="text"
                        placeholder="Contoh: HEMAT10"
                        :disabled="voucherApplied?.valid"
                        class="ppob-input flex-1 rounded-md border border-default bg-default px-2.5 py-1.5 text-xs uppercase focus:outline-none focus:ring-2 focus:ring-primary disabled:opacity-60"
                        @keyup.enter.prevent="applyVoucher"
                      >
                      <UButton
                        type="button"
                        size="xs"
                        color="primary"
                        variant="soft"
                        :loading="applyingVoucher"
                        :disabled="voucherApplied?.valid"
                        @click="applyVoucher"
                      >
                        Pakai
                      </UButton>
                    </div>

                    <p
                      v-if="voucherApplied?.valid"
                      class="text-success text-[11px] flex items-center gap-1"
                    >
                      <UIcon
                        name="i-lucide-circle-check"
                        class="size-3.5"
                      />
                      Voucher {{ voucherApplied.code }} aktif — potongan {{ formatRupiah(discountAmount) }}
                    </p>
                    <p
                      v-else-if="voucherError"
                      class="text-error text-[11px]"
                    >
                      {{ voucherError }}
                    </p>
                  </div>
                </div>

                <!-- Direct Midtrans Options (Available for both Guest & Member) -->
                <div class="space-y-1.5">
                  <span class="block text-[11px] text-muted">
                    {{ isAuthenticated ? 'Atau bayar langsung via Midtrans:' : 'Pilih pembayaran instan via Midtrans (tanpa login):' }}
                  </span>
                  <div class="grid grid-cols-3 gap-2">
                    <button
                      v-for="pm in midtransMethods"
                      :key="pm.code"
                      type="button"
                      class="flex items-center gap-1.5 rounded-lg border px-2.5 py-2 text-xs font-medium text-left cursor-pointer transition-colors"
                      :class="effectivePaymentMethod === pm.code
                        ? 'border-primary bg-primary/10 text-primary'
                        : 'border-default bg-default hover:border-primary/40'"
                      @click="paymentMethod = pm.code"
                    >
                      <UIcon
                        :name="pm.icon"
                        class="size-3.5 shrink-0"
                      />
                      <span class="truncate">{{ pm.label }}</span>
                    </button>
                  </div>
                </div>
              </div>
            </ClientOnly>

            <UAlert
              v-if="submitError"
              color="error"
              variant="subtle"
              icon="i-lucide-alert-triangle"
              :title="submitError"
            />

            <div
              v-if="discountAmount > 0"
              class="rounded-lg bg-elevated p-3 text-xs space-y-1.5"
            >
              <div class="flex justify-between text-muted">
                <span>Harga Produk</span>
                <span>{{ formatRupiah(orderAmount) }}</span>
              </div>
              <div class="flex justify-between text-success">
                <span>Diskon Voucher</span>
                <span>-{{ formatRupiah(discountAmount) }}</span>
              </div>
              <div class="flex justify-between font-semibold text-sm pt-1.5 border-t border-default">
                <span>Total Bayar</span>
                <span class="text-primary">{{ formatRupiah(payableAmount) }}</span>
              </div>
            </div>

            <UButton
              type="submit"
              color="primary"
              block
              size="lg"
              :loading="submitting"
              :disabled="!canSubmitOrder"
              icon="i-lucide-shopping-cart"
            >
              {{ effectivePaymentMethod === 'WALLET' ? 'Bayar Pakai Saldo' : 'Bayar Sekarang' }} {{ selectedProduct ? `(${formatRupiah(payableAmount)})` : '' }}
            </UButton>
          </form>
        </UCard>
      </section>
    </div>

    <!-- Mobile Sticky Quick-Checkout Bar (floats above bottom navbar) -->
    <div
      v-if="selectedProduct"
      class="lg:hidden fixed inset-x-4 bottom-20 z-40 rounded-xl border border-default/70 bg-default/90 backdrop-blur-md px-4 py-2.5 flex items-center justify-between gap-3 shadow-lg"
    >
      <div class="min-w-0">
        <div class="text-xs font-semibold truncate">
          {{ selectedProduct.name }}
          <UBadge
            v-if="getVariantLabelText(selectedProduct.isGlobal)"
            :color="getVariantBadgeColor(selectedProduct.isGlobal)"
            variant="solid"
            size="xs"
          >
            {{ getVariantLabelText(selectedProduct.isGlobal) }}
          </UBadge>
        </div>
        <div class="text-sm font-bold text-primary">
          {{ formatRupiah(selectedProduct.sellingPrice) }}
        </div>
      </div>
      <UButton
        color="primary"
        size="sm"
        icon="i-lucide-arrow-down"
        class="shrink-0"
        @click="scrollToCheckout"
      >
        Lanjut Bayar
      </UButton>
    </div>
  </UContainer>
</template>
