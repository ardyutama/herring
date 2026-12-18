<script setup lang="ts">
import { computed, reactive, shallowRef, useTemplateRef } from 'vue'
import type { CandidateSummary } from '@/features/candidates/api'
import { problemMessage, problemMessageText } from '@/shared/problem-details'
import { fieldErrorsOf } from '@/shared/validation'
import type {
  EmailTemplateKind,
  EmailTemplateWritePayload,
  TemplateSource,
  VacancyEmailTemplates,
} from '../api'
import type { EmailTemplatesViewState } from '../useEmailTemplates'
import TemplateSection from './TemplateSection.vue'
import TemplateViewDialog from './TemplateViewDialog.vue'

const props = defineProps<{
  vacancyId: string
  status: 'open' | 'closed'
  roundCandidates: CandidateSummary[]
  templates: VacancyEmailTemplates | null
  loadError: string | null
  viewState: EmailTemplatesViewState
  saving: boolean
  deleting: boolean
  sources: Partial<Record<EmailTemplateKind, TemplateSource[]>>
}>()

const emit = defineEmits<{
  reload: []
  save: [kind: EmailTemplateKind, payload: EmailTemplateWritePayload]
  remove: [kind: EmailTemplateKind]
}>()

const closed = computed(() => props.status === 'closed')

const shortlistedSection = useTemplateRef<InstanceType<typeof TemplateSection>>('shortlistedSection')
const rejectedSection = useTemplateRef<InstanceType<typeof TemplateSection>>('rejectedSection')

const savingKind = shallowRef<EmailTemplateKind | null>(null)
const saveErrors = reactive<Record<EmailTemplateKind, string | null>>({
  shortlisted: null,
  rejected: null,
})

const deletingKind = shallowRef<EmailTemplateKind | null>(null)
const deleteErrors = reactive<Record<EmailTemplateKind, string | null>>({
  shortlisted: null,
  rejected: null,
})

const viewOpen = shallowRef(false)
const viewKind = shallowRef<EmailTemplateKind>('shortlisted')
const viewTemplate = shallowRef<EmailTemplateWritePayload | null>(null)
const viewCopiedFrom = shallowRef<string | null>(null)

function onSave(kind: EmailTemplateKind, payload: EmailTemplateWritePayload) {
  savingKind.value = kind
  saveErrors[kind] = null
  emit('save', kind, payload)
}

function onDelete(kind: EmailTemplateKind) {
  deletingKind.value = kind
  deleteErrors[kind] = null
  emit('remove', kind)
}

function openPreview(kind: EmailTemplateKind, payload: EmailTemplateWritePayload) {
  viewKind.value = kind
  viewTemplate.value = payload
  viewCopiedFrom.value = null
  viewOpen.value = true
}

function openView(kind: EmailTemplateKind) {
  const existing = props.templates?.[kind]
  viewKind.value = kind
  viewTemplate.value = existing ? { subject: existing.subject, body: existing.body } : null
  viewCopiedFrom.value = null
  viewOpen.value = true
}

function openCopyReadonly(kind: EmailTemplateKind, source: TemplateSource) {
  viewKind.value = kind
  viewTemplate.value = { subject: source.subject, body: source.body }
  viewCopiedFrom.value = source.vacancyTitle
  viewOpen.value = true
}

defineExpose({
  saveSucceeded(kind: EmailTemplateKind) {
    saveErrors[kind] = null
    if (savingKind.value === kind) {
      savingKind.value = null
    }
  },
  saveFailed(kind: EmailTemplateKind, error: unknown) {
    if (savingKind.value === kind) {
      savingKind.value = null
    }
    if (fieldErrorsOf(error)) {
      const target = kind === 'shortlisted' ? shortlistedSection.value : rejectedSection.value
      target?.applyServerErrors(error)
    } else {
      saveErrors[kind] = problemMessageText(problemMessage(error, "Couldn't save the template"))
    }
  },
  removeSettled(kind: EmailTemplateKind, error?: unknown) {
    if (error) {
      deleteErrors[kind] = problemMessageText(problemMessage(error, "Couldn't delete the template"))
    } else {
      deleteErrors[kind] = null
    }
    if (deletingKind.value === kind) {
      deletingKind.value = null
    }
  },
})
</script>

<template>
  <div class="flex flex-col gap-4">
    <UAlert
      v-if="closed"
      class="shrink-0"
      color="warning"
      variant="subtle"
      icon="i-lucide-lock-keyhole"
      title="Vacancy closed — templates are settled. Reopen the vacancy to change them."
    />

    <div
      v-if="viewState === 'loading'"
      class="flex flex-col gap-4"
      aria-busy="true"
      aria-label="Loading email templates"
    >
      <USkeleton class="h-44 w-full rounded-[12px]" />
      <USkeleton class="h-44 w-full rounded-[12px]" />
    </div>

    <UAlert
      v-else-if="viewState === 'error'"
      class="shrink-0"
      color="error"
      variant="subtle"
      icon="i-lucide-triangle-alert"
      title="Couldn't load email templates"
      :description="loadError ?? undefined"
      role="alert"
      :actions="[
        {
          label: 'Try again',
          color: 'error',
          variant: 'outline',
          onClick: () => emit('reload'),
        },
      ]"
    />

    <template v-else>
      <TemplateSection
        ref="shortlistedSection"
        kind="shortlisted"
        :template="templates?.shortlisted ?? null"
        :sources="sources.shortlisted ?? null"
        :readonly="closed"
        :saving="saving && savingKind === 'shortlisted'"
        :save-error="saveErrors.shortlisted"
        :deleting="deleting && deletingKind === 'shortlisted'"
        :delete-error="deleteErrors.shortlisted"
        @save="(payload) => onSave('shortlisted', payload)"
        @preview="(payload) => openPreview('shortlisted', payload)"
        @view="openView('shortlisted')"
        @confirm-delete="onDelete('shortlisted')"
        @copy-readonly="(source) => openCopyReadonly('shortlisted', source)"
      />

      <TemplateSection
        ref="rejectedSection"
        kind="rejected"
        :template="templates?.rejected ?? null"
        :sources="sources.rejected ?? null"
        :readonly="closed"
        :saving="saving && savingKind === 'rejected'"
        :save-error="saveErrors.rejected"
        :deleting="deleting && deletingKind === 'rejected'"
        :delete-error="deleteErrors.rejected"
        @save="(payload) => onSave('rejected', payload)"
        @preview="(payload) => openPreview('rejected', payload)"
        @view="openView('rejected')"
        @confirm-delete="onDelete('rejected')"
        @copy-readonly="(source) => openCopyReadonly('rejected', source)"
      />

      <p class="text-[12.5px] text-slate-ink">
        Placeholders: <span class="font-mono text-ink">&#123;&#123;candidate_name&#125;&#125;</span>
        · <span class="font-mono text-ink">&#123;&#123;vacancy_title&#125;&#125;</span> (unnamed
        candidates read as "there").
      </p>
    </template>

    <TemplateViewDialog
      v-model:open="viewOpen"
      :vacancy-id="props.vacancyId"
      :kind="viewKind"
      :template="viewTemplate"
      :copied-from="viewCopiedFrom"
      :candidates="props.roundCandidates"
    />
  </div>
</template>
