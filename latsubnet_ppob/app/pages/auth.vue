<script setup lang="ts">
import type { AuthResponseDto, OtpChallengeDto } from '~/composables/useAuth'

const { apiFetch } = useApi()
const { setSession } = useAuth()

const mode = ref<'login' | 'register'>('login')
const fullName = ref('')
const phoneNumber = ref('')
const otpCode = ref('')
const challengeId = ref<string | null>(null)
const resendSeconds = ref(0)
const loading = ref(false)
const errorMsg = ref('')
const infoMsg = ref('')

let resendTimer: ReturnType<typeof setInterval> | undefined

function clearResendTimer() {
  if (resendTimer) {
    clearInterval(resendTimer)
    resendTimer = undefined
  }
  resendSeconds.value = 0
}

function startResendTimer() {
  clearResendTimer()
  resendSeconds.value = 60
  resendTimer = setInterval(() => {
    resendSeconds.value -= 1
    if (resendSeconds.value <= 0) clearResendTimer()
  }, 1000)
}

function switchMode(next: 'login' | 'register') {
  mode.value = next
  errorMsg.value = ''
  infoMsg.value = ''
  challengeId.value = null
  otpCode.value = ''
  clearResendTimer()
}

async function requestOtp() {
  errorMsg.value = ''
  infoMsg.value = ''
  loading.value = true
  try {
    const challenge = await apiFetch<OtpChallengeDto>('/auth/otp/send', {
      method: 'POST',
      body: {
        phoneNumber: phoneNumber.value,
        mode: mode.value,
        fullName: mode.value === 'register' ? fullName.value : null
      }
    })
    challengeId.value = challenge.challengeId
    otpCode.value = ''
    infoMsg.value = challenge.message
    startResendTimer()
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    errorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Autentikasi gagal.'
  } finally {
    loading.value = false
  }
}

async function handleSubmit() {
  if (!challengeId.value) {
    await requestOtp()
    return
  }

  errorMsg.value = ''
  loading.value = true
  try {
    const res = await apiFetch<AuthResponseDto>('/auth/otp/verify', {
      method: 'POST',
      body: { challengeId: challengeId.value, code: otpCode.value }
    })
    setSession(res)
    await navigateTo(res.user.role === 'Admin' ? '/admin' : '/')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    errorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Verifikasi OTP gagal.'
  } finally {
    loading.value = false
  }
}

function changePhoneNumber() {
  challengeId.value = null
  otpCode.value = ''
  infoMsg.value = ''
  errorMsg.value = ''
  clearResendTimer()
}

onUnmounted(clearResendTimer)
</script>

<template>
  <UContainer class="py-10 md:py-16 flex items-center justify-center min-h-[calc(100vh-11rem)]">
    <div class="w-full max-w-md space-y-5">
      <!-- Brand Header -->
      <div class="text-center space-y-2">
        <img
          src="/logo.png"
          alt="Latsubnet PPOB"
          width="48"
          height="48"
          class="inline-block size-12 rounded-2xl shadow-sm"
        >
        <h1 class="text-2xl font-bold tracking-tight">
          {{ mode === 'login' ? 'Masuk dengan WhatsApp' : 'Daftar dengan WhatsApp' }}
        </h1>
        <p class="text-sm text-muted">
          {{ mode === 'login'
            ? 'Kami akan mengirim kode OTP ke nomor WhatsApp Anda.'
            : 'Daftar dengan nama dan nomor WhatsApp. Tidak perlu password atau email.' }}
        </p>
      </div>

      <!-- Main Card -->
      <UCard class="shadow-xl border border-default/80">
        <!-- Segmented Tab Switcher -->
        <div
          role="tablist"
          aria-label="Mode Autentikasi"
          class="grid grid-cols-2 gap-1 rounded-xl bg-elevated p-1 mb-5"
        >
          <button
            type="button"
            role="tab"
            :aria-selected="mode === 'login'"
            class="rounded-lg py-2 text-xs font-semibold transition-all cursor-pointer"
            :class="mode === 'login'
              ? 'bg-default text-primary shadow-sm ring-1 ring-default/60'
              : 'text-muted hover:text-default'"
            @click="switchMode('login')"
          >
            Masuk
          </button>
          <button
            type="button"
            role="tab"
            :aria-selected="mode === 'register'"
            class="rounded-lg py-2 text-xs font-semibold transition-all cursor-pointer"
            :class="mode === 'register'
              ? 'bg-default text-primary shadow-sm ring-1 ring-default/60'
              : 'text-muted hover:text-default'"
            @click="switchMode('register')"
          >
            Daftar Akun
          </button>
        </div>

        <form
          class="space-y-4"
          @submit.prevent="handleSubmit"
        >
          <div v-if="mode === 'register' && !challengeId">
            <label
              for="full-name"
              class="block text-xs font-semibold mb-1.5"
            >Nama Lengkap</label>
            <div class="relative">
              <UIcon
                name="i-lucide-user"
                class="size-4 text-muted absolute left-3 top-2.5 pointer-events-none"
              />
              <input
                id="full-name"
                v-model="fullName"
                name="fullName"
                type="text"
                required
                autocomplete="name"
                enterkeyhint="next"
                placeholder="Nama lengkap Anda"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
              <div class="ppob-error-msg">
                Nama lengkap wajib diisi.
              </div>
            </div>
          </div>

          <div v-if="!challengeId">
            <label
              for="auth-phone"
              class="block text-xs font-semibold mb-1.5"
            >Nomor WhatsApp</label>
            <div class="relative">
              <UIcon
                name="i-lucide-phone"
                class="size-4 text-muted absolute left-3 top-2.5 pointer-events-none"
              />
              <input
                id="auth-phone"
                v-model="phoneNumber"
                name="phoneNumber"
                type="tel"
                required
                autocomplete="tel"
                enterkeyhint="next"
                pattern="(\+?62|0)8[0-9]{7,12}"
                placeholder="081234567890 atau 6281234567890"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
            </div>
            <p class="mt-1 text-[11px] text-muted">
              Gunakan nomor Indonesia dengan awalan 08, 62, atau +62.
            </p>
          </div>

          <div v-if="challengeId">
            <label
              for="auth-otp"
              class="block text-xs font-semibold mb-1.5"
            >Kode OTP</label>
            <div class="relative">
              <UIcon
                name="i-lucide-message-square-key"
                class="size-4 text-muted absolute left-3 top-2.5 pointer-events-none"
              />
              <input
                id="auth-otp"
                v-model="otpCode"
                name="otp"
                type="text"
                inputmode="numeric"
                autocomplete="one-time-code"
                pattern="[0-9]{6}"
                maxlength="6"
                required
                enterkeyhint="done"
                placeholder="Masukkan 6 digit kode"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
            </div>
            <p class="mt-1 text-[11px] text-muted">
              Kode berlaku selama 5 menit. Pastikan nomor WhatsApp Anda benar.
            </p>
          </div>

          <UAlert
            v-if="errorMsg"
            color="error"
            variant="subtle"
            icon="i-lucide-alert-circle"
            :title="errorMsg"
          />

          <UAlert
            v-if="infoMsg"
            color="info"
            variant="subtle"
            icon="i-lucide-message-circle"
            :title="infoMsg"
          />

          <UButton
            type="submit"
            color="primary"
            size="lg"
            block
            :loading="loading"
            :icon="challengeId ? 'i-lucide-shield-check' : 'i-lucide-message-circle'"
          >
            {{ challengeId ? 'Verifikasi dan Masuk' : 'Kirim Kode WhatsApp' }}
          </UButton>

          <div
            v-if="challengeId"
            class="flex items-center justify-between text-xs"
          >
            <button
              type="button"
              class="text-muted hover:text-default underline cursor-pointer"
              @click="changePhoneNumber"
            >
              Ganti nomor
            </button>
            <button
              type="button"
              class="text-primary font-semibold disabled:text-muted disabled:cursor-not-allowed cursor-pointer"
              :disabled="loading || resendSeconds > 0"
              @click="requestOtp"
            >
              {{ resendSeconds > 0 ? `Kirim ulang (${resendSeconds} dtk)` : 'Kirim ulang OTP' }}
            </button>
          </div>
        </form>

        <template #footer>
          <div class="flex items-center justify-between text-xs text-muted">
            <span>Ingin langsung top-up?</span>
            <NuxtLink
              to="/"
              class="text-primary font-semibold hover:underline inline-flex items-center gap-1"
            >
              <span>Lanjut sebagai Guest</span>
              <UIcon
                name="i-lucide-arrow-right"
                class="size-3.5"
              />
            </NuxtLink>
          </div>
        </template>
      </UCard>
    </div>
  </UContainer>
</template>
