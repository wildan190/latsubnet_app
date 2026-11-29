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

function fillDemo(role: 'Admin' | 'Buyer') {
  mode.value = 'login'
  if (role === 'Admin') {
    email.value = 'admin@latsubnet.id'
    password.value = 'Admin123!'
  } else {
    email.value = 'buyer@latsubnet.id'
    password.value = 'Buyer123!'
  }
}
</script>

<template>
  <UContainer class="py-12 max-w-md">
    <UCard>
      <template #header>
        <div class="flex items-center justify-between">
          <h1 class="text-xl font-bold">
            {{ mode === 'login' ? 'Masuk ke Latsubnet PPOB' : 'Daftar Akun Baru' }}
          </h1>
          <div class="flex gap-1">
            <UButton
              size="xs"
              :variant="mode === 'login' ? 'solid' : 'ghost'"
              @click="mode = 'login'; errorMsg = ''"
            >
              Masuk
            </UButton>
            <UButton
              size="xs"
              :variant="mode === 'register' ? 'solid' : 'ghost'"
              @click="mode = 'register'; errorMsg = ''"
            >
              Daftar
            </UButton>
          </div>
        </div>
      </template>

      <form
        class="space-y-4"
        @submit.prevent="handleSubmit"
      >
        <div v-if="mode === 'register'">
          <label
            for="full-name"
            class="block text-sm font-medium mb-1"
          >Nama Lengkap</label>
          <input
            id="full-name"
            v-model="fullName"
            name="fullName"
            type="text"
            required
            autocomplete="name"
            enterkeyhint="next"
            placeholder="Budi Gamer"
            class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm"
          >
          <div class="ppob-error-msg">
            Nama lengkap wajib diisi.
          </div>
        </div>

        <div>
          <label
            for="auth-email"
            class="block text-sm font-medium mb-1"
          >Email</label>
          <span
            id="auth-email-hint"
            class="block text-xs text-muted mb-1"
          >Format: nama@domain.com</span>
          <input
            id="auth-email"
            v-model="email"
            name="email"
            type="email"
            required
            autocomplete="username"
            spellcheck="false"
            enterkeyhint="next"
            aria-describedby="auth-email-hint"
            placeholder="buyer@latsubnet.id"
            class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm"
          >
          <div class="ppob-error-msg">
            Masukkan alamat email yang valid.
          </div>
        </div>

        <div v-if="mode === 'register'">
          <label
            for="auth-phone"
            class="block text-sm font-medium mb-1"
          >Nomor HP (Opsional)</label>
          <input
            id="auth-phone"
            v-model="phoneNumber"
            name="phoneNumber"
            type="tel"
            autocomplete="tel"
            enterkeyhint="next"
            placeholder="081234567890"
            class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm"
          >
        </div>

        <div>
          <div class="flex items-center justify-between mb-1">
            <label
              for="auth-password"
              class="block text-sm font-medium"
            >Password</label>
            <button
              type="button"
              class="text-xs text-primary hover:underline cursor-pointer"
              @click="showPassword = !showPassword"
            >
              {{ showPassword ? 'Sembunyikan' : 'Tampilkan' }}
            </button>
          </div>
          <span
            id="auth-pw-hint"
            class="block text-xs text-muted mb-1"
          >Minimal 8 karakter</span>
          <input
            id="auth-password"
            v-model="password"
            name="password"
            :type="showPassword ? 'text' : 'password'"
            required
            minlength="8"
            :autocomplete="mode === 'login' ? 'current-password' : 'new-password'"
            enterkeyhint="done"
            aria-describedby="auth-pw-hint"
            placeholder="Minimal 8 karakter"
            class="ppob-input w-full rounded-md border border-default bg-default px-3 py-2 text-sm"
          >
          <div class="ppob-error-msg">
            Password minimal 8 karakter.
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
          block
          :loading="loading"
        >
          {{ mode === 'login' ? 'Masuk' : 'Buat Akun' }}
        </UButton>
      </form>

      <template #footer>
        <div class="space-y-2">
          <div class="text-xs text-muted">
            Akun Demo (Seeder):
          </div>
          <div class="flex gap-2">
            <UButton
              size="xs"
              variant="outline"
              color="neutral"
              @click="fillDemo('Buyer')"
            >
              Isi Akun Buyer
            </UButton>
            <UButton
              size="xs"
              variant="outline"
              color="primary"
              @click="fillDemo('Admin')"
            >
              Isi Akun Admin
            </UButton>
          </div>
        </div>
      </template>
    </UCard>
  </UContainer>
</template>
