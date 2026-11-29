<script setup lang="ts">
import type { OrderDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAuthenticated } = useAuth()

const searchOrderCode = ref('')
const myOrders = ref<OrderDto[]>([])
const loading = ref(false)

onMounted(async () => {
  if (!isAuthenticated.value) return
  loading.value = true
  try {
    myOrders.value = await apiFetch<OrderDto[]>('/orders/my')
  } catch {
    myOrders.value = []
  } finally {
    loading.value = false
  }
})

function searchOrder() {
  const code = searchOrderCode.value.trim()
  if (!code) return
  navigateTo(`/orders/${encodeURIComponent(code)}`)
}
</script>

<template>
  <UContainer class="py-8 space-y-6">
    <div class="space-y-2">
      <h1 class="text-2xl font-bold">
        Lacak Pesanan
      </h1>
      <p class="text-sm text-muted">
        Masukkan kode pesanan Anda (contoh: <code>PPOB-20261129...</code>) untuk melihat status pembayaran dan pengiriman Digiflazz.
      </p>
    </div>

    <form
      class="flex gap-2 max-w-lg"
      @submit.prevent="searchOrder"
    >
      <UInput
        v-model="searchOrderCode"
        placeholder="Masukkan Kode Pesanan..."
        icon="i-lucide-search"
        class="flex-1"
      />
      <UButton
        type="submit"
        color="primary"
      >
        Cek Status
      </UButton>
    </form>

    <UCard v-if="isAuthenticated">
      <template #header>
        <h2 class="font-semibold">
          Riwayat Pesanan Saya
        </h2>
      </template>

      <div
        v-if="loading"
        class="space-y-2"
      >
        <USkeleton
          v-for="i in 3"
          :key="i"
          class="h-12"
        />
      </div>

      <div
        v-else-if="myOrders.length === 0"
        class="text-sm text-muted py-4"
      >
        Belum ada riwayat pesanan.
      </div>

      <div
        v-else
        tabindex="0"
        role="region"
        aria-label="Riwayat Pesanan"
        class="table-wrapper"
      >
        <table class="ppob-table text-sm">
          <thead>
            <tr class="border-b border-default text-left text-xs text-muted">
              <th class="py-2 px-3">
                Kode Order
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
                Pembayaran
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
              v-for="o in myOrders"
              :key="o.id"
              class="border-b border-default/60"
            >
              <td
                data-label="Kode Order"
                class="py-2.5 px-3 font-mono text-xs"
              >
                {{ o.orderCode }}
              </td>
              <td
                data-label="Produk"
                class="py-2.5 px-3"
              >
                {{ o.productName }}
              </td>
              <td
                data-label="Tujuan"
                class="py-2.5 px-3 font-mono text-xs"
              >
                {{ o.customerNo }}
              </td>
              <td
                data-label="Total"
                class="py-2.5 px-3 font-semibold"
              >
                {{ formatRupiah(o.amount) }}
              </td>
              <td
                data-label="Pembayaran"
                class="py-2.5 px-3"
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
                class="py-2.5 px-3"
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
                class="py-2.5 px-3"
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
  </UContainer>
</template>
