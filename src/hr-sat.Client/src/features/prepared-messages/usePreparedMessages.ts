import {
  computed,
  onScopeDispose,
  shallowRef,
  toValue,
  watch,
  type MaybeRefOrGetter,
} from 'vue'
import type { CandidateSummary } from '@/features/candidates/api'
import type {
  EmailTemplate,
  EmailTemplateKind,
  RenderedMessage,
} from '@/features/email-templates/api'
import { listEmailTemplates, renderEmailTemplate } from '@/features/email-templates/api'
import { problemMessage, problemMessageText } from '@/shared/problem-details'
import {
  clipboardText,
  filterCandidatesByAudience,
  partitionPreparedPool,
  type PreparedMessageAudience,
} from './format'

/** One Prepared Message row's render lifecycle. */
export type PreparedMessageState =
  | { kind: 'loading' }
  | { kind: 'error'; message: string }
  | { kind: 'ready'; message: RenderedMessage }

export interface PreparedMessageRow {
  candidate: CandidateSummary
  state: PreparedMessageState
}

export type PreparedMessagesViewState = 'loading' | 'error' | 'ready'

const COPIED_FEEDBACK_MS = 2000

export function usePreparedMessages(
  vacancyId: MaybeRefOrGetter<string>,
  candidates: MaybeRefOrGetter<CandidateSummary[] | null>,
  open: MaybeRefOrGetter<boolean>,
  audience: MaybeRefOrGetter<PreparedMessageAudience> = 'all',
) {
  const templates = shallowRef<EmailTemplate[] | null>(null)
  const loadError = shallowRef<string | null>(null)
  const renderedCache = shallowRef<Map<number, PreparedMessageState>>(new Map())
  const copiedCandidateId = shallowRef<number | null>(null)
  let copyTimer: ReturnType<typeof setTimeout> | null = null
  let generation = 0

  const viewState = computed<PreparedMessagesViewState>(() => {
    if (loadError.value !== null) {
      return 'error'
    }
    if (toValue(candidates) === null || templates.value === null) {
      return 'loading'
    }
    return 'ready'
  })

  const filteredCandidates = computed(() =>
    filterCandidatesByAudience(toValue(candidates) ?? [], toValue(audience)),
  )
  const pool = computed(() => partitionPreparedPool(filteredCandidates.value))
  const contactable = computed(() => pool.value.contactable)
  const missingEmail = computed(() => pool.value.missingEmail)
  const excludedUndecided = computed(() => pool.value.undecided.length)
  const excludedOutcome = computed(() => pool.value.outcomeRecorded.length)
  const excludedScreenedOut = computed(() => pool.value.screenedOut.length)

  /** Kinds with at least one Contactable Candidate but no template — blocked with a path forward. */
  const missingTemplateKinds = computed<EmailTemplateKind[]>(() => {
    const present = templates.value ?? []
    const kinds = new Set<EmailTemplateKind>()
    for (const candidate of contactable.value) {
      if (candidate.reviewStatus !== 'shortlisted' && candidate.reviewStatus !== 'rejected') {
        continue
      }
      if (!present.some((template) => template.kind === candidate.reviewStatus)) {
        kinds.add(candidate.reviewStatus)
      }
    }
    return [...kinds]
  })

  const rows = computed<PreparedMessageRow[]>(() => {
    const present = templates.value
    if (present === null) {
      return []
    }
    return contactable.value.flatMap<PreparedMessageRow>((candidate) => {
      if (candidate.reviewStatus !== 'shortlisted' && candidate.reviewStatus !== 'rejected') {
        return []
      }
      if (!present.some((template) => template.kind === candidate.reviewStatus)) {
        return []
      }
      return [
        {
          candidate,
          state: renderedCache.value.get(candidate.id) ?? { kind: 'loading' },
        },
      ]
    })
  })

  function setCachedState(candidateId: number, state: PreparedMessageState, token: number) {
    if (token !== generation) {
      return
    }
    const next = new Map(renderedCache.value)
    next.set(candidateId, state)
    renderedCache.value = next
  }

  async function renderCandidate(candidate: CandidateSummary, token: number) {
    if (token !== generation) {
      return
    }
    if (candidate.reviewStatus !== 'shortlisted' && candidate.reviewStatus !== 'rejected') {
      return
    }
    const template = (templates.value ?? []).find((item) => item.kind === candidate.reviewStatus)
    if (!template) {
      return
    }
    setCachedState(candidate.id, { kind: 'loading' }, token)
    try {
      const message = await renderEmailTemplate(toValue(vacancyId), {
        subject: template.subject,
        body: template.body,
        candidateId: candidate.id,
      })
      setCachedState(candidate.id, { kind: 'ready', message }, token)
    } catch (error) {
      setCachedState(
        candidate.id,
        {
          kind: 'error',
          message: problemMessageText(problemMessage(error, "Couldn't prepare this message")),
        },
        token,
      )
    }
  }

  async function renderUncachedRows(token: number) {
    if (token !== generation || templates.value === null) {
      return
    }
    const uncached = rows.value
      .map((row) => row.candidate)
      .filter((candidate) => !renderedCache.value.has(candidate.id))
    await Promise.all(uncached.map((candidate) => renderCandidate(candidate, token)))
  }

  async function load() {
    const token = ++generation
    loadError.value = null
    templates.value = null
    renderedCache.value = new Map()
    copiedCandidateId.value = null

    if (toValue(candidates) === null) {
      return
    }

    try {
      const list = await listEmailTemplates(toValue(vacancyId))
      if (token !== generation) {
        return
      }
      templates.value = list
      await renderUncachedRows(token)
    } catch (error) {
      if (token !== generation) {
        return
      }
      loadError.value = problemMessageText(problemMessage(error, "Couldn't load email templates"))
    }
  }

  /** Re-renders one failed row, leaving the rest of the list alone. */
  function retry(candidate: CandidateSummary) {
    if (rows.value.some((row) => row.candidate.id === candidate.id)) {
      void renderCandidate(candidate, generation)
    }
  }

  /** Clipboard fallback: writes To/Subject/body and flags the row as copied — no toast. */
  async function copy(candidate: CandidateSummary, message: RenderedMessage) {
    await navigator.clipboard.writeText(
      clipboardText(candidate.contactEmail ?? '', message.subject, message.body),
    )
    copiedCandidateId.value = candidate.id
    if (copyTimer !== null) {
      clearTimeout(copyTimer)
    }
    copyTimer = setTimeout(() => {
      copiedCandidateId.value = null
      copyTimer = null
    }, COPIED_FEEDBACK_MS)
  }

  watch(
    [() => toValue(open), () => toValue(candidates) !== null],
    ([isOpen, hasCandidates]) => {
      if (!isOpen) {
        return
      }
      if (hasCandidates) {
        void load()
      } else {
        generation += 1
        loadError.value = null
        templates.value = null
        renderedCache.value = new Map()
        copiedCandidateId.value = null
      }
    },
    { immediate: true },
  )

  watch(
    () => toValue(audience),
    () => {
      if (toValue(open) && templates.value !== null) {
        void renderUncachedRows(generation)
      }
    },
  )

  function invalidate() {
    if (toValue(open) && toValue(candidates) !== null) {
      void load()
    } else {
      generation += 1
      templates.value = null
      renderedCache.value = new Map()
    }
  }

  onScopeDispose(() => {
    if (copyTimer !== null) {
      clearTimeout(copyTimer)
    }
  })

  return {
    viewState,
    loadError,
    rows,
    contactableCount: computed(() => contactable.value.length),
    missingEmail,
    excludedUndecided,
    excludedOutcome,
    excludedScreenedOut,
    missingTemplateKinds,
    copiedCandidateId,
    load,
    invalidate,
    retry,
    copy,
  }
}
