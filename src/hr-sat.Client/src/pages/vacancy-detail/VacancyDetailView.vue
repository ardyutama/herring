<script setup lang="ts">
import { computed, shallowRef, toRef, useTemplateRef, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import StatusBadge from '@/features/vacancies/components/StatusBadge.vue'
import HiringPlanSummary from '@/features/vacancies/components/HiringPlanSummary.vue'
import ImportDialog from '@/features/import/components/ImportDialog.vue'
import GuidedSetupDialog from '@/features/form-layout/components/GuidedSetupDialog.vue'
import FormLayoutEditDialog from '@/features/form-layout/components/FormLayoutEditDialog.vue'
import DriftDialog from '@/features/import-form/components/DriftDialog.vue'
import FormLayoutSummary from '@/features/form-layout/components/FormLayoutSummary.vue'
import CandidateDeleteDialog from '@/features/candidates/components/CandidateDeleteDialog.vue'
import ImportResultList from '@/features/candidates/components/ImportResultList.vue'
import CandidateList from '@/features/candidates/components/CandidateList.vue'
import CandidateToolbar from '@/features/candidates/components/CandidateToolbar.vue'
import { useCandidates } from '@/features/candidates/useCandidates'
import RoundList from '@/features/intake-rounds/components/RoundList.vue'
import CreateRoundDialog from '@/features/intake-rounds/components/CreateRoundDialog.vue'
import CloseRoundDialog from '@/features/intake-rounds/components/CloseRoundDialog.vue'
import { useIntakeRounds, roundDisplayName } from '@/features/intake-rounds/useIntakeRounds'
import PromoteCandidatesDialog from '@/features/promote-candidates/components/PromoteCandidatesDialog.vue'
import { usePromoteCandidates } from '@/features/promote-candidates/usePromoteCandidates'
import EmailTemplatesPanel from '@/features/email-templates/components/EmailTemplatesPanel.vue'
import PreparedMessageListDialog from '@/features/prepared-messages/components/PreparedMessageListDialog.vue'
import type { PreparedMessageAudience } from '@/features/prepared-messages/format'
import ScreeningSection from '@/features/screening/components/ScreeningSection.vue'
import ScreeningRulesDialog from '@/features/screening/components/ScreeningRulesDialog.vue'
import { useScreeningRules } from '@/features/screening/useScreeningRules'
import { candidateFilterQuery } from '@/features/candidates/filter'
import { problemMessage, problemMessageText } from '@/shared/problem-details'
import { setDocumentTitle } from '@/shared/documentTitle'
import { useActionDialog } from '@/shared/useActionDialog'
import { useVacancyDetail } from '@/features/vacancy-detail/useVacancyDetail'
import { useCloseVacancy } from '@/features/vacancy-detail/useCloseVacancy'
import { useVacancyDetailFlow } from '@/features/vacancy-detail/useVacancyDetailFlow'
import { useImportConsole } from '@/features/vacancy-detail/useImportConsole'
import { useMessagingConsole } from '@/features/vacancy-detail/useMessagingConsole'
import CloseVacancyDialog from '@/features/vacancy-detail/components/CloseVacancyDialog.vue'
import { formatDate, progressPercent } from '@/features/vacancies/format'
import { hiringShortage } from '@/features/vacancies/hiring'
import type { CandidateSummary } from '@/features/candidates/api'
import type {
  EmailTemplateKind,
  EmailTemplateWritePayload,
} from '@/features/email-templates/api'
import type { VacancyRound } from '@/features/vacancies/api'
import CandidateListFallback from './CandidateListFallback.vue'

const props = defineProps<{
  id: string
}>()

const route = useRoute()
const router = useRouter()
const vacancyId = toRef(props, 'id')

// The leaf lifecycles, composed here — the view is the composition surface.
const { vacancy, loadError, viewState, load } = useVacancyDetail(vacancyId)

watch(
  () => vacancy.value?.title,
  (title) => {
    if (title) {
      setDocumentTitle(title)
    }
  },
  { immediate: true },
)

const rounds = computed<VacancyRound[]>(() => vacancy.value?.rounds ?? [])
// The composer's refresh announcement reaches the rounds flow lazily: it is
// only ever invoked from a create/close mutation, after composition below.
const roundsFlow = useIntakeRounds(rounds, vacancyId, () => flow.refreshVacancyAndCandidates())
const {
  creating: creatingRound,
  closing: closingRound,
  canCreateRound,
  create: createRoundAction,
  close: closeRound,
} = roundsFlow
const closedRounds = roundsFlow.closedRounds
const activeRound = roundsFlow.activeRound

const flow = useVacancyDetailFlow({
  vacancy,
  rounds,
  activeRound,
  closedRounds,
  reloadVacancy: load,
  // Composed below; the composer invokes its reloads only from mutations and
  // import outcomes, never during setup.
  reloadCandidates: () => candidatesFlow.load(),
  reloadLayout: () => importConsole.formLayout.load(),
  reloadMessaging: () => messaging.messagingSummary.load(),
})
const {
  selectedRoundId,
  selectedRound,
  selectRound,
  isClosed,
  candidatesReadonly,
  canImport,
  canPromote,
} = flow

const selectedRoundParam = computed(() =>
  selectedRoundId.value === null ? '' : String(selectedRoundId.value),
)
const selectedRoundClosed = computed(() => selectedRound.value?.status === 'closed')
const candidatesFlow = useCandidates(vacancyId, selectedRoundParam, {
  vacancyClosed: isClosed,
  hasActiveRound: computed(() => activeRound.value !== null),
  selectedRoundClosed,
})
const {
  response: candidatesResponse,
  listState,
  status: statusFilter,
  outcome: outcomeFilter,
  searchDraft,
  screenedAll,
  page,
  receivedSort,
  toggleReceivedSort,
  clearFilters,
  backToFirstPage,
  pending: candidatesPending,
  loadError: candidatesError,
  viewState: candidatesViewState,
  removing,
  load: loadCandidates,
  remove: removeCandidate,
} = candidatesFlow

// Saving rules reclassifies live; the modal-atomic cascade refreshes the list.
const screeningFlow = useScreeningRules(
  vacancyId,
  computed(() => activeRound.value !== null),
  flow.refreshVacancyAndCandidates,
)

const { closing: closingVacancy, close: closeVacancy } = useCloseVacancy(vacancy, load)

// The import console composes the .eml and Form Response channels, the Form
// Layout behind them, and the import-request dialog, and owns what crosses
// between them. The view binds the console's coordinations and the leaves'
// own state directly — the leaves arrive as whole instances; the console
// forwards nothing member-wise (ticket: review adjudication 2026-09-20).
const importConsole = useImportConsole({
  vacancyId,
  roundId: selectedRoundParam,
  refreshVacancyAndCandidates: flow.refreshVacancyAndCandidates,
  refreshVacancyCandidatesAndLayout: flow.refreshVacancyCandidatesAndLayout,
})
const { formImport } = importConsole
const { emlImport: { results } } = importConsole
const {
  layout: formLayoutMapping,
  loadError: formLayoutLoadError,
  viewState: formLayoutViewState,
  saving: formLayoutSaving,
  saveError: formLayoutSaveError,
  load: loadFormLayout,
} = importConsole.formLayout
// Dialog v-models destructure to the top level: a nested member binding would
// overwrite the computeds instead of writing through them. The refusal
// dialogs' open models live on the import-form leaf, derived from its step
// union (pack: dialog visibility).
const {
  requestImport,
  importDialogOpen,
  importAlert,
  importBusy,
  importEmlFiles,
  importCsvFile,
  layoutEditing,
  openLayoutEdit,
  saveLayoutEdit,
} = importConsole
const { guidedSetupOpen, headerDriftOpen } = formImport

const {
  open: promoteOpen,
  sourceRoundId: promoteSourceRoundId,
  promotableCandidates,
  sourceLoading: promoteSourceLoading,
  sourceError: promoteSourceError,
  selectedCandidateIds: promoteSelectedCandidateIds,
  submitting: promoting,
  submitError: promoteSubmitError,
  canSubmit: canPromoteSubmit,
  openDialog: openPromoteDialog,
  submit: submitPromotions,
} = usePromoteCandidates(
  vacancyId,
  activeRound,
  closedRounds,
  canPromote,
  flow.refreshVacancyAndCandidates,
)

// Vacancy rollup derivations for the header cards and dialogs.
const progress = computed(() => (vacancy.value ? progressPercent(vacancy.value.progress) : 0))
const roundShortage = computed(() => {
  const hiring = vacancy.value?.hiring
  return hiring ? hiringShortage(hiring) : null
})
const vacancyRequirements = computed(
  () => vacancy.value?.requirements.map((requirement) => requirement.phrase) ?? [],
)

// The round manager is view UI state; the chrome flags derive over the flow's.
const roundManagementOpen = shallowRef(false)
const overviewOpen = shallowRef(false)
const progressNote = computed(() => {
  const screenedOut = candidatesResponse.value?.counts.screenedOut ?? 0
  return screenedOut > 0 ? `${screenedOut} screened out not counted` : 'Candidates processed'
})
const canOpenRound = computed(() => !isClosed.value && canCreateRound.value)
const showRoundChrome = computed(() => rounds.value.length > 1 || roundManagementOpen.value)
const showRoundManager = computed(
  () =>
    !isClosed.value &&
    rounds.value.length === 1 &&
    (activeRound.value !== null || candidatesViewState.value !== 'empty'),
)

function openRoundManager() {
  roundManagementOpen.value = true
}

// The section hugs the toolbar/table edge-to-edge on every filtered state,
// not just ready; the async states keep their padding.
const candidateSectionFlush = computed(() => {
  const kind = listState.value.kind
  return (
    kind === 'ready' ||
    kind === 'no-matches' ||
    kind === 'all-screened' ||
    kind === 'stale-page'
  )
})

// The messaging console composes the round's messaging summary, the Prepared
// Message list, and the Email Templates flow, and owns what crosses between
// them — the send scope, the dialog open flags, and the templates-revision
// signal. The view binds the console's coordinations and the leaves' own
// state directly — the leaves arrive as whole instances (ticket:
// messaging-console-seam 2026-09-20); only the router navigation and the
// save/remove settle mediation stay here.
const messaging = useMessagingConsole({
  vacancyId,
  roundId: selectedRoundParam,
  selectedRound,
})
const { preparedMessages, emailTemplates } = messaging
const messagingSummaries = messaging.messagingSummary.summaries
// Dialog v-models destructure to the top level (see the import console above).
const {
  preparedOpen,
  activeTab: preparedActiveTab,
  audience: preparedAudience,
  isSingleScope,
  sendRoundName,
  openPrepared,
} = messaging

function initialAudienceFromStatus(): PreparedMessageAudience {
  if (statusFilter.value === 'shortlisted' || statusFilter.value === 'rejected') {
    return statusFilter.value
  }
  return 'all'
}

watch(
  () => route.query.messages,
  (messagesParam, previousParam) => {
    if (messagesParam === '1') {
      openPrepared(undefined, initialAudienceFromStatus())
    } else if (previousParam === '1') {
      preparedOpen.value = false
    }
  },
  { immediate: true },
)

let leavingFromPrepared = false

watch(preparedOpen, (isOpen) => {
  if (!isOpen && !leavingFromPrepared && route.query.messages !== undefined) {
    const nextQuery = { ...route.query }
    delete nextQuery.messages
    void router.replace({ query: nextQuery })
  }
  leavingFromPrepared = false
})

const emailTemplatesPanel = useTemplateRef<InstanceType<typeof EmailTemplatesPanel>>(
  'emailTemplatesPanel',
)

async function onEmailTemplateSave(kind: EmailTemplateKind, payload: EmailTemplateWritePayload) {
  try {
    await messaging.saveTemplate(kind, payload)
    emailTemplatesPanel.value?.saveSucceeded(kind)
  } catch (error) {
    emailTemplatesPanel.value?.saveFailed(kind, error)
  }
}

async function onEmailTemplateRemove(kind: EmailTemplateKind) {
  try {
    await messaging.removeTemplate(kind)
    emailTemplatesPanel.value?.removeSettled(kind)
  } catch (error) {
    emailTemplatesPanel.value?.removeSettled(kind, error)
  }
}

const {
  open: deleteOpen,
  payload: deletingCandidate,
  error: deleteError,
  request: requestDelete,
  confirm: confirmDelete,
} = useActionDialog<CandidateSummary>()
const {
  open: createRoundOpen,
  request: requestCreateRound,
  confirm: confirmCreateRound,
} = useActionDialog()
const {
  open: closeRoundOpen,
  payload: roundToClose,
  request: requestCloseRoundDialog,
  confirm: confirmCloseRound,
} = useActionDialog<VacancyRound>()
const {
  open: closeVacancyOpen,
  request: requestCloseVacancy,
  confirm: confirmCloseVacancy,
} = useActionDialog()

function openReviewFromPrepared(candidate: CandidateSummary) {
  leavingFromPrepared = true
  preparedOpen.value = false
  openReview(candidate)
}

function openCreateRound() {
  requestCreateRound()
}

async function onCreateRoundSubmit(payload: { name: string | null }) {
  await confirmCreateRound(async () => {
    const created = await createRoundAction(payload.name)
    if (created === null) {
      return false
    }
    // The new round becomes the selected one.
    selectRound(created)
    return true
  })
}

function requestCloseRound(round: VacancyRound) {
  requestCloseRoundDialog(round)
}

async function confirmCloseVacancyDialog() {
  await confirmCloseVacancy(() => closeVacancy())
}

async function confirmCloseRoundDialog() {
  await confirmCloseRound(async (round) => (round ? closeRound(round) : false))
}

function requestDeleteCandidate(candidate: CandidateSummary) {
  requestDelete(candidate)
}

async function confirmDeleteCandidate() {
  await confirmDelete(async (candidate) => {
    if (candidate === null) {
      return false
    }
    try {
      await removeCandidate(candidate)
      await flow.refreshVacancyAndCandidates()
      return null
    } catch (error) {
      const message = problemMessage(error, 'Something went wrong')
      if (message.kind !== 'failure') {
        await flow.refreshVacancyAndCandidates()
      }
      return problemMessageText(message)
    }
  })
}

function openReview(candidate: CandidateSummary) {
  if (!router.hasRoute('candidate-review') || selectedRoundId.value === null) {
    return
  }

  void router.push({
    name: 'candidate-review',
    params: { id: props.id, roundId: selectedRoundId.value, candidateId: candidate.id },
    // The review queue mirrors the visible list, page and screened toggle included.
    query: candidateFilterQuery(candidatesFlow.filters.value),
  })
}
</script>

<template>
  <div class="flex flex-col gap-4">
    <nav
      class="flex items-center gap-2 text-[13.5px] text-slate-ink"
      aria-label="Breadcrumb"
    >
      <RouterLink
        class="inline-flex items-center gap-1 font-medium text-slate-ink transition-colors hover:text-cobalt focus-visible:outline-2 focus-visible:outline-primary"
        to="/"
      >
        <UIcon name="i-lucide-chevron-left" class="size-4" aria-hidden="true" />
        Vacancies
      </RouterLink>
      <template v-if="vacancy">
        <span aria-hidden="true">/</span>
        <span class="min-w-0 truncate">{{ vacancy.title }}</span>
      </template>
    </nav>

    <!-- Loading -->
    <div
      v-if="viewState === 'loading'"
      class="herring-card herring-skeleton-delayed p-6"
      aria-busy="true"
      aria-label="Loading vacancy"
    >
      <div class="flex flex-col gap-4">
        <USkeleton class="h-6 w-1/3" />
        <USkeleton class="h-4 w-3/5" />
        <USkeleton class="h-48 w-full rounded-xl" />
      </div>
    </div>

    <UAlert
      v-else-if="viewState === 'error'"
      class="shrink-0"
      color="error"
      variant="subtle"
      icon="i-lucide-triangle-alert"
      title="Couldn't load vacancy"
      :description="loadError ?? undefined"
      role="alert"
      :actions="[{ label: 'Try again', color: 'error', variant: 'outline', onClick: load }]"
    />

    <template v-else-if="vacancy">
      <header class="flex flex-wrap items-end justify-between gap-4">
        <div class="min-w-0">
          <div class="herring-eyebrow">{{ isClosed ? 'Closed vacancy' : 'Open vacancy' }}</div>
          <h1 class="font-display text-[26px] leading-[1.1] font-bold tracking-[-0.01em] text-ink md:text-[32px]">
            {{ vacancy.title }}
          </h1>
          <div class="mt-2 flex flex-wrap items-center gap-2.5 text-[14.5px] text-slate-ink">
            <StatusBadge :status="vacancy.status" />
            <span>Opened {{ formatDate(vacancy.openedOn) }}</span>
            <template v-if="showRoundChrome">
              <span aria-hidden="true">·</span>
              <span>{{ activeRound ? `Round ${activeRound.roundNumber} active` : 'All rounds settled' }}</span>
            </template>
          </div>
        </div>
        <div class="flex flex-wrap items-center gap-2.5">
          <UButton
            v-if="showRoundManager && !roundManagementOpen"
            color="neutral"
            variant="ghost"
            icon="i-lucide-layers-2"
            class="h-[38px] rounded-[10px] px-3.5 font-semibold"
            @click="openRoundManager"
          >
            Manage rounds
          </UButton>
          <UButton
            v-if="canImport"
            color="primary"
            icon="i-lucide-upload"
            class="h-[38px] rounded-[10px] px-4 font-semibold"
            @click="requestImport()"
          >
            Import candidates
          </UButton>
          <UButton
            color="neutral"
            variant="outline"
            icon="i-lucide-send"
            class="h-[38px] rounded-[10px] bg-white px-3.5 font-semibold"
            @click="openPrepared(undefined, initialAudienceFromStatus())"
          >
            Send email
          </UButton>
          <UButton
            v-if="!isClosed"
            color="neutral"
            variant="outline"
            icon="i-lucide-lock"
            class="h-[38px] rounded-[10px] bg-white px-3.5 font-semibold"
            @click="requestCloseVacancy()"
          >
            Close vacancy
          </UButton>
        </div>
      </header>

      <button
        type="button"
        class="flex w-full items-center justify-between gap-2.5 rounded-[10px] border border-line bg-white px-3.5 py-2.5 text-left text-[13.5px] font-semibold text-ink md:hidden"
        :aria-expanded="overviewOpen"
        aria-controls="vacancy-overview"
        @click="overviewOpen = !overviewOpen"
      >
        <span>
          Vacancy overview ·
          <span class="font-mono">{{ progress }}%</span> reviewed
          <template v-if="roundShortage !== null">
            · <span class="font-mono">{{ roundShortage }}</span> still needed
          </template>
        </span>
        <UIcon
          name="i-lucide-chevron-down"
          class="size-4 shrink-0 transition-transform duration-200 ease-[cubic-bezier(0.16,1,0.3,1)]"
          :class="overviewOpen ? 'rotate-180' : ''"
          aria-hidden="true"
        />
      </button>

      <div
        id="vacancy-overview"
        class="flex-col gap-3 md:flex"
        :class="overviewOpen ? 'herring-fade-in flex' : 'hidden'"
      >
        <div
          class="-mx-3.5 flex snap-x gap-2.5 overflow-x-auto px-3.5 pb-1.5 md:mx-0 md:grid md:grid-cols-2 md:gap-3 md:overflow-visible md:px-0 md:pb-0 xl:grid-cols-[1.15fr_1.35fr_1fr_1fr]"
        >
          <section
            class="herring-card flex min-w-0 flex-col gap-2 p-4 max-md:w-[78%] max-md:shrink-0 max-md:snap-start"
            aria-label="Vacancy progress"
          >
            <div class="flex items-center justify-between gap-2">
              <h2 class="herring-label">Vacancy progress</h2>
              <span class="font-mono text-[11.5px] font-medium text-slate-ink">{{ progress }}%</span>
            </div>
            <div class="flex flex-wrap items-baseline gap-2 font-display text-[22px] leading-[1.1] font-bold text-ink">
              <span class="font-mono">{{ vacancy.progress.processedCandidates }}/{{ vacancy.progress.totalCandidates }}</span>
              <small class="font-sans text-[13px] font-normal text-slate-ink">reviewed</small>
            </div>
            <div class="h-2 overflow-hidden rounded-full bg-track">
              <div
                class="h-full rounded-full bg-cobalt transition-[width] duration-300 ease-[cubic-bezier(0.16,1,0.3,1)]"
                :style="{ width: `${progress}%` }"
              />
            </div>
            <p class="text-[12.5px] text-slate-ink">{{ progressNote }}</p>
          </section>

          <div class="min-w-0 max-md:w-[78%] max-md:shrink-0 max-md:snap-start [&>section]:h-full">
            <HiringPlanSummary :hiring="vacancy.hiring" />
          </div>

          <div class="min-w-0 max-md:w-[78%] max-md:shrink-0 max-md:snap-start [&>section]:h-full">
            <FormLayoutSummary
              :state="formLayoutViewState"
              :layout="formLayoutMapping"
              :load-error="formLayoutLoadError"
              :can-edit="!isClosed"
              @edit="openLayoutEdit()"
              @retry="loadFormLayout"
            />
          </div>

          <div class="min-w-0 max-md:w-[78%] max-md:shrink-0 max-md:snap-start [&>section]:h-full">
            <ScreeningSection
              :state="screeningFlow.viewState.value"
              :rule-count="screeningFlow.ruleCount.value"
              :load-error="screeningFlow.loadError.value"
              :has-header-snapshot="(formLayoutMapping?.headerSnapshot.length ?? 0) > 0"
              :screened-out-count="candidatesResponse?.counts.screenedOut ?? null"
              :round-name="selectedRound ? roundDisplayName(selectedRound) : null"
              @edit="screeningFlow.openEditor"
              @retry="screeningFlow.load"
            />
          </div>
        </div>

        <div
          v-if="vacancyRequirements.length > 0"
          class="flex flex-wrap items-center gap-2"
          role="group"
          aria-label="Skills requirements"
        >
          <span class="herring-label mr-1 shrink-0 font-medium">Vacancy requirements</span>
          <span
            v-for="(requirement, index) in vacancyRequirements"
            :key="requirement"
            class="herring-chip"
          >
            <span class="font-mono text-[11px] font-semibold text-cobalt">{{ index + 1 }}</span>
            {{ requirement }}
          </span>
        </div>
      </div>

      <div class="herring-card overflow-hidden">
        <RoundList
          v-if="showRoundChrome"
          :rounds="rounds"
          :selected-round-id="selectedRoundId"
          :can-create-round="canOpenRound"
          :creating="creatingRound"
          @select="selectRound"
          @create="openCreateRound"
          @close="requestCloseRound"
        >
          <template #actions>
            <UButton
              v-if="canPromote"
              color="neutral"
              variant="outline"
              size="sm"
              icon="i-lucide-layers"
              @click="openPromoteDialog"
            >
              Promote from…
            </UButton>
          </template>
        </RoundList>

        <HiringPlanSummary variant="context" :hiring="vacancy.hiring" />

        <section
          :class="candidateSectionFlush ? 'p-0' : 'p-3'"
          aria-label="Candidates"
        >
          <div
            v-if="listState.kind === 'loading'"
            class="herring-skeleton-delayed flex flex-col p-2"
            aria-busy="true"
            aria-label="Loading candidates"
          >
            <div class="flex items-center gap-4 border-b border-line-subtle px-3 pb-3 pt-1">
              <USkeleton class="h-3 w-24" />
              <USkeleton class="h-3 w-20" />
              <USkeleton class="h-3 w-28" />
              <USkeleton class="h-3 w-16" />
            </div>
            <div
              v-for="n in 4"
              :key="n"
              class="flex items-center gap-4 border-b border-line-subtle px-3 py-4 last:border-b-0"
            >
              <USkeleton class="h-4 w-1/4" />
              <USkeleton class="h-4 w-12" />
              <USkeleton class="h-4 w-1/3" />
              <USkeleton class="h-5 w-20 rounded-full" />
            </div>
          </div>

          <UAlert
            v-else-if="listState.kind === 'error'"
            class="shrink-0"
            color="error"
            variant="subtle"
            icon="i-lucide-triangle-alert"
            title="Couldn't load candidates"
            :description="candidatesError ?? undefined"
            role="alert"
            :actions="[{ label: 'Try again', color: 'error', variant: 'outline', onClick: loadCandidates }]"
          />

          <CandidateListFallback
            v-else-if="listState.kind === 'empty'"
            :state="listState"
            :can-open-round="canOpenRound"
            @open-round="openCreateRound"
            @import="requestImport()"
            @clear-filters="clearFilters"
          />

          <template v-else-if="candidatesResponse">
            <CandidateToolbar
              v-model:status="statusFilter"
              v-model:outcome="outcomeFilter"
              v-model:query="searchDraft"
              v-model:screened="screenedAll"
              :counts="candidatesResponse.counts"
              :has-form-layout="formLayoutViewState === 'ready'"
            />
            <CandidateList
              v-if="listState.kind === 'ready'"
              :vacancy-id="id"
              :candidates="candidatesResponse.items"
              :received-sort="receivedSort"
              :page="page"
              :page-size="candidatesResponse.pageSize"
              :total="candidatesResponse.filteredTotal"
              :pending="candidatesPending"
              :readonly="candidatesReadonly"
              @remove="requestDeleteCandidate"
              @review="openReview"
              @send="openPrepared"
              @toggle-received-sort="toggleReceivedSort"
              @update:page="page = $event"
            />
            <CandidateListFallback
              v-else
              :state="listState"
              :can-open-round="canOpenRound"
              @open-round="openCreateRound"
              @import="requestImport()"
              @clear-filters="clearFilters"
              @show-screened="screenedAll = true"
              @back-to-first-page="backToFirstPage"
            />
          </template>
        </section>
      </div>

      <section
        v-if="results && results.length > 0"
        class="herring-card overflow-hidden py-2"
        aria-label="Last import results"
      >
        <h2 class="herring-label border-b border-line-subtle px-5 pb-3 pt-2">
          Last import
        </h2>
        <ImportResultList :results="results" />
      </section>
    </template>

    <ImportDialog
      v-model:open="importDialogOpen"
      :busy="importBusy"
      :alert="importAlert"
      :summary="formImport.summaryLine.value"
      @eml-files="importEmlFiles"
      @csv-file="importCsvFile"
    />
    <GuidedSetupDialog
      v-model:open="guidedSetupOpen"
      :headers="formImport.guidedSetup.value?.headers ?? []"
      :initial-columns="formLayoutMapping?.columns ?? null"
      :initial-headers="formLayoutMapping?.headerSnapshot ?? null"
      :file-name="formImport.guidedSetup.value?.file.name ?? null"
      :busy="formImport.guidedSetup.value?.submitting ?? false"
      :alert="formImport.alert.value"
      @save="formImport.submitLayout"
      @cancel="formImport.cancel"
    />
    <FormLayoutEditDialog
      v-model:open="layoutEditing"
      :headers="formLayoutMapping?.headerSnapshot ?? []"
      :initial-columns="formLayoutMapping?.columns ?? null"
      :busy="formLayoutSaving"
      :alert="formLayoutSaveError"
      @save="saveLayoutEdit"
    />
    <DriftDialog
      v-model:open="headerDriftOpen"
      :changes="formImport.headerDrift.value?.changes ?? []"
      :busy="formImport.headerDrift.value?.submitting ?? false"
      :alert="formImport.alert.value"
      @confirm="formImport.confirmDrift"
      @remap="formImport.remap"
      @cancel="formImport.cancel"
    />
    <CandidateDeleteDialog
      v-model:open="deleteOpen"
      :candidate="deletingCandidate"
      :deleting="removing"
      :error="deleteError"
      @confirm="confirmDeleteCandidate"
    />
    <ScreeningRulesDialog
      v-model:open="screeningFlow.open.value"
      :header-snapshot="formLayoutMapping?.headerSnapshot ?? []"
      :column-labels="formLayoutMapping?.columns.map((column) => ({ ordinal: column.ordinal, label: column.label })) ?? []"
      :initial-rules="screeningFlow.ruleSet.value?.rules ?? []"
      :preview="screeningFlow.preview.value"
      :preview-failed="screeningFlow.previewFailed.value"
      :has-active-round="activeRound !== null"
      :busy="screeningFlow.saving.value"
      :alert="screeningFlow.saveError.value"
      :readonly="isClosed"
      @save="screeningFlow.save"
      @change="screeningFlow.onDraftChange"
    />
    <CreateRoundDialog
      v-model:open="createRoundOpen"
      :saving="creatingRound"
      @submit="onCreateRoundSubmit"
    />
    <CloseRoundDialog
      v-model:open="closeRoundOpen"
      :round="roundToClose"
      :shortage="roundShortage"
      :closing="closingRound"
      @confirm="confirmCloseRoundDialog"
    />
    <CloseVacancyDialog
      v-model:open="closeVacancyOpen"
      :vacancy="vacancy"
      :closing="closingVacancy"
      @confirm="confirmCloseVacancyDialog"
    />
    <PromoteCandidatesDialog
      v-model:open="promoteOpen"
      v-model:source-round-id="promoteSourceRoundId"
      v-model:selected-candidate-ids="promoteSelectedCandidateIds"
      :rounds="closedRounds"
      :promotable-candidates="promotableCandidates"
      :loading="promoteSourceLoading"
      :error="promoteSourceError"
      :submitting="promoting"
      :submit-error="promoteSubmitError"
      :can-submit="canPromoteSubmit"
      @submit="submitPromotions"
    />
    <PreparedMessageListDialog
      v-model:open="preparedOpen"
      v-model:active-tab="preparedActiveTab"
      v-model:audience="preparedAudience"
      :vacancy-title="vacancy?.title ?? ''"
      :round-name="sendRoundName"
      :single-candidate="isSingleScope"
      :view-state="preparedMessages.viewState.value"
      :load-error="preparedMessages.loadError.value"
      :rows="preparedMessages.rows.value"
      :missing-email="preparedMessages.missingEmail.value"
      :excluded-undecided="preparedMessages.excludedUndecided.value"
      :excluded-outcome="preparedMessages.excludedOutcome.value"
      :excluded-screened-out="preparedMessages.excludedScreenedOut.value"
      :missing-template-kinds="preparedMessages.missingTemplateKinds.value"
      :copied-candidate-id="preparedMessages.copiedCandidateId.value"
      @open-review="openReviewFromPrepared"
      @retry="preparedMessages.retry"
      @copy="preparedMessages.copy"
      @reload="preparedMessages.load"
    >
      <template #templates>
        <EmailTemplatesPanel
          v-if="vacancy"
          ref="emailTemplatesPanel"
          :vacancy-id="id"
          :status="vacancy.status"
          :round-candidates="messagingSummaries ?? []"
          :templates="emailTemplates.templates.value"
          :load-error="emailTemplates.loadError.value"
          :view-state="emailTemplates.viewState.value"
          :saving="emailTemplates.saving.value"
          :deleting="emailTemplates.deleting.value"
          :sources="emailTemplates.sources.value"
          @reload="emailTemplates.load"
          @save="onEmailTemplateSave"
          @remove="onEmailTemplateRemove"
        />
      </template>
    </PreparedMessageListDialog>
  </div>
</template>
