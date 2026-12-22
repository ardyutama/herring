<script setup lang="ts">
import { notePhraseGroups, type NotePhrase } from '../notePhrases'

/**
 * The two chip rows below the Notes editor (glossary-free client aid):
 * Replacements overwrite the selection or the whole draft, Additionals insert
 * at the caret. Click is the primary path; Alt+<chip number> fires while
 * Notes is focused — the kbd hint advertises it (ADR-0008 #8).
 */
const props = withDefaults(
  defineProps<{
    disabled?: boolean
  }>(),
  { disabled: false },
)

const emit = defineEmits<{
  insert: [phrase: NotePhrase]
}>()

function onInsert(phrase: NotePhrase) {
  if (props.disabled) {
    return
  }
  emit('insert', phrase)
}
</script>

<template>
  <div class="flex flex-col gap-2" aria-label="Note phrases">
    <div
      v-for="group in notePhraseGroups"
      :key="group.id"
      class="flex flex-wrap items-center gap-2"
    >
      <span class="herring-label">{{ group.label }}</span>
      <UButton
        v-for="phrase in group.phrases"
        :key="phrase.index"
        size="xs"
        color="neutral"
        variant="outline"
        class="rounded-full border border-line bg-white py-1 pl-1.5 pr-2.5 text-[12.5px] font-medium text-ink hover:border-cobalt hover:bg-cobalt-tint"
        :disabled="props.disabled"
        :title="`Press Alt+${phrase.index} while Notes is focused`"
        @click="onInsert(phrase)"
      >
        <kbd class="herring-kbd" aria-hidden="true">Alt+{{ phrase.index }}</kbd>
        {{ phrase.text }}
      </UButton>
    </div>
  </div>
</template>
