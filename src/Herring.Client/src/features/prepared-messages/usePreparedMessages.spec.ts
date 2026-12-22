import { effectScope, ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CandidateSummary } from '@/features/candidates/api'
import type { RenderedMessage } from '@/features/email-templates/api'
import type { PreparedMessageAudience } from './format'
import { usePreparedMessages } from './usePreparedMessages'

const emailTemplateMocks = vi.hoisted(() => ({
  listEmailTemplates: vi.fn(),
  renderEmailTemplate: vi.fn(),
}))

vi.mock('@/features/email-templates/api', async () => {
  const actual = await vi.importActual<typeof import('@/features/email-templates/api')>(
    '@/features/email-templates/api',
  )
  return { ...actual, ...emailTemplateMocks }
})

type Deferred<T> = {
  promise: Promise<T>
  resolve: (value: T) => void
}

function deferred<T>(): Deferred<T> {
  let resolve!: (value: T) => void
  const promise = new Promise<T>((resolvePromise) => {
    resolve = resolvePromise
  })
  return { promise, resolve }
}

function candidate(id = 7, overrides: Partial<CandidateSummary> = {}): CandidateSummary {
  return {
    id,
    fullName: `Candidate ${id}`,
    contactEmail: `candidate-${id}@example.com`,
    notes: null,
    reviewStatus: 'shortlisted',
    hireOutcome: 'none',
    isResubmitted: false,
    intakeSource: 'email',
    screenedOut: false,
    firedRules: [],
    sourceSenderName: null,
    sourceSenderEmail: null,
    sourceSubject: null,
    sourceSentAt: null,
    cvDocumentCount: 0,
    cvLink: null,
    ...overrides,
  }
}

const shortlistedTemplate = {
  id: 1,
  vacancyId: 1,
  kind: 'shortlisted' as const,
  subject: 'Hello {{candidate_name}}',
  body: 'A prepared message',
}

const rejectedTemplate = {
  id: 2,
  vacancyId: 1,
  kind: 'rejected' as const,
  subject: 'Thank you {{candidate_name}}',
  body: 'A rejection message',
}

describe('US-19: prepared message loading', () => {
  let scope: ReturnType<typeof effectScope> | null = null

  beforeEach(() => {
    emailTemplateMocks.listEmailTemplates.mockReset()
    emailTemplateMocks.renderEmailTemplate.mockReset()
    emailTemplateMocks.listEmailTemplates.mockResolvedValue([shortlistedTemplate, rejectedTemplate])
  })

  afterEach(() => {
    scope?.stop()
    scope = null
  })

  it('does not let an older load overwrite the newest rendered rows', async () => {
    const renders = [deferred<RenderedMessage>(), deferred<RenderedMessage>()]
    emailTemplateMocks.renderEmailTemplate.mockImplementation(
      () => renders[emailTemplateMocks.renderEmailTemplate.mock.calls.length - 1]!.promise,
    )
    const target = candidate()
    scope = effectScope()
    const prepared = scope.run(() =>
      usePreparedMessages(ref('1'), ref([target]), ref(false)),
    )!

    const firstLoad = prepared.load()
    await flushPromises()
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(1)

    const secondLoad = prepared.load()
    await flushPromises()
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(2)

    const newestMessage = { subject: 'Generation 2', body: 'Newest content' }
    renders[1]!.resolve(newestMessage)
    await secondLoad
    expect(prepared.rows.value[0]?.state).toEqual({ kind: 'ready', message: newestMessage })

    renders[0]!.resolve({ subject: 'Generation 1', body: 'Stale content' })
    await firstLoad

    expect(prepared.rows.value[0]?.state).toEqual({ kind: 'ready', message: newestMessage })
  })

  it('stays in loading state while candidates are null and loads once candidates arrive', async () => {
    emailTemplateMocks.renderEmailTemplate.mockResolvedValue({
      subject: 'Hello Candidate 7',
      body: 'Ready',
    })
    const candidates = ref<CandidateSummary[] | null>(null)
    const open = ref(true)
    scope = effectScope()
    const prepared = scope.run(() => usePreparedMessages(ref('1'), candidates, open))!

    await flushPromises()
    expect(prepared.viewState.value).toBe('loading')
    expect(emailTemplateMocks.listEmailTemplates).not.toHaveBeenCalled()

    candidates.value = [candidate(7)]
    await flushPromises()

    expect(prepared.viewState.value).toBe('ready')
    expect(emailTemplateMocks.listEmailTemplates).toHaveBeenCalledTimes(1)
    expect(prepared.rows.value).toHaveLength(1)
    expect(prepared.rows.value[0]?.state).toEqual({
      kind: 'ready',
      message: { subject: 'Hello Candidate 7', body: 'Ready' },
    })
  })

  it('caches rendered rows per load across audience switches and clears cache on invalidate', async () => {
    emailTemplateMocks.renderEmailTemplate.mockImplementation(
      (_vacancyId: string, payload: { candidateId: number }) =>
        Promise.resolve({
          subject: `Message for ${payload.candidateId}`,
          body: `Body ${payload.candidateId}`,
        }),
    )

    const shortlisted = candidate(1, { reviewStatus: 'shortlisted' })
    const rejected = candidate(2, { reviewStatus: 'rejected' })
    const open = ref(true)
    const audience = ref<PreparedMessageAudience>('shortlisted')

    scope = effectScope()
    const prepared = scope.run(() =>
      usePreparedMessages(ref('1'), ref([shortlisted, rejected]), open, audience),
    )!

    await flushPromises()
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(1)
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledWith(
      '1',
      expect.objectContaining({ candidateId: 1 }),
    )
    expect(prepared.rows.value.map((row) => row.candidate.id)).toEqual([1])

    audience.value = 'all'
    await flushPromises()
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(2)
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenLastCalledWith(
      '1',
      expect.objectContaining({ candidateId: 2 }),
    )
    expect(prepared.rows.value.map((row) => row.candidate.id)).toEqual([1, 2])

    audience.value = 'rejected'
    await flushPromises()
    audience.value = 'shortlisted'
    await flushPromises()
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(2)

    prepared.invalidate()
    await flushPromises()
    expect(emailTemplateMocks.listEmailTemplates).toHaveBeenCalledTimes(2)
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenCalledTimes(3)
    expect(emailTemplateMocks.renderEmailTemplate).toHaveBeenLastCalledWith(
      '1',
      expect.objectContaining({ candidateId: 1 }),
    )
  })
})