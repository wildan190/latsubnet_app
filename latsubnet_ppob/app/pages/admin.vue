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
const copiedMsg = ref('')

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
  try {
    await apiFetch('/products/sync-digiflazz?markup=1500', { method: 'POST' })
    await loadAll()
  } finally {
    syncing.value = false
  }
}

function openCreateModal() {
  editingProduct.value = null
  Object.assign(form, {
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
  productDialog.value?.showModal()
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
  if (editingProduct.value) {
    await apiFetch(`/products/${editingProduct.value.id}`, {
      method: 'PUT',
      body: { ...form, id: editingProduct.value.id }
    })
  } else {
    await apiFetch('/products', {
      method: 'POST',
      body: { ...form }
    })
  }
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

async function copyUrl(label: string, url: string) {
  if (!import.meta.client) return
  await navigator.clipboard.writeText(url)
  copiedMsg.value = `${label} berhasil disalin!`
  setTimeout(() => {
    copiedMsg.value = ''
  }, 2500)
}
</script>

<template>
  <UContainer class="py-8 space-y-6">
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
            Kelola produk, harga jual, pantau saldo Digiflazz, order, dan webhook URL.
          </p>
        </div>

        <div class="flex gap-2">
          <UButton
            color="neutral"
            variant="outline"
            icon="i-lucide-refresh-cw"
            :loading="syncing"
            @click="syncDigiflazz"
          >
            Sync Produk Digiflazz
          </UButton>
          <UButton
            color="primary"
            icon="i-lucide-plus"
            @click="openCreateModal"
          >
            Tambah Produk
          </UButton>
        </div>
      </div>

      <!-- Summary Cards & Embedded Payment Notification URL -->
      <div class="grid grid-cols-1 lg:grid-cols-3 gap-4">
        <UCard>
          <div class="text-xs text-muted">
            Saldo Akun Digiflazz
          </div>
          <div class="text-2xl font-bold text-primary mt-1">
            {{ digiflazzBalance ? formatRupiah(digiflazzBalance.balance) : '-' }}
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
                  Modal
                </th>
                <th class="py-2 px-3">
                  Harga Jual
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
                v-for="p in products"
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
                  data-label="Modal"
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
                    :color="o.paymentStatus === 'Paid' ? 'success' : 'warning'"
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
                  class="py-2 px-3"
                >
                  <UButton
                    :to="`/orders/${o.orderCode}`"
                    size="xs"
                    variant="outline"
                  >
                    Detail
                  </UButton>
                </td>
              </tr>
            </tbody>
          </table>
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
      </UCard>

      <!-- Native Product Form Dialog -->
      <dialog
        ref="productDialog"
        aria-labelledby="product-dialog-title"
        class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-lg shadow-xl"
      >
        <h1
          id="product-dialog-title"
          class="text-lg font-bold mb-4"
        >
          {{ editingProduct ? 'Edit Produk' : 'Tambah Produk Baru' }}
        </h1>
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
                :disabled="!!editingProduct"
                required
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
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
              >Harga Modal (Rp)</label>
              <input
                id="p-base"
                v-model.number="form.basePrice"
                type="number"
                min="100"
                required
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
              >
            </div>
            <div>
              <label
                for="p-sell"
                class="block text-xs font-medium mb-1"
              >Harga Jual (Rp)</label>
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
    </template>
  </UContainer>
</template>
