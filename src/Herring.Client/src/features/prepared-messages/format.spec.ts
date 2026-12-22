import { describe, expect, it } from 'vitest'
import type { CandidateSummary } from '@/features/candidates/api'
import {
  clipboardText,
  filterCandidatesByAudience,
  mailtoHref,
  partitionPreparedPool,
  preparedSummaryParts,
  sendScope,
} from './format'

function candidate(id: number, overrides: Partial<CandidateSummary> = {}): CandidateSummary {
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

describe('US-19: prepared message send scope & audience pool', () => {
  it('narrows a row send to the selected candidate', () => {
    const target = candidate(2)
    const roundCandidates = [candidate(1), target, candidate(3)]

    expect(sendScope(target, roundCandidates)).toEqual([target])
  })

  it('keeps the complete selected round or null while loading for Send To All', () => {
    const roundCandidates = [candidate(1), candidate(2), candidate(3)]

    expect(sendScope(null, roundCandidates)).toBe(roundCandidates)
    expect(sendScope(null, null)).toBeNull()
  })

  it('filters candidates by audience', () => {
    const shortlisted = candidate(1, { reviewStatus: 'shortlisted' })
    const rejected = candidate(2, { reviewStatus: 'rejected' })
    const undecided = candidate(3, { reviewStatus: 'new' })
    const all = [shortlisted, rejected, undecided]

    expect(filterCandidatesByAudience(all, 'all')).toEqual(all)
    expect(filterCandidatesByAudience(all, 'shortlisted')).toEqual([shortlisted])
    expect(filterCandidatesByAudience(all, 'rejected')).toEqual([rejected])
  })

  it('partitions candidates in strict priority order: screenedOut -> undecided -> outcome -> missingEmail -> contactable', () => {
    const screenedNew = candidate(1, { screenedOut: true, reviewStatus: 'new', contactEmail: null })
    const screenedShortlisted = candidate(2, {
      screenedOut: true,
      reviewStatus: 'shortlisted',
      hireOutcome: 'hired',
    })
    const isNew = candidate(3, { reviewStatus: 'new', contactEmail: null })
    const isFlagged = candidate(4, { reviewStatus: 'flagged' })
    const hired = candidate(5, { reviewStatus: 'shortlisted', hireOutcome: 'hired', contactEmail: null })
    const noEmail = candidate(6, { reviewStatus: 'rejected', contactEmail: null })
    const emptyEmail = candidate(7, { reviewStatus: 'shortlisted', contactEmail: '' })
    const benchReady = candidate(8, { reviewStatus: 'shortlisted', hireOutcome: 'none' })
    const rejectedReady = candidate(9, { reviewStatus: 'rejected' })

    const pool = partitionPreparedPool([
      screenedNew,
      screenedShortlisted,
      isNew,
      isFlagged,
      hired,
      noEmail,
      emptyEmail,
      benchReady,
      rejectedReady,
    ])

    expect(pool.screenedOut).toEqual([screenedNew, screenedShortlisted])
    expect(pool.undecided).toEqual([isNew, isFlagged])
    expect(pool.outcomeRecorded).toEqual([hired])
    expect(pool.missingEmail).toEqual([noEmail, emptyEmail])
    expect(pool.contactable).toEqual([benchReady, rejectedReady])
  })

  it('formats summary counts and ordered non-zero left-out reasons', () => {
    expect(
      preparedSummaryParts({
        ready: 3,
        undecided: 2,
        outcomeRecorded: 1,
        screenedOut: 4,
        missingEmail: 5,
      }),
    ).toEqual({
      readyCount: 3,
      leftOutCount: 12,
      reasons: [
        '2 undecided (New/Flagged)',
        '1 with a Hire Outcome',
        '4 screened out',
        '5 without an email address',
      ],
    })

    expect(
      preparedSummaryParts({
        ready: 2,
        undecided: 0,
        outcomeRecorded: 0,
        screenedOut: 0,
        missingEmail: 0,
      }),
    ).toEqual({
      readyCount: 2,
      leftOutCount: 0,
      reasons: [],
    })
  })

  it('encodes reserved URI characters in mailto recipients so crafted emails cannot inject headers', () => {
    const href = mailtoHref(
      'applicant@example.com?bcc=evil@attacker.com&subject=Override,other@evil.com#frag',
      'Interview invite',
      'Hello there',
    )

    const [recipientPart, queryPart] = href.split('?')
    expect(recipientPart).not.toContain('&')
    expect(recipientPart).not.toContain(',')
    expect(recipientPart).not.toContain('#')
    expect(recipientPart).toBe(
      'mailto:applicant@example.com%3Fbcc%3Devil@attacker.com%26subject%3DOverride%2Cother@evil.com%23frag',
    )
    expect(queryPart).toBe('subject=Interview%20invite&body=Hello%20there')
  })

  it('strips line breaks from recipient and subject in clipboard text', () => {
    const text = clipboardText(
      'applicant@example.com\r\nBcc: evil@attacker.com',
      'Interview\nCc: evil@attacker.com',
      'Body line 1\nBody line 2',
    )

    expect(text).toBe(
      'To: applicant@example.com Bcc: evil@attacker.com\nSubject: Interview Cc: evil@attacker.com\n\nBody line 1\nBody line 2',
    )
  })
})