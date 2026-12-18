<script setup lang="ts">
import type { OrderDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAuthenticated } = useAuth()

const searchOrderCode = ref('')
const myOrders = ref<OrderDto[]>([])
const loading = ref(false)
const copiedSnId = ref('')

async function copySn(id: string, sn: string) {
  if (!import.meta.client) return
  await navigator.clipboard.writeText(sn)
  copiedSnId.value = id
  setTimeout(() => {
    copiedSnId.value = ''
  }, 2000)
}

async function loadMyOrders() {
  if (!isAuthenticated.value) return
  loading.value = true
  try {
    myOrders.value = await apiFetch<OrderDto[]>('/orders/my')
  } catch {
    myOrders.value = []
  } finally {
    loading.value = false
  }
}

onMounted(loadMyOrders)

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

    <ClientOnly>
      <UCard v-if="isAuthenticated">
        <template #header>
          <div class="flex items-center justify-between">
            <h2 class="font-semibold">
              Riwayat Transaksi Saya
            </h2>
            <UButton
              size="xs"
              variant="ghost"
              icon="i-lucide-refresh-cw"
              :loading="loading"
              @click="loadMyOrders"
            >
              Refresh
            </UButton>
          </div>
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
          Belum ada riwayat transaksi.
        </div>

        <div
          v-else
          tabindex="0"
          role="region"
          aria-label="Riwayat Transaksi"
          class="table-wrapper"
        >
          <table class="ppob-table text-sm">
            <thead>
              <tr class="border-b border-default text-left text-xs text-muted">
                <th class="py-2 px-3">
                  Tanggal &amp; Kode
                </th>
                <th class="py-2 px-3">
                  Produk
                </th>
                <th class="py-2 px-3">
                  Tujuan
                </th>
                <th class="py-2 px-3">
                  Token / SN / Kode
                </th>
                <th class="py-2 px-3">
                  Total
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
                v-for="o in myOrders"
                :key="o.id"
                class="border-b border-default/60"
              >
                <td
                  data-label="Tanggal & Kode"
                  class="py-2.5 px-3"
                >
                  <div class="font-mono text-xs font-medium">
                    {{ o.orderCode }}
                  </div>
                  <div class="text-[11px] text-muted">
                    {{ new Date(o.createdAt).toLocaleString('id-ID') }}
                  </div>
                </td>
                <td
                  data-label="Produk"
                  class="py-2.5 px-3 font-medium"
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
                  data-label="Token / SN / Kode"
                  class="py-2.5 px-3"
                >
                  <div
                    v-if="o.digiflazzSn"
                    class="flex items-center gap-1.5"
                  >
                    <code class="font-mono text-xs font-semibold text-success break-all">{{ o.digiflazzSn }}</code>
                    <UButton
                      size="xs"
                      variant="ghost"
                      color="neutral"
                      :icon="copiedSnId === o.id ? 'i-lucide-check' : 'i-lucide-copy'"
                      aria-label="Salin Token atau SN"
                      @click="copySn(o.id, o.digiflazzSn)"
                    />
                  </div>
                  <span
                    v-else
                    class="text-xs text-muted"
                  >-</span>
                </td>
                <td
                  data-label="Total"
                  class="py-2.5 px-3 font-semibold"
                >
                  {{ formatRupiah(o.amount) }}
                </td>
                <td
                  data-label="Status"
                  class="py-2.5 px-3"
                >
                  <div class="flex flex-col gap-1">
                    <div class="flex flex-wrap gap-1">
                      <UBadge
                        :color="o.paymentStatus === 'Paid' ? 'success' : o.paymentStatus === 'Refunded' ? 'info' : o.paymentStatus === 'Failed' ? 'error' : 'warning'"
                        variant="subtle"
                        size="xs"
                      >
                        {{ o.paymentStatus }}
                      </UBadge>
                      <UBadge
                        :color="o.digiflazzStatus === 'Success' ? 'success' : o.digiflazzStatus === 'Failed' ? 'error' : 'neutral'"
                        variant="subtle"
                        size="xs"
                      >
                        {{ o.digiflazzStatus }}
                      </UBadge>
                    </div>
                    <p
                      v-if="o.digiflazzStatus === 'Failed' && o.digiflazzMessage"
                      class="text-[11px] text-error line-clamp-2"
                      :title="o.digiflazzMessage"
                    >
                      {{ o.digiflazzMessage }}
                    </p>
                  </div>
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

      <UAlert
        v-else
        color="info"
        variant="subtle"
        icon="i-lucide-history"
        title="Masuk untuk Melihat Semua Riwayat Transaksi"
        description="Dengan masuk ke akun, seluruh pembelian pulsa, token PLN, dan top-up game beserta SN/Token-nya akan tersimpan di halaman ini."
      />
    </ClientOnly>
  </UContainer>
</template>
