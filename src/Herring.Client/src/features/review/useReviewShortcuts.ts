import type { CandidateHireOutcome, CandidateReviewStatus } from '@/features/candidates/api'
import { computed, shallowRef, type Ref } from 'vue'
import type { NotePhrase } from './notePhrases'

export const requirementShortcutKeys = ['1', '2', '3', '4', '5', '6', '7', '8', '9'] as const

export interface NotesFocusHandle {
  focus: () => void
  blur: () => void
  isFocused: () => boolean
  insertPhrase: (phrase: NotePhrase) => void
}

export interface SourceEmailHandle {
  open: () => void
  toggle: () => void
  close: () => void
  isOpen: () => boolean
}

interface UseReviewShortcutsOptions {
  canPrev: Readonly<Ref<boolean>>
  canNext: Readonly<Ref<boolean>>
  busy: Readonly<Ref<boolean>>
  reviewReadOnly: Readonly<Ref<boolean>>
  /** A form candidate's stored CV link exists; C and the header button share it. */
  canOpenCv: Readonly<Ref<boolean>>
  notesEditor: Readonly<Ref<NotesFocusHandle | null>>
  sourceEmailPanel: Readonly<Ref<SourceEmailHandle | null>>
  shortcutsHelpOpen: Ref<boolean>
  requirementCount: Readonly<Ref<number>>
  outcomeDialogOpen: Readonly<Ref<boolean>>
  canSetOutcome: Readonly<Ref<boolean>>
  hireOutcome: Readonly<Ref<CandidateHireOutcome>>
  onPrev: () => void | Promise<void>
  onNext: () => void | Promise<void>
  onEditDetails: () => void
  onOpenCv: () => void
  onDecide: (status: Exclude<CandidateReviewStatus, 'new'>) => void | Promise<void>
  onSetOutcome: (outcome: CandidateHireOutcome) => void | Promise<void>
  onToggleRequirement: (index: number) => void | Promise<void>
  saveNotes: () => Promise<boolean>
  /** Inserts the phrase chip with the given 1-based number into the Notes draft. */
  onNotePhrase: (index: number) => void
}

type ShortcutDefinition =
  | ((event?: KeyboardEvent) => void)
  | {
      usingInput?: string | boolean
      handler: (event?: KeyboardEvent) => void
    }

function isEditableElement(element: Element | null): element is HTMLElement {
  return Boolean(
    element &&
      (element.tagName === 'TEXTAREA' ||
        element.tagName === 'INPUT' ||
        element.tagName === 'SELECT' ||
        (element instanceof HTMLElement && element.isContentEditable)),
  )
}

function isEditableTarget(target: EventTarget | null): boolean {
  return target instanceof Element && isEditableElement(target)
}

/** Owns the review workspace keymap and lets defineShortcuts clean it up with the view scope. */
export function useReviewShortcuts(options: UseReviewShortcutsOptions) {
  const {
    canPrev,
    canNext,
    busy,
    notesEditor,
    sourceEmailPanel,
    shortcutsHelpOpen,
    requirementCount,
  } = options

  function isNotesFocused() {
    return notesEditor.value?.isFocused() ?? false
  }

  async function toggleNotes() {
    if (shortcutsHelpOpen.value || options.reviewReadOnly.value) {
      return
    }

    if (isNotesFocused()) {
      notesEditor.value?.blur()
      await options.saveNotes()
      return
    }

    if (!isEditableElement(document.activeElement)) {
      notesEditor.value?.focus()
    }
  }

  function exitEditing() {
    if (!isEditableElement(document.activeElement)) {
      return
    }

    document.activeElement.blur()
    void options.saveNotes()
  }

  function isArmed(event?: KeyboardEvent) {
    return (
      !shortcutsHelpOpen.value &&
      !options.outcomeDialogOpen.value &&
      !isEditableTarget(event?.target ?? null) &&
      !isEditableElement(document.activeElement)
    )
  }

  const shortcuts = computed<Record<string, ShortcutDefinition>>(() => {
    const definitions: Record<string, ShortcutDefinition> = {
      ArrowLeft: (event) => {
        if (isArmed(event) && canPrev.value && !busy.value) {
          void options.onPrev()
        }
      },
      ArrowRight: (event) => {
        if (isArmed(event) && canNext.value && !busy.value) {
          void options.onNext()
        }
      },
      E: (event) => {
        if (isArmed(event) && !options.reviewReadOnly.value) {
          options.onEditDetails()
        }
      },
      O: (event) => {
        if (isArmed(event)) {
          sourceEmailPanel.value?.toggle()
        }
      },
      // The form variant's CV link opens in a new tab; inert on the email
      // variant and on an empty link cell, mirroring the header button.
      C: (event) => {
        if (isArmed(event) && options.canOpenCv.value && !busy.value) {
          options.onOpenCv()
        }
      },
      S: (event) => {
        if (
          isArmed(event) &&
          !busy.value &&
          !options.reviewReadOnly.value &&
          options.hireOutcome.value === 'none'
        ) {
          void options.onDecide('shortlisted')
        }
      },
      F: (event) => {
        if (
          isArmed(event) &&
          !busy.value &&
          !options.reviewReadOnly.value &&
          options.hireOutcome.value === 'none'
        ) {
          void options.onDecide('flagged')
        }
      },
      R: (event) => {
        if (
          isArmed(event) &&
          !busy.value &&
          !options.reviewReadOnly.value &&
          options.hireOutcome.value === 'none'
        ) {
          void options.onDecide('rejected')
        }
      },
      shift_h: (event) => {
        if (isArmed(event) && options.canSetOutcome.value && options.hireOutcome.value !== 'hired' && !busy.value) {
          void options.onSetOutcome('hired')
        }
      },
      shift_u: (event) => {
        if (isArmed(event) && options.canSetOutcome.value && options.hireOutcome.value === 'hired' && !busy.value) {
          void options.onSetOutcome('runaway')
        }
      },
      shift_d: (event) => {
        if (isArmed(event) && options.canSetOutcome.value && options.hireOutcome.value === 'none' && !busy.value) {
          void options.onSetOutcome('declined')
        }
      },
      N: {
        handler: () => {
          void toggleNotes()
        },
      },
      Escape: {
        usingInput: true,
        handler: () => {
          if (options.outcomeDialogOpen.value) {
            return
          }
          if (shortcutsHelpOpen.value) {
            shortcutsHelpOpen.value = false
            return
          }
          if (sourceEmailPanel.value?.isOpen()) {
            sourceEmailPanel.value.close()
            return
          }
          exitEditing()
        },
      },
      '?': (event) => {
        if (isArmed(event)) {
          shortcutsHelpOpen.value = true
        }
      },
    }

    requirementShortcutKeys.slice(0, requirementCount.value).forEach((shortcut, index) => {
      definitions[shortcut] = (event) => {
        if (isArmed(event) && !busy.value && !options.reviewReadOnly.value) {
          void options.onToggleRequirement(index)
        }
      }
    })

    // Phrase chips: Alt+<chip number> while Notes is focused. `usingInput`
    // keeps the combo alive inside the textarea; the focus gate keeps
    // triage-mode Alt+digits inert.
    requirementShortcutKeys.forEach((digit) => {
      definitions[`alt_${digit}`] = {
        usingInput: true,
        handler: () => {
          if (
            shortcutsHelpOpen.value ||
            options.outcomeDialogOpen.value ||
            options.reviewReadOnly.value
          ) {
            return
          }
          if (!isNotesFocused()) {
            return
          }
          options.onNotePhrase(Number(digit))
        },
      }
    })

    return definitions
  })

  const editingMode = shallowRef(false)

  function onFocusIn(event: FocusEvent) {
    editingMode.value = isEditableTarget(event.target)
  }

  function onFocusOut(event: FocusEvent) {
    editingMode.value = isEditableTarget(event.relatedTarget)
  }

  defineShortcuts(shortcuts)

  return {
    editingMode,
    onFocusIn,
    onFocusOut,
  }
}