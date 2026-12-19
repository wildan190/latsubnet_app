<script setup lang="ts">
import type { ProductDto } from '~/composables/useApi'
import { formatRupiah, getCategoryIcon, getVariantBadgeColor } from '~/composables/useApi'

interface DigiflazzCatalogItem {
  buyerSkuCode: string
  productName: string
  category: string
  brand: string
  type: string
  price: number
  isAvailable: boolean
  unlimitedStock: boolean
  stock: number
  description?: string | null
  alreadyInStore: boolean
}

const props = defineProps<{
  products: ProductDto[]
  syncMarkup: number
}>()

const emit = defineEmits<{
  refresh: []
  feedback: [type: 'success' | 'error', message: string]
}>()

const { apiFetch } = useApi()

const search = ref('')
const categoryFilter = ref('Semua')
const statusFilter = ref<'Semua' | 'Aktif' | 'Gangguan'>('Semua')
const page = ref(1)
const pageSize = 15
const bulkMarginLoading = ref(false)
const labelSavingId = ref<string | null>(null)
const labelDrafts = reactive<Record<string, string>>({})

const showAllCategories = ref(false)

const categories = computed(() => {
  const counts = new Map<string, number>()
  for (const p of props.products) {
    counts.set(p.category, (counts.get(p.category) ?? 0) + 1)
  }
  const sorted = Array.from(counts.entries())
    .sort((a, b) => b[1] - a[1])
    .map(([name, count]) => ({ name, count }))
  return [{ name: 'Semua', count: props.products.length }, ...sorted]
})

const visibleCategories = computed(() =>
  showAllCategories.value ? categories.value : categories.value.slice(0, 11)
)

const filteredProducts = computed(() => {
  const q = search.value.trim().toLowerCase()
  return props.products.filter((p) => {
    const matchCat = categoryFilter.value === 'Semua' || p.category === categoryFilter.value
    const matchStatus = statusFilter.value === 'Semua'
      || (statusFilter.value === 'Aktif' && p.isActive)
      || (statusFilter.value === 'Gangguan' && !p.isActive)
    const matchQ = !q || p.name.toLowerCase().includes(q) || p.buyerSkuCode.toLowerCase().includes(q) || p.category.toLowerCase().includes(q)
    return matchCat && matchStatus && matchQ
  })
})

const totalPages = computed(() => Math.max(1, Math.ceil(filteredProducts.value.length / pageSize)))
const paginatedProducts = computed(() => {
  const start = (page.value - 1) * pageSize
  return filteredProducts.value.slice(start, start + pageSize)
})

watch([search, categoryFilter, statusFilter], () => {
  page.value = 1
})

// Sinkronkan draft label tiap baris dari data server (kecuali baris yang sedang disimpan).
watch(paginatedProducts, (rows) => {
  for (const p of rows) {
    if (labelSavingId.value === p.id) continue
    labelDrafts[p.id] = p.variantLabel || ''
  }
}, { immediate: true })

/** Warna tepi input label agar varian Global/Lokal mudah dibedakan sekilas. */
function variantLabelInputClass(label?: string | null) {
  switch (getVariantBadgeColor(label)) {
    case 'info': return 'border-info/60 text-info font-medium'
    case 'warning': return 'border-warning/60 text-warning font-medium'
    default: return 'border-default'
  }
}

/** Simpan label varian langsung dari tabel tanpa membuka modal. */
async function commitVariantLabel(p: ProductDto) {
  const next = (labelDrafts[p.id] || '').trim().slice(0, 40)
  const current = (p.variantLabel || '').trim()
  if (next === current) {
    labelDrafts[p.id] = p.variantLabel || ''
    return
  }
  labelSavingId.value = p.id
  try {
    await apiFetch(`/products/${p.id}`, {
      method: 'PUT',
      body: {
        id: p.id,
        name: p.name,
        category: p.category,
        brand: p.brand,
        description: p.description,
        basePrice: p.basePrice,
        sellingPrice: p.sellingPrice,
        isActive: p.isActive,
        unlimitedStock: p.unlimitedStock,
        stock: p.stock,
        inputHint: p.inputHint,
        inputPattern: p.inputPattern,
        variantLabel: next || null
      }
    })
    p.variantLabel = next || null
    labelDrafts[p.id] = next
    emit('feedback', 'success', next
      ? `Label "${next}" disimpan untuk ${p.name}.`
      : `Label produk ${p.name} dikosongkan.`)
  } catch (err: unknown) {
    labelDrafts[p.id] = p.variantLabel || ''
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    emit('feedback', 'error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menyimpan label produk.')
  } finally {
    labelSavingId.value = null
  }
}

async function applyBulkMarginPercent(percent: number) {
  bulkMarginLoading.value = true
  try {
    const res = await apiFetch<{ updatedCount: number }>('/products/apply-margin', {
      method: 'POST',
      body: { markupAmount: 0, markupPercent: Math.max(0, percent), category: null }
    })
    emit('feedback', 'success', `Margin ${percent}% berhasil diterapkan ke ${res.updatedCount} produk.`)
    emit('refresh')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    emit('feedback', 'error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menerapkan margin 3%.')
  } finally {
    bulkMarginLoading.value = false
  }
}

async function applyBulkMarginNominal() {
  bulkMarginLoading.value = true
  try {
    const res = await apiFetch<{ updatedCount: number }>('/products/apply-margin', {
      method: 'POST',
      body: {
        markupAmount: Math.max(0, props.syncMarkup || 0),
        markupPercent: null,
        category: categoryFilter.value === 'Semua' ? null : categoryFilter.value
      }
    })
    emit('feedback', 'success', `Margin +${formatRupiah(props.syncMarkup || 0)} diterapkan ke ${res.updatedCount} produk.`)
    emit('refresh')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    emit('feedback', 'error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menerapkan margin.')
  } finally {
    bulkMarginLoading.value = false
  }
}

// Product Create / Edit & Delete Dialogs
const isProductModalOpen = ref(false)
const deleteDialog = ref<HTMLDialogElement | null>(null)
const editingProduct = ref<ProductDto | null>(null)
const productToDelete = ref<ProductDto | null>(null)

const catalogSearch = ref('')
const catalogCmd = ref<'prepaid' | 'pasca'>('prepaid')
const catalogLoading = ref(false)
const catalogError = ref('')
const catalogItems = ref<DigiflazzCatalogItem[]>([])
const selectedCatalogSku = ref('')
const productSaveError = ref('')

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
  inputPattern: '',
  variantLabel: ''
})

async function searchDigiflazzCatalog() {
  catalogLoading.value = true
  catalogError.value = ''
  try {
    const params = new URLSearchParams({ cmd: catalogCmd.value })
    if (catalogSearch.value.trim()) params.set('search', catalogSearch.value.trim())
    catalogItems.value = await apiFetch<DigiflazzCatalogItem[]>(`/products/digiflazz-catalog?${params.toString()}`)
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    catalogError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal mengambil katalog dari Digiflazz.'
  } finally {
    catalogLoading.value = false
  }
}

function selectCatalogItem(item: DigiflazzCatalogItem) {
  selectedCatalogSku.value = item.buyerSkuCode
  const markup = Math.max(0, props.syncMarkup || 1500)
  Object.assign(form, {
    buyerSkuCode: item.buyerSkuCode,
    name: item.productName,
    category: item.category || item.brand || 'Umum',
    brand: item.brand || item.category || 'UMUM',
    type: item.type || 'Umum',
    description: item.description || '',
    basePrice: item.price,
    sellingPrice: item.price + markup,
    isActive: item.isAvailable,
    unlimitedStock: item.unlimitedStock,
    stock: item.stock
  })
}

function handleCatalogSelect(sku: string) {
  const found = catalogItems.value.find(i => i.buyerSkuCode === sku)
  if (found) selectCatalogItem(found)
}

function openCreateModal() {
  editingProduct.value = null
  productSaveError.value = ''
  catalogError.value = ''
  catalogSearch.value = ''
  selectedCatalogSku.value = ''
  catalogItems.value = []
  Object.assign(form, {
    buyerSkuCode: '',
    name: '',
    category: 'Mobile Legends',
    brand: 'MOBILE LEGENDS',
    type: 'Umum',
    description: '',
    basePrice: 10000,
    sellingPrice: 10000 + Math.max(0, props.syncMarkup || 1500),
    isActive: true,
    unlimitedStock: true,
    stock: 0,
    inputHint: '',
    inputPattern: '',
    variantLabel: ''
  })
  isProductModalOpen.value = true
  searchDigiflazzCatalog()
}

let catalogSearchTimer: ReturnType<typeof setTimeout> | null = null
watch(catalogSearch, () => {
  if (editingProduct.value || !isProductModalOpen.value) return
  if (catalogSearchTimer) clearTimeout(catalogSearchTimer)
  catalogSearchTimer = setTimeout(() => {
    searchDigiflazzCatalog()
  }, 350)
})

watch(catalogCmd, () => {
  if (!editingProduct.value && isProductModalOpen.value) {
    searchDigiflazzCatalog()
  }
})

function openEditModal(p: ProductDto) {
  editingProduct.value = p
  productSaveError.value = ''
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
    inputPattern: p.inputPattern || '',
    variantLabel: p.variantLabel || ''
  })
  isProductModalOpen.value = true
}

async function saveProduct() {
  productSaveError.value = ''
  try {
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
    isProductModalOpen.value = false
    emit('refresh')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    productSaveError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menyimpan produk.'
  }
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
  emit('refresh')
}

defineExpose({ openCreateModal })
</script>

<template>
  <UCard>
    <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
      <div class="flex flex-wrap items-center gap-2">
        <UInput
          v-model="search"
          icon="i-lucide-search"
          placeholder="Cari SKU atau nama produk..."
          size="sm"
          class="w-56"
        />
        <USelect
          v-model="statusFilter"
          :items="['Semua', 'Aktif', 'Gangguan']"
          size="sm"
          class="w-36"
          aria-label="Filter Status Produk"
        />
        <UButton
          size="xs"
          variant="solid"
          color="primary"
          :loading="bulkMarginLoading"
          @click="applyBulkMarginPercent(3)"
        >
          Terapkan Margin 3% (Semua Produk)
        </UButton>
        <UButton
          size="xs"
          variant="outline"
          color="neutral"
          :loading="bulkMarginLoading"
          @click="applyBulkMarginNominal"
        >
          +{{ formatRupiah(syncMarkup || 0) }} ({{ categoryFilter }})
        </UButton>
      </div>
      <span class="text-xs text-muted">
        {{ filteredProducts.length }} produk ditemukan
      </span>
    </div>

    <!-- Category Icon Menu Grid (sama seperti Buyer View) -->
    <div class="grid grid-cols-3 sm:grid-cols-4 md:grid-cols-6 gap-2.5 mb-4">
      <button
        v-for="cat in visibleCategories"
        :key="cat.name"
        type="button"
        class="group flex flex-col items-center justify-center gap-1.5 rounded-xl border p-2.5 text-center transition-all cursor-pointer focus-visible:outline-3 outline-primary/40"
        :class="categoryFilter === cat.name
          ? 'border-primary bg-primary/10 text-primary ring-1 ring-primary shadow-sm'
          : 'border-default bg-default hover:border-primary/50 hover:bg-elevated/60'"
        @click="categoryFilter = cat.name"
      >
        <div
          class="size-8 rounded-lg flex items-center justify-center transition-colors"
          :class="categoryFilter === cat.name
            ? 'bg-primary text-inverted'
            : 'bg-elevated text-primary group-hover:bg-primary/15'"
        >
          <UIcon
            :name="getCategoryIcon(cat.name)"
            class="size-4"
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
        v-if="categories.length > 11"
        type="button"
        class="flex flex-col items-center justify-center gap-1.5 rounded-xl border border-dashed border-default bg-elevated/40 p-2.5 text-center transition-colors hover:border-primary/50 cursor-pointer"
        @click="showAllCategories = !showAllCategories"
      >
        <div class="size-8 rounded-lg bg-default flex items-center justify-center text-primary">
          <UIcon
            :name="showAllCategories ? 'i-lucide-chevron-up' : 'i-lucide-grid-2x2-plus'"
            class="size-4"
          />
        </div>
        <span class="text-xs font-semibold leading-tight">
          {{ showAllCategories ? 'Ringkas' : 'Lainnya' }}
        </span>
        <span class="text-[10px] text-muted leading-none">
          {{ showAllCategories ? 'Tutup' : `+${categories.length - 11} menu` }}
        </span>
      </button>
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
              Label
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
            v-for="p in paginatedProducts"
            :key="p.id"
            class="border-b border-default/60"
            :class="!p.isActive ? 'bg-warning/5' : ''"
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
              data-label="Label"
              class="py-2 px-3"
            >
              <div class="flex items-center gap-1">
                <input
                  v-model="labelDrafts[p.id]"
                  maxlength="40"
                  placeholder="—"
                  class="w-24 rounded-md border bg-default px-2 py-1 text-xs"
                  :class="variantLabelInputClass(labelDrafts[p.id])"
                  :disabled="labelSavingId === p.id"
                  aria-label="Label pembeda produk"
                  @keydown.enter.prevent="commitVariantLabel(p)"
                  @blur="commitVariantLabel(p)"
                >
                <UIcon
                  v-if="labelSavingId === p.id"
                  name="i-lucide-loader-circle"
                  class="size-3.5 shrink-0 animate-spin text-muted"
                />
              </div>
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
                :color="p.isActive ? 'success' : 'warning'"
                variant="subtle"
                size="xs"
                :icon="p.isActive ? 'i-lucide-check-circle' : 'i-lucide-alert-triangle'"
              >
                {{ p.isActive ? 'Aktif' : 'Gangguan' }}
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
      v-if="totalPages > 1"
      class="flex flex-wrap items-center justify-between gap-3 pt-4 mt-2 border-t border-default text-xs"
    >
      <span class="text-muted">
        Halaman {{ page }} dari {{ totalPages }} ({{ filteredProducts.length }} produk)
      </span>
      <div class="flex items-center gap-1.5">
        <UButton
          size="xs"
          variant="outline"
          color="neutral"
          icon="i-lucide-chevron-left"
          :disabled="page <= 1"
          @click="page--"
        >
          Prev
        </UButton>
        <UButton
          size="xs"
          variant="outline"
          color="neutral"
          trailing-icon="i-lucide-chevron-right"
          :disabled="page >= totalPages"
          @click="page++"
        >
          Next
        </UButton>
      </div>
    </div>

    <!-- Product Create / Edit Modal (UModal agar USelect portal tidak tertutup top-layer) -->
    <UModal
      v-model:open="isProductModalOpen"
      :title="editingProduct ? 'Atur Harga Jual Produk Digiflazz' : 'Tambah Produk Terhubung Digiflazz'"
      :description="editingProduct
        ? 'Harga modal & stok disinkronkan otomatis dari Digiflazz. Atur harga jual dan status di toko Anda.'
        : 'Cari dan pilih SKU langsung dari katalog Digiflazz agar transaksi otomatis terhubung saat dibeli.'"
      class="sm:max-w-xl"
    >
      <template #body>
        <div
          v-if="!editingProduct"
          class="mb-4 rounded-lg border border-default bg-elevated/50 p-3 space-y-2.5"
        >
          <div class="flex flex-wrap items-center gap-2">
            <USelect
              v-model="catalogCmd"
              :items="['prepaid', 'pasca']"
              size="xs"
              class="w-28"
              aria-label="Jenis Produk Digiflazz"
            />
            <UInput
              v-model="catalogSearch"
              icon="i-lucide-search"
              placeholder="Ketik nama / SKU di Digiflazz (mis. ML, xld10, PLN)..."
              size="xs"
              class="flex-1 min-w-40"
              @keydown.enter.prevent="searchDigiflazzCatalog"
            />
            <UButton
              type="button"
              size="xs"
              color="primary"
              :loading="catalogLoading"
              @click="searchDigiflazzCatalog"
            >
              Cari
            </UButton>
          </div>

          <UAlert
            v-if="catalogError"
            color="error"
            variant="subtle"
            :title="catalogError"
          />

          <div
            v-else-if="catalogLoading"
            class="text-xs text-muted py-2"
          >
            Memuat katalog Digiflazz...
          </div>

          <div
            v-else-if="catalogItems.length === 0"
            class="text-xs text-muted py-2"
          >
            Tidak ada produk Digiflazz yang cocok dengan pencarian.
          </div>

          <template v-else>
            <div>
              <label
                for="digiflazz-select"
                class="block text-[11px] font-medium text-muted mb-1"
              >Pilih Produk Digiflazz ({{ catalogItems.length }} hasil)</label>
              <USelect
                id="digiflazz-select"
                v-model="selectedCatalogSku"
                :items="catalogItems.map(i => ({
                  label: `[${i.buyerSkuCode}] ${i.productName} — ${formatRupiah(i.price)}${i.alreadyInStore ? ' (Sudah Ada)' : ''}${!i.isAvailable ? ' [Gangguan]' : ''}`,
                  value: i.buyerSkuCode,
                  disabled: i.alreadyInStore
                }))"
                placeholder="-- Pilih produk dari Digiflazz --"
                size="xs"
                class="w-full"
                @update:model-value="handleCatalogSelect"
              />
            </div>

            <div class="max-h-36 overflow-y-auto space-y-1.5 pr-1">
              <div
                v-for="item in catalogItems"
                :key="item.buyerSkuCode"
                class="rounded-md border border-default bg-default px-2.5 py-1.5 flex items-center justify-between gap-2 text-xs"
                :class="selectedCatalogSku === item.buyerSkuCode ? 'border-primary bg-primary/5' : ''"
              >
                <div class="min-w-0">
                  <div class="font-medium truncate">
                    {{ item.productName }}
                  </div>
                  <div class="text-[11px] text-muted">
                    <code>{{ item.buyerSkuCode }}</code> • {{ formatRupiah(item.price) }}
                    <span v-if="!item.isAvailable"> • <span class="text-warning">Gangguan</span></span>
                  </div>
                </div>
                <UButton
                  type="button"
                  size="xs"
                  :disabled="item.alreadyInStore"
                  :color="item.alreadyInStore ? 'neutral' : 'primary'"
                  variant="subtle"
                  @click="selectCatalogItem(item)"
                >
                  {{ item.alreadyInStore ? 'Sudah Ada' : selectedCatalogSku === item.buyerSkuCode ? 'Dipilih' : 'Pilih' }}
                </UButton>
              </div>
            </div>
          </template>
        </div>

        <form
          id="admin-product-form"
          class="space-y-3"
          @submit.prevent="saveProduct"
        >
          <div class="grid grid-cols-2 gap-3">
            <div>
              <label
                for="p-sku"
                class="block text-xs font-medium mb-1"
              >SKU Digiflazz (buyer_sku_code)</label>
              <input
                id="p-sku"
                v-model="form.buyerSkuCode"
                :disabled="!!editingProduct"
                required
                placeholder="Contoh: xld10 / ML86"
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
                :class="editingProduct ? 'bg-elevated opacity-80' : 'bg-default'"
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
                min="1"
                required
                :disabled="!!editingProduct"
                class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
                :class="editingProduct ? 'bg-elevated opacity-80' : 'bg-default'"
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
          <div>
            <label
              for="p-label"
              class="block text-xs font-medium mb-1"
            >Label Pembeda (mis. Global / Lokal)</label>
            <div class="flex flex-wrap items-center gap-2">
              <input
                id="p-label"
                v-model="form.variantLabel"
                maxlength="40"
                placeholder="Kosongkan jika tidak perlu"
                class="flex-1 min-w-40 rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
              <UButton
                type="button"
                size="xs"
                variant="outline"
                color="neutral"
                @click="form.variantLabel = 'Global'"
              >
                Global
              </UButton>
              <UButton
                type="button"
                size="xs"
                variant="outline"
                color="neutral"
                @click="form.variantLabel = 'Lokal'"
              >
                Lokal
              </UButton>
              <UButton
                v-if="form.variantLabel"
                type="button"
                size="xs"
                variant="ghost"
                color="error"
                @click="form.variantLabel = ''"
              >
                Hapus
              </UButton>
            </div>
            <p class="text-[11px] text-muted mt-1">
              Akan tampil sebagai badge di halaman pembeli agar tidak tertukar.
            </p>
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
            >Produk Aktif (uncheck jika sedang gangguan)</label>
          </div>
          <UAlert
            v-if="productSaveError"
            color="error"
            variant="subtle"
            :title="productSaveError"
          />
          <div class="flex justify-end gap-2 pt-3">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              @click="isProductModalOpen = false"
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
      </template>
    </UModal>

    <!-- Delete Confirmation Dialog -->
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
  </UCard>
</template>
