<script setup lang="ts">
import { computed } from 'vue'
import type { ProblemMessageColor } from '@/shared/problem-details'
import type { FormHeaderChangeView } from '../format'

const open = defineModel<boolean>('open', { required: true })

const props = withDefaults(
  defineProps<{
    /** The changed ordinals, enriched with the role and Column Label each carries. */
    changes: FormHeaderChangeView[]
    busy?: boolean
    alert?: { color: ProblemMessageColor; title: string; description?: string } | null
  }>(),
  { busy: false, alert: null },
)

const emit = defineEmits<{
  confirm: []
  remap: []
  cancel: []
}>()

const hasMissingPicked = computed(() =>
  props.changes.some((change) => change.missing && change.picked),
)
const hasMissingScreened = computed(() =>
  props.changes.some((change) => change.missing && change.usedByScreeningRule),
)

const statusLine = computed(() => {
  if (hasMissingPicked.value) {
    return 'A picked column is no longer in this file — re-map the layout to continue.'
  }
  if (hasMissingScreened.value) {
    return 'A column used by a screening rule is no longer in this file. Confirming treats its cells as empty until you update the screening rules.'
  }
  return 'Confirming keeps the mapping and labels and continues the import.'
})

const driftTitle = computed(() => {
  const count = props.changes.length
  return count === 1 ? '1 column label differs' : `${count} column labels differ`
})

const introLine = computed(() => {
  const count = props.changes.length
  const columns = count === 1 ? '1 column' : `${count} columns`
  return `The file's headers differ from the saved layout at ${columns}. Confirm the mapping still points at the right columns, or re-map first.`
})

function bindingLine(change: FormHeaderChangeView): string {
  const parts = [String(change.ordinal)]
  if (change.picked) {
    parts.push(change.role ? `bound to ${change.role}` : 'shown as form answer')
  }
  if (change.usedByScreeningRule) {
    parts.push('used by screening rule')
  }
  if (change.label) {
    parts.push(`label “${change.label}”`)
  }
  return parts.join(' · ')
}
</script>

<template>
  <UModal
    v-model:open="open"
    title="Form headers changed"
    :dismissible="false"
    :close="false"
  >
    <template #body>
      <div class="flex flex-col gap-4">
        <section class="rounded-[12px] border border-[#f0d594] bg-[#fff9e8] p-3.5">
          <h3 class="flex items-center gap-2 font-display text-[15px] font-bold text-fl-fg">
            <UIcon name="i-lucide-triangle-alert" class="size-4 shrink-0" aria-hidden="true" />
            Header drift detected · {{ driftTitle }}
          </h3>
          <p class="mt-1 text-[13px] text-slate-ink">{{ introLine }}</p>

          <div
            class="mt-3 grid grid-cols-[3rem_minmax(0,1fr)_minmax(0,1fr)_5rem] gap-x-3 px-2 pb-1.5 font-mono text-[11px] font-medium tracking-[0.08em] text-slate-ink uppercase"
            aria-hidden="true"
          >
            <span>#</span>
            <span>Layout header (old)</span>
            <span>File header (new)</span>
            <span>Change</span>
          </div>
          <ul class="flex flex-col" role="list" aria-label="Changed columns">
            <li
              v-for="change in props.changes"
              :key="change.ordinal"
              class="grid grid-cols-[3rem_minmax(0,1fr)_minmax(0,1fr)_5rem] gap-x-3 gap-y-0.5 border-t border-[#f0d594]/60 bg-[#fff1c9] px-2 py-2 text-[13px] text-ink"
            >
              <span class="font-mono font-bold">C{{ change.ordinal }}</span>
              <span class="min-w-0 font-semibold break-words">{{ change.was }}</span>
              <span
                class="min-w-0 font-semibold break-words"
                :class="change.missing ? 'italic text-slate-ink' : ''"
              >{{ change.now }}</span>
              <span class="font-semibold">{{ change.missing ? 'Removed' : 'Renamed' }}</span>
              <p class="col-span-full text-xs font-normal text-slate-ink">{{ bindingLine(change) }}</p>
            </li>
          </ul>
        </section>

        <UAlert
          v-if="props.alert"
          class="shrink-0"
          :color="props.alert.color"
          variant="subtle"
          icon="i-lucide-triangle-alert"
          :title="props.alert.title"
          :description="props.alert.description"
          role="alert"
        />
      </div>
    </template>

    <template #footer>
      <div class="flex w-full flex-col gap-3">
        <p class="text-[13px] text-slate-ink" role="status">
          {{ statusLine }}
        </p>
        <div class="flex flex-wrap justify-end gap-2">
          <UButton
            color="neutral"
            variant="outline"
            :disabled="props.busy"
            @click="emit('cancel')"
          >
            Cancel import
          </UButton>
          <UButton
            color="neutral"
            variant="outline"
            icon="i-lucide-pencil-line"
            :disabled="props.busy"
            @click="emit('remap')"
          >
            Re-map…
          </UButton>
          <UButton
            color="primary"
            :disabled="hasMissingPicked"
            :loading="props.busy"
            @click="emit('confirm')"
          >
            Confirm mapping & import
          </UButton>
        </div>
      </div>
    </template>
  </UModal>
</template>
