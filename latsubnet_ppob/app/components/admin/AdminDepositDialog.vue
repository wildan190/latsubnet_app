<script setup lang="ts">
import { formatRupiah } from '~/composables/useApi'

const { apiFetch } = useApi()

const dialogRef = ref<HTMLDialogElement | null>(null)
const loading = ref(false)
const form = reactive({
  amount: 100000,
  bank: 'BCA',
  ownerName: ''
})
const ticket = ref<{
  success: boolean
  rc: string
  bank: string
  paymentMethod: string
  accountNo: string
  notes: string
  amount: number
  message: string
} | null>(null)

function open() {
  ticket.value = null
  dialogRef.value?.showModal()
}

async function requestDeposit() {
  loading.value = true
  try {
    ticket.value = await apiFetch('/admin/digiflazz-deposit', {
      method: 'POST',
      body: { ...form }
    })
  } finally {
    loading.value = false
  }
}

defineExpose({ open })
</script>

<template>
  <dialog
    ref="dialogRef"
    aria-labelledby="deposit-dialog-title"
    class="m-auto rounded-xl border border-default bg-default p-6 w-full max-w-md shadow-xl"
  >
    <h1
      id="deposit-dialog-title"
      class="text-lg font-bold mb-1"
    >
      Request Tiket Deposit Digiflazz
    </h1>
    <p class="text-xs text-muted mb-4">
      Buat tiket deposit ke Digiflazz (`POST /v1/deposit`). Transfer sesuai nominal unik &amp; berita acara.
    </p>

    <form
      class="space-y-3"
      @submit.prevent="requestDeposit"
    >
      <div>
        <label
          for="dep-amount"
          class="block text-xs font-medium mb-1"
        >Nominal Deposit (Rp)</label>
        <input
          id="dep-amount"
          v-model.number="form.amount"
          type="number"
          min="10000"
          step="1000"
          required
          class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
        >
      </div>
      <div>
        <label
          for="dep-bank"
          class="block text-xs font-medium mb-1"
        >Bank / Metode Tujuan</label>
        <USelect
          id="dep-bank"
          v-model="form.bank"
          :items="['BCA', 'MANDIRI', 'BRI', 'BNI', 'Flip', 'ShopeePay']"
          size="sm"
          class="w-full"
        />
      </div>
      <div>
        <label
          for="dep-owner"
          class="block text-xs font-medium mb-1"
        >Nama Pemilik Rekening Pengirim</label>
        <input
          id="dep-owner"
          v-model="form.ownerName"
          required
          placeholder="Contoh: John Doe"
          class="w-full rounded-md border border-default px-3 py-1.5 text-sm"
        >
      </div>

      <UAlert
        v-if="ticket"
        :color="ticket.success ? 'success' : 'error'"
        variant="subtle"
        :title="ticket.success ? `${ticket.bank} (${ticket.paymentMethod}): ${ticket.accountNo}` : ticket.message"
        :description="ticket.success ? `Transfer tepat: ${formatRupiah(ticket.amount)} • Berita: ${ticket.notes}` : undefined"
      />

      <div class="flex justify-end gap-2 pt-3">
        <UButton
          type="button"
          variant="outline"
          color="neutral"
          @click="dialogRef?.close()"
        >
          Tutup
        </UButton>
        <UButton
          type="submit"
          color="primary"
          :loading="loading"
        >
          Buat Tiket
        </UButton>
      </div>
    </form>
  </dialog>
</template>
