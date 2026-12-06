<script setup lang="ts">
import type { OrderDto, ProductDto, WebhookConfigDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { user } = useAuth()

const products = ref<ProductDto[]>([])
const webhookConfig = ref<WebhookConfigDto | null>(null)
const loading = ref(true)
const errorMsg = ref('')

const selectedCategory = ref('Semua')
const searchQuery = ref('')
const selectedProduct = ref<ProductDto | null>(null)

const customerNo = ref('')
const customerEmail = ref('')
const customerPhone = ref('')
const paymentMethod = ref('QRIS')
const submitting = ref(false)
const submitError = ref('')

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

watch([selectedProduct, customerNo], () => {
  plnInfo.value = null
  pascaInfo.value = null
})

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

const paymentMethods = [
  { code: 'QRIS', label: 'QRIS (Semua E-Wallet & Bank)', icon: 'i-lucide-qr-code' },
  { code: 'BCA_VA', label: 'BCA Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'BNI_VA', label: 'BNI Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'BRI_VA', label: 'BRI Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'GOPAY', label: 'GoPay', icon: 'i-lucide-wallet' },
  { code: 'SHOPEEPAY', label: 'ShopeePay', icon: 'i-lucide-wallet' }
]

const categories = computed(() => {
  const cats = Array.from(new Set(products.value.map(p => p.category)))
  return ['Semua', ...cats]
})

const filteredProducts = computed(() => {
  return products.value.filter((p) => {
    const matchCat = selectedCategory.value === 'Semua' || p.category === selectedCategory.value
    const q = searchQuery.value.trim().toLowerCase()
    const matchSearch = !q || p.name.toLowerCase().includes(q) || p.category.toLowerCase().includes(q) || p.buyerSkuCode.toLowerCase().includes(q)
    return matchCat && matchSearch
  })
})

onMounted(async () => {
  if (user.value?.email) {
    customerEmail.value = user.value.email
  }
  if (user.value?.phoneNumber) {
    customerPhone.value = user.value.phoneNumber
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

  submitError.value = ''
  submitting.value = true
  try {
    const order = await apiFetch<OrderDto>('/orders', {
      method: 'POST',
      body: {
        productId: selectedProduct.value.id,
        customerNo: customerNo.value.trim(),
        customerEmail: customerEmail.value.trim(),
        customerPhone: customerPhone.value.trim() || null,
        paymentMethod: paymentMethod.value
      }
    })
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
    <section class="rounded-2xl border border-default bg-elevated/60 p-6 md:p-8 flex flex-col md:flex-row md:items-center md:justify-between gap-4">
      <div class="space-y-2 max-w-2xl">
        <UBadge
          color="primary"
          variant="subtle"
        >
          Proses Otomatis 24/7 • Midtrans &amp; Digiflazz
        </UBadge>
        <h1 class="text-2xl md:text-3xl font-bold tracking-tight">
          Top-Up Game, Pulsa &amp; Token PLN Instan
        </h1>
        <p class="text-sm md:text-base text-muted">
          Pilih kategori game atau produk digital, masukkan ID tujuan, bayar via QRIS/VA, dan sistem langsung meneruskan pesanan ke Digiflazz secara otomatis.
        </p>
      </div>

      <div
        v-if="webhookConfig"
        class="rounded-xl border border-default bg-default p-3.5 text-xs space-y-1 shrink-0 max-w-xs"
      >
        <div class="font-semibold flex items-center gap-1.5">
          <UIcon
            name="i-lucide-webhook"
            class="size-4 text-primary"
          />
          <span>Embedded Payment Notification URL</span>
        </div>
        <code class="block truncate text-[11px] text-muted">{{ webhookConfig.midtransPaymentNotificationUrl }}</code>
        <div class="flex items-center gap-1.5 pt-1">
          <UBadge
            :color="webhookConfig.midtransUseSandboxSimulator ? 'warning' : 'success'"
            variant="subtle"
            size="xs"
          >
            {{ webhookConfig.midtransUseSandboxSimulator ? 'Mode Sandbox Simulator' : 'Mode Live' }}
          </UBadge>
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

        <!-- Category Filter -->
        <div class="flex flex-wrap gap-2">
          <UButton
            v-for="cat in categories"
            :key="cat"
            size="xs"
            :variant="selectedCategory === cat ? 'solid' : 'outline'"
            :color="selectedCategory === cat ? 'primary' : 'neutral'"
            @click="selectedCategory = cat"
          >
            {{ cat }}
          </UButton>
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
          class="grid grid-cols-1 sm:grid-cols-2 gap-3"
        >
          <button
            v-for="product in filteredProducts"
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
              <span class="text-xs font-medium text-primary">{{ product.category }}</span>
              <UBadge
                color="neutral"
                variant="subtle"
                size="xs"
              >
                {{ product.buyerSkuCode }}
              </UBadge>
            </div>
            <div class="font-semibold text-sm mt-1">
              {{ product.name }}
            </div>
            <div class="mt-2 flex items-center justify-between">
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
      </section>

      <!-- Right: Checkout Form -->
      <section class="lg:col-span-5">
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
              <div class="font-semibold">
                {{ selectedProduct.name }}
              </div>
              <div class="text-primary font-bold">
                {{ formatRupiah(selectedProduct.sellingPrice) }}
              </div>
            </div>

            <div>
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
                Email Notifikasi
              </label>
              <span
                id="email-hint"
                class="block text-xs text-muted mb-1"
              >
                Format: nama@domain.com
              </span>
              <input
                id="customer-email"
                v-model="customerEmail"
                name="customerEmail"
                type="email"
                required
                autocomplete="email"
                spellcheck="false"
                aria-describedby="email-hint"
                placeholder="gamer@example.com"
                class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
              >
              <div class="ppob-error-msg">
                Masukkan alamat email yang valid (contoh: nama@domain.com).
              </div>
            </div>

            <div>
              <label
                for="customer-phone"
                class="block text-sm font-medium mb-1"
              >
                Nomor WhatsApp (Opsional)
              </label>
              <input
                id="customer-phone"
                v-model="customerPhone"
                name="customerPhone"
                type="tel"
                autocomplete="tel"
                placeholder="081234567890"
                class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
              >
            </div>

            <div>
              <span class="block text-sm font-medium mb-2">Metode Pembayaran (Midtrans)</span>
              <div class="grid grid-cols-2 gap-2">
                <button
                  v-for="pm in paymentMethods"
                  :key="pm.code"
                  type="button"
                  class="flex items-center gap-2 rounded-lg border px-3 py-2 text-xs font-medium text-left cursor-pointer transition-colors"
                  :class="paymentMethod === pm.code
                    ? 'border-primary bg-primary/10 text-primary'
                    : 'border-default hover:border-primary/40'"
                  @click="paymentMethod = pm.code"
                >
                  <UIcon
                    :name="pm.icon"
                    class="size-4 shrink-0"
                  />
                  <span class="truncate">{{ pm.label }}</span>
                </button>
              </div>
            </div>

            <UAlert
              v-if="submitError"
              color="error"
              variant="subtle"
              icon="i-lucide-alert-triangle"
              :title="submitError"
            />

            <UButton
              type="submit"
              color="primary"
              block
              size="lg"
              :loading="submitting"
              :disabled="!selectedProduct"
              icon="i-lucide-shopping-cart"
            >
              Bayar Sekarang {{ selectedProduct ? `(${formatRupiah(selectedProduct.sellingPrice)})` : '' }}
            </UButton>
          </form>
        </UCard>
      </section>
    </div>
  </UContainer>
</template>
