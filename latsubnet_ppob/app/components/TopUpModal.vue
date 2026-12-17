<script setup lang="ts">
import type { WalletSummaryDto, WalletTransactionDto, WebhookConfigDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

declare global {
  interface Window {
    snap?: {
      pay: (
        snapToken: string,
        options?: {
          onSuccess?: () => void
          onPending?: () => void
          onError?: () => void
          onClose?: () => void
        }
      ) => void
    }
  }
}

const { apiFetch } = useApi()
const { isAuthenticated, refreshProfile } = useAuth()
const { isOpen, closeModal } = useTopUpModal()

const dialogRef = ref<HTMLDialogElement | null>(null)
const loading = ref(false)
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
  { code: 'QRIS', label: 'QRIS', icon: 'i-lucide-qr-code' },
  { code: 'BCA_VA', label: 'BCA VA', icon: 'i-lucide-landmark' },
  { code: 'BNI_VA', label: 'BNI VA', icon: 'i-lucide-landmark' },
  { code: 'BRI_VA', label: 'BRI VA', icon: 'i-lucide-landmark' },
  { code: 'GOPAY', label: 'GoPay', icon: 'i-lucide-wallet' },
  { code: 'SHOPEEPAY', label: 'ShopeePay', icon: 'i-lucide-wallet' }
]

async function loadWallet() {
  if (!isAuthenticated.value) return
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

watch(isOpen, (open) => {
  if (!import.meta.client) return
  if (open) {
    errorMsg.value = ''
    successMsg.value = ''
    dialogRef.value?.showModal()
    loadWallet()
  } else {
    dialogRef.value?.close()
  }
})

function handleDialogClose() {
  closeModal()
}

function loadSnapScript(): Promise<void> {
  if (!import.meta.client) return Promise.resolve()
  if (window.snap) return Promise.resolve()

  const clientKey = webhookConfig.value?.midtransClientKey || ''
  const isProd = !!webhookConfig.value?.midtransIsProduction
  const src = isProd
    ? 'https://app.midtrans.com/snap/snap.js'
    : 'https://app.sandbox.midtrans.com/snap/snap.js'

  return new Promise((resolve, reject) => {
    const existing = document.querySelector<HTMLScriptElement>('script[data-midtrans-snap="1"]')
    if (existing) {
      if (window.snap) {
        resolve()
        return
      }
      existing.addEventListener('load', () => resolve(), { once: true })
      existing.addEventListener('error', () => reject(new Error('Gagal memuat Midtrans Snap.')), { once: true })
      return
    }

    const script = document.createElement('script')
    script.src = src
    script.setAttribute('data-client-key', clientKey)
    script.setAttribute('data-midtrans-snap', '1')
    script.onload = () => resolve()
    script.onerror = () => reject(new Error('Gagal memuat Midtrans Snap.'))
    document.head.appendChild(script)
  })
}

async function openSnapPopup(snapToken: string, fallbackRedirectUrl?: string | null) {
  try {
    await loadSnapScript()
    if (!window.snap) throw new Error('Snap belum siap.')

    // Tutup native <dialog> top-layer agar popup Midtrans Snap tampil di atas & bisa diklik
    closeModal()

    window.snap.pay(snapToken, {
      onSuccess: async () => {
        await refreshProfile()
        await navigateTo('/')
      },
      onPending: async () => {
        await refreshProfile()
        await navigateTo('/')
      },
      onError: async () => {
        await navigateTo('/')
      },
      onClose: async () => {
        await refreshProfile()
        await navigateTo('/')
      }
    })
  } catch {
    if (fallbackRedirectUrl && import.meta.client) {
      window.location.href = fallbackRedirectUrl
    }
  }
}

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

    if (!webhookConfig.value?.midtransUseSandboxSimulator && res.midtransSnapToken && import.meta.client) {
      await openSnapPopup(res.midtransSnapToken, res.midtransRedirectUrl)
    }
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
  <dialog
    ref="dialogRef"
    aria-labelledby="topup-dialog-title"
    class="m-auto rounded-2xl border border-default bg-default p-6 w-full max-w-lg shadow-2xl max-h-[90vh] overflow-y-auto"
    @close="handleDialogClose"
  >
    <div class="flex items-start justify-between gap-3 mb-4">
      <div>
        <h2
          id="topup-dialog-title"
          class="text-lg font-bold flex items-center gap-2"
        >
          <UIcon
            name="i-lucide-wallet"
            class="size-5 text-primary"
          />
          <span>Top-Up Saldo Akun</span>
        </h2>
        <p class="text-xs text-muted mt-0.5">
          Saldo saat ini: <strong class="text-primary">{{ formatRupiah(wallet?.balance ?? 0) }}</strong>
        </p>
      </div>
      <UButton
        type="button"
        variant="ghost"
        color="neutral"
        size="xs"
        icon="i-lucide-x"
        aria-label="Tutup"
        @click="closeModal"
      />
    </div>

    <form
      class="space-y-4"
      @submit.prevent="createTopUp"
    >
      <div>
        <span class="block text-xs font-medium mb-2">Nominal Cepat</span>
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
          for="modal-topup-amount"
          class="block text-xs font-medium mb-1"
        >Nominal Top-Up (Minimal Rp 10.000)</label>
        <input
          id="modal-topup-amount"
          v-model.number="amount"
          type="number"
          min="10000"
          step="1000"
          required
          class="w-full rounded-md border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary"
        >
      </div>

      <div>
        <span class="block text-xs font-medium mb-2">Metode Pembayaran (Midtrans)</span>
        <div class="grid grid-cols-3 gap-2">
          <button
            v-for="pm in paymentMethods"
            :key="pm.code"
            type="button"
            class="flex items-center gap-1.5 rounded-lg border px-2.5 py-2 text-xs font-medium text-left cursor-pointer transition-colors"
            :class="paymentMethod === pm.code
              ? 'border-primary bg-primary/10 text-primary'
              : 'border-default hover:border-primary/40'"
            @click="paymentMethod = pm.code"
          >
            <UIcon
              :name="pm.icon"
              class="size-3.5 shrink-0"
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
          v-if="activeTopup.midtransSnapToken && !webhookConfig?.midtransUseSandboxSimulator"
          type="button"
          size="xs"
          color="primary"
          icon="i-lucide-credit-card"
          @click="openSnapPopup(activeTopup.midtransSnapToken, activeTopup.midtransRedirectUrl)"
        >
          Bayar Sekarang (Popup)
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

    <!-- Recent Mutations -->
    <div
      v-if="wallet?.transactions.length"
      class="mt-5 pt-4 border-t border-default space-y-2"
    >
      <div class="flex items-center justify-between text-xs font-semibold">
        <span>Mutasi Saldo Terbaru</span>
        <span class="text-muted">{{ wallet.transactions.length }} transaksi</span>
      </div>
      <div class="space-y-1.5 max-h-44 overflow-y-auto pr-1">
        <div
          v-for="tx in wallet.transactions.slice(0, 6)"
          :key="tx.id"
          class="rounded-md border border-default px-2.5 py-2 flex items-center justify-between gap-2 text-xs"
        >
          <div class="min-w-0">
            <div class="flex items-center gap-1.5">
              <UBadge
                :color="tx.type === 'TopUp' ? 'success' : tx.type === 'Refund' ? 'info' : 'neutral'"
                variant="subtle"
                size="xs"
              >
                {{ tx.type }}
              </UBadge>
              <span class="font-medium truncate">{{ tx.description }}</span>
            </div>
            <div class="text-[10px] text-muted mt-0.5">
              {{ tx.referenceCode }} • {{ tx.status }}
            </div>
          </div>
          <div class="flex items-center gap-1.5 shrink-0">
            <span
              class="font-bold"
              :class="tx.amount >= 0 ? 'text-success' : 'text-error'"
            >
              {{ tx.amount >= 0 ? '+' : '' }}{{ formatRupiah(tx.amount) }}
            </span>
            <UButton
              v-if="tx.type === 'TopUp' && tx.status === 'Pending' && tx.midtransSnapToken && !webhookConfig?.midtransUseSandboxSimulator"
              type="button"
              size="xs"
              color="primary"
              variant="outline"
              icon="i-lucide-credit-card"
              @click="openSnapPopup(tx.midtransSnapToken, tx.midtransRedirectUrl)"
            >
              Bayar
            </UButton>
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
    </div>
  </dialog>
</template>
