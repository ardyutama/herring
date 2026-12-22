import type { FormLayoutColumn } from '@/features/form-layout/api'
import { formLayoutRoleNames } from '@/features/form-layout/format'

export interface FormHeaderChangeDto {
  ordinal: number
  was: string
  now: string
  usedByScreeningRule?: boolean
}

export interface FormHeaderChangeView {
  ordinal: number
  was: string
  now: string
  picked: boolean
  role: string | null
  label: string | null
  usedByScreeningRule: boolean
  missing: boolean
}

export const columnNoLongerPresent = 'column no longer present'

export function describeHeaderChanges(
  changes: readonly FormHeaderChangeDto[],
  columns: readonly FormLayoutColumn[],
): FormHeaderChangeView[] {
  const columnByOrdinal = new Map(columns.map((column) => [column.ordinal, column]))
  return [...changes]
    .sort((left, right) => left.ordinal - right.ordinal)
    .map((change) => {
      const column = columnByOrdinal.get(change.ordinal)
      const picked = column !== undefined
      return {
        ordinal: change.ordinal,
        was: change.was,
        now: change.now,
        picked,
        role: column?.role ? formLayoutRoleNames[column.role] : null,
        label: column?.label ?? null,
        usedByScreeningRule: change.usedByScreeningRule ?? !picked,
        missing: change.now === columnNoLongerPresent,
      }
    })
}
