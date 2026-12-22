import { describe, expect, it } from 'vitest'
import { candidateDetailsValidationErrors } from './validation'

describe('US-17: candidate details email validation', () => {
  it('accepts standard email addresses including plus-addressing', () => {
    expect(
      candidateDetailsValidationErrors('Alice Applicant', 'alice.smith+hr@example.com'),
    ).toEqual({})
  })

  it.each([
    'applicant@example.com?bcc=evil@attacker.com',
    'applicant@example.com,evil@attacker.com',
    'applicant@example.com#fragment',
    'applicant@example.com%3Fbcc=evil@attacker.com',
  ])('rejects crafted email %s containing URI delimiter characters', (craftedEmail) => {
    expect(candidateDetailsValidationErrors('Alice Applicant', craftedEmail)).toEqual({
      contactEmail: 'Enter a valid email address.',
    })
  })
})
