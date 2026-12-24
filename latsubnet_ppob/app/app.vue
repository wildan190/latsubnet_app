<script setup lang="ts">
const { user, isAuthenticated, isAdmin, logout, refreshProfile } = useAuth()
const { openModal: openTopUpModal } = useTopUpModal()
const route = useRoute()
const config = useRuntimeConfig()
const scalarBaseUrl = computed(() => config.public.apiBase.replace(/\/api\/?$/, '') + '/scalar')
const scalarV1Url = computed(() => `${scalarBaseUrl.value}/v1`)
const scalarV2Url = computed(() => `${scalarBaseUrl.value}/v2`)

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
    { rel: 'icon', href: '/favicon.ico' },
    { rel: 'apple-touch-icon', href: '/apple-touch-icon.png' }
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
    <UHeader :toggle="false">
      <template #left>
        <NuxtLink
          to="/"
          class="flex items-center gap-2 font-bold text-lg tracking-tight focus-visible:outline-3 outline-primary/25 rounded-md p-1 -ms-1"
        >
          <img
            src="/logo.png"
            alt=""
            width="28"
            height="28"
            class="size-7 rounded-lg shadow-sm"
          >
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
          :to="scalarV1Url"
          target="_blank"
          variant="ghost"
          color="neutral"
          size="sm"
          icon="i-lucide-book-open"
          class="hidden sm:inline-flex"
        >
          API v1
        </UButton>

        <UButton
          :to="scalarV2Url"
          target="_blank"
          variant="ghost"
          color="neutral"
          size="sm"
          icon="i-lucide-book-open"
          class="hidden sm:inline-flex"
        >
          Partner API v2
        </UButton>

        <UColorModeButton />

        <ClientOnly>
          <template #fallback>
            <USkeleton class="h-8 w-20 rounded-md" />
          </template>
          <template v-if="isAuthenticated">
            <UButton
              color="primary"
              variant="subtle"
              size="sm"
              icon="i-lucide-wallet"
              @click="openTopUpModal"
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

    <UMain class="pb-24 md:pb-0">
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

    <ClientOnly>
      <TopUpModal />

      <!-- Mobile Floating Transparent Bottom Navbar -->
      <nav
        aria-label="Navigasi Bawah Mobile"
        class="md:hidden fixed bottom-3 inset-x-4 z-50 rounded-2xl border border-default/60 bg-default/70 backdrop-blur-md shadow-lg px-2 py-1.5 flex items-center justify-around gap-1"
      >
        <NuxtLink
          to="/"
          class="flex flex-col items-center justify-center gap-0.5 px-3 py-1.5 rounded-xl text-[11px] font-medium transition-colors"
          :class="route.path === '/' ? 'text-primary bg-primary/10' : 'text-muted hover:text-default'"
        >
          <UIcon
            name="i-lucide-zap"
            class="size-4"
          />
          <span>Top-Up</span>
        </NuxtLink>

        <NuxtLink
          to="/orders"
          class="flex flex-col items-center justify-center gap-0.5 px-3 py-1.5 rounded-xl text-[11px] font-medium transition-colors"
          :class="route.path.startsWith('/orders') ? 'text-primary bg-primary/10' : 'text-muted hover:text-default'"
        >
          <UIcon
            name="i-lucide-receipt-text"
            class="size-4"
          />
          <span>Pesanan</span>
        </NuxtLink>

        <button
          v-if="isAuthenticated"
          type="button"
          class="flex flex-col items-center justify-center gap-0.5 px-3 py-1.5 rounded-xl text-[11px] font-medium text-muted hover:text-primary transition-colors cursor-pointer"
          @click="openTopUpModal"
        >
          <UIcon
            name="i-lucide-wallet"
            class="size-4 text-primary"
          />
          <span>Saldo</span>
        </button>

        <NuxtLink
          v-if="isAdmin"
          to="/admin"
          class="flex flex-col items-center justify-center gap-0.5 px-3 py-1.5 rounded-xl text-[11px] font-medium transition-colors"
          :class="route.path.startsWith('/admin') ? 'text-primary bg-primary/10' : 'text-muted hover:text-default'"
        >
          <UIcon
            name="i-lucide-shield-check"
            class="size-4"
          />
          <span>Admin</span>
        </NuxtLink>

        <NuxtLink
          v-if="!isAuthenticated"
          to="/auth"
          class="flex flex-col items-center justify-center gap-0.5 px-3 py-1.5 rounded-xl text-[11px] font-medium transition-colors"
          :class="route.path.startsWith('/auth') ? 'text-primary bg-primary/10' : 'text-muted hover:text-default'"
        >
          <UIcon
            name="i-lucide-log-in"
            class="size-4"
          />
          <span>Masuk</span>
        </NuxtLink>
      </nav>
    </ClientOnly>
  </UApp>
</template>
