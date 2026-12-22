<script setup lang="ts">
import { shallowRef, useTemplateRef } from 'vue'

const props = withDefaults(
  defineProps<{
    busy?: boolean
    disabled?: boolean
  }>(),
  { busy: false, disabled: false },
)

const emit = defineEmits<{
  files: [files: File[]]
}>()

const fileInput = useTemplateRef<HTMLInputElement>('fileInput')
const dragDepth = shallowRef(0)
const dragOver = shallowRef(false)

const inactive = () => props.disabled || props.busy

function openFilePicker() {
  if (inactive()) {
    return
  }
  fileInput.value?.click()
}

function onInputChange(event: Event) {
  const input = event.target as HTMLInputElement
  emitFiles(Array.from(input.files ?? []))
  // Reset so picking the same file again re-triggers the change event.
  input.value = ''
}

function onDragEnter(event: DragEvent) {
  if (inactive()) {
    return
  }
  if (!hasFiles(event)) {
    return
  }
  dragDepth.value += 1
  dragOver.value = true
}

function onDragLeave() {
  if (dragDepth.value > 0) {
    dragDepth.value -= 1
  }
  if (dragDepth.value === 0) {
    dragOver.value = false
  }
}

function onDrop(event: DragEvent) {
  dragDepth.value = 0
  dragOver.value = false
  if (inactive()) {
    return
  }
  emitFiles(Array.from(event.dataTransfer?.files ?? []))
}

function hasFiles(event: DragEvent): boolean {
  return Array.from(event.dataTransfer?.types ?? []).includes('Files')
}

function emitFiles(files: File[]) {
  if (files.length === 0) {
    return
  }
  emit('files', files)
}
</script>

<template>
  <div
    class="dropzone flex min-h-60 flex-col items-center justify-center gap-2 rounded-[12px] border-2 border-dashed border-[#aebfd4] bg-[#f8fbfe] p-10 text-center transition-colors hover:border-cobalt hover:bg-cobalt-tint/50"
    :class="{
      'dropzone--active border-cobalt bg-cobalt-tint': dragOver,
      'dropzone--busy border-solid': busy,
    }"
    role="region"
    aria-label="Import candidate files"
    @dragenter.prevent="onDragEnter"
    @dragover.prevent
    @dragleave.prevent="onDragLeave"
    @drop.prevent="onDrop"
  >
    <span
      class="dropzone__icon mb-2 inline-flex size-12 items-center justify-center rounded-[12px] bg-cobalt-tint text-cobalt"
      :class="{ 'bg-white': dragOver }"
      aria-hidden="true"
    >
      <UIcon name="i-lucide-upload" class="size-6" />
    </span>
    <p class="dropzone__title font-display text-lg font-bold text-ink">
      Drop .eml files or a Google Forms .csv export
    </p>
    <p class="dropzone__hint max-w-md text-[13px] text-slate-ink">
      Each email becomes a candidate of this vacancy; a form export imports one candidate per
      row, keeping the latest response.
    </p>
    <UButton
      color="neutral"
      variant="outline"
      :disabled="disabled"
      :loading="busy"
      @click="openFilePicker"
    >
      {{ busy ? 'Importing…' : 'Choose .eml or .csv files' }}
    </UButton>
    <input
      ref="fileInput"
      type="file"
      class="sr-only"
      accept=".eml,.csv"
      multiple
      :disabled="disabled || busy"
      aria-label="Choose .eml or .csv files"
      @change="onInputChange"
    />
  </div>
</template>
