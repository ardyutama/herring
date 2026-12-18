<script setup lang="ts">
import { computed } from 'vue'
import type { CandidateSummary } from '@/features/candidates/api'
import { candidateDisplayName } from '@/features/candidates/format'
import type { EmailTemplateKind, RenderedMessage } from '@/features/email-templates/api'
import { emailTemplateKindLabel } from '@/features/email-templates/format'
import {
  mailtoHref,
  preparedSummaryParts,
  type PreparedMessageAudience,
  type PreparedMessageTab,
} from '../format'
import type { PreparedMessageRow, PreparedMessagesViewState } from '../usePreparedMessages'

const open = defineModel<boolean>('open', { required: true })
const activeTab = defineModel<PreparedMessageTab>('activeTab', { default: 'messages' })
const audience = defineModel<PreparedMessageAudience>('audience', { default: 'all' })

const props = defineProps<{
  vacancyTitle: string
  roundName: string
  singleCandidate?: boolean
  viewState: PreparedMessagesViewState
  loadError: string | null
  rows: PreparedMessageRow[]
  missingEmail: CandidateSummary[]
  excludedUndecided: number
  excludedOutcome: number
  excludedScreenedOut: number
  missingTemplateKinds: EmailTemplateKind[]
  copiedCandidateId: number | null
}>()

const emit = defineEmits<{
  'open-review': [candidate: CandidateSummary]
  retry: [candidate: CandidateSummary]
  copy: [candidate: CandidateSummary, message: RenderedMessage]
  reload: []
}>()

const audienceItems: Array<{ value: PreparedMessageAudience; label: string }> = [
  { value: 'all', label: 'All contactable (Bench + Rejected)' },
  { value: 'shortlisted', label: 'Shortlisted (Bench)' },
  { value: 'rejected', label: 'Rejected' },
]

const description = computed(() => {
  const scope = props.vacancyTitle ? `${props.vacancyTitle} · ${props.roundName}` : props.roundName
  return `${scope}. Eligible Contactable Candidates are Rejected or Shortlisted on the Bench with an email address.`
})

const summary = computed(() =>
  preparedSummaryParts({
    ready: props.rows.length,
    undecided: props.excludedUndecided,
    outcomeRecorded: props.excludedOutcome,
    screenedOut: props.excludedScreenedOut,
    missingEmail: props.missingEmail.length,
  }),
)

const showEmpty = computed(
  () => props.rows.length === 0 && props.missingTemplateKinds.length === 0,
)

const statusPills: Record<
  CandidateSummary['reviewStatus'],
  { label: string; tone: string; icon?: string }
> = {
  new: { label: 'New', tone: 'herring-badge-new' },
  flagged: { label: 'Flagged', tone: 'herring-badge-flagged', icon: 'i-lucide-flag' },
  shortlisted: { label: 'Shortlisted', tone: 'herring-badge-shortlisted', icon: 'i-lucide-check' },
  rejected: { label: 'Rejected', tone: 'herring-badge-rejected', icon: 'i-lucide-x' },
}
</script>

<template>
  <UModal
    v-model:open="open"
    title="Prepared Messages"
    :description="description"
    :ui="{
      content: 'sm:max-w-[760px] rounded-[16px] divide-y-0 overflow-hidden',
      header: 'px-[22px] pt-5 pb-3.5 pr-12',
      title: 'font-display text-[21px] font-bold text-ink',
      description: 'mt-1 text-[13.5px] text-slate-ink',
      body: 'px-[22px] pt-0 pb-[18px]',
      footer: 'justify-end border-t border-line-subtle bg-surface-subtle px-[22px] py-3.5',
    }"
  >
    <template #body>
      <div class="flex flex-col">
        <div
          role="tablist"
          aria-label="Prepared Messages sections"
          class="-mx-[22px] mb-3.5 flex gap-0.5 border-b border-line px-[22px]"
        >
          <button
            type="button"
            role="tab"
            :aria-selected="activeTab === 'messages'"
            class="-mb-px cursor-pointer border-b-[3px] px-3 py-2.5 text-[14.5px] font-semibold transition-colors"
            :class="
              activeTab === 'messages'
                ? 'border-cobalt text-cobalt'
                : 'border-transparent text-slate-ink hover:text-ink'
            "
            @click="activeTab = 'messages'"
          >
            Messages
          </button>
          <button
            type="button"
            role="tab"
            :aria-selected="activeTab === 'templates'"
            class="-mb-px cursor-pointer border-b-[3px] px-3 py-2.5 text-[14.5px] font-semibold transition-colors"
            :class="
              activeTab === 'templates'
                ? 'border-cobalt text-cobalt'
                : 'border-transparent text-slate-ink hover:text-ink'
            "
            @click="activeTab = 'templates'"
          >
            Edit Templates
          </button>
        </div>

        <div v-if="activeTab === 'messages'" role="tabpanel" class="flex flex-col gap-3">
          <div
            v-if="viewState === 'loading'"
            class="flex flex-col gap-3"
            aria-busy="true"
            aria-label="Loading prepared messages"
          >
            <USkeleton class="h-9 w-56 rounded-[9px]" />
            <USkeleton class="h-10 w-full rounded-[10px]" />
            <USkeleton class="h-28 w-full rounded-[12px]" />
            <USkeleton class="h-28 w-full rounded-[12px]" />
          </div>

          <UAlert
            v-else-if="viewState === 'error'"
            class="shrink-0"
            color="error"
            variant="subtle"
            icon="i-lucide-triangle-alert"
            title="Couldn't load email templates"
            :description="loadError ?? undefined"
            role="alert"
            :actions="[
              {
                label: 'Try again',
                color: 'error',
                variant: 'outline',
                onClick: () => emit('reload'),
              },
            ]"
          />

          <template v-else>
            <div v-if="!props.singleCandidate" class="flex flex-col gap-1.5">
              <label for="prepared-messages-audience" class="text-[13px] font-semibold text-ink">
                Audience
              </label>
              <USelect
                id="prepared-messages-audience"
                v-model="audience"
                :items="audienceItems"
                value-key="value"
                label-key="label"
                aria-label="Audience"
                class="w-full max-w-[300px]"
              />
            </div>

            <p class="rounded-[10px] bg-[#eef3f9] px-3 py-2.5 text-[13.5px] text-ink">
              <strong class="font-semibold">{{ summary.readyCount }}</strong>
              {{ summary.readyCount === 1 ? 'message' : 'messages' }} ready<template
                v-if="summary.leftOutCount > 0"
              >
                · <strong class="font-semibold">{{ summary.leftOutCount }}</strong> left out:
                {{ summary.reasons.join(', ') }}.</template
              ><template v-else>.</template>
            </p>

            <UAlert
              v-for="kind in missingTemplateKinds"
              :key="kind"
              class="shrink-0"
              color="warning"
              variant="subtle"
              icon="i-lucide-file-warning"
              :title="`No ${emailTemplateKindLabel(kind).toLowerCase()} template yet`"
              description="Create it to prepare these messages."
              :actions="[
                {
                  label: 'Create template',
                  color: 'warning',
                  variant: 'outline',
                  onClick: () => {
                    activeTab = 'templates'
                  },
                },
              ]"
            />

            <ul v-if="rows.length > 0" class="flex flex-col gap-2.5">
              <li
                v-for="row in rows"
                :key="row.candidate.id"
                class="flex flex-col gap-2 rounded-[12px] border border-line bg-white px-3.5 py-3"
              >
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-[13px]">
                    <span class="font-semibold text-ink">
                      {{ candidateDisplayName(row.candidate) }}
                    </span>
                    <span
                      class="herring-badge"
                      :class="statusPills[row.candidate.reviewStatus].tone"
                    >
                      <UIcon
                        v-if="statusPills[row.candidate.reviewStatus].icon"
                        :name="statusPills[row.candidate.reviewStatus].icon!"
                        class="size-3"
                        aria-hidden="true"
                      />
                      {{ statusPills[row.candidate.reviewStatus].label }}
                    </span>
                    <span class="min-w-0 truncate text-slate-ink">
                      &lt;{{ row.candidate.contactEmail }}&gt;
                    </span>
                  </div>

                  <div v-if="row.state.kind === 'ready'" class="flex shrink-0 flex-wrap gap-1.5">
                    <a
                      class="inline-flex h-8 items-center gap-1.5 rounded-lg border border-line bg-white px-[11px] text-[13px] font-semibold text-ink no-underline transition-colors hover:border-[#b9c9dc] hover:bg-surface-subtle focus-visible:outline-2 focus-visible:outline-primary"
                      :href="
                        mailtoHref(
                          row.candidate.contactEmail ?? '',
                          row.state.message.subject,
                          row.state.message.body,
                        )
                      "
                    >
                      <UIcon name="i-lucide-mail" class="size-3.5" aria-hidden="true" />
                      Open in mail client
                    </a>
                    <UButton
                      color="neutral"
                      variant="outline"
                      size="sm"
                      :icon="
                        copiedCandidateId === row.candidate.id ? 'i-lucide-check' : 'i-lucide-copy'
                      "
                      @click="emit('copy', row.candidate, row.state.message)"
                    >
                      {{ copiedCandidateId === row.candidate.id ? 'Copied' : 'Copy' }}
                    </UButton>
                  </div>
                </div>

                <div
                  v-if="row.state.kind === 'loading'"
                  class="flex flex-col gap-2"
                  aria-busy="true"
                  aria-label="Preparing message"
                >
                  <USkeleton class="h-4 w-2/3" />
                  <USkeleton class="h-12 w-full" />
                </div>

                <UAlert
                  v-if="row.state.kind === 'error'"
                  class="shrink-0"
                  color="error"
                  variant="subtle"
                  icon="i-lucide-triangle-alert"
                  title="Couldn't prepare this message"
                  :description="row.state.message"
                  :actions="[
                    {
                      label: 'Try again',
                      color: 'error',
                      variant: 'outline',
                      onClick: () => emit('retry', row.candidate),
                    },
                  ]"
                />

                <template v-if="row.state.kind === 'ready'">
                  <p class="text-[12.5px] text-slate-ink">
                    Subject: {{ row.state.message.subject }}
                  </p>
                  <pre class="m-0 whitespace-pre-wrap font-sans text-[13.5px] leading-[1.5] text-ink">{{
                    row.state.message.body
                  }}</pre>
                </template>
              </li>
            </ul>

            <div
              v-if="showEmpty"
              class="flex flex-col items-center gap-2 px-5 py-9 text-center text-slate-ink"
            >
              <h3 class="font-display text-[18px] font-bold text-ink">No contactable candidates</h3>
              <p class="max-w-md text-[13.5px]">
                Contactable candidates are Rejected or on the Shortlisted Bench with an email
                address.
              </p>
              <UButton
                color="neutral"
                variant="outline"
                size="sm"
                icon="i-lucide-pencil"
                class="mt-1"
                @click="activeTab = 'templates'"
              >
                Edit Templates
              </UButton>
            </div>

            <section
              v-if="missingEmail.length > 0"
              aria-label="Needs an email address"
              class="mt-1 flex flex-col gap-1"
            >
              <h3 class="text-[13px] font-semibold text-ink">Needs an email address</h3>
              <ul class="flex flex-col divide-y divide-line-subtle">
                <li
                  v-for="candidate in missingEmail"
                  :key="candidate.id"
                  class="flex items-center justify-between gap-2.5 py-2"
                >
                  <span class="min-w-0 text-[13.5px]">
                    <strong class="font-semibold text-ink">
                      {{ candidateDisplayName(candidate) }}
                    </strong>
                    <span class="text-[12.5px] text-slate-ink"> · no email on file</span>
                  </span>
                  <UButton
                    color="neutral"
                    variant="outline"
                    size="sm"
                    trailing-icon="i-lucide-arrow-right"
                    @click="emit('open-review', candidate)"
                  >
                    Add email in review
                  </UButton>
                </li>
              </ul>
            </section>
          </template>
        </div>

        <div v-else role="tabpanel">
          <slot name="templates" />
        </div>
      </div>
    </template>

    <template #footer>
      <UButton color="neutral" variant="outline" @click="open = false">Done</UButton>
    </template>
  </UModal>
</template>
