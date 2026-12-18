<script setup lang="ts">
interface ShortcutRow {
  key: string
  action: string
  /** Extra scope shown under the action when the row is narrower than its column. */
  note?: string
  group?: string
}

const triageRows: ShortcutRow[] = [
  { key: '←', action: 'Previous candidate' },
  { key: '→', action: 'Next candidate' },
  { key: 'Shift+← / Shift+→', action: 'Previous/next CV page', note: 'Review workspace' },
  { key: 'S', action: 'Shortlist candidate' },
  { key: 'F', action: 'Flag candidate' },
  { key: 'R', action: 'Reject candidate' },
  { key: 'Shift+H', action: 'Mark Hired', group: 'Hire outcomes' },
  { key: 'Shift+U', action: 'Mark Runaway' },
  { key: 'Shift+D', action: 'Mark Declined' },
  { key: '1-9', action: 'Toggle requirement by position' },
  { key: 'E', action: 'Edit candidate details' },
  { key: 'O', action: 'Open/close source email' },
  { key: 'C', action: 'Open CV link in a new tab', note: 'Triage mode, form candidates' },
  { key: 'N', action: 'Focus Notes' },
  { key: '?', action: 'Open shortcuts help' },
]

const editingRows: ShortcutRow[] = [
  { key: 'N', action: 'Leave Notes and save', note: 'Notes focused' },
  { key: 'Alt+1-9', action: 'Insert the note phrase with that chip number', note: 'Notes focused' },
  { key: 'Esc', action: 'Leave editing and save Notes' },
]

const props = defineProps<{
  open: boolean
}>()

const emit = defineEmits<{
  close: []
}>()
</script>

<template>
  <UModal
    :open="props.open"
    title="Keyboard shortcuts"
    description="Keep candidate review moving without leaving the keyboard."
    scrollable
    :ui="{ content: 'sm:max-w-3xl' }"
    @update:open="(value) => { if (!value) emit('close') }"
  >
    <template #body>
      <div class="flex flex-col gap-4">
        <p class="m-0 text-sm leading-6 text-slate-ink">
          Triage mode arms navigation and decision shortcuts. Editing mode keeps Notes and Escape
          available while text fields have focus.
        </p>
        <div class="grid gap-x-8 gap-y-5 md:grid-cols-2">
          <section aria-labelledby="shortcuts-triage">
            <h3 id="shortcuts-triage" class="mb-1 flex items-center gap-2 text-sm text-ink">
              <UIcon name="i-lucide-keyboard" class="size-4" aria-hidden="true" />
              Triage Mode
            </h3>
            <ul class="m-0 flex list-none flex-col divide-y divide-line-subtle p-0">
              <template v-for="shortcut in triageRows" :key="`${shortcut.key}-${shortcut.action}`">
                <li v-if="shortcut.group" class="herring-label pb-1 pt-3">{{ shortcut.group }}</li>
                <li class="flex items-center justify-between gap-3 py-2 text-sm">
                  <span class="min-w-0 text-ink">
                    {{ shortcut.action }}
                    <span v-if="shortcut.note" class="block text-xs text-slate-ink">{{ shortcut.note }}</span>
                  </span>
                  <kbd class="herring-kbd shrink-0 whitespace-nowrap">{{ shortcut.key }}</kbd>
                </li>
              </template>
            </ul>
          </section>
          <section aria-labelledby="shortcuts-editing">
            <h3 id="shortcuts-editing" class="mb-1 flex items-center gap-2 text-sm text-ink">
              <UIcon name="i-lucide-pencil" class="size-4" aria-hidden="true" />
              Editing Mode
            </h3>
            <ul class="m-0 flex list-none flex-col divide-y divide-line-subtle p-0">
              <li
                v-for="shortcut in editingRows"
                :key="`${shortcut.key}-${shortcut.action}`"
                class="flex items-center justify-between gap-3 py-2 text-sm"
              >
                <span class="min-w-0 text-ink">
                  {{ shortcut.action }}
                  <span v-if="shortcut.note" class="block text-xs text-slate-ink">{{ shortcut.note }}</span>
                </span>
                <kbd class="herring-kbd shrink-0 whitespace-nowrap">{{ shortcut.key }}</kbd>
              </li>
            </ul>
            <p class="m-0 mt-3 text-xs leading-5 text-slate-ink">
              Decisions commit your notes, set the review status and move to the next candidate.
            </p>
          </section>
        </div>
      </div>
    </template>

    <template #footer>
      <div class="flex justify-end">
        <UButton color="neutral" variant="outline" @click="emit('close')">Close</UButton>
      </div>
    </template>
  </UModal>
</template>
