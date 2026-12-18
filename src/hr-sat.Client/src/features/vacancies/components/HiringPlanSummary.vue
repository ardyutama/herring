<script setup lang="ts">
import { computed } from 'vue'
import type { VacancyHiring } from '../api'
import { hiringProgressText, hiringShortage, isFilled } from '../hiring'

const props = withDefaults(
  defineProps<{
    hiring?: VacancyHiring | null
    variant?: 'summary' | 'context'
  }>(),
  { variant: 'summary' },
)

const shortage = computed(() => {
  const hiring = props.hiring
  return hiring ? hiringShortage(hiring) : null
})

const filled = computed(() => (props.hiring ? isFilled(props.hiring) : false))
</script>

<template>
  <section
    v-if="props.variant === 'summary'"
    class="herring-card flex flex-col gap-2 p-4"
    aria-label="Hiring plan"
  >
    <div class="flex items-center justify-between gap-2">
      <h2 class="herring-label">Hiring plan</h2>
      <span v-if="filled" class="herring-badge herring-badge-filled">
        <UIcon name="i-lucide-check" class="size-3" aria-hidden="true" />
        Filled
      </span>
    </div>

    <dl v-if="props.hiring" class="grid grid-cols-3 gap-2">
      <div class="flex flex-col">
        <dd class="order-first font-mono text-[22px] leading-[1.1] font-semibold text-ink">
          {{ props.hiring.neededHires }}
        </dd>
        <dt class="text-xs text-slate-ink">Needed hires</dt>
      </div>
      <div class="flex flex-col">
        <dd class="order-first font-mono text-[22px] leading-[1.1] font-semibold text-ink">
          {{ props.hiring.activeHires }}
        </dd>
        <dt class="text-xs text-slate-ink">Active hires</dt>
      </div>
      <div class="flex flex-col">
        <dd class="order-first font-mono text-[22px] leading-[1.1] font-semibold text-ink">
          {{ shortage }}
        </dd>
        <dt class="text-xs text-slate-ink">Still needed</dt>
      </div>
    </dl>
    <p v-else class="text-[13px] text-slate-ink">No hiring target set</p>
    <p v-if="props.hiring" class="text-[13px] text-slate-ink">Staffing target for this vacancy</p>
  </section>

  <section
    v-else
    class="border-b border-line-subtle bg-surface-subtle px-3.5 py-2"
    aria-label="Candidate workspace hiring plan"
  >
    <div class="flex flex-wrap items-center gap-x-3 gap-y-1 text-[13px]">
      <span class="herring-label">Hiring plan</span>
      <template v-if="props.hiring">
        <span class="font-mono text-ink tabular-nums">{{ hiringProgressText(props.hiring) }}</span>
        <span v-if="filled" class="herring-badge herring-badge-filled">
          <UIcon name="i-lucide-check" class="size-3" aria-hidden="true" />
          Filled
        </span>
      </template>
      <span v-else class="text-slate-ink">No hiring target set</span>
    </div>
  </section>
</template>
