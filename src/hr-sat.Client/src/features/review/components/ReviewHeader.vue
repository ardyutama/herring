<script setup lang="ts">
import { formatDate } from '@/features/vacancies/format'
import type { CandidateHireOutcome, CandidateReviewStatus } from '@/features/candidates/api'
import type { LocationQueryRaw } from 'vue-router'

const reviewStatusBadges: Record<CandidateReviewStatus, { label: string; icon?: string }> = {
  new: { label: 'New' },
  flagged: { label: 'Flagged', icon: 'i-lucide-flag' },
  shortlisted: { label: 'Shortlisted', icon: 'i-lucide-check' },
  rejected: { label: 'Rejected', icon: 'i-lucide-x' },
}

const hireOutcomeBadges: Record<Exclude<CandidateHireOutcome, 'none'>, { label: string; icon?: string }> = {
  hired: { label: 'Hired', icon: 'i-lucide-check' },
  runaway: { label: 'Runaway', icon: 'i-lucide-triangle-alert' },
  declined: { label: 'Declined' },
}

defineProps<{
  vacancyId: string
  title: string
  /** The candidate's display name, the page's h1. */
  candidateName: string
  openedOn: string
  /** Round number of this review; null while the vacancy rounds are unknown. */
  roundNumber: number | null
  /** 1-based position of the current candidate; 0 while unknown. */
  position: number
  total: number
  processed: number
  progressTotal: number
  backQuery: LocationQueryRaw
  reviewStatus: CandidateReviewStatus
  hireOutcome: CandidateHireOutcome
  isResubmitted: boolean
}>()

// Mobile-only pane switch; at lg both panes show side by side.
const pane = defineModel<'evidence' | 'review'>('pane', { default: 'evidence' })
</script>

<template>
  <header class="flex shrink-0 flex-wrap items-center justify-between gap-x-4 gap-y-2 border-b border-line bg-white px-3.5 py-2.5 md:px-5 md:py-3">
    <div class="min-w-0">
      <nav class="mb-0.5 flex items-center gap-1.5 text-[13px] text-slate-ink" aria-label="Breadcrumb">
        <RouterLink
          :to="{ name: 'vacancy-detail', params: { id: vacancyId }, query: backQuery }"
          aria-label="Back to candidate list"
          title="Back to candidate list"
          class="inline-flex min-w-0 items-center gap-1 rounded-md font-medium text-slate-ink hover:text-cobalt"
        >
          <UIcon name="i-lucide-chevron-left" class="size-3.5 shrink-0" aria-hidden="true" />
          <span class="truncate">{{ title }}</span>
        </RouterLink>
        <span aria-hidden="true">/</span>
        <span v-if="roundNumber !== null" class="shrink-0">Round {{ roundNumber }}</span>
        <span v-else class="shrink-0">Opened {{ formatDate(openedOn) }}</span>
      </nav>
      <h1 class="flex flex-wrap items-center gap-2.5 font-display text-[22px] leading-tight font-bold text-ink">
        {{ candidateName }}
        <span
          class="herring-badge"
          :class="`herring-badge-${reviewStatus}`"
          :aria-label="`Review status: ${reviewStatusBadges[reviewStatus].label}`"
        >
          <UIcon
            v-if="reviewStatusBadges[reviewStatus].icon"
            :name="reviewStatusBadges[reviewStatus].icon!"
            class="size-3"
            aria-hidden="true"
          />
          {{ reviewStatusBadges[reviewStatus].label }}
        </span>
        <span
          v-if="hireOutcome !== 'none'"
          class="herring-badge"
          :class="`herring-badge-${hireOutcome}`"
          :aria-label="`Hire outcome: ${hireOutcomeBadges[hireOutcome].label}`"
        >
          <UIcon
            v-if="hireOutcomeBadges[hireOutcome].icon"
            :name="hireOutcomeBadges[hireOutcome].icon!"
            class="size-3"
            aria-hidden="true"
          />
          {{ hireOutcomeBadges[hireOutcome].label }}
        </span>
        <span
          v-else-if="reviewStatus === 'shortlisted'"
          class="herring-badge herring-badge-bench"
          aria-label="Hire outcome: Bench"
        >
          Bench
        </span>
        <UTooltip
          v-if="isResubmitted"
          text="A newer form response replaced the stored one on a later upload. Review status, notes, and typed details were kept."
        >
          <span class="herring-badge herring-badge-resubmitted">Resubmitted</span>
        </UTooltip>
      </h1>
    </div>

    <div class="flex flex-wrap items-center gap-3">
      <div class="text-right font-mono leading-[1.25] tabular-nums text-slate-ink">
        <span class="block text-[13px] font-medium text-slate-ink" aria-label="Candidate position">
          {{ position }} / {{ total }}
        </span>
        <span class="block text-[11.5px] font-medium text-slate-ink" aria-label="Vacancy progress">
          {{ processed }} / {{ progressTotal }} reviewed
        </span>
      </div>
      <div class="herring-seg lg:hidden" role="group" aria-label="Workspace pane">
        <button
          type="button"
          class="herring-seg-btn"
          :aria-pressed="pane === 'evidence'"
          @click="pane = 'evidence'"
        >Evidence</button>
        <button
          type="button"
          class="herring-seg-btn"
          :aria-pressed="pane === 'review'"
          @click="pane = 'review'"
        >Review</button>
      </div>
    </div>
  </header>
</template>

