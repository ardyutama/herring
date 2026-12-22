export const notesMaxLength = 4000
export const candidateNameMaxLength = 300
export const candidateEmailMaxLength = 320
export const candidatePhoneMaxLength = 100

export function notesValidationError(notes: string): string | null {
  if (notes.length > notesMaxLength) {
    return `Notes must be ${notesMaxLength} characters or fewer.`
  }
  return null
}

export interface CandidateDetailsValidationErrors {
  fullName?: string
  contactEmail?: string
  contactPhone?: string
}

const STRICT_EMAIL_PATTERN =
  /^[A-Za-z0-9.!$'*+/^_`{|}~-]+@[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)+$/

export function candidateDetailsValidationErrors(
  fullName: string,
  contactEmail: string,
  contactPhone = '',
): CandidateDetailsValidationErrors {
  const errors: CandidateDetailsValidationErrors = {}
  if (fullName.trim().length === 0) {
    errors.fullName = 'Name is required.'
  } else if (fullName.trim().length > candidateNameMaxLength) {
    errors.fullName = `Name must be ${candidateNameMaxLength} characters or fewer.`
  }

  if (contactEmail.trim().length === 0) {
    errors.contactEmail = 'Email is required.'
  } else if (
    contactEmail.trim().length > candidateEmailMaxLength ||
    !STRICT_EMAIL_PATTERN.test(contactEmail.trim())
  ) {
    errors.contactEmail = 'Enter a valid email address.'
  }

  if (contactPhone.trim().length > candidatePhoneMaxLength) {
    errors.contactPhone = `Phone must be ${candidatePhoneMaxLength} characters or fewer.`
  }

  return errors
}
