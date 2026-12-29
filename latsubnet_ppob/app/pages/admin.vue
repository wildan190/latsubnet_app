<script setup lang="ts">
import type { CustomerDto, OrderDto, PartnerDto, ProductDto, TransactionLogDto, VoucherDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAdmin } = useAuth()

const activeTab = ref<'products' | 'orders' | 'customers' | 'vouchers' | 'partners' | 'logs'>('products')
const products = ref<ProductDto[]>([])
const orders = ref<OrderDto[]>([])
const logs = ref<TransactionLogDto[]>([])
const customers = ref<CustomerDto[]>([])
const vouchers = ref<VoucherDto[]>([])
const partners = ref<PartnerDto[]>([])
const digiflazzBalance = ref<{ success: boolean, balance: number, message: string } | null>(null)

const loading = ref(true)
const balanceLoading = ref(false)
const syncing = ref(false)
const syncMarkup = ref(1500)
const feedbackType = ref<'success' | 'error'>('success')
const feedbackMsg = ref('')

const productsTabRef = ref<{ openCreateModal: () => void } | null>(null)
const depositDialogRef = ref<{ open: () => void } | null>(null)

function handleFeedback(type: 'success' | 'error', message: string) {
  feedbackType.value = type
  feedbackMsg.value = message
}

async function loadAll() {
  loading.value = true
  try {
    const [prods, ords, lgs, custs, vouchs, prtrs] = await Promise.all([
      apiFetch<ProductDto[]>('/products?includeInactive=true'),
      apiFetch<OrderDto[]>('/admin/orders'),
      apiFetch<TransactionLogDto[]>('/admin/logs?limit=50'),
      apiFetch<CustomerDto[]>('/admin/customers'),
      apiFetch<VoucherDto[]>('/vouchers'),
      apiFetch<PartnerDto[]>('/admin/partners')
    ])
    products.value = prods
    orders.value = ords
    logs.value = lgs
    customers.value = custs
    vouchers.value = vouchs
    partners.value = prtrs
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    handleFeedback('error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal memuat data admin. Silakan login ulang.')
  } finally {
    loading.value = false
  }
  // Saldo Digiflazz ditarik dari API eksternal (bisa lambat), jadi jangan
  // memblokir tampilan data utama — muat terpisah setelah data inti tampil.
  void loadDigiflazzBalance()
}

async function loadDigiflazzBalance() {
  balanceLoading.value = true
  try {
    digiflazzBalance.value = await apiFetch<{ success: boolean, balance: number, message: string }>('/admin/digiflazz-balance')
  } catch {
    // Abaikan: kartu saldo mempertahankan status terakhir bila gagal.
  } finally {
    balanceLoading.value = false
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
  feedbackMsg.value = ''
  try {
    const res = await apiFetch<{ inserted: number, updated: number, totalFetched: number }>(
      `/products/sync-digiflazz?markup=${Math.max(0, syncMarkup.value || 0)}`,
      { method: 'POST' }
    )
    handleFeedback('success', `Stok Digiflazz tersinkron: ${res.inserted} produk baru, ${res.updated} diperbarui (total ${res.totalFetched}).`)
    await loadAll()
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    handleFeedback('error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal sinkronisasi produk dari Digiflazz.')
  } finally {
    syncing.value = false
  }
}

function openCreateProduct() {
  activeTab.value = 'products'
  nextTick(() => {
    productsTabRef.value?.openCreateModal()
  })
}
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
          description="Silakan login dengan akun Admin untuk mengakses panel ini."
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
        <!-- Header -->
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 class="text-2xl font-bold">
              Admin Panel PPOB
            </h1>
            <p class="text-sm text-muted">
              Tarik stok &amp; katalog dari Digiflazz, tambah produk, atur margin harga jual, dan pantau saldo &amp; transaksi.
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
            <UButton
              color="neutral"
              variant="outline"
              icon="i-lucide-plus"
              @click="openCreateProduct"
            >
              Tambah Produk
            </UButton>
            <UButton
              to="/"
              color="neutral"
              variant="subtle"
              icon="i-lucide-shopping-bag"
            >
              Mode Buyer
            </UButton>
          </div>
        </div>

        <UAlert
          v-if="feedbackMsg"
          :color="feedbackType"
          variant="subtle"
          :title="feedbackMsg"
          :icon="feedbackType === 'success' ? 'i-lucide-check-circle' : 'i-lucide-alert-circle'"
        />

        <!-- Saldo Digiflazz -->
        <UCard>
          <div class="flex flex-wrap items-center justify-between gap-4">
            <div>
              <div class="text-xs text-muted">
                Saldo Akun Digiflazz
              </div>
              <div class="text-2xl font-bold text-primary mt-1">
                <span v-if="digiflazzBalance">{{ formatRupiah(digiflazzBalance.balance) }}</span>
                <span
                  v-else-if="balanceLoading"
                  class="text-base text-muted"
                >Memuat saldo…</span>
                <span v-else>-</span>
              </div>
              <div class="text-xs text-muted mt-1">
                {{ digiflazzBalance?.message }}
              </div>
            </div>
            <UButton
              size="sm"
              variant="outline"
              icon="i-lucide-plus-circle"
              @click="depositDialogRef?.open()"
            >
              Tiket Deposit Digiflazz
            </UButton>
          </div>
        </UCard>

        <!-- KPI & Charts -->
        <AdminDashboardCharts
          :products="products"
          :orders="orders"
        />

        <!-- Tabs -->
        <div class="flex flex-wrap gap-2 border-b border-default pb-2">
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
            :variant="activeTab === 'customers' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'customers'"
          >
            Pelanggan ({{ customers.length }})
          </UButton>
          <UButton
            :variant="activeTab === 'vouchers' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'vouchers'"
          >
            Diskon / Voucher ({{ vouchers.length }})
          </UButton>
          <UButton
            :variant="activeTab === 'partners' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'partners'"
          >
            Partner API ({{ partners.length }})
          </UButton>
          <UButton
            :variant="activeTab === 'logs' ? 'solid' : 'ghost'"
            size="sm"
            @click="activeTab = 'logs'"
          >
            Log Transaksi ({{ logs.length }})
          </UButton>
        </div>

        <AdminProductsTab
          v-if="activeTab === 'products'"
          ref="productsTabRef"
          :products="products"
          :sync-markup="syncMarkup"
          @refresh="loadAll"
          @feedback="handleFeedback"
        />

        <AdminCustomersTab
          v-else-if="activeTab === 'customers'"
          :customers="customers"
          @refresh="loadAll"
        />

        <AdminVouchersTab
          v-else-if="activeTab === 'vouchers'"
          :vouchers="vouchers"
          @refresh="loadAll"
          @feedback="handleFeedback"
        />

        <AdminPartnersTab
          v-else-if="activeTab === 'partners'"
          :partners="partners"
          @refresh="loadAll"
          @feedback="handleFeedback"
        />

        <AdminOrdersLogsTab
          v-else
          :mode="activeTab"
          :orders="orders"
          :logs="logs"
          @refresh="loadAll"
        />

        <AdminDepositDialog ref="depositDialogRef" />
      </template>
    </ClientOnly>
  </UContainer>
</template>
