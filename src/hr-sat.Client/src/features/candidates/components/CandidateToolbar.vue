<script setup lang="ts">
import { computed } from 'vue'
import type { CandidateListCounts } from '../api'
import type { CandidateOutcomeFilter, CandidateStatusFilter } from '../filter'

const props = withDefaults(
  defineProps<{
    /** Server-computed counts, rendered verbatim — no client recomputation. */
    counts: CandidateListCounts
    /** A form layout makes typed contact details searchable (decision 33). */
    hasFormLayout?: boolean
  }>(),
  { hasFormLayout: false },
)

const status = defineModel<CandidateStatusFilter>('status', { required: true })
const outcome = defineModel<CandidateOutcomeFilter>('outcome', { required: true })
const query = defineModel<string>('query', { required: true })
const screenedAll = defineModel<boolean>('screened', { required: true })

const chips: { value: CandidateStatusFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'new', label: 'New' },
  { value: 'flagged', label: 'Flagged' },
  { value: 'shortlisted', label: 'Shortlisted' },
  { value: 'rejected', label: 'Rejected' },
]

const outcomeChips: { value: CandidateOutcomeFilter; label: string }[] = [
  { value: 'any', label: 'Any outcome' },
  { value: 'undecided', label: 'Bench' },
  { value: 'hired', label: 'Hired' },
  { value: 'runaway', label: 'Runaway' },
  { value: 'declined', label: 'Declined' },
]

const showOutcomeChips = computed(() => status.value === 'all' || status.value === 'shortlisted')

// The All chip carries the non-screened funnel total; both count families come
// from the server payload.
const allCount = computed(() => props.counts.outcome.any)

// The toggle is unavailable-but-explained at zero (the Send-button precedent),
// never hidden — the toolbar stays spatially stable as imports land.
const screenedDisabled = computed(() => props.counts.screenedOut === 0)

const searchPlaceholder = computed(() =>
  props.hasFormLayout ? 'Name, email, or phone' : 'Name, sender email, or subject',
)

function countFor(value: CandidateStatusFilter): number {
  return value === 'all' ? allCount.value : props.counts.status[value]
}

function outcomeCountFor(value: CandidateOutcomeFilter): number {
  return props.counts.outcome[value]
}
</script>

<template>
  <div class="flex flex-col border-b border-line">
    <div class="flex flex-wrap items-center gap-x-3.5 gap-y-2.5 px-3.5 py-3">
      <div class="herring-seg" role="group" aria-label="Filter by review status">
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
        :placeholder="searchPlaceholder"
        aria-label="Search candidates"
        class="w-full lg:w-72"
        :ui="{ base: 'h-[38px] rounded-[10px] bg-white ring-line' }"
      />
      <div class="ml-auto flex items-center gap-2 max-lg:ml-0 lg:ml-0">
        <UTooltip
          :text="'No screened-out candidates in this round.'"
          :disabled="!screenedDisabled"
        >
          <UCheckbox
            v-model="screenedAll"
            label="Show screened out"
            :disabled="screenedDisabled"
          />
        </UTooltip>
        <span class="font-mono text-[13px] text-slate-ink tabular-nums">{{ counts.screenedOut }}</span>
      </div>
    </div>
    <Transition name="herring-collapse">
      <div v-if="showOutcomeChips" class="grid">
        <div class="min-h-0 overflow-hidden">
          <div
            class="flex flex-wrap items-center gap-x-3.5 gap-y-2 border-t border-line-subtle bg-[#fbfdff] px-3.5 py-2"
            role="group"
            aria-label="Filter by hire outcome"
          >
            <span class="herring-label font-medium tracking-[0.06em]">Hire outcome</span>
            <div class="herring-seg">
              <button
                v-for="chip in outcomeChips"
                :key="chip.value"
                type="button"
                class="herring-seg-btn"
                :aria-pressed="outcome === chip.value"
                @click="outcome = chip.value"
              >
                {{ chip.label }}
                <span
                  v-if="chip.value !== 'any'"
                  class="font-mono text-xs font-medium text-slate-ink tabular-nums"
                >{{ outcomeCountFor(chip.value) }}</span>
              </button>
            </div>
          </div>
        </div>
      </div>
    </Transition>
  </div>
</template>
