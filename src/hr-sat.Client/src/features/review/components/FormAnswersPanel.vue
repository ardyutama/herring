<script setup lang="ts">
import { computed } from 'vue'
import { formatReceivedAt, normalizeCvLink } from '@/features/candidates/format'
import type { FormAnswerRow } from '../format'
import type { FormAnswersViewState } from '../useFormAnswers'

// Form Answers takes the review grid's dominant slot for form-sourced
// candidates: the vacancy's picked, role-less columns in column order, rendered
// read-only from the stored raw Form Response (issue 04, grill decision 5).
const props = defineProps<{
  state: Exclude<FormAnswersViewState, 'idle'>
  answers: FormAnswerRow[]
  error: string | null
  /** The form Timestamp (system data); raw or parsed ISO. */
  submittedAt: string | null
  isResubmitted: boolean
  /** The stored CV link; null when the cell is empty. */
  cvLink: string | null
  /** The form layout is still loading, so the CV-link state is unknown. */
  cvLinkPending: boolean
}>()

const emit = defineEmits<{
  retry: []
}>()

const submittedAtLabel = computed(() =>
  props.submittedAt ? formatReceivedAt(props.submittedAt) : null,
)
const safeCvLink = computed(() => normalizeCvLink(props.cvLink))
</script>

<template>
  <section class="flex min-w-0 flex-1 flex-col gap-3 bg-evidence-canvas p-5" aria-label="Form answers">
    <div class="flex flex-wrap items-center justify-between gap-3 rounded-[12px] bg-white px-4 py-3.5">
      <div class="min-w-0">
        <h2 class="herring-label">Form answers</h2>
        <p class="m-0 mt-1 flex flex-wrap items-center gap-x-1.5 gap-y-1 text-[13px] text-slate-ink">
          <span>Form Response</span>
          <template v-if="submittedAtLabel">
            <span aria-hidden="true">·</span>
            <span>Submitted <span class="font-mono font-semibold text-ink">{{ submittedAtLabel }}</span></span>
          </template>
          <span v-if="isResubmitted" class="herring-badge herring-badge-resubmitted">Resubmitted</span>
        </p>
      </div>

      <!-- The CV link is the primary header action; the disabled gap state
           never hides, so HR sees the missing link (decision 1). -->
      <USkeleton v-if="cvLinkPending" class="h-9 w-28 rounded-[10px]" aria-hidden="true" />
      <UButton
        v-else-if="safeCvLink"
        :to="safeCvLink"
        target="_blank"
        rel="noopener"
        icon="i-lucide-external-link"
        color="primary"
        variant="solid"
        aria-keyshortcuts="C"
        title="Open CV in a new tab (C)"
      >
        Open CV
        <kbd class="herring-kbd bg-white/25" aria-hidden="true">C</kbd>
      </UButton>
      <UButton
        v-else
        disabled
        icon="i-lucide-file-warning"
        color="neutral"
        variant="outline"
        title="No valid CV link in the form response"
      >
        No CV link
      </UButton>
    </div>

    <div class="rounded-[12px] bg-white px-[18px] py-1.5">
      <!-- Shape-matched skeleton while the layout loads (ADR-0008 #14). -->
      <div
        v-if="state === 'loading'"
        class="flex flex-col gap-5 py-3"
        aria-busy="true"
        aria-label="Loading form answers"
      >
        <div v-for="n in 4" :key="n" class="flex flex-col gap-1.5">
          <USkeleton class="h-3 w-28" />
          <USkeleton class="h-4 w-3/4" />
        </div>
      </div>

      <div
        v-else-if="state === 'error'"
        class="flex flex-col items-center gap-3 px-4 py-16 text-center"
        role="alert"
      >
        <UIcon name="i-lucide-file-x-2" class="size-8 text-slate-ink" aria-hidden="true" />
        <p class="m-0 text-sm text-slate-ink">{{ error ?? "Couldn't load the form answers." }}</p>
        <UButton color="neutral" variant="outline" @click="emit('retry')">Try again</UButton>
      </div>

      <p v-else-if="answers.length === 0" class="m-0 px-4 py-16 text-center text-sm text-slate-ink">
        This response has no picked columns to show.
      </p>

      <dl v-else class="m-0 flex flex-col divide-y divide-line-subtle">
        <div v-for="answer in answers" :key="answer.ordinal" class="flex flex-col gap-1 py-3">
          <dt class="text-[14px]">
            <span class="font-mono text-[11.5px] font-normal text-[#5b6a7e]">{{ answer.ordinal }} · </span><span class="font-bold text-ink">{{ answer.label }}</span><span
              v-if="answer.header"
              class="font-mono text-[11.5px] font-normal text-[#5b6a7e]"
            > · {{ answer.header }}</span>
          </dt>
          <!-- Raw cell verbatim: multi-line text wraps, long URLs break. -->
          <dd
            class="m-0 min-w-0 whitespace-pre-wrap break-words text-[14.5px] leading-6"
            :class="answer.value.trim() ? 'text-ink' : 'italic text-slate-ink'"
          >{{ answer.value.trim() ? answer.value : 'No answer' }}</dd>
        </div>
      </dl>
    </div>
  </section>
</template>

