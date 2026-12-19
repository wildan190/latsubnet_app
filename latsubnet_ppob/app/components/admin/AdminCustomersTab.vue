<script setup lang="ts">
import type { CustomerDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const props = defineProps<{
  customers: CustomerDto[]
}>()

const search = ref('')
const statusFilter = ref<'Semua' | 'Terdaftar' | 'Guest'>('Semua')
const page = ref(1)
const pageSize = 10

const registeredCount = computed(() => props.customers.filter(c => c.isRegistered).length)
const guestCount = computed(() => props.customers.length - registeredCount.value)

const filteredCustomers = computed(() => {
  const q = search.value.trim().toLowerCase()
  return props.customers.filter((c) => {
    const matchStatus = statusFilter.value === 'Semua'
      || (statusFilter.value === 'Terdaftar' ? c.isRegistered : !c.isRegistered)
    const matchQ = !q
      || (c.fullName ?? '').toLowerCase().includes(q)
      || c.email.toLowerCase().includes(q)
      || (c.phoneNumber ?? '').includes(q)
    return matchStatus && matchQ
  })
})

const totalPages = computed(() => Math.max(1, Math.ceil(filteredCustomers.value.length / pageSize)))
const paginatedCustomers = computed(() => {
  const start = (page.value - 1) * pageSize
  return filteredCustomers.value.slice(start, start + pageSize)
})

watch([search, statusFilter], () => {
  page.value = 1
})

function displayName(c: CustomerDto): string {
  return c.fullName?.trim() || c.email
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
</script>

<template>
  <UCard>
    <!-- Ringkasan -->
    <div class="grid grid-cols-1 sm:grid-cols-3 gap-3 mb-4">
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          Total Pelanggan
        </div>
        <div class="text-xl font-bold text-primary mt-0.5">
          {{ customers.length }}
        </div>
      </div>
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          Sudah Regist
        </div>
        <div class="text-xl font-bold text-success mt-0.5">
          {{ registeredCount }}
        </div>
      </div>
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          Belum Regist (Guest)
        </div>
        <div class="text-xl font-bold text-muted mt-0.5">
          {{ guestCount }}
        </div>
      </div>
    </div>

    <!-- Filter -->
    <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
      <div class="flex flex-wrap items-center gap-2">
        <UInput
          v-model="search"
          icon="i-lucide-search"
          placeholder="Cari nama, email, atau nomor HP..."
          size="sm"
          class="w-64"
        />
        <USelect
          v-model="statusFilter"
          :items="['Semua', 'Terdaftar', 'Guest']"
          size="sm"
          class="w-36"
          aria-label="Filter Status Registrasi"
        />
      </div>
      <span class="text-xs text-muted">
        {{ filteredCustomers.length }} pelanggan ditemukan
      </span>
    </div>

    <div
      tabindex="0"
      role="region"
      aria-label="Daftar Pelanggan"
      class="table-wrapper"
    >
      <table class="ppob-table text-sm">
        <thead>
          <tr class="border-b border-default text-left text-xs text-muted">
            <th class="py-2 px-3">
              No
            </th>
            <th class="py-2 px-3">
              Pelanggan
            </th>
            <th class="py-2 px-3">
              Kontak
            </th>
            <th class="py-2 px-3">
              Status
            </th>
            <th class="py-2 px-3">
              Saldo
            </th>
            <th class="py-2 px-3">
              Order
            </th>
            <th class="py-2 px-3">
              Total Belanja
            </th>
            <th class="py-2 px-3">
              Pembelian Terakhir
            </th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-if="paginatedCustomers.length === 0"
          >
            <td
              colspan="8"
              class="py-8 px-3 text-center text-muted"
            >
              Tidak ada pelanggan yang cocok dengan filter.
            </td>
          </tr>
          <tr
            v-for="(c, idx) in paginatedCustomers"
            :key="c.key"
            class="border-b border-default/60"
          >
            <td
              data-label="No"
              class="py-2 px-3 text-muted"
            >
              {{ (page - 1) * pageSize + idx + 1 }}
            </td>
            <td
              data-label="Pelanggan"
              class="py-2 px-3"
            >
              <div class="font-medium">
                {{ displayName(c) }}
              </div>
              <div
                v-if="c.fullName"
                class="text-[11px] text-muted"
              >
                {{ c.email }}
              </div>
            </td>
            <td
              data-label="Kontak"
              class="py-2 px-3 font-mono text-xs"
            >
              {{ c.phoneNumber || '-' }}
            </td>
            <td
              data-label="Status"
              class="py-2 px-3"
            >
              <UBadge
                :color="c.isRegistered ? 'success' : 'neutral'"
                variant="subtle"
                size="xs"
                :icon="c.isRegistered ? 'i-lucide-user-check' : 'i-lucide-user-x'"
              >
                {{ c.isRegistered ? 'Terdaftar' : 'Guest' }}
              </UBadge>
            </td>
            <td
              data-label="Saldo"
              class="py-2 px-3 font-semibold"
            >
              <span v-if="c.isRegistered">{{ formatRupiah(c.balance ?? 0) }}</span>
              <span
                v-else
                class="text-muted"
              >-</span>
            </td>
            <td
              data-label="Order"
              class="py-2 px-3"
            >
              {{ c.totalOrders }}
            </td>
            <td
              data-label="Total Belanja"
              class="py-2 px-3 text-primary font-semibold"
            >
              {{ formatRupiah(c.totalSpent) }}
            </td>
            <td
              data-label="Pembelian Terakhir"
              class="py-2 px-3"
            >
              <template v-if="c.lastOrderAt">
                <div class="font-medium line-clamp-1">
                  {{ c.lastProductName || '-' }}
                </div>
                <div class="text-[11px] text-muted">
                  {{ formatDateTime(c.lastOrderAt) }}
                  <span v-if="c.lastOrderAmount != null"> • {{ formatRupiah(c.lastOrderAmount) }}</span>
                </div>
              </template>
              <span
                v-else
                class="text-muted"
              >Belum ada transaksi</span>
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
        Halaman {{ page }} dari {{ totalPages }} ({{ filteredCustomers.length }} pelanggan)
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
  </UCard>
</template>
