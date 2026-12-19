<script setup lang="ts">
import type { VoucherDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const props = defineProps<{
  vouchers: VoucherDto[]
}>()

const emit = defineEmits<{
  refresh: []
  feedback: [type: 'success' | 'error', message: string]
}>()

const { apiFetch } = useApi()

const search = ref('')
const page = ref(1)
const pageSize = 10

const filteredVouchers = computed(() => {
  const q = search.value.trim().toLowerCase()
  return props.vouchers.filter(v => !q || v.code.toLowerCase().includes(q) || (v.description ?? '').toLowerCase().includes(q))
})

const totalPages = computed(() => Math.max(1, Math.ceil(filteredVouchers.value.length / pageSize)))
const paginatedVouchers = computed(() => {
  const start = (page.value - 1) * pageSize
  return filteredVouchers.value.slice(start, start + pageSize)
})

watch(search, () => {
  page.value = 1
})

// Create / Edit
const isModalOpen = ref(false)
const editingVoucher = ref<VoucherDto | null>(null)
const saveError = ref('')
const saving = ref(false)

const form = reactive({
  code: '',
  description: '',
  discountType: 'Percentage' as 'Percentage' | 'Fixed',
  discountValue: 10,
  maxDiscount: 20000 as number | null,
  minPurchase: 0,
  usageLimit: null as number | null,
  perUserLimit: 1,
  startAt: '',
  endAt: '',
  isActive: true
})

function toIso(value: string): string | null {
  if (!value) return null
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

function toLocalInput(value?: string | null): string {
  if (!value) return ''
  const d = new Date(value)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function openCreateModal() {
  editingVoucher.value = null
  saveError.value = ''
  Object.assign(form, {
    code: '',
    description: '',
    discountType: 'Percentage',
    discountValue: 10,
    maxDiscount: 20000,
    minPurchase: 0,
    usageLimit: null,
    perUserLimit: 1,
    startAt: '',
    endAt: '',
    isActive: true
  })
  isModalOpen.value = true
}

function openEditModal(v: VoucherDto) {
  editingVoucher.value = v
  saveError.value = ''
  Object.assign(form, {
    code: v.code,
    description: v.description ?? '',
    discountType: v.discountType === 'Fixed' ? 'Fixed' : 'Percentage',
    discountValue: v.discountValue,
    maxDiscount: v.maxDiscount ?? null,
    minPurchase: v.minPurchase,
    usageLimit: v.usageLimit ?? null,
    perUserLimit: v.perUserLimit,
    startAt: toLocalInput(v.startAt),
    endAt: toLocalInput(v.endAt),
    isActive: v.isActive
  })
  isModalOpen.value = true
}

function applyPreset(type: 'Percentage' | 'Fixed', value: number, maxDiscount: number | null) {
  form.discountType = type
  form.discountValue = value
  form.maxDiscount = maxDiscount
}

async function saveVoucher() {
  saveError.value = ''
  saving.value = true
  const payload = {
    code: form.code.trim().toUpperCase(),
    description: form.description.trim() || null,
    discountType: form.discountType,
    discountValue: form.discountValue,
    maxDiscount: form.discountType === 'Percentage' && form.maxDiscount ? form.maxDiscount : null,
    minPurchase: form.minPurchase || 0,
    usageLimit: form.usageLimit || null,
    perUserLimit: form.perUserLimit || 0,
    startAt: toIso(form.startAt),
    endAt: toIso(form.endAt),
    isActive: form.isActive
  }

  try {
    if (editingVoucher.value) {
      await apiFetch(`/vouchers/${editingVoucher.value.id}`, {
        method: 'PUT',
        body: { ...payload, id: editingVoucher.value.id }
      })
      emit('feedback', 'success', `Voucher ${payload.code} diperbarui.`)
    } else {
      await apiFetch('/vouchers', {
        method: 'POST',
        body: { ...payload }
      })
      emit('feedback', 'success', `Voucher ${payload.code} dibuat.`)
    }
    isModalOpen.value = false
    emit('refresh')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    saveError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menyimpan voucher.'
  } finally {
    saving.value = false
  }
}

// Delete
const deleteDialog = ref<HTMLDialogElement | null>(null)
const voucherToDelete = ref<VoucherDto | null>(null)

function confirmDelete(v: VoucherDto) {
  voucherToDelete.value = v
  deleteDialog.value?.showModal()
}

async function executeDelete() {
  if (!voucherToDelete.value) return
  try {
    await apiFetch(`/vouchers/${voucherToDelete.value.id}`, { method: 'DELETE' })
    emit('feedback', 'success', `Voucher ${voucherToDelete.value.code} dihapus.`)
    emit('refresh')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    emit('feedback', 'error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menghapus voucher.')
  } finally {
    deleteDialog.value?.close()
    voucherToDelete.value = null
  }
}

function formatValue(v: VoucherDto): string {
  if (v.discountType === 'Fixed') return formatRupiah(v.discountValue)
  const cap = v.maxDiscount ? ` (maks ${formatRupiah(v.maxDiscount)})` : ''
  return `${v.discountValue}%${cap}`
}

function formatDateTime(value?: string | null): string {
  if (!value) return '-'
  return new Date(value).toLocaleString('id-ID', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  })
}

function formatPeriod(v: VoucherDto): string {
  if (!v.startAt && !v.endAt) return 'Tanpa batas waktu'
  const start = v.startAt ? formatDateTime(v.startAt) : 'Kapan saja'
  const end = v.endAt ? formatDateTime(v.endAt) : 'Tanpa batas'
  return `${start} — ${end}`
}

function voucherStatus(v: VoucherDto): { label: string, color: 'success' | 'neutral' | 'info' | 'error' | 'warning' } {
  if (!v.isActive) return { label: 'Nonaktif', color: 'neutral' }
  const now = Date.now()
  if (v.startAt && new Date(v.startAt).getTime() > now) return { label: 'Terjadwal', color: 'info' }
  if (v.endAt && new Date(v.endAt).getTime() < now) return { label: 'Kedaluwarsa', color: 'error' }
  if (v.usageLimit != null && v.usedCount >= v.usageLimit) return { label: 'Kuota Habis', color: 'warning' }
  return { label: 'Aktif', color: 'success' }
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
          placeholder="Cari kode atau keterangan voucher..."
          size="sm"
          class="w-64"
        />
        <UButton
          size="sm"
          color="primary"
          icon="i-lucide-plus"
          @click="openCreateModal"
        >
          Buat Voucher
        </UButton>
      </div>
      <span class="text-xs text-muted">
        {{ filteredVouchers.length }} voucher • berlaku untuk pembayaran Saldo Akun
      </span>
    </div>

    <div
      tabindex="0"
      role="region"
      aria-label="Daftar Voucher Diskon"
      class="table-wrapper"
    >
      <table class="ppob-table text-sm">
        <thead>
          <tr class="border-b border-default text-left text-xs text-muted">
            <th class="py-2 px-3">
              No
            </th>
            <th class="py-2 px-3">
              Kode
            </th>
            <th class="py-2 px-3">
              Diskon
            </th>
            <th class="py-2 px-3">
              Min. Belanja
            </th>
            <th class="py-2 px-3">
              Kuota
            </th>
            <th class="py-2 px-3">
              Masa Berlaku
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
          <tr v-if="paginatedVouchers.length === 0">
            <td
              colspan="8"
              class="py-8 px-3 text-center text-muted"
            >
              Belum ada voucher. Klik "Buat Voucher" untuk menambahkan.
            </td>
          </tr>
          <tr
            v-for="(v, idx) in paginatedVouchers"
            :key="v.id"
            class="border-b border-default/60"
          >
            <td
              data-label="No"
              class="py-2 px-3 text-muted"
            >
              {{ (page - 1) * pageSize + idx + 1 }}
            </td>
            <td
              data-label="Kode"
              class="py-2 px-3"
            >
              <div class="font-mono font-semibold text-primary">
                {{ v.code }}
              </div>
              <div
                v-if="v.description"
                class="text-[11px] text-muted line-clamp-1"
              >
                {{ v.description }}
              </div>
            </td>
            <td
              data-label="Diskon"
              class="py-2 px-3 font-semibold"
            >
              {{ formatValue(v) }}
            </td>
            <td
              data-label="Min. Belanja"
              class="py-2 px-3"
            >
              {{ v.minPurchase > 0 ? formatRupiah(v.minPurchase) : '-' }}
            </td>
            <td
              data-label="Kuota"
              class="py-2 px-3"
            >
              {{ v.usedCount }} / {{ v.usageLimit ?? '∞' }}
            </td>
            <td
              data-label="Masa Berlaku"
              class="py-2 px-3 text-xs text-muted"
            >
              {{ formatPeriod(v) }}
            </td>
            <td
              data-label="Status"
              class="py-2 px-3"
            >
              <UBadge
                :color="voucherStatus(v).color"
                variant="subtle"
                size="xs"
              >
                {{ voucherStatus(v).label }}
              </UBadge>
            </td>
            <td
              data-label="Aksi"
              class="py-2 px-3 flex gap-1"
            >
              <UButton
                size="xs"
                variant="outline"
                @click="openEditModal(v)"
              >
                Edit
              </UButton>
              <UButton
                size="xs"
                variant="outline"
                color="error"
                @click="confirmDelete(v)"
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
        Halaman {{ page }} dari {{ totalPages }} ({{ filteredVouchers.length }} voucher)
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

    <!-- Voucher Create / Edit Modal -->
    <UModal
      v-model:open="isModalOpen"
      :title="editingVoucher ? 'Ubah Voucher Diskon' : 'Buat Voucher Diskon'"
      description="Voucher hanya berlaku untuk pembayaran memakai Saldo Akun (WALLET)."
      class="sm:max-w-lg"
    >
      <template #body>
        <form
          class="space-y-3"
          @submit.prevent="saveVoucher"
        >
          <div class="flex flex-wrap items-center gap-2 rounded-lg border border-default bg-elevated/50 p-2.5">
            <span class="text-[11px] text-muted">Preset cepat:</span>
            <UButton
              type="button"
              size="xs"
              variant="outline"
              color="primary"
              @click="applyPreset('Percentage', 10, 20000)"
            >
              10% (maks Rp 20rb)
            </UButton>
            <UButton
              type="button"
              size="xs"
              variant="outline"
              color="primary"
              @click="applyPreset('Fixed', 5000, null)"
            >
              Potongan Rp 5rb
            </UButton>
          </div>

          <div class="grid grid-cols-2 gap-3">
            <div>
              <label
                for="v-code"
                class="block text-xs font-medium mb-1"
              >Kode Voucher</label>
              <input
                id="v-code"
                v-model="form.code"
                required
                placeholder="Contoh: HEMAT10"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm font-mono uppercase"
              >
            </div>
            <div>
              <label
                for="v-type"
                class="block text-xs font-medium mb-1"
              >Tipe Diskon</label>
              <USelect
                id="v-type"
                v-model="form.discountType"
                :items="[
                  { label: 'Persentase (%)', value: 'Percentage' },
                  { label: 'Nominal (Rp)', value: 'Fixed' }
                ]"
                size="sm"
                class="w-full"
              />
            </div>
          </div>

          <div>
            <label
              for="v-desc"
              class="block text-xs font-medium mb-1"
            >Keterangan (opsional)</label>
            <input
              id="v-desc"
              v-model="form.description"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
          </div>

          <div class="grid grid-cols-2 gap-3">
            <div>
              <label
                for="v-value"
                class="block text-xs font-medium mb-1"
              >{{ form.discountType === 'Percentage' ? 'Besar Diskon (%)' : 'Potongan (Rp)' }}</label>
              <input
                id="v-value"
                v-model.number="form.discountValue"
                type="number"
                min="1"
                required
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
            <div>
              <label
                for="v-min"
                class="block text-xs font-medium mb-1"
              >Min. Belanja (Rp)</label>
              <input
                id="v-min"
                v-model.number="form.minPurchase"
                type="number"
                min="0"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
          </div>

          <div v-if="form.discountType === 'Percentage'">
            <label
              for="v-max"
              class="block text-xs font-medium mb-1"
            >Maks. Diskon (Rp)</label>
            <input
              id="v-max"
              v-model.number="form.maxDiscount"
              type="number"
              min="0"
              placeholder="Kosongkan = tanpa batas"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
          </div>

          <div class="grid grid-cols-2 gap-3">
            <div>
              <label
                for="v-usage"
                class="block text-xs font-medium mb-1"
              >Kuota Total</label>
              <input
                id="v-usage"
                v-model.number="form.usageLimit"
                type="number"
                min="1"
                placeholder="Kosong = tanpa batas"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
            <div>
              <label
                for="v-peruser"
                class="block text-xs font-medium mb-1"
              >Maks. per Pengguna</label>
              <input
                id="v-peruser"
                v-model.number="form.perUserLimit"
                type="number"
                min="0"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
          </div>
          <p class="text-[11px] text-muted -mt-1">
            Isi 0 pada "Maks. per Pengguna" untuk tanpa batas per pengguna.
          </p>

          <div class="grid grid-cols-2 gap-3">
            <div>
              <label
                for="v-start"
                class="block text-xs font-medium mb-1"
              >Mulai Berlaku</label>
              <input
                id="v-start"
                v-model="form.startAt"
                type="datetime-local"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
            <div>
              <label
                for="v-end"
                class="block text-xs font-medium mb-1"
              >Berakhir</label>
              <input
                id="v-end"
                v-model="form.endAt"
                type="datetime-local"
                class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
              >
            </div>
          </div>

          <div class="flex items-center gap-2">
            <input
              id="v-active"
              v-model="form.isActive"
              type="checkbox"
            >
            <label
              for="v-active"
              class="text-sm"
            >Voucher Aktif</label>
          </div>

          <UAlert
            v-if="saveError"
            color="error"
            variant="subtle"
            :title="saveError"
          />

          <div class="flex justify-end gap-2 pt-2">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              @click="isModalOpen = false"
            >
              Batal
            </UButton>
            <UButton
              type="submit"
              color="primary"
              :loading="saving"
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
      aria-labelledby="voucher-delete-title"
      class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-sm shadow-xl"
    >
      <h1
        id="voucher-delete-title"
        class="text-lg font-bold"
      >
        Hapus Voucher?
      </h1>
      <p class="text-sm text-muted mt-2">
        Voucher <strong>{{ voucherToDelete?.code }}</strong> akan dihapus permanen. Riwayat transaksi yang sudah memakai voucher ini tidak terpengaruh.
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
