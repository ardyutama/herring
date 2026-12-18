<script setup lang="ts">
import { computed } from 'vue'
import type {
  CandidateHireOutcome,
  CandidateReviewStatus,
  CandidateSummary,
} from '../api'
import type { ReceivedSort } from '../filter'
import {
  candidateDisplayName,
  contactability,
  contactBlockReason,
  formatReceivedAt,
  normalizeCvLink,
} from '../format'

const props = withDefaults(
  defineProps<{
    vacancyId: string
    candidates: CandidateSummary[]
    receivedSort: ReceivedSort
    /** Current 1-based page; the list is server-paged. */
    page: number
    pageSize: number
    /** The filtered in-scope total behind the pager and the position counter. */
    total: number
    /** A page transition is in flight: chrome holds, skeleton rows swap in. */
    pending?: boolean
    readonly?: boolean
  }>(),
  { pending: false, readonly: false },
)

const emit = defineEmits<{
  remove: [candidate: CandidateSummary]
  review: [candidate: CandidateSummary]
  send: [candidate: CandidateSummary]
  toggleReceivedSort: []
  'update:page': [page: number]
}>()

function sendLabel(candidate: CandidateSummary): string {
  const classification = contactability(candidate)
  return classification.kind === 'contactable'
    ? 'Send email'
    : `Send email — ${contactBlockReason(classification)}`
}

/** Decision 3 (issue 04): a tinted glyph badge before the name identifies the intake source. */
const sourceIcons: Record<string, string> = {
  email: 'i-lucide-mail',
  form: 'i-lucide-file-text',
}

const sourceLabels: Record<string, string> = {
  email: 'Source Email',
  form: 'Form Response',
}

const sourceTints: Record<string, string> = {
  email: 'bg-[#eaf0f7] text-slate-ink',
  form: 'bg-cobalt-tint text-cobalt',
}

function sourceIcon(candidate: CandidateSummary): string {
  return sourceIcons[candidate.intakeSource] ?? 'i-lucide-help-circle'
}

function sourceLabel(candidate: CandidateSummary): string {
  return sourceLabels[candidate.intakeSource] ?? candidate.intakeSource
}

function sourceTint(candidate: CandidateSummary): string {
  return sourceTints[candidate.intakeSource] ?? sourceTints.email!
}

interface StatusPill {
  label: string
  tone: string
  icon?: string
}

const reviewStatusPills: Record<CandidateReviewStatus, StatusPill> = {
  new: { label: 'New', tone: 'herring-badge-new' },
  flagged: { label: 'Flagged', tone: 'herring-badge-flagged', icon: 'i-lucide-flag' },
  shortlisted: { label: 'Shortlisted', tone: 'herring-badge-shortlisted', icon: 'i-lucide-check' },
  rejected: { label: 'Rejected', tone: 'herring-badge-rejected', icon: 'i-lucide-x' },
}

const hireOutcomePills: Record<Exclude<CandidateHireOutcome, 'none'>, StatusPill> = {
  hired: { label: 'Hired', tone: 'herring-badge-hired', icon: 'i-lucide-check' },
  runaway: { label: 'Runaway', tone: 'herring-badge-runaway', icon: 'i-lucide-triangle-alert' },
  declined: { label: 'Declined', tone: 'herring-badge-declined' },
}

const benchPill: StatusPill = { label: 'Bench', tone: 'herring-badge-bench' }

/** A shortlisted candidate with no recorded outcome waits on the Bench. */
function outcomePill(candidate: CandidateSummary): StatusPill | null {
  if (candidate.hireOutcome !== 'none') {
    return hireOutcomePills[candidate.hireOutcome]
  }
  return candidate.reviewStatus === 'shortlisted' ? benchPill : null
}

// Column proportions applied via <colgroup> so the semantic table keeps a fixed layout.
// Order is fixed by the S3 sketch: Candidate | Received | CV | Notes | Review status | Actions.
const columnWidths = ['27%', '16%', '10%', '20%', '18%', '6.5rem']

// The pager only exists when a second page does — a one-page round is not dead UI.
const showPagination = computed(() => props.total > props.pageSize)
const pageStart = computed(() => (props.page - 1) * props.pageSize + 1)
const pageEnd = computed(() => Math.min(props.page * props.pageSize, props.total))

/** At most two rule chips render; the rest collapse into a "+N more rules" chip. */
const MAX_VISIBLE_RULE_CHIPS = 2

function safeCvLink(candidate: CandidateSummary): string | null {
  return normalizeCvLink(candidate.cvLink)
}

function visibleRules(candidate: CandidateSummary) {
  return candidate.firedRules.slice(0, MAX_VISIBLE_RULE_CHIPS)
}

function collapsedRuleCount(candidate: CandidateSummary): number {
  return candidate.firedRules.length - MAX_VISIBLE_RULE_CHIPS
}
</script>

<template>
  <div>
    <div class="overflow-x-auto">
      <table class="ctable w-full table-fixed border-collapse md:min-w-[56rem]">
      <colgroup>
        <col v-for="width in columnWidths" :key="width" :style="{ width }" />
      </colgroup>
      <thead class="ctable__head">
        <tr>
          <th class="ctable__th" scope="col">Candidate</th>
          <th
            class="ctable__th"
            scope="col"
            :aria-sort="receivedSort === 'oldest' ? 'ascending' : 'descending'"
          >
            <button
              type="button"
              class="-mx-1 -my-0.5 inline-flex cursor-pointer items-center gap-1 rounded-md px-1 py-0.5 uppercase tracking-[0.06em] transition-colors hover:text-cobalt focus-visible:outline-2 focus-visible:outline-primary"
              :title="receivedSort === 'oldest' ? 'Oldest first - click for newest first' : 'Newest first - click for oldest first'"
              @click="emit('toggleReceivedSort')"
            >
              Received
              <UIcon
                :name="receivedSort === 'oldest' ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
                class="size-3.5"
                aria-hidden="true"
              />
            </button>
          </th>
          <th class="ctable__th" scope="col">CV</th>
          <th class="ctable__th" scope="col">Notes</th>
          <th class="ctable__th" scope="col">Review status</th>
          <th class="ctable__th" scope="col">
            <span class="sr-only">Actions</span>
          </th>
        </tr>
      </thead>

      <!-- Page transitions keep the chrome stable and swap in shape-matched
           skeleton rows (ADR-0008 #14) — no full-panel spinner. -->
      <tbody v-if="pending" class="herring-skeleton-delayed" aria-busy="true" aria-label="Loading candidates">
        <tr v-for="n in 4" :key="n" class="crow">
          <td class="ctable__col"><USkeleton class="h-4 w-3/4" /></td>
          <td class="ctable__col"><USkeleton class="h-3 w-16" /></td>
          <td class="ctable__col"><USkeleton class="h-4 w-4" /></td>
          <td class="ctable__col"><USkeleton class="h-3 w-1/2" /></td>
          <td class="ctable__col"><USkeleton class="h-5 w-20 rounded-full" /></td>
          <td class="ctable__col" />
        </tr>
      </tbody>

      <tbody v-else>
        <tr
          v-for="candidate in candidates"
          :key="candidate.id"
          class="crow cursor-pointer focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary"
          :class="{ 'crow--screened': candidate.screenedOut }"
          tabindex="0"
          :aria-label="`Open ${candidateDisplayName(candidate)} for review`"
          @click="emit('review', candidate)"
          @keydown.enter.prevent="emit('review', candidate)"
          @keydown.space.prevent="emit('review', candidate)"
        >
          <td class="ctable__col crow__name">
            <div class="flex min-w-0 items-center gap-3">
              <UTooltip :text="sourceLabel(candidate)">
                <span
                  class="grid size-[30px] shrink-0 place-items-center rounded-lg"
                  :class="sourceTint(candidate)"
                >
                  <UIcon
                    :name="sourceIcon(candidate)"
                    class="size-4"
                    :aria-label="sourceLabel(candidate)"
                  />
                </span>
              </UTooltip>
              <div class="min-w-0">
                <span
                  class="crow__name-text block max-w-full truncate text-sm font-semibold"
                  :class="candidate.screenedOut ? 'text-slate-ink' : 'text-ink'"
                >{{ candidateDisplayName(candidate) }}</span>
                <!-- Fired-rule chips stack under the name: no new column, the
                     colgroup never reflows on toggle (decision 26). -->
                <div
                  v-if="candidate.firedRules.length > 0"
                  class="mt-1 flex max-w-full flex-wrap items-center gap-1"
                >
                  <UTooltip
                    v-for="rule in visibleRules(candidate)"
                    :key="rule.index"
                    :text="rule.display"
                  >
                    <span class="crow__rule-chip herring-chip herring-chip-rule min-h-5 max-w-full truncate px-2 py-0 text-[11.5px]">
                      {{ rule.display }}
                    </span>
                  </UTooltip>
                  <UTooltip v-if="collapsedRuleCount(candidate) > 0">
                    <span class="herring-chip herring-chip-rule min-h-5 px-2 py-0 text-[11.5px]">
                      +{{ collapsedRuleCount(candidate) }} more rules
                    </span>
                    <template #content>
                      <ul class="flex max-w-72 flex-col gap-1">
                        <li
                          v-for="rule in candidate.firedRules"
                          :key="rule.index"
                        >{{ rule.display }}</li>
                      </ul>
                    </template>
                  </UTooltip>
                </div>
                <span
                  v-else
                  class="block max-w-full truncate text-[13px] text-slate-ink"
                >{{ candidate.contactEmail ?? 'No email address' }}</span>
              </div>
            </div>
          </td>

          <td class="ctable__col crow__received">
            <span class="block whitespace-nowrap text-[12.5px] text-slate-ink tabular-nums">{{ formatReceivedAt(candidate.sourceSentAt) }}</span>
          </td>

          <td class="ctable__col crow__cv">
            <!-- Decision 1 (issue 04): the CV cell is a four-state matrix. Form
                 candidates carry a Drive link, never a local PDF, so they must not
                 show the email "No CV" gap. -->
            <template v-if="candidate.intakeSource === 'form'">
              <a
                v-if="safeCvLink(candidate)"
                :href="safeCvLink(candidate)!"
                target="_blank"
                rel="noopener"
                class="inline-flex items-center gap-1.5 text-[13px] text-ink hover:text-cobalt focus-visible:outline-2 focus-visible:outline-primary"
                title="Open CV link in a new tab"
                @click.stop
              >
                <UIcon name="i-lucide-link" class="size-4 shrink-0" aria-hidden="true" />
                Link
              </a>
              <span v-else class="inline-flex items-center gap-1.5 text-[13px] text-[#5b6a7e]">
                <UIcon name="i-lucide-x" class="size-4 shrink-0" aria-hidden="true" />
                No CV link
              </span>
            </template>
            <template v-else>
              <span
                v-if="candidate.cvDocumentCount > 0"
                class="inline-flex items-center gap-1.5 text-[13px] text-ink"
                :title="candidate.cvDocumentCount === 1 ? '1 CV document' : `${candidate.cvDocumentCount} CV documents`"
              >
                <UIcon name="i-lucide-paperclip" class="size-4 shrink-0" aria-hidden="true" />
                <span aria-hidden="true">{{ candidate.cvDocumentCount === 1 ? 'CV.pdf' : `${candidate.cvDocumentCount} PDFs` }}</span>
                <span class="sr-only">{{ candidate.cvDocumentCount === 1 ? '1 CV document' : `${candidate.cvDocumentCount} CV documents` }}</span>
              </span>
              <span v-else class="inline-flex items-center gap-1.5 text-[13px] text-[#5b6a7e]">
                <UIcon name="i-lucide-x" class="size-4 shrink-0" aria-hidden="true" />
                No CV
              </span>
            </template>
          </td>

          <td class="ctable__col crow__notes-cell" :class="{ 'max-md:!hidden': !candidate.notes }">
            <span v-if="candidate.notes" class="crow__notes block truncate text-[13px] text-slate-ink max-md:whitespace-normal">{{ candidate.notes }}</span>
            <span v-else class="crow__placeholder text-[13px] text-[#64748b]">—</span>
          </td>

          <td class="ctable__col crow__status">
            <div class="flex flex-wrap items-center gap-1.5">
              <span v-if="candidate.screenedOut" class="herring-badge herring-badge-screened">
                <UIcon name="i-lucide-lock" class="size-3" aria-hidden="true" />
                Screened out
              </span>
              <span
                v-else
                class="herring-badge"
                :class="reviewStatusPills[candidate.reviewStatus].tone"
              >
                <UIcon
                  v-if="reviewStatusPills[candidate.reviewStatus].icon"
                  :name="reviewStatusPills[candidate.reviewStatus].icon!"
                  class="size-3"
                  aria-hidden="true"
                />
                {{ reviewStatusPills[candidate.reviewStatus].label }}
              </span>
              <span
                v-if="outcomePill(candidate) && !candidate.screenedOut"
                class="herring-badge"
                :class="outcomePill(candidate)!.tone"
              >
                <UIcon
                  v-if="outcomePill(candidate)!.icon"
                  :name="outcomePill(candidate)!.icon!"
                  class="size-3"
                  aria-hidden="true"
                />
                {{ outcomePill(candidate)!.label }}
              </span>
              <span v-if="candidate.isResubmitted" class="herring-badge herring-badge-resubmitted">
                Resubmitted
              </span>
            </div>
          </td>

          <td class="ctable__col ctable__col--actions text-right">
            <div class="crow__actions inline-flex items-center gap-1">
              <template v-if="!readonly">
                <UButton
                  icon="i-lucide-send"
                  color="neutral"
                  variant="ghost"
                  size="sm"
                  class="text-slate-ink"
                  :aria-label="sendLabel(candidate)"
                  :title="sendLabel(candidate)"
                  :disabled="contactability(candidate).kind !== 'contactable'"
                  @click.stop="emit('send', candidate)"
                />
                <!-- Screened-out candidates can never be deleted (decision 7);
                     the row stays fully clickable into review. -->
                <UButton
                  v-if="!candidate.screenedOut"
                  icon="i-lucide-trash-2"
                  color="error"
                  variant="ghost"
                  size="sm"
                  aria-label="Delete candidate"
                  title="Delete candidate"
                  @click.stop="emit('remove', candidate)"
                />
              </template>
            </div>
          </td>
        </tr>
      </tbody>
      </table>
    </div>

    <div
      v-if="showPagination"
      class="flex items-center justify-between gap-3 border-t border-line-subtle px-3.5 py-3"
    >
      <p class="font-mono text-[13px] text-slate-ink tabular-nums">{{ pageStart }}-{{ pageEnd }} of {{ total }}</p>
      <UPagination
        :page="page"
        :items-per-page="pageSize"
        :total="total"
        @update:page="emit('update:page', $event)"
      />
    </div>
  </div>
</template>

<style scoped>
.ctable__th {
  position: sticky;
  top: 0;
  z-index: 2;
  padding: 10px 14px;
  border-bottom: 1px solid var(--color-line);
  background: #f8fbfe;
  font-family: var(--font-mono);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0.06em;
  text-align: left;
  text-transform: uppercase;
  white-space: nowrap;
  color: var(--color-slate-ink);
}

.ctable {
  border-collapse: separate;
  border-spacing: 0;
}

.ctable__col {
  padding: 12px 14px;
  border-bottom: 1px solid var(--color-line-subtle);
  vertical-align: middle;
  transition: background-color 0.12s;
}

.crow:last-child .ctable__col {
  border-bottom: none;
}

.crow--screened > .ctable__col {
  background: #fafcfe;
}

.crow:hover > .ctable__col {
  background: #f6faff;
}

@media (max-width: 767px) {
  .ctable,
  .ctable tbody,
  .ctable__col {
    display: block;
  }

  .ctable__head {
    display: none;
  }

  .crow {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    grid-template-areas:
      'name status'
      'cv actions'
      'notes notes';
    gap: 6px 10px;
    padding: 12px 14px;
    border-bottom: 1px solid var(--color-line-subtle);
  }

  .crow:last-child {
    border-bottom: none;
  }

  .crow > .ctable__col {
    padding: 0;
    border-bottom: none;
    background: transparent;
  }

  .crow--screened,
  .crow--screened:hover {
    background: #fafcfe;
  }

  .crow:hover {
    background: #f6faff;
  }

  .crow__name {
    grid-area: name;
    min-width: 0;
  }

  .crow__status {
    grid-area: status;
    align-self: start;
    justify-self: end;
  }

  .crow__cv {
    grid-area: cv;
  }

  .crow__received {
    display: none;
  }

  .crow__notes-cell {
    grid-area: notes;
  }

  .ctable__col--actions {
    grid-area: actions;
  }
}
</style>
