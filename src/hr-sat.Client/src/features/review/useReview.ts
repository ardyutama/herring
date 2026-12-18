import { computed, shallowRef, watch, type Ref } from 'vue'
import { getVacancy, type VacancyDetails } from '@/features/vacancies/api'
import {
  getReviewQueue,
  type CandidateHireOutcome,
  type CandidateReviewStatus,
  type CandidateSummary,
} from '@/features/candidates/api'
import type { CandidateFilterState } from '@/features/candidates/filter'
import {
  getCandidateDetails,
  updateCandidateDetails,
  updateCandidateNotes,
  updateCandidateOutcome,
  updateCandidateRequirementReview,
  updateCandidateReview,
  type CandidateDetailsPayload,
  type CandidateDetails,
} from './api'
import { notesValidationError } from './validation'
import {
  problemMessage,
  problemMessageText,
  type ProblemMessage,
} from '@/shared/problem-details'

export type ReviewViewState = 'loading' | 'error' | 'ready'
export type NotesSaveState = 'idle' | 'saving' | 'saved' | 'error'

interface ReviewDecisionResult {
  applied: boolean
  nextCandidateId: string | null
}

export function useReview(
  vacancyId: Ref<string>,
  roundId: Ref<string>,
  candidateId: Ref<string>,
  filters: Ref<CandidateFilterState>,
) {
  const vacancy = shallowRef<VacancyDetails | null>(null)
  const summaries = shallowRef<CandidateSummary[] | null>(null)
  const candidate = shallowRef<CandidateDetails | null>(null)
  const loadError = shallowRef<string | null>(null)

  const notes = shallowRef('')
  const notesSaveState = shallowRef<NotesSaveState>('idle')
  const notesSavedAt = shallowRef<Date | null>(null)

  const savingDetails = shallowRef(false)
  const detailsError = shallowRef<string | null>(null)
  const savingRequirementId = shallowRef<number | null>(null)
  const requirementError = shallowRef<string | null>(null)
  const deciding = shallowRef(false)
  const decisionError = shallowRef<string | null>(null)
  const settingOutcome = shallowRef(false)
  const outcomeError = shallowRef<string | null>(null)
  const shortlistWarningActive = shallowRef(false)
  const conflictWarning = shallowRef<ProblemMessage | null>(null)
  // True while a cache-miss fetch for the routed candidate is in flight and the
  // previous candidate stays mounted, so mutations must not target it.
  const switchingCandidate = shallowRef(false)

  let contextToken = 0
  let detailsToken = 0

  // Session-scoped per vacancy/round: lets Prev/Next swap candidates without a
  // network round trip, and dedupes a prefetch with the navigation it precedes.
  const detailsCache = new Map<number, CandidateDetails>()
  const inFlightDetails = new Map<number, Promise<CandidateDetails>>()

  // The queue arrives filtered and ordered by the server, mirroring the
  // list's URL state (`screened=all` included) — no client-side pass.
  const reviewCandidates = computed(() => summaries.value ?? [])
  // The routed candidate drives Prev/Next so rapid navigation advances cleanly;
  // the displayed candidate drives the position so it updates with the header.
  const targetIndex = computed(() =>
    reviewCandidates.value.findIndex((summary) => String(summary.id) === candidateId.value),
  )
  const displayedIndex = computed(() => {
    const displayedId = candidate.value ? String(candidate.value.id) : candidateId.value
    return reviewCandidates.value.findIndex((summary) => String(summary.id) === displayedId)
  })
  const requirements = computed(() =>
    [...(vacancy.value?.requirements ?? [])].sort((left, right) => left.position - right.position),
  )
  const requirementCount = computed(() => requirements.value.length)
  const total = computed(() => reviewCandidates.value.length)
  /** 1-based position of the current candidate; 0 while the ordering is unknown. */
  const position = computed(() => (displayedIndex.value < 0 ? 0 : displayedIndex.value + 1))
  const previousCandidateId = computed(() =>
    targetIndex.value > 0 ? String(reviewCandidates.value[targetIndex.value - 1]!.id) : null,
  )
  const nextCandidateId = computed(() =>
    targetIndex.value >= 0 && targetIndex.value < total.value - 1
      ? String(reviewCandidates.value[targetIndex.value + 1]!.id)
      : null,
  )

  const notesDirty = computed(
    () => candidate.value !== null && notes.value !== (candidate.value.notes ?? ''),
  )

  // A closed round or closed vacancy freezes all review data (notes, status,
  // requirement reviews, details) — the workspace stays readable but stops mutating.
  const isRoundClosed = computed(
    () => vacancy.value?.rounds.find((round) => String(round.id) === roundId.value)?.status === 'closed',
  )
  const isReviewReadOnly = computed(
    () => isRoundClosed.value || vacancy.value?.status === 'closed',
  )
  const canSetHireOutcome = computed(
    () => vacancy.value?.status === 'open' && candidate.value?.reviewStatus === 'shortlisted',
  )

  const viewState = computed<ReviewViewState>(() => {
    if (loadError.value !== null) {
      return 'error'
    }
    if (vacancy.value === null || candidate.value === null) {
      return 'loading'
    }
    return 'ready'
  })

  function hasCandidateDetails(current: CandidateDetails | null): boolean {
    return Boolean(current?.fullName?.trim() && current.contactEmail?.trim())
  }

  const candidateDetailsWarning = computed(() => {
    const current = candidate.value
    if (
      !current ||
      (!shortlistWarningActive.value && current.reviewStatus !== 'shortlisted') ||
      hasCandidateDetails(current)
    ) {
      return null
    }

    return 'Candidate details are not saved. Verify the name and email before moving to the next candidate.'
  })

  function patchSummary(updated: CandidateDetails) {
    if (summaries.value === null) {
      return
    }

    const previousSummary = summaries.value.find((summary) => summary.id === updated.id)
    summaries.value = summaries.value.map((summary) =>
      summary.id === updated.id
        ? {
            ...summary,
            fullName: updated.fullName,
            contactEmail: updated.contactEmail,
            notes: updated.notes,
            reviewStatus: updated.reviewStatus,
            hireOutcome: updated.hireOutcome,
          }
        : summary,
    )

    if (vacancy.value !== null) {
      // Vacancy Progress excludes the screened-out: they sit outside HR's
      // decision funnel (processed = shortlisted + rejected over the rest).
      const nonScreened = summaries.value.filter((summary) => !summary.screenedOut)
      const processedCandidates = nonScreened.filter(
        (summary) =>
          summary.reviewStatus === 'shortlisted' || summary.reviewStatus === 'rejected',
      ).length
      vacancy.value = {
        ...vacancy.value,
        progress: {
          processedCandidates,
          totalCandidates: nonScreened.length,
        },
        hiring: vacancy.value.hiring
          ? {
              ...vacancy.value.hiring,
              activeHires: previousSummary
                ? vacancy.value.hiring.activeHires
                    - (previousSummary.hireOutcome === 'hired' ? 1 : 0)
                    + (updated.hireOutcome === 'hired' ? 1 : 0)
                : vacancy.value.hiring.activeHires,
            }
          : vacancy.value.hiring,
      }
    }
  }

  async function loadContext() {
    const token = ++contextToken
    loadError.value = null
    try {
      const current = filters.value
      const [details, list] = await Promise.all([
        getVacancy(vacancyId.value),
        getReviewQueue(vacancyId.value, roundId.value, {
          status: current.status,
          outcome: current.outcome,
          query: current.query,
          sort: current.receivedSort,
          screened: current.screenedAll,
        }),
      ])
      // Ignore stale responses when the route param changed meanwhile.
      if (token !== contextToken) {
        return
      }
      vacancy.value = details
      summaries.value = list
      prefetchAdjacent()
    } catch (error) {
      if (token !== contextToken) {
        return
      }
      loadError.value = problemMessageText(problemMessage(error, 'Something went wrong'))
    }
  }

  function clearDetailsCache() {
    detailsCache.clear()
    inFlightDetails.clear()
  }

  function fetchCandidateDetails(id: number): Promise<CandidateDetails> {
    const existing = inFlightDetails.get(id)
    if (existing) {
      return existing
    }
    const token = contextToken
    const request: Promise<CandidateDetails> = getCandidateDetails(
      vacancyId.value,
      roundId.value,
      id,
    )
      .then((details) => {
        if (token === contextToken) {
          detailsCache.set(id, details)
        }
        return details
      })
      .finally(() => {
        if (inFlightDetails.get(id) === request) {
          inFlightDetails.delete(id)
        }
      })
    inFlightDetails.set(id, request)
    return request
  }

  /** Quietly warms the neighbours so Prev/Next hits the cache; failures stay silent. */
  function prefetchAdjacent() {
    for (const neighbour of [nextCandidateId.value, previousCandidateId.value]) {
      const id = Number(neighbour)
      if (neighbour === null || detailsCache.has(id) || inFlightDetails.has(id)) {
        continue
      }
      fetchCandidateDetails(id).catch(() => {})
    }
  }

  /** Swaps in a candidate atomically: details, notes draft, and per-candidate state. */
  function applyCandidate(details: CandidateDetails) {
    candidate.value = details
    notes.value = details.notes ?? ''
    notesSaveState.value = 'idle'
    notesSavedAt.value = null
    shortlistWarningActive.value = false
    conflictWarning.value = null
    savingDetails.value = false
    detailsError.value = null
    savingRequirementId.value = null
    requirementError.value = null
    decisionError.value = null
    outcomeError.value = null
    loadError.value = null
  }

  async function loadDetails() {
    const token = ++detailsToken
    loadError.value = null
    const id = Number(candidateId.value)
    if (!Number.isFinite(id)) {
      switchingCandidate.value = false
      loadError.value = 'Unknown candidate'
      return
    }

    const cached = detailsCache.get(id)
    if (cached) {
      applyCandidate(cached)
      switchingCandidate.value = false
      prefetchAdjacent()
      return
    }

    // Keep the outgoing candidate mounted until the next one is ready.
    switchingCandidate.value = candidate.value !== null
    try {
      const details = await fetchCandidateDetails(id)
      if (token !== detailsToken) {
        return
      }
      applyCandidate(details)
      switchingCandidate.value = false
      prefetchAdjacent()
    } catch (error) {
      if (token !== detailsToken) {
        return
      }
      switchingCandidate.value = false
      loadError.value = problemMessageText(problemMessage(error, 'Something went wrong'))
    }
  }

  async function updateDetails(payload: CandidateDetailsPayload): Promise<boolean> {
    const current = candidate.value
    if (!current || switchingCandidate.value || savingDetails.value) {
      return false
    }

    savingDetails.value = true
    detailsError.value = null
    conflictWarning.value = null
    try {
      const updated = await updateCandidateDetails(vacancyId.value, roundId.value, current.id, payload)
      detailsCache.set(updated.id, updated)
      if (candidate.value?.id !== updated.id) {
        return false
      }
      candidate.value = updated
      patchSummary(updated)
      return true
    } catch (error) {
      const message = reviewProblemMessage(error)
      if (message.kind === 'lifecycle') {
        conflictWarning.value = message
      } else {
        detailsError.value = problemMessageText(message)
      }
      return false
    } finally {
      savingDetails.value = false
    }
  }

  async function updateRequirementReview(
    requirementId: number,
    confirmed: boolean,
  ): Promise<boolean> {
    const current = candidate.value
    if (!current || switchingCandidate.value || savingRequirementId.value !== null) {
      return false
    }

    savingRequirementId.value = requirementId
    requirementError.value = null
    conflictWarning.value = null
    try {
      const updated = await updateCandidateRequirementReview(
        vacancyId.value,
        roundId.value,
        current.id,
        requirementId,
        confirmed,
      )
      detailsCache.set(updated.id, updated)
      if (candidate.value?.id !== updated.id) {
        return false
      }
      candidate.value = updated
      return true
    } catch (error) {
      const message = reviewProblemMessage(error)
      if (message.kind === 'lifecycle') {
        conflictWarning.value = message
      } else {
        requirementError.value = problemMessageText(message)
      }
      return false
    } finally {
      savingRequirementId.value = null
    }
  }

  async function setOutcome(outcome: CandidateHireOutcome, note?: string): Promise<boolean> {
    const current = candidate.value
    if (!current || switchingCandidate.value || settingOutcome.value || !canSetHireOutcome.value) {
      return false
    }
    if (!(await saveNotes())) {
      return false
    }

    settingOutcome.value = true
    outcomeError.value = null
    conflictWarning.value = null
    try {
      const updated = await updateCandidateOutcome(
        vacancyId.value,
        roundId.value,
        current.id,
        note?.trim() ? { outcome, note: note.trim() } : { outcome },
      )
      detailsCache.set(updated.id, updated)
      if (candidate.value?.id !== updated.id) {
        return false
      }
      candidate.value = updated
      notes.value = updated.notes ?? ''
      patchSummary(updated)
      return true
    } catch (error) {
      const message = reviewProblemMessage(error)
      if (message.kind === 'lifecycle') {
        conflictWarning.value = message
      } else {
        outcomeError.value = problemMessageText(message)
      }
      return false
    } finally {
      settingOutcome.value = false
    }
  }

  async function toggleRequirementAt(index: number): Promise<boolean> {
    const current = candidate.value
    const requirement = requirements.value[index]
    if (!current || !requirement) {
      return false
    }

    const requirementId = Number(requirement.id)
    const confirmed = current.requirementReviews.some(
      (review) => review.requirementId === requirementId && review.confirmed,
    )
    return updateRequirementReview(requirementId, !confirmed)
  }

  /** Commits pending notes. Returns false when the save failed or was invalid. */
  async function saveNotes(): Promise<boolean> {
    const current = candidate.value
    // Rapid Prev/Next must not wait on a candidate that is already on its way out.
    if (!current || switchingCandidate.value || !notesDirty.value || isReviewReadOnly.value) {
      return true
    }
    if (notesValidationError(notes.value) !== null) {
      notesSaveState.value = 'error'
      return false
    }
    notesSaveState.value = 'saving'
    try {
      const updated = await updateCandidateNotes(vacancyId.value, roundId.value, current.id, notes.value)
      detailsCache.set(updated.id, updated)
      if (candidate.value?.id !== updated.id) {
        return false
      }
      candidate.value = updated
      notes.value = updated.notes ?? ''
      notesSaveState.value = 'saved'
      notesSavedAt.value = new Date()
      patchSummary(updated)
      return true
    } catch (error) {
      const message = reviewProblemMessage(error)
      if (message.kind === 'lifecycle') {
        conflictWarning.value = message
      }
      notesSaveState.value = 'error'
      return false
    }
  }

  async function advanceToNextCandidate(): Promise<string | null> {
    if (candidateDetailsWarning.value || !(await saveNotes())) {
      return null
    }
    return nextCandidateId.value
  }

  /**
   * Decision-as-commit (ADR-0008 #9): saves pending notes and sets the review
   * status in one call. Reports whether the decision was applied and returns
   * the next candidate id to auto-advance to when one exists.
   */
  async function decide(status: CandidateReviewStatus): Promise<ReviewDecisionResult> {
    const current = candidate.value
    if (!current || switchingCandidate.value || deciding.value) {
      return { applied: false, nextCandidateId: null }
    }
    const nextCandidateAfterDecision = nextCandidateId.value
    if (status === 'shortlisted' && !hasCandidateDetails(current)) {
      shortlistWarningActive.value = true
      return { applied: false, nextCandidateId: null }
    }
    if (notesValidationError(notes.value) !== null) {
      notesSaveState.value = 'error'
      return { applied: false, nextCandidateId: null }
    }
    deciding.value = true
    decisionError.value = null
    conflictWarning.value = null
    try {
      const updated = await updateCandidateReview(vacancyId.value, roundId.value, current.id, {
        reviewStatus: status,
        notes: notes.value,
      })
      detailsCache.set(updated.id, updated)
      if (candidate.value?.id !== updated.id) {
        return { applied: false, nextCandidateId: null }
      }
      candidate.value = updated
      notes.value = updated.notes ?? ''
      notesSaveState.value = 'saved'
      notesSavedAt.value = new Date()
      patchSummary(updated)
      shortlistWarningActive.value = false
      if (candidateDetailsWarning.value) {
        return { applied: true, nextCandidateId: null }
      }
      return { applied: true, nextCandidateId: nextCandidateAfterDecision }
    } catch (error) {
      const message = reviewProblemMessage(error)
      if (message.kind === 'lifecycle') {
        conflictWarning.value = message
      } else {
        decisionError.value = problemMessageText(message)
      }
      return { applied: false, nextCandidateId: null }
    } finally {
      deciding.value = false
    }
  }

  watch(notes, () => {
    if (notesDirty.value && notesSaveState.value !== 'saving') {
      notesSaveState.value = 'idle'
    }
  })

  // Reload the vacancy context when the vacancy or round route param changes.
  watch(
    [vacancyId, roundId],
    () => {
      vacancy.value = null
      summaries.value = null
      candidate.value = null
      notes.value = ''
      switchingCandidate.value = false
      loadError.value = null
      conflictWarning.value = null
      clearDetailsCache()
      void loadContext()
    },
    { immediate: true },
  )

  // Load the routed candidate; the previous one stays mounted until it arrives.
  watch(candidateId, () => void loadDetails(), { immediate: true })

  return {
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
    load: async () => {
      clearDetailsCache()
      await loadContext()
      await loadDetails()
    },
    saveNotes,
    advanceToNextCandidate,
    updateDetails,
    updateRequirementReview,
    toggleRequirementAt,
    setOutcome,
    decide,
  }
}

function reviewProblemMessage(error: unknown): ProblemMessage {
  return problemMessage(error, 'Something went wrong', {
    conflictDescription:
      'The data changed on the server. Go back and reopen this round to see the latest, then try again.',
  })
}
