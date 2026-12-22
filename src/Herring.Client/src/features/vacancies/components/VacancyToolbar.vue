<script setup lang="ts">
import type { VacancyStatusFilter } from '../useVacancies'

const props = defineProps<{
  counts: { open: number; closed: number }
}>()

const status = defineModel<VacancyStatusFilter>('status', { required: true })
const query = defineModel<string>('query', { required: true })

const chips: { value: VacancyStatusFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'open', label: 'Open' },
  { value: 'closed', label: 'Closed' },
]

function countFor(value: VacancyStatusFilter): number {
  return value === 'all' ? props.counts.open + props.counts.closed : props.counts[value]
}
</script>

<template>
  <div class="flex flex-col items-start gap-3 sm:flex-row sm:items-center">
    <div class="herring-seg" role="group" aria-label="Filter by vacancy status">
      <button
        v-for="chip in chips"
        :key="chip.value"
        type="button"
        class="herring-seg-btn"
        :aria-pressed="status === chip.value"
        @click="status = chip.value"
      >
        {{ chip.label }}
        <span class="font-mono text-xs font-medium text-slate-ink tabular-nums">{{ countFor(chip.value) }}</span>
      </button>
    </div>
    <UInput
      v-model="query"
      icon="i-lucide-search"
      placeholder="Search vacancies"
      aria-label="Search vacancies"
      class="w-full sm:w-72 md:w-80"
      :ui="{ base: 'h-[38px] rounded-[10px] bg-white ring-line' }"
    />
  </div>
</template>
