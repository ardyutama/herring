<script setup lang="ts">
import { computed, shallowRef, toRef, useTemplateRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useToast } from '@nuxt/ui/composables/useToast'
import { candidateDisplayName, normalizeCvLink } from '@/features/candidates/format'
import ReviewHeader from '@/features/review/components/ReviewHeader.vue'
import RequirementsPanel from '@/features/review/components/RequirementsPanel.vue'
import CandidateDetailsPanel from '@/features/review/components/CandidateDetailsPanel.vue'
import PriorApplicationNotice from '@/features/review/components/PriorApplicationNotice.vue'
import ScreenedOutNotice from '@/features/review/components/ScreenedOutNotice.vue'
import SourceEmailPanel from '@/features/review/components/SourceEmailPanel.vue'
import NotesEditor from '@/features/review/components/NotesEditor.vue'
import NotePhraseChips from '@/features/review/components/NotePhraseChips.vue'
import CvViewer from '@/features/review/components/CvViewer.vue'
import FormAnswersPanel from '@/features/review/components/FormAnswersPanel.vue'
import ReviewActionBar from '@/features/review/components/ReviewActionBar.vue'
import OutcomeConfirmDialog from '@/features/review/components/OutcomeConfirmDialog.vue'
import ShortcutsHelpModal from '@/features/review/components/ShortcutsHelpModal.vue'
import { useReview } from '@/features/review/useReview'
import { useFormAnswers } from '@/features/review/useFormAnswers'
import {
  useReviewShortcuts,
  type NotesFocusHandle,
  type SourceEmailHandle,
} from '@/features/review/useReviewShortcuts'
import type { CandidateHireOutcome, CandidateReviewStatus } from '@/features/candidates/api'
import { candidateFilterStateFromQuery } from '@/features/candidates/filter'
import type { CandidateDetailsPayload } from '@/features/review/api'
import { formatPriorApplicationAnnouncement } from '@/features/review/format'
import { notePhraseByIndex, type NotePhrase } from '@/features/review/notePhrases'

const props = defineProps<{
  id: string
  roundId: string
  candidateId: string
}>()

const router = useRouter()
const route = useRoute()
const toast = useToast()
const reviewFilters = computed(() => candidateFilterStateFromQuery(route.query))
const {
  vacancy,
  requirements,
  requirementCount,
  candidate,
  loadError,
  viewState,
  isRoundClosed,
  isReviewReadOnly,
  candidateDetailsWarning,
  conflictWarning,
  position,
  total,
  previousCandidateId,
  nextCandidateId,
  notes,
  notesDirty,
  notesSaveState,
  notesSavedAt,
  savingDetails,
  detailsError,
  savingRequirementId,
  requirementError,
  deciding,
  decisionError,
  settingOutcome,
  outcomeError,
  canSetHireOutcome,
  load,
  saveNotes,
  updateDetails,
  updateRequirementReview,
  toggleRequirementAt,
  setOutcome,
  decide,
  advanceToNextCandidate,
} = useReview(
  toRef(props, 'id'),
  toRef(props, 'roundId'),
  toRef(props, 'candidateId'),
  reviewFilters,
)

const notesEditor = useTemplateRef<NotesFocusHandle>('notesEditor')
const candidateDetailsPanel = useTemplateRef<{ focusEditing: () => void }>('candidateDetailsPanel')
const sourceEmailPanel = useTemplateRef<SourceEmailHandle>('sourceEmailPanel')
const shortcutsHelpOpen = shallowRef(false)

// The workspace branches by Intake Source (issue 04): a form-sourced candidate
// has no local PDF, so the dominant slot shows the form evidence instead.
const isFormVariant = computed(() => candidate.value?.intakeSource === 'form')
const {
  formAnswersState,
  formAnswersError,
  formAnswers,
  cvLink,
  submittedAt,
  retryFormAnswers,
} = useFormAnswers(toRef(props, 'id'), candidate)
const canOpenCv = computed(() => cvLink.value !== null)

function openCv() {
  const link = normalizeCvLink(cvLink.value)
  if (link !== null) {
    window.open(link, '_blank', 'noopener')
  }
}
const outcomeDialogOpen = shallowRef(false)
type ConsequentialOutcome = Extract<CandidateHireOutcome, 'runaway' | 'declined'>
const pendingOutcome = shallowRef<ConsequentialOutcome | null>(null)
const announcement = shallowRef('')
const canPrev = computed(() => previousCandidateId.value !== null)
const canNext = computed(() => nextCandidateId.value !== null)
const currentHireOutcome = computed<CandidateHireOutcome>(() => candidate.value?.hireOutcome ?? 'none')

type PendingAnnouncement =
  | { kind: 'decision'; verb: string }
  | { kind: 'navigation' }
  | null

let pendingAnnouncement: PendingAnnouncement = null
let displayedCandidateId: number | null = null

const decisionAnnouncementVerbs: Record<Exclude<CandidateReviewStatus, 'new'>, string> = {
  shortlisted: 'Shortlisted',
  flagged: 'Flagged',
  rejected: 'Rejected',
}

watch(candidateDetailsWarning, (warning) => {
  if (warning) {
    toast.add({
      title: warning,
      color: 'warning',
      class: 'review-details-warning-toast',
    })
  }
})

watch(conflictWarning, (warning) => {
  if (warning) {
    toast.add({
      title: warning.title,
      description: warning.description,
      color: warning.color,
      class: 'review-details-warning-toast',
    })
  }
})

function goToCandidate(id: string | null, nextAnnouncement: PendingAnnouncement = null) {
  if (id === null) {
    return
  }
  pendingAnnouncement = nextAnnouncement
  void router.push({
    name: 'candidate-review',
    params: { id: props.id, roundId: props.roundId, candidateId: id },
    query: route.query,
  })
}

// ADR-0008 #9: Prev/Next navigation silently commits pending notes.
async function onPrev() {
  if (await saveNotes()) {
    goToCandidate(previousCandidateId.value, { kind: 'navigation' })
  }
}

async function onNext() {
  const nextCandidateId = await advanceToNextCandidate()
  goToCandidate(nextCandidateId, nextCandidateId === null ? null : { kind: 'navigation' })
}

// Decision-as-commit: one call saves notes, sets the status, and auto-advances.
async function onDecide(status: CandidateReviewStatus) {
  const result = await decide(status)
  if (result.applied && status === 'shortlisted') {
    toast.add({ title: 'Candidate shortlisted successfully', color: 'success', class: 'review-details-warning-toast' })
  }
  const nextAnnouncement =
    result.nextCandidateId === null
      ? null
      : status === 'new'
        ? { kind: 'navigation' as const }
        : { kind: 'decision' as const, verb: decisionAnnouncementVerbs[status] }
  goToCandidate(
    result.nextCandidateId,
    nextAnnouncement,
  )
}

function onDetailsSave(payload: CandidateDetailsPayload) {
  if (isReviewReadOnly.value) {
    return
  }
  void updateDetails(payload)
}

function onSetOutcome(outcome: CandidateHireOutcome) {
  if (outcome === 'runaway' || outcome === 'declined') {
    pendingOutcome.value = outcome
    outcomeDialogOpen.value = true
    return
  }
  void setOutcome(outcome)
}

async function onConfirmOutcome(note: string) {
  const outcome = pendingOutcome.value
  if (outcome === null) {
    return
  }

  const nextCandidateAfterOutcome = nextCandidateId.value
  if (!(await setOutcome(outcome, note))) {
    return
  }

  outcomeDialogOpen.value = false
  goToCandidate(
    nextCandidateAfterOutcome,
    nextCandidateAfterOutcome === null ? null : { kind: 'navigation' },
  )
}

function onRequirementToggle(requirementId: number, confirmed: boolean) {
  if (isReviewReadOnly.value) {
    return
  }
  void updateRequirementReview(requirementId, confirmed)
}

// Phrase chips (and their Alt+digit shortcut) edit the Notes draft only;
// the usual commit paths (Save, N/Escape, decision-as-commit) still persist.
function onNotePhraseInsert(phrase: NotePhrase) {
  if (isReviewReadOnly.value) {
    return
  }
  notesEditor.value?.insertPhrase(phrase)
}

function onNotePhraseShortcut(index: number) {
  if (isReviewReadOnly.value) {
    return
  }
  const phrase = notePhraseByIndex(index)
  if (phrase) {
    onNotePhraseInsert(phrase)
  }
}

watch(candidate, (current) => {
  if (!current || current.id === displayedCandidateId) {
    return
  }

  const isFirstCandidate = displayedCandidateId === null
  displayedCandidateId = current.id
  if (isFirstCandidate) {
    pendingAnnouncement = null
    return
  }

  const nextAnnouncement = pendingAnnouncement ?? { kind: 'navigation' as const }
  pendingAnnouncement = null
  const prefix = nextAnnouncement.kind === 'decision' ? `${nextAnnouncement.verb}. ` : ''
  const priorAnnouncement = current.priorApplications[0]
    ? ` ${formatPriorApplicationAnnouncement(current.priorApplications[0])}`
    : ''
  announcement.value = `${prefix}Candidate ${position.value} of ${total.value}: ${candidateDisplayName(current)}${priorAnnouncement ? `.${priorAnnouncement}` : ''}`
})

useReviewShortcuts({
  canPrev,
  canNext,
  busy: deciding,
  reviewReadOnly: isReviewReadOnly,
  canOpenCv,
  notesEditor,
  sourceEmailPanel,
  shortcutsHelpOpen,
  requirementCount,
  outcomeDialogOpen,
  onEditDetails: () => {
    if (!isReviewReadOnly.value) {
      candidateDetailsPanel.value?.focusEditing()
    }
  },
  onOpenCv: openCv,
  onPrev,
  onNext,
  onDecide,
  canSetOutcome: canSetHireOutcome,
  hireOutcome: currentHireOutcome,
  onSetOutcome,
  onToggleRequirement: (index) => {
    void toggleRequirementAt(index)
  },
  saveNotes,
  onNotePhrase: onNotePhraseShortcut,
})

watch(outcomeDialogOpen, (open) => {
  if (!open) {
    pendingOutcome.value = null
  }
})
</script>

<template>
  <!-- Full-height column: only the scroll region below scrolls. The action bar
       is a flex footer outside it, so it stays pinned to the panel bottom no
       matter how much or how little content renders. -->
  <div class="flex min-h-0 flex-1 flex-col gap-5">
    <p class="sr-only" aria-live="polite" aria-atomic="true">{{ announcement }}</p>

    <div class="min-h-0 flex-1 overflow-y-auto">
      <div class="flex flex-col gap-5">
        <!-- Shape-matched skeleton (ADR-0008 #14) -->
        <div
          v-if="viewState === 'loading'"
          class="flex flex-col gap-5"
          aria-busy="true"
          aria-label="Loading review workspace"
        >
          <div class="flex items-center gap-3">
            <USkeleton class="size-10 rounded-xl" />
            <div class="min-w-0 flex-1">
              <USkeleton class="h-6 w-1/3" />
              <USkeleton class="mt-2 h-3 w-24" />
            </div>
            <USkeleton class="h-5 w-12" />
          </div>
          <div class="grid gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
            <div class="flex flex-col gap-5">
              <USkeleton class="h-40 w-full rounded-xl" />
              <USkeleton class="h-56 w-full rounded-xl" />
              <USkeleton class="h-24 w-full rounded-xl" />
            </div>
            <USkeleton class="h-[32rem] w-full rounded-xl" />
          </div>
        </div>

        <UAlert
          v-else-if="viewState === 'error'"
          color="error"
          variant="subtle"
          icon="i-lucide-triangle-alert"
          title="Couldn't load the review workspace"
          :description="loadError ?? undefined"
          role="alert"
          class="shrink-0"
          :actions="[{ label: 'Try again', color: 'error', variant: 'outline', onClick: load }]"
        />

        <template v-else-if="vacancy && candidate">
          <UAlert
            v-if="isRoundClosed"
            color="neutral"
            variant="subtle"
            icon="i-lucide-lock-keyhole"
            title="This round is closed"
            description="Review data is read-only. Notes, review status, and requirement reviews can no longer be changed."
            class="shrink-0"
            data-testid="round-closed-banner"
          />

          <!-- Screening disposition reads full-width above the evidence grid;
               it is advisory chrome, never a decision. -->
          <ScreenedOutNotice :screening="candidate.screening" />

          <ReviewHeader
            :vacancy-id="id"
            :back-query="route.query"
            :title="vacancy.title"
            :opened-on="vacancy.openedOn"
            :position="position"
            :total="total"
            :processed="vacancy.progress.processedCandidates"
            :progress-total="vacancy.progress.totalCandidates"
            :review-status="candidate.reviewStatus"
            :hire-outcome="candidate.hireOutcome"
            :is-round-closed="isRoundClosed"
            :vacancy-closed="vacancy.status === 'closed'"
            :intake-source="candidate.intakeSource"
            :submitted-at="submittedAt"
            :is-resubmitted="candidate.isResubmitted"
            :cv-link="cvLink"
            :cv-link-pending="formAnswersState === 'loading'"
          />

          <div class="grid gap-5 lg:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
            <!-- Left column scrolls independently; the viewer keeps a fixed height. -->
            <div
              class="flex min-w-0 flex-col gap-5 lg:overflow-y-auto lg:pr-1"
            >
              <RequirementsPanel
                :requirements="requirements"
                :reviews="candidate.requirementReviews"
                :saving-requirement-id="savingRequirementId"
                :error="requirementError"
                :readonly="isReviewReadOnly"
                @toggle="onRequirementToggle"
              />
              <PriorApplicationNotice :applications="candidate.priorApplications" />
              <CandidateDetailsPanel
                ref="candidateDetailsPanel"
                :candidate="candidate"
                :saving="savingDetails"
                :error="detailsError"
                :readonly="isReviewReadOnly"
                @save="onDetailsSave"
              />
              <!-- The source email is email-variant evidence; form candidates have
                   no source subject/body, so the panel is never mounted for them. -->
              <SourceEmailPanel
                v-if="!isFormVariant"
                ref="sourceEmailPanel"
                :subject="candidate.sourceSubject"
                :sender-name="candidate.sourceSenderName"
                :sender-email="candidate.sourceSenderEmail"
                :sent-at="candidate.sourceSentAt"
                :body="candidate.sourceBodyText"
              />
              <NotesEditor
                ref="notesEditor"
                v-model="notes"
                :save-state="notesSaveState"
                :saved-at="notesSavedAt"
                :dirty="notesDirty"
                :readonly="isReviewReadOnly"
                @save="saveNotes"
              >
                <NotePhraseChips :disabled="isReviewReadOnly" @insert="onNotePhraseInsert" />
              </NotesEditor>
            </div>

            <FormAnswersPanel
              v-if="isFormVariant"
              :state="formAnswersState === 'idle' ? 'ready' : formAnswersState"
              :answers="formAnswers"
              :error="formAnswersError"
              class="self-start lg:sticky lg:top-6"
              @retry="retryFormAnswers"
            />
            <CvViewer
              v-else
              :documents="candidate.documents"
              class="self-start lg:sticky lg:top-6"
            />
          </div>
        </template>
      </div>
    </div>

    <!-- Footer bar: outside the scroll region, so it never overlaps content
         and never shifts with it. Only the ready workspace renders it. -->
    <ReviewActionBar
      v-if="viewState === 'ready' && vacancy && candidate"
      :review-status="candidate.reviewStatus"
      :hire-outcome="candidate.hireOutcome"
      :can-set-outcome="canSetHireOutcome"
      :is-round-closed="isRoundClosed"
      :vacancy-closed="vacancy.status === 'closed'"
      :can-prev="previousCandidateId !== null"
      :can-next="nextCandidateId !== null"
      :busy="deciding"
      :error="decisionError"
      :outcome-busy="settingOutcome"
      :outcome-error="outcomeError"
      @prev="onPrev"
      @next="onNext"
      @decide="onDecide"
      @set-outcome="onSetOutcome"
      @help="shortcutsHelpOpen = true"
    />

    <OutcomeConfirmDialog
      v-model:open="outcomeDialogOpen"
      :outcome="pendingOutcome"
      :busy="settingOutcome"
      :error="outcomeError"
      @confirm="onConfirmOutcome"
    />

    <ShortcutsHelpModal
      :open="shortcutsHelpOpen"
      @close="shortcutsHelpOpen = false"
    />
  </div>
</template>

<style scoped>
:global(.review-details-warning-toast) {
  position: fixed !important;
  top: 1rem !important;
  right: 1rem !important;
  bottom: auto !important;
  left: auto !important;
  width: min(24rem, calc(100vw - 2rem)) !important;
  z-index: 101 !important;
}
</style>
