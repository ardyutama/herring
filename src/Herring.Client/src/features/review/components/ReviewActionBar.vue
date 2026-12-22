<script setup lang="ts">
import UDropdownMenu from '@nuxt/ui/runtime/components/DropdownMenu.vue'
import type { DropdownMenuItem } from '@nuxt/ui'
import { computed } from 'vue'
import type { CandidateHireOutcome, CandidateReviewStatus } from '@/features/candidates/api'

interface Decision {
  status: Exclude<CandidateReviewStatus, 'new'>
  label: string
  shortcut: string
  icon: string
  tone: 'sl' | 'fl' | 'rj'
}

// Glossary verbs (ADR-0008 #11); the current status renders filled, the rest outline.
const decisions: Decision[] = [
  { status: 'shortlisted', label: 'Shortlist', shortcut: 'S', icon: 'i-lucide-check', tone: 'sl' },
  { status: 'flagged', label: 'Flag', shortcut: 'F', icon: 'i-lucide-flag', tone: 'fl' },
  { status: 'rejected', label: 'Reject', shortcut: 'R', icon: 'i-lucide-x', tone: 'rj' },
]

interface Outcome {
  outcome: Exclude<CandidateHireOutcome, 'none'>
  label: string
  shortcut: string
}

const outcomes: Outcome[] = [
  { outcome: 'hired', label: 'Mark Hired', shortcut: 'H' },
  { outcome: 'runaway', label: 'Mark Runaway', shortcut: 'U' },
  { outcome: 'declined', label: 'Mark Declined', shortcut: 'D' },
]

const props = withDefaults(
  defineProps<{
    reviewStatus: CandidateReviewStatus
    hireOutcome: CandidateHireOutcome
    canSetOutcome: boolean
    screenedOut?: boolean
    isRoundClosed: boolean
    vacancyClosed: boolean
    canPrev: boolean
    canNext: boolean
    busy?: boolean
    error?: string | null
    outcomeBusy?: boolean
    outcomeError?: string | null
    editingMode?: boolean
  }>(),
  {
    screenedOut: false,
    busy: false,
    error: null,
    outcomeBusy: false,
    outcomeError: null,
    editingMode: false,
  },
)

const emit = defineEmits<{
  prev: []
  next: []
  decide: [status: CandidateReviewStatus]
  setOutcome: [outcome: CandidateHireOutcome]
  help: []
}>()

function outcomeDisabled(outcome: Exclude<CandidateHireOutcome, 'none'>): boolean {
  if (!props.canSetOutcome || props.busy || props.outcomeBusy) {
    return true
  }
  if (outcome === 'runaway') {
    return props.hireOutcome !== 'hired'
  }
  if (outcome === 'declined') {
    return props.hireOutcome !== 'none'
  }
  return props.hireOutcome === 'hired'
}

const reviewDecisionLocked = computed(() => props.hireOutcome !== 'none')
const currentOutcome = computed(() => outcomes.find((outcome) => outcome.outcome === props.hireOutcome) ?? null)
const outcomeDisplayName = computed(() => currentOutcome.value?.label.replace('Mark ', '') ?? 'Bench')
const outcomeTriggerAriaLabel = computed(() => `Hire outcome: ${outcomeDisplayName.value}`)

const outcomeItems = computed<DropdownMenuItem[][]>(() => [
  outcomes.map((outcome) => ({
    label: outcome.label,
    kbds: [`⇧${outcome.shortcut}`],
    disabled: outcomeDisabled(outcome.outcome),
    onSelect: () => emit('setOutcome', outcome.outcome),
  })),
  [{
    label: 'Clear outcome',
    disabled: props.hireOutcome === 'none' || !props.canSetOutcome || props.busy || props.outcomeBusy,
    onSelect: () => emit('setOutcome', 'none'),
  }],
])
</script>

<template>
  <div
    class="relative z-10 flex shrink-0 flex-col gap-2 border-t border-line bg-white px-2.5 py-2 shadow-[0_-6px_20px_-12px_rgba(12,35,64,0.25)] md:px-4 md:py-2.5"
    aria-label="Review actions"
  >
    <p
      v-if="error"
      class="m-0 flex w-full items-center gap-2 rounded-lg border border-error/30 bg-error-soft px-3 py-2 text-sm text-error-fg"
      role="alert"
    >
      <UIcon name="i-lucide-triangle-alert" class="size-4 shrink-0" aria-hidden="true" />
      {{ error }}
    </p>
    <p
      v-if="outcomeError"
      class="m-0 flex w-full items-center gap-2 rounded-lg border border-error/30 bg-error-soft px-3 py-2 text-sm text-error-fg"
      role="alert"
    >
      <UIcon name="i-lucide-triangle-alert" class="size-4 shrink-0" aria-hidden="true" />
      {{ outcomeError }}
    </p>
    <div class="flex flex-wrap items-center justify-between gap-2 md:flex-nowrap md:gap-2.5">
      <UButton
        color="neutral"
        variant="outline"
        class="h-11 min-w-11 shrink-0 justify-center rounded-[10px] bg-white px-2.5 md:px-3.5"
        icon="i-lucide-chevron-left"
        :disabled="!canPrev || busy"
        aria-label="Previous candidate"
        aria-keyshortcuts="ArrowLeft"
        @click="emit('prev')"
      >
        <span class="hidden md:inline">Prev</span>
        <kbd class="herring-kbd hidden md:inline-flex" aria-hidden="true">←</kbd>
      </UButton>

      <div
        v-if="(!isRoundClosed && !vacancyClosed) || (!vacancyClosed && reviewStatus === 'shortlisted')"
        class="order-first flex w-full flex-wrap items-center gap-2 md:order-none md:w-auto md:flex-nowrap"
      >
        <div
          v-if="!isRoundClosed && !vacancyClosed"
          class="flex w-full items-center gap-2 md:w-auto"
          role="group"
          aria-label="Review decision"
        >
          <button
            v-for="decision in decisions"
            :key="decision.status"
            type="button"
            class="herring-dec flex-1 px-2 md:flex-initial md:px-4"
            :class="`herring-dec-${decision.tone}`"
            :disabled="busy || reviewDecisionLocked"
            :title="reviewDecisionLocked ? 'Clear the hire outcome before changing review status.' : undefined"
            :aria-pressed="reviewStatus === decision.status"
            :aria-keyshortcuts="decision.shortcut"
            @click="emit('decide', decision.status)"
          >
            <UIcon :name="decision.icon" class="size-4 shrink-0" aria-hidden="true" />
            <span>{{ decision.label }}</span>
            <kbd class="herring-kbd hidden md:inline-flex" aria-hidden="true">{{ decision.shortcut }}</kbd>
          </button>
        </div>

        <div
          v-if="!vacancyClosed && reviewStatus === 'shortlisted'"
          class="flex items-center"
          role="group"
          aria-label="Hire outcomes"
        >
          <UDropdownMenu
            :items="outcomeItems"
            :content="{ side: 'top', align: 'start', sideOffset: 8 }"
            :ui="{
              content: 'min-w-60 rounded-[12px] border border-line bg-white p-1.5 shadow-[0_14px_40px_-10px_rgba(12,35,64,0.35)] ring-0 divide-line-subtle',
              group: 'p-0',
              item: 'min-h-10 rounded-lg px-3 py-2.5 text-sm font-medium text-ink data-highlighted:bg-[#f1f6fb]',
              itemTrailingKbds: 'inline-flex items-center gap-0.5 shrink-0 ms-auto',
            }"
          >
            <UButton
              color="neutral"
              variant="outline"
              class="h-11 justify-between rounded-[10px] border-line bg-white px-4 font-semibold text-ink hover:border-[#b9c9dc] hover:bg-[#f8fbfe]"
              trailing-icon="i-lucide-chevron-up"
              :loading="outcomeBusy"
              :disabled="!canSetOutcome || busy"
              :aria-label="outcomeTriggerAriaLabel"
              :title="
                screenedOut
                  ? 'Adjust screening rules to resurface this candidate before recording a hire outcome.'
                  : 'Hire outcome options'
              "
            >
              <span>Hire outcome: {{ outcomeDisplayName }}</span>
            </UButton>
          </UDropdownMenu>
        </div>
      </div>

      <div class="flex shrink-0 items-center gap-2">
        <span
          class="hidden h-8 items-center gap-2 whitespace-nowrap rounded-full px-3 font-mono text-xs xl:inline-flex"
          :class="editingMode ? 'bg-[#fdecc4] text-[#6a3a00]' : 'bg-sidebar text-spring'"
          role="status"
          data-testid="review-mode-indicator"
        >
          <span
            class="size-2 rounded-full"
            :class="editingMode ? 'bg-[#b45309]' : 'bg-spring'"
            aria-hidden="true"
          />
          {{ editingMode ? 'Editing Mode · shortcuts paused' : 'Triage Mode · keys armed' }}
        </span>

        <UButton
          color="neutral"
          variant="outline"
          class="h-11 min-w-11 shrink-0 justify-center rounded-[10px] bg-white px-2.5 md:px-3.5"
          icon="i-lucide-keyboard"
          aria-label="Keyboard shortcuts"
          aria-keyshortcuts="?"
          title="Open keyboard shortcuts (?)"
          @click="emit('help')"
        >
          <span class="hidden md:inline">Shortcuts</span>
          <kbd class="herring-kbd hidden md:inline-flex" aria-hidden="true">?</kbd>
        </UButton>

        <UButton
          color="neutral"
          variant="outline"
          class="h-11 min-w-11 shrink-0 justify-center rounded-[10px] bg-white px-2.5 hover:bg-primary/10 md:px-3.5"
          trailing-icon="i-lucide-chevron-right"
          :disabled="!canNext || busy"
          aria-label="Next candidate"
          aria-keyshortcuts="ArrowRight"
          @click="emit('next')"
        >
          <span class="hidden md:inline">Next</span>
          <kbd class="herring-kbd hidden md:inline-flex" aria-hidden="true">→</kbd>
        </UButton>
      </div>
    </div>
  </div>
</template>
