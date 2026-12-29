<script setup lang="ts">
import type { CreateApiKeyResponseDto, PartnerAccountDto, PartnerDto, PartnerWebhookConfigDto } from '~/composables/useApi'

const props = defineProps<{
  partners: PartnerDto[]
}>()

const emit = defineEmits<{
  refresh: []
  feedback: [type: 'success' | 'error', message: string]
}>()

const { apiFetch } = useApi()

const search = ref('')
const page = ref(1)
const pageSize = 10

const totalActiveKeys = computed(() => props.partners.reduce((sum, p) => sum + p.activeApiKeys, 0))
const webhookCount = computed(() => props.partners.filter(p => p.callbackUrl).length)

const filteredPartners = computed(() => {
  const q = search.value.trim().toLowerCase()
  return props.partners.filter(p =>
    !q || p.name.toLowerCase().includes(q) || p.email.toLowerCase().includes(q)
  )
})

const totalPages = computed(() => Math.max(1, Math.ceil(filteredPartners.value.length / pageSize)))
const paginatedPartners = computed(() => {
  const start = (page.value - 1) * pageSize
  return filteredPartners.value.slice(start, start + pageSize)
})

watch(search, () => {
  page.value = 1
})

function formatDateTime(value?: string | null): string {
  if (!value) return '-'
  return new Date(value).toLocaleString('id-ID', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit'
  })
}

// --- Onboard partner ---
const onboardOpen = ref(false)
const onboardSaving = ref(false)
const onboardError = ref('')
const onboardForm = reactive({ name: '', email: '' })

function openOnboard() {
  onboardError.value = ''
  onboardForm.name = ''
  onboardForm.email = ''
  onboardOpen.value = true
}

async function submitOnboard() {
  onboardError.value = ''
  onboardSaving.value = true
  try {
    const res = await apiFetch<PartnerAccountDto>('/admin/partners', {
      method: 'POST',
      body: { name: onboardForm.name.trim(), email: onboardForm.email.trim() }
    })
    onboardOpen.value = false
    emit('refresh')
    emit('feedback', 'success', `Partner ${res.name} berhasil di-onboard.`)
    showSecret(`API Key Partner — ${res.name}`, [
      { label: 'API Key', value: res.apiKey },
      { label: 'Callback Secret (HMAC)', value: res.callbackSecret }
    ])
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    onboardError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal membuat akun partner.'
  } finally {
    onboardSaving.value = false
  }
}

// --- Issue additional API key ---
const keyOpen = ref(false)
const keySaving = ref(false)
const keyError = ref('')
const keyTarget = ref<PartnerDto | null>(null)
const keyForm = reactive({ name: '' })

function openIssueKey(p: PartnerDto) {
  keyTarget.value = p
  keyError.value = ''
  keyForm.name = ''
  keyOpen.value = true
}

async function submitIssueKey() {
  if (!keyTarget.value) return
  keyError.value = ''
  keySaving.value = true
  try {
    const res = await apiFetch<CreateApiKeyResponseDto>(
      `/admin/partners/${keyTarget.value.id}/keys`,
      { method: 'POST', body: { name: keyForm.name.trim() || null } }
    )
    keyOpen.value = false
    emit('refresh')
    emit('feedback', 'success', `API Key baru untuk ${keyTarget.value.name} diterbitkan.`)
    showSecret(`API Key Baru — ${keyTarget.value.name}`, [
      { label: 'API Key', value: res.apiKey }
    ])
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    keyError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menerbitkan API Key.'
  } finally {
    keySaving.value = false
  }
}

// --- Webhook config ---
const webhookOpen = ref(false)
const webhookSaving = ref(false)
const webhookError = ref('')
const webhookTarget = ref<PartnerDto | null>(null)
const webhookForm = reactive({ callbackUrl: '' })

function openWebhook(p: PartnerDto) {
  webhookTarget.value = p
  webhookError.value = ''
  webhookForm.callbackUrl = p.callbackUrl ?? ''
  webhookOpen.value = true
}

async function submitWebhook() {
  if (!webhookTarget.value) return
  webhookError.value = ''
  webhookSaving.value = true
  try {
    const res = await apiFetch<PartnerWebhookConfigDto>(
      `/admin/partners/${webhookTarget.value.id}/webhook`,
      { method: 'PUT', body: { callbackUrl: webhookForm.callbackUrl.trim() || null } }
    )
    webhookOpen.value = false
    emit('refresh')
    emit('feedback', 'success', webhookForm.callbackUrl.trim()
      ? `Webhook ${webhookTarget.value.name} disimpan.`
      : `Webhook ${webhookTarget.value.name} dinonaktifkan.`)
    showSecret(`Secret Webhook — ${webhookTarget.value.name}`, [
      { label: 'Callback Secret (HMAC)', value: res.callbackSecret }
    ])
  } catch (err: unknown) {
    const fetchErr = err as { data?: { detail?: string, title?: string } }
    webhookError.value = fetchErr?.data?.detail || fetchErr?.data?.title || 'Gagal menyimpan webhook.'
  } finally {
    webhookSaving.value = false
  }
}

// --- Secret reveal (tampil sekali) ---
type SecretItem = { label: string, value: string }
const secretOpen = ref(false)
const secretTitle = ref('')
const secretItems = ref<SecretItem[]>([])
const copiedLabel = ref('')

function showSecret(title: string, items: SecretItem[]) {
  secretTitle.value = title
  secretItems.value = items
  copiedLabel.value = ''
  secretOpen.value = true
}

async function copySecret(item: SecretItem) {
  try {
    await navigator.clipboard.writeText(item.value)
    copiedLabel.value = item.label
    setTimeout(() => {
      if (copiedLabel.value === item.label) copiedLabel.value = ''
    }, 2000)
  } catch {
    emit('feedback', 'error', 'Gagal menyalin ke clipboard.')
  }
}
</script>

<template>
  <UCard>
    <!-- Ringkasan -->
    <div class="grid grid-cols-1 sm:grid-cols-3 gap-3 mb-4">
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          Total Partner
        </div>
        <div class="text-xl font-bold text-primary mt-0.5">
          {{ partners.length }}
        </div>
      </div>
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          API Key Aktif
        </div>
        <div class="text-xl font-bold text-success mt-0.5">
          {{ totalActiveKeys }}
        </div>
      </div>
      <div class="rounded-xl border border-default bg-elevated/40 px-4 py-3">
        <div class="text-xs text-muted">
          Webhook Terpasang
        </div>
        <div class="text-xl font-bold text-muted mt-0.5">
          {{ webhookCount }}
        </div>
      </div>
    </div>

    <!-- Filter -->
    <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
      <div class="flex flex-wrap items-center gap-2">
        <UInput
          v-model="search"
          icon="i-lucide-search"
          placeholder="Cari nama atau email partner..."
          size="sm"
          class="w-64"
        />
        <UButton
          size="sm"
          color="primary"
          icon="i-lucide-plus"
          @click="openOnboard"
        >
          Onboard Partner
        </UButton>
      </div>
      <span class="text-xs text-muted">
        {{ filteredPartners.length }} partner • akses via header X-Api-Key
      </span>
    </div>

    <div
      tabindex="0"
      role="region"
      aria-label="Daftar Partner Open API"
      class="table-wrapper"
    >
      <table class="ppob-table text-sm">
        <thead>
          <tr class="border-b border-default text-left text-xs text-muted">
            <th class="py-2 px-3">
              No
            </th>
            <th class="py-2 px-3">
              Partner
            </th>
            <th class="py-2 px-3">
              Status
            </th>
            <th class="py-2 px-3">
              API Key Aktif
            </th>
            <th class="py-2 px-3">
              Terakhir Dipakai
            </th>
            <th class="py-2 px-3">
              Webhook
            </th>
            <th class="py-2 px-3">
              Dibuat
            </th>
            <th class="py-2 px-3">
              Aksi
            </th>
          </tr>
        </thead>
        <tbody>
          <tr v-if="paginatedPartners.length === 0">
            <td
              colspan="8"
              class="py-8 px-3 text-center text-muted"
            >
              Belum ada partner. Klik "Onboard Partner" untuk membuat akun + API Key pertamanya.
            </td>
          </tr>
          <tr
            v-for="(p, idx) in paginatedPartners"
            :key="p.id"
            class="border-b border-default/60"
          >
            <td
              data-label="No"
              class="py-2 px-3 text-muted"
            >
              {{ (page - 1) * pageSize + idx + 1 }}
            </td>
            <td
              data-label="Partner"
              class="py-2 px-3"
            >
              <div class="font-medium">
                {{ p.name }}
              </div>
              <div class="text-[11px] text-muted">
                {{ p.email }}
              </div>
            </td>
            <td
              data-label="Status"
              class="py-2 px-3"
            >
              <UBadge
                :color="p.isActive ? 'success' : 'neutral'"
                variant="subtle"
                size="xs"
              >
                {{ p.isActive ? 'Aktif' : 'Nonaktif' }}
              </UBadge>
            </td>
            <td
              data-label="API Key Aktif"
              class="py-2 px-3"
            >
              <UBadge
                :color="p.activeApiKeys > 0 ? 'primary' : 'warning'"
                variant="subtle"
                size="xs"
              >
                {{ p.activeApiKeys }} key
              </UBadge>
            </td>
            <td
              data-label="Terakhir Dipakai"
              class="py-2 px-3 text-xs text-muted"
            >
              {{ formatDateTime(p.lastUsedAt) }}
            </td>
            <td
              data-label="Webhook"
              class="py-2 px-3"
            >
              <span
                v-if="p.callbackUrl"
                class="text-xs text-success"
              >Terpasang</span>
              <span
                v-else
                class="text-xs text-muted"
              >Belum ada</span>
            </td>
            <td
              data-label="Dibuat"
              class="py-2 px-3 text-xs text-muted"
            >
              {{ formatDateTime(p.createdAt) }}
            </td>
            <td
              data-label="Aksi"
              class="py-2 px-3"
            >
              <div class="flex flex-wrap gap-1">
                <UButton
                  size="xs"
                  variant="outline"
                  color="primary"
                  icon="i-lucide-key-round"
                  @click="openIssueKey(p)"
                >
                  Terbitkan Key
                </UButton>
                <UButton
                  size="xs"
                  variant="outline"
                  color="neutral"
                  icon="i-lucide-webhook"
                  @click="openWebhook(p)"
                >
                  Webhook
                </UButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div
      v-if="totalPages > 1"
      class="flex flex-wrap items-center justify-between gap-3 pt-4 mt-2 border-t border-default text-xs"
    >
      <span class="text-muted">
        Halaman {{ page }} dari {{ totalPages }} ({{ filteredPartners.length }} partner)
      </span>
      <div class="flex items-center gap-1.5">
        <UButton
          size="xs"
          variant="outline"
          color="neutral"
          icon="i-lucide-chevron-left"
          :disabled="page <= 1"
          @click="page--"
        >
          Prev
        </UButton>
        <UButton
          size="xs"
          variant="outline"
          color="neutral"
          trailing-icon="i-lucide-chevron-right"
          :disabled="page >= totalPages"
          @click="page++"
        >
          Next
        </UButton>
      </div>
    </div>

    <!-- Onboard Partner Modal -->
    <UModal
      v-model:open="onboardOpen"
      title="Onboard Partner Baru"
      description="Membuat akun Partner (Role &quot;Partner&quot;) sekaligus API Key pertamanya. Key hanya ditampilkan sekali."
      class="sm:max-w-md"
    >
      <template #body>
        <form
          class="space-y-3"
          @submit.prevent="submitOnboard"
        >
          <div>
            <label
              for="p-name"
              class="block text-xs font-medium mb-1"
            >Nama Partner</label>
            <input
              id="p-name"
              v-model="onboardForm.name"
              required
              placeholder="Contoh: Toko Sinar Jaya"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
          </div>
          <div>
            <label
              for="p-email"
              class="block text-xs font-medium mb-1"
            >Email Partner</label>
            <input
              id="p-email"
              v-model="onboardForm.email"
              type="email"
              required
              placeholder="partner@contoh.com"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
          </div>

          <UAlert
            v-if="onboardError"
            color="error"
            variant="subtle"
            :title="onboardError"
          />

          <div class="flex justify-end gap-2 pt-2">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              @click="onboardOpen = false"
            >
              Batal
            </UButton>
            <UButton
              type="submit"
              color="primary"
              :loading="onboardSaving"
            >
              Buat Partner
            </UButton>
          </div>
        </form>
      </template>
    </UModal>

    <!-- Issue Key Modal -->
    <UModal
      v-model:open="keyOpen"
      :title="`Terbitkan API Key — ${keyTarget?.name ?? ''}`"
      description="Buat API Key tambahan untuk partner ini (mis. rotasi key). Key hanya ditampilkan sekali."
      class="sm:max-w-md"
    >
      <template #body>
        <form
          class="space-y-3"
          @submit.prevent="submitIssueKey"
        >
          <div>
            <label
              for="k-name"
              class="block text-xs font-medium mb-1"
            >Label Key (opsional)</label>
            <input
              id="k-name"
              v-model="keyForm.name"
              placeholder="Contoh: Key Produksi"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
          </div>

          <UAlert
            v-if="keyError"
            color="error"
            variant="subtle"
            :title="keyError"
          />

          <div class="flex justify-end gap-2 pt-2">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              @click="keyOpen = false"
            >
              Batal
            </UButton>
            <UButton
              type="submit"
              color="primary"
              :loading="keySaving"
            >
              Terbitkan
            </UButton>
          </div>
        </form>
      </template>
    </UModal>

    <!-- Webhook Modal -->
    <UModal
      v-model:open="webhookOpen"
      :title="`Webhook Callback — ${webhookTarget?.name ?? ''}`"
      description="URL callback untuk menerima status order (Success/Failed). Kosongkan untuk menonaktifkan."
      class="sm:max-w-lg"
    >
      <template #body>
        <form
          class="space-y-3"
          @submit.prevent="submitWebhook"
        >
          <div>
            <label
              for="w-url"
              class="block text-xs font-medium mb-1"
            >Callback URL</label>
            <input
              id="w-url"
              v-model="webhookForm.callbackUrl"
              type="url"
              placeholder="https://partner.example.com/webhook/latsubnet"
              class="w-full rounded-md border border-default bg-default px-3 py-1.5 text-sm"
            >
            <p class="text-[11px] text-muted mt-1">
              Verifikasi signature memakai header <span class="font-mono">X-Callback-Signature</span> (HMAC-SHA256).
            </p>
          </div>

          <UAlert
            v-if="webhookError"
            color="error"
            variant="subtle"
            :title="webhookError"
          />

          <div class="flex justify-end gap-2 pt-2">
            <UButton
              type="button"
              variant="outline"
              color="neutral"
              @click="webhookOpen = false"
            >
              Batal
            </UButton>
            <UButton
              type="submit"
              color="primary"
              :loading="webhookSaving"
            >
              Simpan
            </UButton>
          </div>
        </form>
      </template>
    </UModal>

    <!-- Secret Reveal Modal -->
    <UModal
      v-model:open="secretOpen"
      :title="secretTitle"
      description="Salin sekarang — nilai ini hanya ditampilkan sekali dan tidak bisa dilihat lagi."
      class="sm:max-w-lg"
    >
      <template #body>
        <div class="space-y-3">
          <UAlert
            color="warning"
            variant="subtle"
            icon="i-lucide-triangle-alert"
            title="Simpan di tempat aman"
            description="Server hanya menyimpan hash. Jika hilang, kamu harus menerbitkan key baru."
          />

          <div
            v-for="item in secretItems"
            :key="item.label"
            class="rounded-lg border border-default bg-elevated/40 p-3"
          >
            <div class="text-[11px] text-muted mb-1">
              {{ item.label }}
            </div>
            <div class="flex items-center gap-2">
              <code class="flex-1 break-all font-mono text-xs">{{ item.value }}</code>
              <UButton
                size="xs"
                variant="outline"
                :icon="copiedLabel === item.label ? 'i-lucide-check' : 'i-lucide-copy'"
                :color="copiedLabel === item.label ? 'success' : 'neutral'"
                @click="copySecret(item)"
              >
                {{ copiedLabel === item.label ? 'Tersalin' : 'Salin' }}
              </UButton>
            </div>
          </div>

          <div class="flex justify-end pt-1">
            <UButton
              color="primary"
              @click="secretOpen = false"
            >
              Selesai
            </UButton>
          </div>
        </div>
      </template>
    </UModal>
  </UCard>
</template>
