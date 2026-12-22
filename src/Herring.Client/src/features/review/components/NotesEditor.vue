<script setup lang="ts">
import { nextTick, onMounted, useTemplateRef, watch } from 'vue'
import { formatClockTime } from '../format'
import { applyNotePhrase, type NotePhrase } from '../notePhrases'
import { notesMaxLength } from '../validation'
import type { NotesSaveState } from '../useReview'

const notes = defineModel<string>({ default: '' })

const props = withDefaults(
  defineProps<{
    saveState: NotesSaveState
    savedAt: Date | null
    /** Gates the Save button only; no visible "unsaved" label (ADR-0008 #9). */
    dirty: boolean
    readonly?: boolean
  }>(),
  { readonly: false },
)

const emit = defineEmits<{
  save: []
}>()

const textarea = useTemplateRef<HTMLTextAreaElement>('textarea')

function focus() {
  if (props.readonly) {
    return
  }
  textarea.value?.focus()
}

function blur() {
  textarea.value?.blur()
}

function isFocused() {
  return textarea.value === document.activeElement
}

/**
 * One-click phrase insert shared by the chips and the Alt+digit shortcut.
 * Reads the live selection so a chip click can replace a marked span even
 * though the click itself blurred the textarea; restores a collapsed caret
 * right after the inserted phrase.
 */
function insertPhrase(phrase: NotePhrase) {
  if (props.readonly) {
    return
  }
  const element = textarea.value
  const start = element?.selectionStart ?? notes.value.length
  const end = element?.selectionEnd ?? notes.value.length
  const result = applyNotePhrase(notes.value, start, end, phrase, notesMaxLength)
  notes.value = result.text
  void nextTick(() => {
    element?.focus()
    element?.setSelectionRange(result.cursor, result.cursor)
  })
}

defineExpose({ focus, blur, isFocused, insertPhrase })

// Auto-growing textarea: grows with content up to ~8 lines, then scrolls (S4 spec).
function autogrow() {
  const element = textarea.value
  if (!element) {
    return
  }
  element.style.height = 'auto'
  element.style.height = `${element.scrollHeight}px`
}

watch(notes, autogrow, { flush: 'post' })
onMounted(autogrow)
</script>

<template>
  <section class="herring-card p-4" aria-label="Notes">
    <div class="mb-2 flex items-center justify-between gap-3">
      <div class="flex items-center gap-2">
        <h2 class="herring-label">Notes</h2>
        <span
          class="inline-flex items-center gap-1"
          title="Press N to focus Notes. Press Escape to save and leave."
        >
          <kbd class="herring-kbd text-slate-ink" aria-hidden="true">N</kbd>
          <span class="sr-only">Press N to focus Notes. Press Escape to save and leave Notes.</span>
        </span>
      </div>
      <p class="m-0 font-mono text-xs uppercase tracking-wider text-slate-ink" aria-live="polite">
        <span v-if="props.readonly">Read-only</span>
        <span v-else-if="props.saveState === 'saving'">Saving…</span>
        <span v-else-if="props.saveState === 'saved' && props.savedAt">
          Saved {{ formatClockTime(props.savedAt) }}
        </span>
        <button
          v-else-if="props.saveState === 'error'"
          type="button"
          class="font-medium normal-case text-error underline underline-offset-2"
          @click="emit('save')"
        >
          Not saved - click to retry
        </button>
        <span v-else>Auto-saves</span>
      </p>
    </div>
    <textarea
      ref="textarea"
      v-model="notes"
      :readonly="props.readonly"
      :maxlength="notesMaxLength"
      rows="3"
      placeholder="What stood out? Alt+1 to 5 inserts a phrase."
      aria-label="Candidate notes"
      class="max-h-48 min-h-[120px] w-full resize-none overflow-y-auto rounded-[9px] border border-[#c3d1e2] bg-white px-3 py-2 text-[14.5px] leading-relaxed text-ink placeholder:text-slate-ink/70 focus:border-cobalt focus:outline-none read-only:bg-surface-subtle"
    />
    <!-- Phrase chips (NotePhraseChips) sit below the textarea, inside the card. -->
    <div v-if="$slots.default" class="mt-3">
      <slot />
    </div>
    <div class="mt-3 flex justify-end">
      <UButton
        color="primary"
        size="sm"
        :loading="props.saveState === 'saving'"
        :disabled="props.readonly || !props.dirty || props.saveState === 'saving'"
        @click="emit('save')"
      >
        Save notes
      </UButton>
    </div>
  </section>
</template>
