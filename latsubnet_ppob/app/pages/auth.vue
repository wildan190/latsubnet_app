<script setup lang="ts">
import type { AuthResponseDto } from '~/composables/useAuth'

const { apiFetch } = useApi()
const { setSession } = useAuth()

const mode = ref<'login' | 'register'>('login')
const fullName = ref('')
const email = ref('')
const password = ref('')
const phoneNumber = ref('')
const showPassword = ref(false)
const loading = ref(false)
const errorMsg = ref('')

function switchMode(next: 'login' | 'register') {
  mode.value = next
  errorMsg.value = ''
}

async function handleSubmit() {
  errorMsg.value = ''
  loading.value = true
  try {
    if (mode.value === 'login') {
      const res = await apiFetch<AuthResponseDto>('/auth/login', {
        method: 'POST',
        body: { email: email.value, password: password.value }
      })
      setSession(res)
      await navigateTo(res.user.role === 'Admin' ? '/admin' : '/')
    } else {
      const res = await apiFetch<AuthResponseDto>('/auth/register', {
        method: 'POST',
        body: {
          fullName: fullName.value,
          email: email.value,
          password: password.value,
          phoneNumber: phoneNumber.value || null
        }
      })
      setSession(res)
      await navigateTo('/')
    }
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    errorMsg.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Autentikasi gagal.'
  } finally {
    loading.value = false
  }
}
</script>

<template>
  <UContainer class="py-10 md:py-16 flex items-center justify-center min-h-[calc(100vh-11rem)]">
    <div class="w-full max-w-md space-y-5">
      <!-- Brand Header -->
      <div class="text-center space-y-2">
        <div class="inline-flex size-12 items-center justify-center rounded-2xl bg-primary/15 text-primary ring-1 ring-primary/25 shadow-sm">
          <UIcon
            name="i-lucide-zap"
            class="size-6"
          />
        </div>
        <h1 class="text-2xl font-bold tracking-tight">
          {{ mode === 'login' ? 'Selamat Datang Kembali' : 'Buat Akun Baru' }}
        </h1>
        <p class="text-sm text-muted">
          {{ mode === 'login'
            ? 'Masuk untuk mengakses saldo akun, riwayat SN/token, dan checkout lebih cepat.'
            : 'Daftar gratis untuk menyimpan saldo, melacak transaksi, dan menikmati refund otomatis.' }}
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
          <div v-if="mode === 'register'">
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

          <div>
            <label
              for="auth-email"
              class="block text-xs font-semibold mb-1.5"
            >Alamat Email</label>
            <div class="relative">
              <UIcon
                name="i-lucide-mail"
                class="size-4 text-muted absolute left-3 top-2.5 pointer-events-none"
              />
              <input
                id="auth-email"
                v-model="email"
                name="email"
                type="email"
                required
                autocomplete="username"
                spellcheck="false"
                enterkeyhint="next"
                placeholder="nama@domain.com"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
              <div class="ppob-error-msg">
                Masukkan alamat email yang valid (contoh: nama@domain.com).
              </div>
            </div>
          </div>

          <div v-if="mode === 'register'">
            <label
              for="auth-phone"
              class="block text-xs font-semibold mb-1.5"
            >Nomor WhatsApp <span class="text-muted font-normal">(Opsional)</span></label>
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
                autocomplete="tel"
                enterkeyhint="next"
                placeholder="081234567890"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-3 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
            </div>
          </div>

          <div>
            <div class="flex items-center justify-between mb-1.5">
              <label
                for="auth-password"
                class="block text-xs font-semibold"
              >Password</label>
              <span class="text-[11px] text-muted">Minimal 8 karakter</span>
            </div>
            <div class="relative">
              <UIcon
                name="i-lucide-lock"
                class="size-4 text-muted absolute left-3 top-2.5 pointer-events-none"
              />
              <input
                id="auth-password"
                v-model="password"
                name="password"
                :type="showPassword ? 'text' : 'password'"
                required
                minlength="8"
                :autocomplete="mode === 'login' ? 'current-password' : 'new-password'"
                enterkeyhint="done"
                placeholder="••••••••"
                class="ppob-input w-full rounded-lg border border-default bg-default pl-9 pr-10 py-2 text-sm transition-shadow focus:outline-none focus:ring-2 focus:ring-primary/50 focus:border-primary"
              >
              <button
                type="button"
                :aria-label="showPassword ? 'Sembunyikan password' : 'Tampilkan password'"
                class="absolute right-2.5 top-2 text-muted hover:text-default p-0.5 rounded cursor-pointer"
                @click="showPassword = !showPassword"
              >
                <UIcon
                  :name="showPassword ? 'i-lucide-eye-off' : 'i-lucide-eye'"
                  class="size-4"
                />
              </button>
              <div class="ppob-error-msg">
                Password minimal 8 karakter.
              </div>
            </div>
          </div>

          <UAlert
            v-if="errorMsg"
            color="error"
            variant="subtle"
            icon="i-lucide-alert-circle"
            :title="errorMsg"
          />

          <UButton
            type="submit"
            color="primary"
            size="lg"
            block
            :loading="loading"
            :icon="mode === 'login' ? 'i-lucide-log-in' : 'i-lucide-user-plus'"
          >
            {{ mode === 'login' ? 'Masuk Sekarang' : 'Buat Akun' }}
          </UButton>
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
