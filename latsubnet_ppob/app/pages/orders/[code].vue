<script setup lang="ts">
import type { OrderDto, WebhookConfigDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const route = useRoute()
const { apiFetch } = useApi()
const { payWithPopup } = useMidtransSnap()

const order = ref<OrderDto | null>(null)
const webhookConfig = ref<WebhookConfigDto | null>(null)
const loading = ref(true)
const errorMsg = ref('')
const simLoading = ref(false)
const copiedSn = ref(false)

async function copySn(sn: string) {
  if (!import.meta.client) return
  await navigator.clipboard.writeText(sn)
  copiedSn.value = true
  setTimeout(() => {
    copiedSn.value = false
  }, 2000)
}

async function loadOrder() {
  const code = String(route.params.code)
  try {
    const [ord, wh] = await Promise.all([
      apiFetch<OrderDto>(`/orders/${encodeURIComponent(code)}`),
      apiFetch<WebhookConfigDto>('/webhooks/config').catch(() => null)
    ])
    order.value = ord
    webhookConfig.value = wh
  } catch {
    errorMsg.value = 'Pesanan tidak ditemukan.'
  } finally {
    loading.value = false
  }
}

onMounted(loadOrder)

async function simulateMidtransPay() {
  if (!order.value) return
  simLoading.value = true
  try {
    order.value = await apiFetch<OrderDto>('/webhooks/simulate/midtrans', {
      method: 'POST',
      body: { orderCode: order.value.orderCode, status: 'settlement' }
    })
  } finally {
    simLoading.value = false
  }
}

async function simulateDigiflazzCallback(status: 'Sukses' | 'Gagal') {
  if (!order.value) return
  simLoading.value = true
  try {
    order.value = await apiFetch<OrderDto>('/webhooks/simulate/digiflazz', {
      method: 'POST',
      body: { orderCode: order.value.orderCode, status }
    })
  } finally {
    simLoading.value = false
  }
}

async function checkDigiflazzStatus() {
  if (!order.value) return
  simLoading.value = true
  try {
    order.value = await apiFetch<OrderDto>(`/orders/${order.value.orderCode}/check-status`, {
      method: 'POST'
    })
  } finally {
    simLoading.value = false
  }
}
</script>

<template>
  <UContainer class="py-8 max-w-3xl space-y-6">
    <div class="flex items-center justify-between">
      <UButton
        to="/orders"
        variant="ghost"
        color="neutral"
        icon="i-lucide-arrow-left"
        size="sm"
      >
        Kembali
      </UButton>
      <UButton
        variant="outline"
        color="neutral"
        icon="i-lucide-refresh-cw"
        size="sm"
        @click="loadOrder"
      >
        Refresh Status
      </UButton>
    </div>

    <div
      v-if="loading"
      class="space-y-4"
    >
      <USkeleton class="h-48 rounded-xl" />
      <USkeleton class="h-40 rounded-xl" />
    </div>

    <UAlert
      v-else-if="errorMsg"
      color="error"
      variant="subtle"
      :title="errorMsg"
    />

    <template v-else-if="order">
      <UCard>
        <template #header>
          <div class="flex flex-wrap items-center justify-between gap-2">
            <div>
              <div class="text-xs text-muted">
                Kode Pesanan
              </div>
              <h1 class="text-lg font-bold font-mono">
                {{ order.orderCode }}
              </h1>
            </div>
            <div class="flex gap-2">
              <UBadge
                :color="order.paymentStatus === 'Paid' ? 'success' : order.paymentStatus === 'Refunded' ? 'info' : order.paymentStatus === 'Failed' || order.paymentStatus === 'Expired' ? 'error' : 'warning'"
                variant="subtle"
              >
                Bayar: {{ order.paymentStatus }}
              </UBadge>
              <UBadge
                :color="order.digiflazzStatus === 'Success' ? 'success' : order.digiflazzStatus === 'Failed' || order.digiflazzStatus === 'Cancelled' ? 'error' : 'primary'"
                variant="subtle"
              >
                Digiflazz: {{ order.digiflazzStatus }}
              </UBadge>
            </div>
          </div>
        </template>

        <UAlert
          v-if="order.digiflazzStatus === 'Failed'"
          class="mb-4"
          color="error"
          variant="subtle"
          icon="i-lucide-alert-octagon"
          title="Alasan Transaksi Gagal"
          :description="order.digiflazzMessage || 'Transaksi ditolak oleh provider (Digiflazz).'"
        />

        <dl class="grid grid-cols-1 sm:grid-cols-2 gap-4 text-sm">
          <div>
            <dt class="text-xs text-muted">
              Produk
            </dt>
            <dd class="font-semibold">
              {{ order.productName }} ({{ order.buyerSkuCode }})
            </dd>
          </div>
          <div>
            <dt class="text-xs text-muted">
              ID Tujuan / Nomor
            </dt>
            <dd class="font-mono font-semibold">
              {{ order.customerNo }}
            </dd>
          </div>
          <div>
            <dt class="text-xs text-muted">
              Metode Pembayaran
            </dt>
            <dd>{{ order.paymentMethod }} ({{ order.paymentGateway }})</dd>
          </div>
          <div v-if="order.discountAmount > 0" class="sm:col-span-2 rounded-lg bg-elevated p-3 flex items-center justify-between gap-2">
            <dt class="text-xs text-muted">
              Diskon Voucher{{ order.voucherCode ? ` (${order.voucherCode})` : '' }}
            </dt>
            <dd class="font-bold text-success">
              -{{ formatRupiah(order.discountAmount) }}
            </dd>
          </div>
          <div>
            <dt class="text-xs text-muted">
              Total Bayar
            </dt>
            <dd class="font-bold text-primary text-base">
              {{ formatRupiah(order.amount) }}
            </dd>
          </div>
          <div
            v-if="order.digiflazzSn"
            class="sm:col-span-2 rounded-lg bg-elevated p-3.5 flex items-start justify-between gap-3"
          >
            <div class="min-w-0">
              <dt class="text-xs text-muted">
                Token PLN / Kode Voucher / Serial Number (SN)
              </dt>
              <dd class="font-mono font-bold text-success mt-1 break-all text-base">
                {{ order.digiflazzSn }}
              </dd>
              <p class="text-[11px] text-muted mt-1">
                Untuk Token PLN: masukkan 20 digit token di atas ke meteran. Untuk Top-Up Game langsung: item otomatis masuk ke ID akun dan kode di atas adalah nomor referensi resmi.
              </p>
            </div>
            <UButton
              size="xs"
              variant="outline"
              color="neutral"
              :icon="copiedSn ? 'i-lucide-check' : 'i-lucide-copy'"
              class="shrink-0"
              @click="copySn(order.digiflazzSn)"
            >
              {{ copiedSn ? 'Tersalin' : 'Salin' }}
            </UButton>
          </div>
          <div
            v-if="order.digiflazzMessage"
            class="sm:col-span-2"
          >
            <dt class="text-xs text-muted">
              Pesan Provider
            </dt>
            <dd class="text-sm">
              {{ order.digiflazzMessage }}
            </dd>
          </div>
        </dl>

        <UAlert
          v-if="order.paymentStatus === 'Refunded'"
          class="mt-4"
          color="info"
          variant="subtle"
          icon="i-lucide-shield-check"
          :title="order.userId ? 'Dana Anda Aman — Otomatis Dikembalikan ke Saldo Akun' : 'Dana Anda Aman — Otomatis Di-refund via Midtrans'"
          :description="order.userId
            ? `Karena transaksi gagal diproses oleh provider, dana sebesar ${formatRupiah(order.amount)} telah dikembalikan ke Saldo Akun Anda dan dapat langsung digunakan kembali.`
            : `Karena transaksi gagal diproses oleh provider, pengembalian dana sebesar ${formatRupiah(order.amount)} telah diproses ke metode pembayaran asal.`"
        />

        <UAlert
          v-else-if="order.paymentStatus === 'RefundPending'"
          class="mt-4"
          color="warning"
          variant="subtle"
          icon="i-lucide-clock"
          title="Menunggu Pengembalian Dana (Refund)"
          :description="`Transaksi gagal diproses. Pengembalian dana sebesar ${formatRupiah(order.amount)} sedang diproses oleh tim admin untuk kanal ${order.paymentMethod}.`"
        />

        <!-- Payment & Sandbox Simulator Actions -->
        <template #footer>
          <div class="flex flex-wrap items-center gap-3">
            <UButton
              v-if="order.paymentStatus === 'Pending' && order.midtransSnapToken && !webhookConfig?.midtransUseSandboxSimulator"
              color="primary"
              icon="i-lucide-credit-card"
              @click="payWithPopup(order.midtransSnapToken, webhookConfig, order.midtransRedirectUrl, loadOrder)"
            >
              Bayar Sekarang (Popup Midtrans)
            </UButton>

            <UButton
              v-if="order.paymentStatus === 'Pending' && webhookConfig?.midtransUseSandboxSimulator"
              color="success"
              icon="i-lucide-check-circle"
              :loading="simLoading"
              @click="simulateMidtransPay"
            >
              Simulasi Bayar Sukses (Midtrans Dummy)
            </UButton>

            <UButton
              v-if="order.paymentStatus === 'Paid' && (order.digiflazzStatus === 'Pending' || order.digiflazzStatus === 'Processing')"
              color="primary"
              variant="outline"
              icon="i-lucide-activity"
              :loading="simLoading"
              @click="checkDigiflazzStatus"
            >
              Cek Status ke Digiflazz
            </UButton>

            <template v-if="order.paymentStatus === 'Paid' && order.digiflazzStatus === 'Processing' && webhookConfig?.digiflazzUseSandboxSimulator">
              <UButton
                color="success"
                variant="outline"
                icon="i-lucide-zap"
                :loading="simLoading"
                @click="simulateDigiflazzCallback('Sukses')"
              >
                Simulasi Webhook Digiflazz: Sukses
              </UButton>
              <UButton
                color="error"
                variant="outline"
                icon="i-lucide-x-circle"
                :loading="simLoading"
                @click="simulateDigiflazzCallback('Gagal')"
              >
                Simulasi Webhook Digiflazz: Gagal
              </UButton>
            </template>
          </div>
        </template>
      </UCard>

      <!-- Transaction Logs Timeline -->
      <UCard>
        <template #header>
          <h2 class="font-semibold">
            Log Transaksi &amp; Webhook
          </h2>
        </template>

        <div
          v-if="!order.logs || order.logs.length === 0"
          class="text-sm text-muted"
        >
          Belum ada log transaksi.
        </div>

        <ul
          v-else
          class="space-y-3"
        >
          <li
            v-for="log in order.logs"
            :key="log.id"
            class="border-l-2 border-primary/50 pl-3 py-1 text-sm space-y-0.5"
          >
            <div class="flex items-center justify-between gap-2">
              <span class="font-semibold">{{ log.eventType }} <span class="text-xs font-normal text-muted">({{ log.source }})</span></span>
              <UBadge
                size="xs"
                variant="subtle"
                color="neutral"
              >
                {{ log.status }}
              </UBadge>
            </div>
            <p class="text-muted text-xs">
              {{ log.message }}
            </p>
            <details
              v-if="log.payloadJson"
              class="text-[11px] text-muted"
            >
              <summary class="cursor-pointer text-primary hover:underline">
                Lihat Payload Respons
              </summary>
              <pre class="mt-1 rounded bg-elevated p-2 overflow-x-auto text-[10px] font-mono">{{ log.payloadJson }}</pre>
            </details>
            <div class="text-[11px] text-muted">
              {{ new Date(log.createdAt).toLocaleString('id-ID') }}
            </div>
          </li>
        </ul>
      </UCard>
    </template>
  </UContainer>
</template>
