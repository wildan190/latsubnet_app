<script setup lang="ts">
import type { PartnerDto } from '~/composables/useApi'

const { apiFetch } = useApi()
const { isAdmin } = useAuth()

const partners = ref<PartnerDto[]>([])
const loading = ref(true)
const feedbackType = ref<'success' | 'error'>('success')
const feedbackMsg = ref('')

function handleFeedback(type: 'success' | 'error', message: string) {
  feedbackType.value = type
  feedbackMsg.value = message
}

async function loadPartners() {
  // Jangan set loading=true di sini: skeleton akan meng-unmount AdminPartnersTab
  // sehingga modal reveal API Key yang baru dibuka ikut hilang.
  try {
    partners.value = await apiFetch<PartnerDto[]>('/admin/partners')
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    handleFeedback('error', fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal memuat data partner. Silakan login ulang.')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  if (isAdmin.value) {
    loadPartners()
  } else {
    loading.value = false
  }
})

useSeoMeta({
  title: 'Kelola Partner API — Latsubnet PPOB'
})
</script>

<template>
  <UContainer class="py-8 space-y-6">
    <ClientOnly>
      <template #fallback>
        <div class="space-y-4">
          <USkeleton class="h-12 w-64 rounded-xl" />
          <USkeleton class="h-40 rounded-xl" />
        </div>
      </template>

      <div
        v-if="!isAdmin"
        class="max-w-lg mx-auto"
      >
        <UAlert
          color="warning"
          variant="subtle"
          icon="i-lucide-shield-alert"
          title="Akses Admin Diperlukan"
          description="Silakan login dengan akun Admin untuk mengakses halaman ini."
        />
        <div class="mt-4">
          <UButton
            to="/auth"
            color="primary"
          >
            Ke Halaman Login
          </UButton>
        </div>
      </div>

      <template v-else>
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div>
            <h1 class="text-2xl font-bold">
              Kelola Partner API
            </h1>
            <p class="text-sm text-muted">
              Onboard partner, terbitkan API Key (Open API v2), dan atur webhook callback.
            </p>
          </div>

          <UButton
            to="/admin"
            color="neutral"
            variant="subtle"
            icon="i-lucide-arrow-left"
          >
            Kembali ke Admin Panel
          </UButton>
        </div>

        <UAlert
          v-if="feedbackMsg"
          :color="feedbackType"
          variant="subtle"
          :title="feedbackMsg"
          :icon="feedbackType === 'success' ? 'i-lucide-check-circle' : 'i-lucide-alert-circle'"
        />

        <div
          v-if="loading"
          class="space-y-4"
        >
          <USkeleton class="h-24 rounded-xl" />
          <USkeleton class="h-64 rounded-xl" />
        </div>

        <AdminPartnersTab
          v-else
          :partners="partners"
          @refresh="loadPartners"
          @feedback="handleFeedback"
        />
      </template>
    </ClientOnly>
  </UContainer>
</template>
