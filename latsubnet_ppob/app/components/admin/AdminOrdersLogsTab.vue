<script setup lang="ts">
import type { OrderDto, TransactionLogDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

defineProps<{
  mode: 'orders' | 'logs'
  orders: OrderDto[]
  logs: TransactionLogDto[]
}>()

const emit = defineEmits<{
  refresh: []
}>()

const { apiFetch } = useApi()

async function markOrderRefunded(orderCode: string, forceManualMark: boolean) {
  await apiFetch(`/admin/orders/${orderCode}/refund`, {
    method: 'POST',
    body: { forceManualMark }
  })
  emit('refresh')
}
</script>

<template>
  <UCard v-if="mode === 'orders'">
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
  </UCard>

  <UCard v-else>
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
              class="py-2 px-3 text-xs text-muted whitespace-nowrap"
            >
              {{ new Date(l.createdAt).toLocaleString('id-ID') }}
            </td>
            <td
              data-label="Event"
              class="py-2 px-3 font-mono text-xs"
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
</template>
