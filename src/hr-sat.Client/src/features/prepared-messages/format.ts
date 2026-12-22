import type { CandidateSummary } from '@/features/candidates/api'

export type PreparedMessageAudience = 'all' | 'shortlisted' | 'rejected'
export type PreparedMessageTab = 'messages' | 'templates'

export interface PreparedPool {
  contactable: CandidateSummary[]
  missingEmail: CandidateSummary[]
  screenedOut: CandidateSummary[]
  undecided: CandidateSummary[]
  outcomeRecorded: CandidateSummary[]
}

export interface PreparedSummaryCounts {
  ready: number
  undecided: number
  outcomeRecorded: number
  screenedOut: number
  missingEmail: number
}

export interface PreparedSummaryParts {
  readyCount: number
  leftOutCount: number
  reasons: string[]
}

export function mailtoHref(to: string, subject: string, body: string): string {
  const safeTo = encodeURIComponent(to.trim()).replace(/%40/gi, '@')
  const encodedBody = encodeURIComponent(body.replace(/\r\n/g, '\n')).replace(/%0A/g, '%0D%0A')
  return `mailto:${safeTo}?subject=${encodeURIComponent(subject)}&body=${encodedBody}`
}

export function clipboardText(to: string, subject: string, body: string): string {
  const safeTo = to.replace(/[\r\n]+/g, ' ').trim()
  const safeSubject = subject.replace(/[\r\n]+/g, ' ').trim()
  return `To: ${safeTo}\nSubject: ${safeSubject}\n\n${body}`
}

export function filterCandidatesByAudience(
  candidates: readonly CandidateSummary[],
  audience: PreparedMessageAudience,
): CandidateSummary[] {
  if (audience === 'all') {
    return [...candidates]
  }
  return candidates.filter((candidate) => candidate.reviewStatus === audience)
}

export function partitionPreparedPool(candidates: readonly CandidateSummary[]): PreparedPool {
  const pool: PreparedPool = {
    contactable: [],
    missingEmail: [],
    screenedOut: [],
    undecided: [],
    outcomeRecorded: [],
  }

  for (const candidate of candidates) {
    if (candidate.screenedOut) {
      pool.screenedOut.push(candidate)
    } else if (candidate.reviewStatus === 'new' || candidate.reviewStatus === 'flagged') {
      pool.undecided.push(candidate)
    } else if (candidate.reviewStatus === 'shortlisted' && candidate.hireOutcome !== 'none') {
      pool.outcomeRecorded.push(candidate)
    } else if (!candidate.contactEmail) {
      pool.missingEmail.push(candidate)
    } else {
      pool.contactable.push(candidate)
    }
  }

  return pool
}

export function preparedSummaryParts(counts: PreparedSummaryCounts): PreparedSummaryParts {
  const reasons: string[] = []
  if (counts.undecided > 0) {
    reasons.push(`${counts.undecided} undecided (New/Flagged)`)
  }
  if (counts.outcomeRecorded > 0) {
    reasons.push(`${counts.outcomeRecorded} with a Hire Outcome`)
  }
  if (counts.screenedOut > 0) {
    reasons.push(`${counts.screenedOut} screened out`)
  }
  if (counts.missingEmail > 0) {
    reasons.push(`${counts.missingEmail} without an email address`)
  }

  return {
    readyCount: counts.ready,
    leftOutCount:
      counts.undecided + counts.outcomeRecorded + counts.screenedOut + counts.missingEmail,
    reasons,
  }
}

export function sendScope(
  target: CandidateSummary | null,
  roundCandidates: CandidateSummary[] | null,
): CandidateSummary[] | null {
  return target === null ? roundCandidates : [target]
}
