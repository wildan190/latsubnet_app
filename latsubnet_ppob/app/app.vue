<script setup lang="ts">
const { user, isAuthenticated, isAdmin, logout, refreshProfile } = useAuth()
const config = useRuntimeConfig()
const scalarUrl = computed(() => config.public.apiBase.replace(/\/api\/?$/, '') + '/scalar/v1')

function formatSaldo(val: number | undefined): string {
  return new Intl.NumberFormat('id-ID', {
    style: 'currency',
    currency: 'IDR',
    maximumFractionDigits: 0
  }).format(val ?? 0)
}

onMounted(() => {
  if (isAuthenticated.value) {
    refreshProfile()
  }
})

useHead({
  meta: [
    { name: 'viewport', content: 'width=device-width, initial-scale=1' }
  ],
  link: [
    { rel: 'icon', href: '/favicon.ico' }
  ],
  htmlAttrs: {
    lang: 'id'
  }
})

useSeoMeta({
  title: 'Latsubnet PPOB — Top-Up Game & Produk Digital Instan',
  description: 'Marketplace top-up game, pulsa, dan token PLN instan dengan integrasi Midtrans & Digiflazz.'
})

function handleLogout() {
  logout()
  navigateTo('/')
}
</script>

<template>
  <UApp>
    <UHeader>
      <template #left>
        <NuxtLink
          to="/"
          class="flex items-center gap-2 font-bold text-lg tracking-tight focus-visible:outline-3 outline-primary/25 rounded-md p-1 -ms-1"
        >
          <UIcon
            name="i-lucide-zap"
            class="size-5 text-primary"
          />
          <span>Latsubnet PPOB</span>
        </NuxtLink>

        <nav
          aria-label="Navigasi Utama"
          class="hidden md:flex items-center gap-1 ms-4"
        >
          <UButton
            to="/"
            variant="ghost"
            color="neutral"
            size="sm"
          >
            Top-Up
          </UButton>
          <UButton
            to="/orders"
            variant="ghost"
            color="neutral"
            size="sm"
          >
            Cek Pesanan
          </UButton>
          <ClientOnly>
            <UButton
              v-if="isAuthenticated"
              to="/wallet"
              variant="ghost"
              color="neutral"
              size="sm"
              icon="i-lucide-wallet"
            >
              Top-Up Saldo
            </UButton>
            <UButton
              v-if="isAdmin"
              to="/admin"
              variant="ghost"
              color="primary"
              size="sm"
            >
              Admin Panel
            </UButton>
          </ClientOnly>
        </nav>
      </template>

      <template #right>
        <UButton
          :to="scalarUrl"
          target="_blank"
          variant="ghost"
          color="neutral"
          size="sm"
          icon="i-lucide-book-open"
          class="hidden sm:inline-flex"
        >
          API Docs
        </UButton>

        <UColorModeButton />

        <ClientOnly>
          <template #fallback>
            <USkeleton class="h-8 w-20 rounded-md" />
          </template>
          <template v-if="isAuthenticated">
            <UButton
              to="/wallet"
              color="primary"
              variant="subtle"
              size="sm"
              icon="i-lucide-wallet"
            >
              {{ formatSaldo(user?.balance) }}
            </UButton>
            <UBadge
              color="neutral"
              variant="subtle"
              class="hidden md:inline-flex"
            >
              {{ user?.fullName }}
            </UBadge>
            <UButton
              variant="outline"
              color="neutral"
              size="sm"
              icon="i-lucide-log-out"
              @click="handleLogout"
            >
              Keluar
            </UButton>
          </template>
          <UButton
            v-else
            to="/auth"
            color="primary"
            size="sm"
            icon="i-lucide-log-in"
          >
            Masuk
          </UButton>
        </ClientOnly>
      </template>
    </UHeader>

    <UMain>
      <NuxtPage />
    </UMain>

    <USeparator />

    <UFooter>
      <template #left>
        <p class="text-sm text-muted">
          Latsubnet PPOB • Digiflazz + Midtrans • © {{ new Date().getFullYear() }}
        </p>
      </template>

      <template #right>
        <div class="flex items-center gap-2 text-xs text-muted">
          <NuxtLink
            to="/orders"
            class="hover:underline"
          >
            Lacak Order
          </NuxtLink>
          <span>•</span>
          <NuxtLink
            to="/admin"
            class="hover:underline"
          >
            Admin
          </NuxtLink>
        </div>
      </template>
    </UFooter>
  </UApp>
</template>
