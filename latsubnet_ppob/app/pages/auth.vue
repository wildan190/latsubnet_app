<script setup lang="ts">
import type { AuthResponseDto, OtpChallengeDto } from '~/composables/useAuth'
import { supportedWhatsAppCountries, toInternationalWhatsAppNumber } from '~/utils/whatsappPhone'

const { apiFetch } = useApi()
const { setSession } = useAuth()

const mode = ref<'login' | 'register'>('login')
const fullName = ref('')
const phoneCountryCode = ref('62')
const phoneNumber = ref('')
const otpCode = ref('')
const challengeId = ref<string | null>(null)
const adminPasswordMode = ref(false)
const adminEmail = ref('admin@latsubnet.id')
const adminPassword = ref('')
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
  adminPasswordMode.value = false
  errorMsg.value = ''
  infoMsg.value = ''
  challengeId.value = null
  otpCode.value = ''
  clearResendTimer()
}

async function requestOtp() {
  errorMsg.value = ''
  infoMsg.value = ''
  const internationalPhoneNumber = toInternationalWhatsAppNumber(phoneCountryCode.value, phoneNumber.value)
  if (!internationalPhoneNumber) {
    errorMsg.value = 'Masukkan nomor WhatsApp yang valid.'
    return
  }

  loading.value = true
  try {
    const challenge = await apiFetch<OtpChallengeDto>('/auth/otp/send', {
      method: 'POST',
      body: {
        phoneNumber: internationalPhoneNumber,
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

async function loginAdmin() {
  errorMsg.value = ''
  loading.value = true
  try {
    const res = await apiFetch<AuthResponseDto>('/auth/admin/login', {
      method: 'POST',
      body: { email: adminEmail.value, password: adminPassword.value }
    })
    setSession(res)
    await navigateTo('/admin')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    errorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Login admin gagal.'
  } finally {
    loading.value = false
  }
}

async function handleSubmit() {
  if (adminPasswordMode.value) {
    await loginAdmin()
    return
  }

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
          {{ adminPasswordMode ? 'Masuk Admin' : mode === 'login' ? 'Masuk dengan WhatsApp' : 'Daftar dengan WhatsApp' }}
        </h1>
        <p class="text-sm text-muted">
          {{ adminPasswordMode
            ? 'Masuk menggunakan email dan password admin.'
            : mode === 'login'
            ? 'Kami akan mengirim kode OTP ke nomor WhatsApp Anda.'
            : 'Daftar dengan nama dan nomor WhatsApp. Tidak perlu password atau email.' }}
        </p>
      </div>

      <!-- Main Card -->
      <UCard class="shadow-xl border border-default/80">
        <!-- Segmented Tab Switcher -->
        <div
          v-if="!adminPasswordMode"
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

          <div v-if="adminPasswordMode">
            <label
              for="admin-email"
              class="block text-xs font-semibold mb-1.5"
            >Email Admin</label>
            <input
              id="admin-email"
              v-model="adminEmail"
              name="email"
              type="email"
              required
              autocomplete="username"
              class="ppob-input w-full rounded-lg border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary/50"
            >
          </div>

          <div v-if="adminPasswordMode">
            <label
              for="admin-password"
              class="block text-xs font-semibold mb-1.5"
            >Password</label>
            <input
              id="admin-password"
              v-model="adminPassword"
              name="password"
              type="password"
              required
              autocomplete="current-password"
              class="ppob-input w-full rounded-lg border border-default bg-default px-3 py-2 text-sm focus:outline-none focus:ring-2 focus:ring-primary/50"
            >
          </div>

          <div v-else-if="mode === 'login' && !challengeId">
            <label
              for="auth-phone"
              class="block text-xs font-semibold mb-1.5"
            >Nomor WhatsApp</label>
            <div class="flex gap-2">
              <select
                v-model="phoneCountryCode"
                aria-label="Kode negara WhatsApp"
                class="rounded-lg border border-default bg-default px-2 py-2 text-sm"
              >
                <option
                  v-for="country in supportedWhatsAppCountries"
                  :key="country.callingCode"
                  :value="country.callingCode"
                >
                  {{ country.name }} (+{{ country.callingCode }})
                </option>
              </select>
              <input
                id="auth-phone"
                v-model="phoneNumber"
                name="phoneNumber"
                type="tel"
                inputmode="tel"
                required
                autocomplete="tel-national"
                enterkeyhint="next"
                maxlength="16"
                placeholder="Nomor lokal, contoh 0812..."
                class="ppob-input min-w-0 flex-1 rounded-lg border border-default bg-default px-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
            </div>
            <p class="mt-1 text-[11px] text-muted">
              Pilih negara, lalu masukkan nomor lokal. Boleh diawali 0.
            </p>
          </div>

          <div v-else-if="mode === 'register' && !challengeId">
            <label
              for="auth-phone-register"
              class="block text-xs font-semibold mb-1.5"
            >Nomor WhatsApp</label>
            <div class="flex gap-2">
              <select
                v-model="phoneCountryCode"
                aria-label="Kode negara WhatsApp"
                class="rounded-lg border border-default bg-default px-2 py-2 text-sm"
              >
                <option
                  v-for="country in supportedWhatsAppCountries"
                  :key="country.callingCode"
                  :value="country.callingCode"
                >
                  {{ country.name }} (+{{ country.callingCode }})
                </option>
              </select>
              <input
                id="auth-phone-register"
                v-model="phoneNumber"
                name="phoneNumber"
                type="tel"
                inputmode="tel"
                required
                autocomplete="tel-national"
                enterkeyhint="next"
                maxlength="16"
                placeholder="Nomor lokal, contoh 0812..."
                class="ppob-input min-w-0 flex-1 rounded-lg border border-default bg-default px-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
            </div>
            <p class="mt-1 text-[11px] text-muted">
              Pilih negara, lalu masukkan nomor lokal. Boleh diawali 0.
            </p>
          </div>

          <div v-else-if="challengeId && !adminPasswordMode">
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
            :icon="adminPasswordMode || challengeId ? 'i-lucide-shield-check' : 'i-lucide-message-circle'"
          >
            {{ adminPasswordMode ? 'Masuk Admin' : challengeId ? 'Verifikasi dan Masuk' : 'Kirim Kode WhatsApp' }}
          </UButton>

          <button
            v-if="adminPasswordMode"
            type="button"
            class="w-full text-xs text-muted hover:text-default underline cursor-pointer"
            @click="adminPasswordMode = false"
          >
            Kembali ke login WhatsApp
          </button>
          <button
            v-else-if="mode === 'login' && !challengeId"
            type="button"
            class="w-full text-xs text-muted hover:text-default underline cursor-pointer"
            @click="adminPasswordMode = true"
          >
            Masuk Admin dengan Email dan Password
          </button>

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
