<script setup lang="ts">
import { computed } from 'vue'
import { formLayoutRoles, type FormLayoutDto, type FormLayoutRole } from '../api'
import { columnReference, formLayoutRoleNames } from '../format'
import type { FormLayoutViewState } from '../useFormLayout'

const props = withDefaults(
  defineProps<{
    state: FormLayoutViewState
    layout: FormLayoutDto | null
    loadError?: string | null
    canEdit?: boolean
  }>(),
  { loadError: null, canEdit: false },
)

const emit = defineEmits<{
  edit: []
  retry: []
}>()

const answerCount = computed(
  () => props.layout?.columns.filter((column) => column.role === null).length ?? 0,
)
const answersLine = computed(() =>
  answerCount.value === 1 ? '1 column shown' : `${answerCount.value} columns shown`,
)

const roleChipLabels: Record<FormLayoutRole, string> = {
  name: 'Name',
  contactEmail: 'Email',
  contactPhone: 'Phone',
  cvLink: 'CV',
}

const boundRoles = computed(() =>
  formLayoutRoles.flatMap((role) => {
    const column = props.layout?.columns.find((candidate) => candidate.role === role)
    if (!column) {
      return []
    }
    return [
      {
        role,
        chip: roleChipLabels[role],
        name: formLayoutRoleNames[role],
        // The snapshot always names the column; a Column Label never replaces it here.
        reference: columnReference(column.ordinal, props.layout?.headerSnapshot[column.ordinal] ?? ''),
        ordinal: column.ordinal,
      },
    ]
  }),
)
</script>

<template>
  <section
    class="herring-card flex min-w-0 flex-col gap-2 p-4 transition-colors duration-150 hover:border-[#b8cae0]"
    aria-label="Form layout"
  >
    <div class="flex items-center justify-between gap-2">
      <h2 class="herring-label">Form layout</h2>
      <UButton
        v-if="props.state === 'ready' && props.canEdit"
        color="neutral"
        variant="ghost"
        size="xs"
        icon="i-lucide-sliders-horizontal"
        class="-my-1 -mr-1.5 shrink-0"
        title="Edit layout"
        @click="emit('edit')"
      >
        <span class="sr-only">Edit layout</span>
      </UButton>
    </div>

    <div
      v-if="props.state === 'loading'"
      class="herring-skeleton-delayed flex flex-col gap-2"
      aria-busy="true"
      aria-label="Loading form layout"
    >
      <USkeleton v-for="n in 3" :key="n" class="h-4 w-2/3" />
    </div>

    <UAlert
      v-else-if="props.state === 'error'"
      class="shrink-0"
      color="error"
      variant="subtle"
      icon="i-lucide-triangle-alert"
      title="Couldn't load the form layout"
      :description="props.loadError ?? undefined"
      role="alert"
      :actions="[
        { label: 'Retry', color: 'error', variant: 'outline', onClick: () => emit('retry') },
      ]"
    />

    <p v-else-if="props.state === 'empty'" class="text-[13px] text-slate-ink">
      No form layout yet. The first .csv upload walks you through mapping its columns.
    </p>

    <template v-else-if="props.layout">
      <div class="flex flex-wrap items-baseline gap-2 font-display text-[22px] leading-[1.1] font-bold text-ink">
        <span class="font-mono">{{ boundRoles.length }}</span>{{ ' ' }}<small class="font-sans text-[13px] font-normal text-slate-ink">
          {{ boundRoles.length === 1 ? 'role' : 'roles' }} · {{ answersLine }}
        </small>
      </div>
      <ul class="flex flex-wrap gap-[5px]" role="list" aria-label="Bound roles">
        <li
          v-for="bound in boundRoles"
          :key="bound.role"
          class="herring-chip min-h-[22px] px-2 py-px text-xs"
          :title="`${bound.name} · ${bound.reference}`"
        >
          {{ bound.chip }}
          <span class="font-mono text-[11px] font-medium text-cobalt">C{{ bound.ordinal }}</span>
          <span class="sr-only">({{ bound.name }}: {{ bound.reference }})</span>
        </li>
      </ul>
    </template>
  </section>
</template>
