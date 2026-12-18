<script setup lang="ts">
import { computed } from 'vue'
import type { CandidateScreening } from '../api'

const props = defineProps<{
  /** The candidate's screening disposition; the notice renders only when screened out. */
  screening: CandidateScreening | null
}>()

// Advisory chrome in warm amber, never an alarm: screening is a computed
// disposition and it never decides for HR.
const title = computed(() => {
  const count = props.screening?.firedRules.length ?? 0
  return count === 1 ? 'Screened out by 1 rule' : `Screened out by ${count} rules`
})
</script>

<template>
  <div
    v-if="screening?.screenedOut"
    data-testid="screened-out-notice"
    class="flex items-start gap-2.5 bg-[#fdf0cd] px-5 py-2.5 text-[13.5px] text-[#5e3300]"
  >
    <UIcon name="i-lucide-filter" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
    <div class="min-w-0">
      <p class="m-0 font-bold">{{ title }}</p>
      <span class="mt-1 flex flex-wrap items-center gap-1.5">
        <span
          v-for="rule in screening.firedRules"
          :key="rule.index"
          class="herring-chip herring-chip-rule"
        >
          {{ rule.display }}
        </span>
      </span>
      <p class="m-0 mt-1.5">Screening never decides for you — review, flag, or shortlist as usual.</p>
    </div>
  </div>
</template>
