<script setup lang="ts">
import type { WalletSummaryDto, WalletTransactionDto, WebhookConfigDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAuthenticated, refreshProfile } = useAuth()

const loading = ref(true)
const submitting = ref(false)
const simLoading = ref(false)
const errorMsg = ref('')
const successMsg = ref('')

const wallet = ref<WalletSummaryDto | null>(null)
const webhookConfig = ref<WebhookConfigDto | null>(null)
const activeTopup = ref<WalletTransactionDto | null>(null)

const amount = ref(50000)
const paymentMethod = ref('QRIS')

const presetAmounts = [20000, 50000, 100000, 250000, 500000]
const paymentMethods = [
  { code: 'QRIS', label: 'QRIS (Semua E-Wallet & Bank)', icon: 'i-lucide-qr-code' },
  { code: 'BCA_VA', label: 'BCA Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'BNI_VA', label: 'BNI Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'BRI_VA', label: 'BRI Virtual Account', icon: 'i-lucide-landmark' },
  { code: 'GOPAY', label: 'GoPay', icon: 'i-lucide-wallet' },
  { code: 'SHOPEEPAY', label: 'ShopeePay', icon: 'i-lucide-wallet' }
]

async function loadWallet() {
  if (!isAuthenticated.value) {
    loading.value = false
    return
  }

  loading.value = true
  try {
    const [summary, wh] = await Promise.all([
      apiFetch<WalletSummaryDto>('/wallet'),
      apiFetch<WebhookConfigDto>('/webhooks/config').catch(() => null)
    ])
    wallet.value = summary
    webhookConfig.value = wh
    await refreshProfile()
  } catch (err: unknown) {
    errorMsg.value = err instanceof Error ? err.message : 'Gagal memuat data saldo.'
  } finally {
    loading.value = false
  }
}

onMounted(loadWallet)

async function createTopUp() {
  errorMsg.value = ''
  successMsg.value = ''
  submitting.value = true
  try {
    const res = await apiFetch<WalletTransactionDto>('/wallet/topup', {
      method: 'POST',
      body: {
        amount: amount.value,
        paymentMethod: paymentMethod.value
      }
    })
    activeTopup.value = res
    await loadWallet()
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    errorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal membuat tagihan top-up.'
  } finally {
    submitting.value = false
  }
}

async function simulateTopUpSuccess(refCode: string) {
  simLoading.value = true
  errorMsg.value = ''
  try {
    await apiFetch('/webhooks/simulate/midtrans', {
      method: 'POST',
      body: { orderCode: refCode, status: 'settlement' }
    })
    successMsg.value = `Top-Up ${refCode} berhasil! Saldo akun sudah bertambah.`
    activeTopup.value = null
    await loadWallet()
  } finally {
    simLoading.value = false
  }
}
</script>

<template>
  <UContainer class="py-8 max-w-4xl space-y-6">
    <ClientOnly>
      <template #fallback>
        <USkeleton class="h-40 rounded-xl" />
      </template>

      <div
        v-if="!isAuthenticated"
        class="max-w-md mx-auto space-y-4"
      >
        <UAlert
          color="warning"
          variant="subtle"
          icon="i-lucide-lock"
          title="Login Diperlukan"
          description="Silakan masuk ke akun Anda terlebih dahulu untuk melakukan top-up dan melihat riwayat saldo."
        />
        <UButton
          to="/auth"
          color="primary"
          block
        >
          Masuk / Daftar
        </UButton>
      </div>

      <template v-else>
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 class="text-2xl font-bold">
              Saldo &amp; Top-Up Akun
            </h1>
            <p class="text-sm text-muted">
              Isi saldo via Midtrans untuk belanja produk PPOB lebih cepat. Jika transaksi gagal, dana otomatis kembali ke saldo Anda.
            </p>
          </div>
          <UButton
            to="/"
            variant="outline"
            color="neutral"
            icon="i-lucide-shopping-bag"
          >
            Belanja Produk
          </UButton>
        </div>

        <div class="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
          <!-- Left: Balance & Top-Up Form -->
          <div class="lg:col-span-5 space-y-4">
            <UCard>
              <div class="text-xs text-muted">
                Saldo Akun Tersedia
              </div>
              <div class="text-3xl font-bold text-primary mt-1">
                {{ formatRupiah(wallet?.balance ?? 0) }}
              </div>
              <div class="text-xs text-muted mt-2 flex items-center gap-1.5">
                <UIcon
                  name="i-lucide-shield-check"
                  class="size-4 text-success"
                />
                <span>Dilindungi DB Transaction &amp; Refund Otomatis</span>
              </div>
            </UCard>

            <UCard>
              <template #header>
                <h2 class="text-base font-semibold">
                  Top-Up Saldo (Midtrans)
                </h2>
              </template>

              <form
                class="space-y-4"
                @submit.prevent="createTopUp"
              >
                <div>
                  <span class="block text-xs font-medium mb-2">Pilih Nominal Cepat</span>
                  <div class="grid grid-cols-3 gap-2">
                    <UButton
                      v-for="preset in presetAmounts"
                      :key="preset"
                      type="button"
                      size="xs"
                      :variant="amount === preset ? 'solid' : 'outline'"
                      :color="amount === preset ? 'primary' : 'neutral'"
                      @click="amount = preset"
                    >
                      {{ formatRupiah(preset) }}
                    </UButton>
                  </div>
                </div>

                <div>
                  <label
                    for="topup-amount"
                    class="block text-xs font-medium mb-1"
                  >Nominal Top-Up (Minimal Rp 10.000)</label>
                  <input
                    id="topup-amount"
                    v-model.number="amount"
                    type="number"
                    min="10000"
                    step="1000"
                    required
                    class="w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
                  >
                </div>

                <div>
                  <span class="block text-xs font-medium mb-2">Metode Pembayaran</span>
                  <div class="grid grid-cols-2 gap-2">
                    <button
                      v-for="pm in paymentMethods"
                      :key="pm.code"
                      type="button"
                      class="flex items-center gap-2 rounded-lg border px-2.5 py-2 text-xs font-medium text-left cursor-pointer transition-colors"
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
                  v-if="errorMsg"
                  color="error"
                  variant="subtle"
                  :title="errorMsg"
                />

                <UAlert
                  v-if="successMsg"
                  color="success"
                  variant="subtle"
                  :title="successMsg"
                />

                <UButton
                  type="submit"
                  color="primary"
                  block
                  :loading="submitting"
                  icon="i-lucide-plus-circle"
                >
                  Buat Tagihan Top-Up ({{ formatRupiah(amount || 0) }})
                </UButton>
              </form>

              <div
                v-if="activeTopup"
                class="mt-4 rounded-lg border border-primary/40 bg-primary/5 p-3 space-y-2 text-xs"
              >
                <div class="font-semibold">
                  Tagihan Siap Dibayar: <code class="text-primary">{{ activeTopup.referenceCode }}</code>
                </div>
                <div class="flex flex-wrap gap-2">
                  <UButton
                    v-if="activeTopup.midtransRedirectUrl && !webhookConfig?.midtransUseSandboxSimulator"
                    :to="activeTopup.midtransRedirectUrl"
                    target="_blank"
                    size="xs"
                    color="primary"
                    icon="i-lucide-external-link"
                  >
                    Bayar via Midtrans
                  </UButton>
                  <UButton
                    v-if="webhookConfig?.midtransUseSandboxSimulator"
                    size="xs"
                    color="success"
                    :loading="simLoading"
                    icon="i-lucide-check-circle"
                    @click="simulateTopUpSuccess(activeTopup.referenceCode)"
                  >
                    Simulasi Bayar Sukses
                  </UButton>
                </div>
              </div>
            </UCard>
          </div>

          <!-- Right: Mutation History -->
          <div class="lg:col-span-7">
            <UCard>
              <template #header>
                <div class="flex items-center justify-between">
                  <h2 class="text-base font-semibold">
                    Riwayat Mutasi Saldo
                  </h2>
                  <UButton
                    size="xs"
                    variant="ghost"
                    icon="i-lucide-refresh-cw"
                    :loading="loading"
                    @click="loadWallet"
                  >
                    Refresh
                  </UButton>
                </div>
              </template>

              <div
                v-if="loading"
                class="space-y-2"
              >
                <USkeleton class="h-12 rounded-md" />
                <USkeleton class="h-12 rounded-md" />
              </div>

              <div
                v-else-if="!wallet?.transactions.length"
                class="text-sm text-muted py-10 text-center"
              >
                Belum ada mutasi saldo.
              </div>

              <div
                v-else
                class="space-y-2.5"
              >
                <div
                  v-for="tx in wallet.transactions"
                  :key="tx.id"
                  class="rounded-lg border border-default p-3 flex flex-wrap items-center justify-between gap-3 text-xs"
                >
                  <div class="space-y-1 min-w-0">
                    <div class="flex items-center gap-2">
                      <UBadge
                        :color="tx.type === 'TopUp' ? 'success' : tx.type === 'Refund' ? 'info' : 'neutral'"
                        variant="subtle"
                        size="xs"
                      >
                        {{ tx.type }}
                      </UBadge>
                      <span class="font-mono text-muted">{{ tx.referenceCode }}</span>
                      <UBadge
                        :color="tx.status === 'Success' ? 'success' : tx.status === 'Pending' ? 'warning' : 'error'"
                        variant="subtle"
                        size="xs"
                      >
                        {{ tx.status }}
                      </UBadge>
                    </div>
                    <div class="font-medium text-sm truncate">
                      {{ tx.description }}
                    </div>
                    <div class="text-[11px] text-muted">
                      {{ new Date(tx.createdAt).toLocaleString('id-ID') }} • Saldo Akhir: {{ formatRupiah(tx.balanceAfter) }}
                    </div>
                  </div>

                  <div class="flex items-center gap-2 shrink-0">
                    <span
                      class="text-sm font-bold"
                      :class="tx.amount >= 0 ? 'text-success' : 'text-error'"
                    >
                      {{ tx.amount >= 0 ? '+' : '' }}{{ formatRupiah(tx.amount) }}
                    </span>
                    <UButton
                      v-if="tx.type === 'TopUp' && tx.status === 'Pending' && webhookConfig?.midtransUseSandboxSimulator"
                      size="xs"
                      color="success"
                      variant="outline"
                      :loading="simLoading"
                      @click="simulateTopUpSuccess(tx.referenceCode)"
                    >
                      Simulasi Bayar
                    </UButton>
                  </div>
                </div>
              </div>
            </UCard>
          </div>
        </div>
      </template>
    </ClientOnly>
  </UContainer>
</template>
