import { afterEach, describe, expect, it } from 'vitest'

import { router } from './router'
import { formatDocumentTitle } from './shared/documentTitle'

afterEach(() => {
  document.title = ''
})

describe('router document titles', () => {
  it('sets route-driven Herring titles on navigation', async () => {
    await router.push('/')
    await router.isReady()
    expect(document.title).toBe('Vacancies — Herring')

    await router.push('/vacancies/1')
    expect(document.title).toBe('Vacancy — Herring')

    await router.push('/vacancies/1/rounds/1/review/1')
    expect(document.title).toBe('Candidate Review — Herring')

    await router.push('/')
    expect(document.title).toBe('Vacancies — Herring')
  })

  it('falls back to Herring when a section title is blank or missing', () => {
    expect(formatDocumentTitle()).toBe('Herring')
    expect(formatDocumentTitle(null)).toBe('Herring')
    expect(formatDocumentTitle('   ')).toBe('Herring')
    expect(formatDocumentTitle('  Accountant  ')).toBe('Accountant — Herring')
  })
})
