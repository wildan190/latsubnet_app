<script setup lang="ts">
import type { OrderDto, ProductDto } from '~/composables/useApi'
import { formatRupiah } from '~/composables/useApi'

const props = defineProps<{
  products: ProductDto[]
  orders: OrderDto[]
}>()

const paidOrders = computed(() => props.orders.filter(o => o.paymentStatus === 'Paid'))
const totalRevenue = computed(() => paidOrders.value.reduce((sum, o) => sum + o.amount, 0))
const totalProfit = computed(() =>
  props.orders
    .filter(o => o.paymentStatus === 'Paid' && o.digiflazzStatus === 'Success')
    .reduce((sum, o) => sum + Math.max(0, o.amount - o.basePrice), 0)
)
const activeProductsCount = computed(() => props.products.filter(p => p.isActive).length)
const disruptedProductsCount = computed(() => props.products.filter(p => !p.isActive).length)

const dailyTrend = computed(() => {
  const days: Array<{ key: string, label: string, revenue: number, count: number }> = []
  const now = new Date()
  for (let i = 6; i >= 0; i--) {
    const d = new Date(now)
    d.setDate(now.getDate() - i)
    const key = d.toISOString().slice(0, 10)
    const label = d.toLocaleDateString('id-ID', { weekday: 'short', day: 'numeric' })
    days.push({ key, label, revenue: 0, count: 0 })
  }

  const map = new Map(days.map(d => [d.key, d]))
  for (const o of props.orders) {
    const key = o.createdAt.slice(0, 10)
    const bucket = map.get(key)
    if (bucket) {
      bucket.count += 1
      if (o.paymentStatus === 'Paid') bucket.revenue += o.amount
    }
  }

  const maxRev = Math.max(1, ...days.map(d => d.revenue))
  const maxCnt = Math.max(1, ...days.map(d => d.count))
  return days.map(d => ({
    ...d,
    heightPct: d.revenue > 0
      ? Math.max(12, Math.round((d.revenue / maxRev) * 100))
      : (d.count > 0 ? Math.max(10, Math.round((d.count / maxCnt) * 40)) : 4)
  }))
})

const statusBreakdown = computed(() => {
  const total = props.orders.length
  const success = props.orders.filter(o => o.digiflazzStatus === 'Success').length
  const failed = props.orders.filter(o => o.digiflazzStatus === 'Failed').length
  const pending = Math.max(0, total - success - failed)

  const circumference = 2 * Math.PI * 36
  const segments = [
    { label: 'Sukses', count: success, colorClass: 'text-success' },
    { label: 'Proses / Pending', count: pending, colorClass: 'text-primary' },
    { label: 'Gagal', count: failed, colorClass: 'text-error' }
  ]

  let offset = 0
  return {
    total,
    segments: segments.map((s) => {
      const length = total > 0 ? (s.count / total) * circumference : 0
      const item = {
        ...s,
        pct: total > 0 ? Math.round((s.count / total) * 100) : 0,
        dashArray: `${length} ${circumference}`,
        dashOffset: -offset
      }
      offset += length
      return item
    })
  }
})

const topCategories = computed(() => {
  const skuToCat = new Map(props.products.map(p => [p.buyerSkuCode, p.category]))
  const counts = new Map<string, { category: string, count: number }>()
  for (const o of props.orders) {
    const cat = skuToCat.get(o.buyerSkuCode) || 'Lainnya'
    const entry = counts.get(cat) ?? { category: cat, count: 0 }
    entry.count += 1
    counts.set(cat, entry)
  }
  const list = Array.from(counts.values()).sort((a, b) => b.count - a.count).slice(0, 5)
  const max = Math.max(1, ...list.map(x => x.count))
  return list.map(x => ({ ...x, pct: Math.round((x.count / max) * 100) }))
})
</script>

<template>
  <div class="space-y-4">
    <!-- KPI Summary Cards -->
    <div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
      <UCard>
        <div class="text-xs text-muted">
          Total Omzet (Lunas)
        </div>
        <div class="text-xl font-bold text-primary mt-1">
          {{ formatRupiah(totalRevenue) }}
        </div>
        <div class="text-xs text-muted mt-1">
          Dari {{ paidOrders.length }} transaksi lunas
        </div>
      </UCard>

      <UCard>
        <div class="text-xs text-muted">
          Estimasi Profit
        </div>
        <div class="text-xl font-bold text-success mt-1">
          {{ formatRupiah(totalProfit) }}
        </div>
        <div class="text-xs text-muted mt-1">
          Margin transaksi sukses
        </div>
      </UCard>

      <UCard>
        <div class="text-xs text-muted">
          Total Transaksi
        </div>
        <div class="text-xl font-bold mt-1">
          {{ orders.length }}
        </div>
        <div class="text-xs text-muted mt-1">
          {{ statusBreakdown.segments[0]?.count ?? 0 }} sukses • {{ statusBreakdown.segments[2]?.count ?? 0 }} gagal
        </div>
      </UCard>

      <UCard>
        <div class="text-xs text-muted">
          Status Produk Digiflazz
        </div>
        <div class="text-xl font-bold mt-1">
          {{ activeProductsCount }} <span class="text-xs font-normal text-muted">/ {{ products.length }} aktif</span>
        </div>
        <div
          class="text-xs mt-1 font-medium"
          :class="disruptedProductsCount > 0 ? 'text-warning' : 'text-muted'"
        >
          {{ disruptedProductsCount }} produk gangguan
        </div>
      </UCard>
    </div>

    <!-- Charts -->
    <div class="grid grid-cols-1 lg:grid-cols-12 gap-4">
      <UCard class="lg:col-span-6">
        <template #header>
          <div class="flex items-center justify-between">
            <h2 class="text-sm font-semibold flex items-center gap-1.5">
              <UIcon
                name="i-lucide-bar-chart-3"
                class="size-4 text-primary"
              />
              <span>Tren Omzet &amp; Order (7 Hari Terakhir)</span>
            </h2>
            <span class="text-xs text-muted">Harian</span>
          </div>
        </template>

        <div class="h-44 flex items-end justify-between gap-2 pt-4">
          <div
            v-for="day in dailyTrend"
            :key="day.key"
            class="flex-1 flex flex-col items-center gap-1.5 h-full justify-end group"
            :title="`${day.label}: ${day.count} order (${formatRupiah(day.revenue)})`"
          >
            <span class="text-[10px] font-medium text-muted opacity-0 group-hover:opacity-100 transition-opacity">
              {{ day.count }}x
            </span>
            <div class="w-full max-w-10 flex items-end justify-center h-28 bg-elevated rounded-md overflow-hidden p-0.5">
              <div
                class="w-full rounded-sm transition-all duration-300"
                :class="day.revenue > 0 ? 'bg-primary' : day.count > 0 ? 'bg-secondary' : 'bg-muted/30'"
                :style="{ height: `${day.heightPct}%` }"
              />
            </div>
            <span class="text-[11px] text-muted whitespace-nowrap">
              {{ day.label }}
            </span>
          </div>
        </div>
      </UCard>

      <UCard class="lg:col-span-3">
        <template #header>
          <h2 class="text-sm font-semibold flex items-center gap-1.5">
            <UIcon
              name="i-lucide-pie-chart"
              class="size-4 text-primary"
            />
            <span>Status Transaksi</span>
          </h2>
        </template>

        <div class="flex flex-col items-center justify-center gap-4 py-1">
          <div class="relative size-28">
            <svg
              viewBox="0 0 100 100"
              class="size-full -rotate-90"
            >
              <circle
                cx="50"
                cy="50"
                r="36"
                fill="none"
                stroke="currentColor"
                stroke-width="12"
                class="text-muted/20"
              />
              <circle
                v-for="seg in statusBreakdown.segments"
                :key="seg.label"
                cx="50"
                cy="50"
                r="36"
                fill="none"
                stroke="currentColor"
                stroke-width="12"
                :class="seg.colorClass"
                :stroke-dasharray="seg.dashArray"
                :stroke-dashoffset="seg.dashOffset"
              />
            </svg>
            <div class="absolute inset-0 flex flex-col items-center justify-center">
              <span class="text-lg font-bold">{{ statusBreakdown.total }}</span>
              <span class="text-[10px] text-muted">Order</span>
            </div>
          </div>

          <div class="w-full space-y-1 text-xs">
            <div
              v-for="seg in statusBreakdown.segments"
              :key="seg.label"
              class="flex items-center justify-between"
            >
              <span class="flex items-center gap-1.5">
                <span
                  class="inline-block size-2 rounded-full bg-current"
                  :class="seg.colorClass"
                />
                <span>{{ seg.label }}</span>
              </span>
              <span class="font-semibold">{{ seg.count }} ({{ seg.pct }}%)</span>
            </div>
          </div>
        </div>
      </UCard>

      <UCard class="lg:col-span-3">
        <template #header>
          <h2 class="text-sm font-semibold flex items-center gap-1.5">
            <UIcon
              name="i-lucide-trending-up"
              class="size-4 text-primary"
            />
            <span>Kategori Terlaris</span>
          </h2>
        </template>

        <div
          v-if="topCategories.length === 0"
          class="text-xs text-muted py-10 text-center"
        >
          Belum ada data transaksi.
        </div>
        <div
          v-else
          class="space-y-3"
        >
          <div
            v-for="cat in topCategories"
            :key="cat.category"
            class="space-y-1 text-xs"
          >
            <div class="flex items-center justify-between">
              <span class="font-medium truncate">{{ cat.category }}</span>
              <span class="text-muted">{{ cat.count }} order</span>
            </div>
            <div class="h-2 w-full rounded-full bg-elevated overflow-hidden">
              <div
                class="h-full rounded-full bg-primary transition-all duration-300"
                :style="{ width: `${cat.pct}%` }"
              />
            </div>
          </div>
        </div>
      </UCard>
    </div>
  </div>
</template>
