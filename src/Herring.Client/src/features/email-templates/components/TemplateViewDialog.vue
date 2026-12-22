<script setup lang="ts">
import { computed, shallowRef, watch } from 'vue'
import type { CandidateSummary } from '@/features/candidates/api'
import type { EmailTemplateKind, EmailTemplateWritePayload } from '../api'
import { emailTemplateKindLabel } from '../format'
import { defaultPreviewCandidate, useTemplatePreview } from '../useTemplatePreview'
import PreparedMessagePreview from './PreparedMessagePreview.vue'

const open = defineModel<boolean>('open', { required: true })

const props = defineProps<{
  vacancyId: string
  kind: EmailTemplateKind
  template: EmailTemplateWritePayload | null
  candidates: CandidateSummary[]
  copiedFrom?: string | null
}>()

const title = computed(() =>
  props.copiedFrom
    ? `Template copied from ${props.copiedFrom}`
    : `${emailTemplateKindLabel(props.kind)} template`,
)

const selectedCandidateId = shallowRef<number | null>(null)
const { preview, previewing, previewError, renderNow, schedule, clear } = useTemplatePreview(
  () => props.vacancyId,
)

watch(open, (isOpen) => {
  clear()
  if (!isOpen) {
    return
  }
  selectedCandidateId.value = defaultPreviewCandidate(props.candidates, props.kind)?.id ?? null
  if (props.template && selectedCandidateId.value !== null) {
    renderNow({
      subject: props.template.subject,
      body: props.template.body,
      candidateId: selectedCandidateId.value,
    })
  }
})

watch(selectedCandidateId, (candidateId) => {
  if (!open.value || !props.template) {
    return
  }
  if (candidateId === null) {
    clear()
    return
  }
  schedule({
    subject: props.template.subject,
    body: props.template.body,
    candidateId,
  })
})
</script>

<template>
  <UModal
    v-model:open="open"
    :title="title"
    :ui="{ content: 'sm:max-w-2xl' }"
  >
    <template #body>
      <div v-if="props.template" class="flex flex-col gap-5">
        <template v-if="props.copiedFrom">
          <div class="flex flex-col gap-3">
            <UFormField label="Subject">
              <UInput :model-value="props.template.subject" readonly class="w-full" />
            </UFormField>
            <UFormField label="Body">
              <UTextarea :model-value="props.template.body" :rows="6" readonly class="w-full" />
            </UFormField>
          </div>
        </template>

        <div v-else class="flex flex-col gap-1">
          <p class="font-medium text-highlighted">{{ props.template.subject }}</p>
          <p class="whitespace-pre-line text-sm text-muted">{{ props.template.body }}</p>
        </div>

        <PreparedMessagePreview
          v-model:candidate-id="selectedCandidateId"
          :candidates="props.candidates"
          :draft-subject="props.template.subject"
          :draft-body="props.template.body"
          :preview="preview"
          :previewing="previewing"
          :error="previewError"
        />
      </div>
    </template>

    <template #footer>
      <div class="flex justify-end">
        <UButton color="neutral" variant="outline" @click="open = false">Close</UButton>
      </div>
    </template>
  </UModal>
</template>
