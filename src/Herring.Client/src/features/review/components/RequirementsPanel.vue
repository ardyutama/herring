<script setup lang="ts">
import { computed } from 'vue'
import type { CandidateRequirementReview } from '../api'
import { requirementShortcutKeys } from '../useReviewShortcuts'
import type { VacancyRequirement } from '@/features/vacancies/api'

const props = withDefaults(
  defineProps<{
    requirements: VacancyRequirement[]
    reviews: CandidateRequirementReview[]
    savingRequirementId: number | null
    error: string | null
    readonly?: boolean
  }>(),
  { readonly: false },
)

const emit = defineEmits<{
  toggle: [requirementId: number, confirmed: boolean]
}>()

// Requirements render in vacancy order (ADR-0008 #13 / S4 spec).
const ordered = computed(() => [...props.requirements].sort((a, b) => a.position - b.position))
const confirmedIds = computed(
  () =>
    new Set(
      props.reviews
        .filter((review) => review.confirmed)
        .map((review) => review.requirementId),
    ),
)
const confirmedCount = computed(() => confirmedIds.value.size)

function isConfirmed(requirementId: number): boolean {
  return confirmedIds.value.has(requirementId)
}

function toRequirementId(value: string): number {
  return Number(value)
}

function shortcutFor(index: number): string | undefined {
  return requirementShortcutKeys[index]
}
</script>

<template>
  <section class="herring-card p-4" aria-label="Manual requirement review">
    <div class="mb-2 flex items-baseline justify-between gap-3">
      <h2 class="herring-label">Requirements checklist</h2>
      <span class="herring-label tabular-nums">
        {{ confirmedCount }} / {{ ordered.length }} confirmed
      </span>
    </div>
    <p v-if="error" class="mb-3 text-sm text-error" role="alert">{{ error }}</p>
    <ul class="m-0 flex list-none flex-col p-0">
      <li v-for="(requirement, index) in ordered" :key="requirement.id">
        <label
          class="flex min-h-10 cursor-pointer items-center gap-2.5 rounded-[9px] px-2.5 py-2 transition-colors duration-150 hover:bg-[#f3f8fc]"
          :class="props.readonly ? 'cursor-not-allowed' : ''"
          :title="shortcutFor(index) ? `Press ${shortcutFor(index)} to toggle this requirement` : undefined"
        >
          <span class="relative inline-flex size-[22px] shrink-0 items-center justify-center">
            <input
              type="checkbox"
              :checked="isConfirmed(toRequirementId(requirement.id))"
              :disabled="props.readonly || savingRequirementId === toRequirementId(requirement.id)"
              :aria-label="`Confirm ${requirement.phrase} requirement`"
              :aria-keyshortcuts="shortcutFor(index)"
              class="peer size-[22px] cursor-pointer appearance-none rounded-[6px] border-2 border-[#94a3b8] bg-white transition-colors checked:border-cobalt checked:bg-cobalt focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cobalt disabled:cursor-not-allowed disabled:opacity-60"
              @change="
                !props.readonly &&
                emit(
                  'toggle',
                  toRequirementId(requirement.id),
                  ($event.target as HTMLInputElement).checked,
                )
              "
            />
            <UIcon
              name="i-lucide-check"
              class="pointer-events-none absolute size-3.5 text-white opacity-0 transition-opacity peer-checked:opacity-100"
              aria-hidden="true"
            />
          </span>
          <span class="min-w-0 flex-1 font-medium text-ink">{{ requirement.phrase }}</span>
          <span v-if="shortcutFor(index)" class="shrink-0">
            <kbd class="herring-kbd text-slate-ink" aria-hidden="true">{{ shortcutFor(index) }}</kbd>
            <span class="sr-only">
              Press {{ shortcutFor(index) }} to toggle {{ requirement.phrase }}.
            </span>
          </span>
        </label>
      </li>
    </ul>
  </section>
</template>
