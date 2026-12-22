<script setup lang="ts">
import { computed, nextTick, reactive, shallowRef, useTemplateRef, watch } from 'vue'
import type { FormSubmitEvent } from '@nuxt/ui'
import { formatDate } from '@/features/vacancies/format'
import { fieldErrorsOf, formErrorsOnly } from '@/shared/validation'
import type {
  EmailTemplate,
  EmailTemplateKind,
  EmailTemplateWritePayload,
  TemplateSource,
} from '../api'
import { emailTemplateKindLabel } from '../format'
import {
  SUBJECT_MAX_LENGTH,
  templateFormFieldKeys,
  templateFormSchema,
  templatePlaceholders,
  templateServerFieldNames,
  type TemplateFormOutput,
} from '../validation'

const props = defineProps<{
  kind: EmailTemplateKind
  template: EmailTemplate | null
  /** null while the sources fetch is still in flight. */
  sources: TemplateSource[] | null
  /** Closed vacancy: mutations hidden, View and copy-from stay (settled lifecycle rule). */
  readonly: boolean
  saving: boolean
  saveError: string | null
  deleting: boolean
  deleteError: string | null
}>()

const emit = defineEmits<{
  save: [payload: EmailTemplateWritePayload]
  preview: [payload: EmailTemplateWritePayload]
  view: []
  confirmDelete: []
  copyReadonly: [source: TemplateSource]
}>()

const kindLabel = computed(() => emailTemplateKindLabel(props.kind))
const heading = computed(() => `${kindLabel.value} template`)
const emptySentence = computed(
  () => `No ${props.kind === 'shortlisted' ? 'shortlisted' : 'rejected'} template yet.`,
)
const submitLabel = computed(() => (props.template ? 'Save changes' : 'Create template'))

const form = reactive({ subject: '', body: '' })
const formRef = useTemplateRef('formRef')
const copiedFrom = shallowRef<string | null>(null)
const confirmingDelete = shallowRef(false)
const selectedSourceId = shallowRef<number | null>(null)

const copyItems = computed(() =>
  (props.sources ?? []).map((source) => ({
    label: `${source.vacancyTitle} — ${formatDate(source.openedOn)}`,
    value: source.vacancyId,
  })),
)

const showSubjectCounter = computed(() => form.subject.length >= SUBJECT_MAX_LENGTH - 150)
const subjectCounterClass = computed(() =>
  form.subject.length >= SUBJECT_MAX_LENGTH - 100 ? 'text-warning' : 'text-slate-ink',
)

watch(
  () => props.template,
  (next) => {
    form.subject = next?.subject ?? ''
    form.body = next?.body ?? ''
    copiedFrom.value = null
    confirmingDelete.value = false
  },
  { immediate: true },
)

const subjectField = useTemplateRef<HTMLElement>('subjectField')
const bodyField = useTemplateRef<HTMLElement>('bodyField')
const lastFocusedField = shallowRef<'subject' | 'body'>('body')

function insertPlaceholder(token: string) {
  const field = lastFocusedField.value
  const root = field === 'subject' ? subjectField.value : bodyField.value
  const input = root?.querySelector('input, textarea') as
    | HTMLInputElement
    | HTMLTextAreaElement
    | null
  const current = form[field]
  const start = input?.selectionStart ?? current.length
  const end = input?.selectionEnd ?? current.length
  form[field] = `${current.slice(0, start)}${token}${current.slice(end)}`
  void nextTick(() => {
    input?.focus()
    input?.setSelectionRange(start + token.length, start + token.length)
  })
}

function onCopyPick(sourceId: number | undefined) {
  if (sourceId === undefined) {
    return
  }

  const source = props.sources?.find((candidate) => candidate.vacancyId === sourceId)
  selectedSourceId.value = null
  if (!source) {
    return
  }

  if (props.readonly) {
    emit('copyReadonly', source)
    return
  }

  form.subject = source.subject
  form.body = source.body
  copiedFrom.value = source.vacancyTitle
}

function onSubmit(event: FormSubmitEvent<TemplateFormOutput>) {
  if (props.readonly) {
    return
  }
  emit('save', { subject: event.data.subject, body: event.data.body })
}

defineExpose({
  applyServerErrors(error: unknown) {
    const serverErrors = fieldErrorsOf(error)
    if (!serverErrors) {
      return
    }
    const formErrors = formErrorsOnly(serverErrors, templateFormFieldKeys)
    formRef.value?.setErrors(
      Object.entries(formErrors).flatMap(([key, messages]) =>
        messages.map((message) => ({
          name: templateServerFieldNames[key] ?? key,
          message,
        })),
      ),
    )
  },
})
</script>

<template>
  <section
    class="overflow-hidden rounded-[12px] border border-line bg-white"
    :aria-label="heading"
  >
    <div class="flex flex-wrap items-center justify-between gap-2 border-b border-line-subtle px-4 py-2.5">
      <div class="flex items-center gap-2">
        <h3 class="text-[13.5px] font-semibold text-ink">{{ heading }}</h3>
        <span
          v-if="!props.readonly || props.template"
          class="rounded-full px-2 py-0.5 text-[11.5px] font-medium"
          :class="
            props.template
              ? 'bg-sl-bg text-sl-fg'
              : 'bg-surface-muted text-slate-ink'
          "
        >
          {{ props.template ? 'Saved' : 'Not saved yet' }}
        </span>
      </div>

      <div v-if="!props.readonly" class="flex items-center gap-1.5">
        <UButton
          size="xs"
          color="neutral"
          variant="outline"
          icon="i-lucide-eye"
          @click="emit('preview', { subject: form.subject, body: form.body })"
        >
          Preview
        </UButton>
        <UButton
          v-if="props.template && !confirmingDelete"
          size="xs"
          color="neutral"
          variant="ghost"
          icon="i-lucide-trash-2"
          @click="confirmingDelete = true"
        >
          Delete
        </UButton>
      </div>
    </div>

    <template v-if="!props.readonly">
      <div class="flex flex-col gap-3 px-4 py-3.5">
        <div
          v-if="confirmingDelete"
          class="flex flex-wrap items-center justify-between gap-3 rounded-[10px] border border-error/25 bg-error-soft/50 px-3 py-2.5"
        >
          <span class="text-[13px] font-semibold text-ink">Delete this template?</span>
          <div class="flex items-center gap-2">
            <UButton
              size="xs"
              color="neutral"
              variant="outline"
              :disabled="props.deleting"
              @click="confirmingDelete = false"
            >
              Cancel
            </UButton>
            <UButton
              size="xs"
              color="error"
              :loading="props.deleting"
              @click="emit('confirmDelete')"
            >
              Delete
            </UButton>
          </div>
        </div>

        <UAlert
          v-if="props.deleteError"
          class="shrink-0"
          color="error"
          variant="subtle"
          icon="i-lucide-triangle-alert"
          :title="props.deleteError"
          role="alert"
        />

        <UAlert
          v-if="props.saveError"
          class="shrink-0"
          color="error"
          variant="subtle"
          icon="i-lucide-triangle-alert"
          :title="props.saveError"
          role="alert"
        />

        <p v-if="copiedFrom" class="flex items-center gap-1.5 text-xs text-slate-ink">
          <UIcon name="i-lucide-copy" class="size-3.5 shrink-0" aria-hidden="true" />
          <span>Copied from {{ copiedFrom }} — nothing is saved until you save.</span>
        </p>

        <UForm
          ref="formRef"
          :schema="templateFormSchema"
          :state="form"
          class="flex flex-col gap-2.5"
          @submit="onSubmit"
        >
          <div ref="subjectField" @focusin="lastFocusedField = 'subject'">
            <UFormField name="subject">
              <div class="flex w-full items-center gap-2">
                <UInput
                  v-model="form.subject"
                  :maxlength="SUBJECT_MAX_LENGTH"
                  :aria-label="`${kindLabel} subject`"
                  placeholder="Subject"
                  autocomplete="off"
                  class="w-full"
                />
                <span
                  v-if="showSubjectCounter"
                  class="shrink-0 font-mono text-[11px] tabular-nums"
                  :class="subjectCounterClass"
                  aria-hidden="true"
                >
                  {{ form.subject.length }}/{{ SUBJECT_MAX_LENGTH }}
                </span>
              </div>
            </UFormField>
          </div>

          <div ref="bodyField" @focusin="lastFocusedField = 'body'">
            <UFormField name="body">
              <UTextarea
                v-model="form.body"
                :rows="5"
                :aria-label="`${kindLabel} body`"
                placeholder="Write the email body…"
                class="w-full"
              />
            </UFormField>
          </div>

          <div class="flex flex-wrap items-center gap-1.5">
            <span class="text-xs text-slate-ink">Insert placeholder:</span>
            <UButton
              v-for="placeholder in templatePlaceholders"
              :key="placeholder.token"
              type="button"
              size="xs"
              color="neutral"
              variant="soft"
              :aria-label="`Insert ${placeholder.label} into ${kindLabel} template`"
              @click="insertPlaceholder(placeholder.token)"
            >
              {{ placeholder.token }}
            </UButton>
          </div>

          <div class="mt-1 flex flex-wrap items-center justify-between gap-3 border-t border-line-subtle pt-3">
            <label
              v-if="props.sources !== null && props.sources.length > 0"
              class="flex min-w-0 flex-1 items-center gap-2"
            >
              <span class="shrink-0 text-xs font-medium text-slate-ink">
                Copy from a previous vacancy
              </span>
              <USelect
                :model-value="selectedSourceId ?? undefined"
                :items="copyItems"
                value-key="value"
                label-key="label"
                placeholder="Choose a vacancy…"
                aria-label="Copy from a previous vacancy"
                class="min-w-0 flex-1 max-w-[260px]"
                @update:model-value="onCopyPick"
              />
            </label>
            <span v-else />

            <UButton type="submit" size="sm" color="primary" :loading="props.saving">
              {{ submitLabel }}
            </UButton>
          </div>
        </UForm>
      </div>
    </template>

    <template v-else>
      <div v-if="props.template" class="flex flex-col gap-2 px-4 py-3">
        <p class="font-medium text-ink">{{ props.template.subject }}</p>
        <pre class="m-0 whitespace-pre-wrap font-sans text-[13.5px] leading-[1.5] text-slate-ink">{{
          props.template.body
        }}</pre>
        <div class="mt-1 flex flex-wrap items-center gap-2">
          <UButton
            size="sm"
            color="neutral"
            variant="outline"
            icon="i-lucide-eye"
            @click="emit('view')"
          >
            View
          </UButton>
        </div>
      </div>

      <div v-else class="px-4 py-3">
        <p class="text-sm text-slate-ink">{{ emptySentence }}</p>
      </div>

      <div
        v-if="props.sources !== null && props.sources.length > 0"
        class="border-t border-line-subtle px-4 py-3"
      >
        <label class="flex items-center gap-2">
          <span class="shrink-0 text-xs font-medium text-slate-ink">
            Copy from a previous vacancy
          </span>
          <USelect
            :model-value="selectedSourceId ?? undefined"
            :items="copyItems"
            value-key="value"
            label-key="label"
            placeholder="Choose a vacancy…"
            aria-label="Copy from a previous vacancy"
            class="min-w-0 flex-1"
            @update:model-value="onCopyPick"
          />
        </label>
      </div>
    </template>
  </section>
</template>
