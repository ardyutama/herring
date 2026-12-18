<script setup lang="ts">
import { computed } from 'vue'
import type { ScreeningRulesViewState } from '../useScreeningRules'

const props = withDefaults(
  defineProps<{
    state: ScreeningRulesViewState
    ruleCount: number
    loadError?: string | null
    /** Rules point at header-snapshot columns; before the first import there is nothing to point at. */
    hasHeaderSnapshot: boolean
    /** Screened-out count of the viewed round; null when no round is selected. */
    screenedOutCount: number | null
    /** Display name of the viewed round; null when no round is selected. */
    roundName: string | null
  }>(),
  { loadError: null },
)

const emit = defineEmits<{
  edit: []
  retry: []
}>()

// The button stays rendered (disabled with the reason in the summary line)
// before the first import — unavailable-but-explained, never hidden. A closed
// vacancy keeps it enabled: the dialog opens read-only.
const canEdit = computed(() => props.hasHeaderSnapshot)

// The count renders large and the clause beside it reads "rules · N screened
// out in Round X"; the clause drops when no round is selected, and never
// reuses the editor's "in the active round".
const summary = computed<{ count: number | null; clause: string }>(() => {
  if (!props.hasHeaderSnapshot) {
    return { count: null, clause: 'Import form responses to set up screening rules.' }
  }
  if (props.ruleCount === 0) {
    return { count: null, clause: 'No screening rules.' }
  }
  const noun = props.ruleCount === 1 ? 'rule' : 'rules'
  if (props.roundName === null || props.screenedOutCount === null) {
    return { count: props.ruleCount, clause: noun }
  }
  return {
    count: props.ruleCount,
    clause: `${noun} · ${props.screenedOutCount} screened out in ${props.roundName}`,
  }
})
</script>

<template>
  <section
    class="herring-card flex min-w-0 flex-col gap-2 p-4 transition-colors duration-150 hover:border-[#b8cae0]"
    aria-label="Screening"
  >
    <div class="flex items-center justify-between gap-2">
      <h2 class="herring-label whitespace-nowrap">Screening rules</h2>
      <UButton
        v-if="props.state === 'ready' || props.state === 'empty'"
        color="neutral"
        variant="ghost"
        size="xs"
        icon="i-lucide-sliders-horizontal"
        class="-my-1 -mr-1.5 shrink-0"
        :disabled="!canEdit"
        title="Screening rules"
        @click="emit('edit')"
      >
        <span class="sr-only">Screening rules</span>
      </UButton>
    </div>

    <div
      v-if="props.state === 'loading'"
      class="herring-skeleton-delayed flex flex-col gap-2"
      aria-busy="true"
      aria-label="Loading screening rules"
    >
      <USkeleton class="h-4 w-2/3" />
    </div>

    <UAlert
      v-else-if="props.state === 'error'"
      class="shrink-0"
      color="error"
      variant="subtle"
      icon="i-lucide-triangle-alert"
      title="Couldn't load the screening rules"
      :description="props.loadError ?? undefined"
      role="alert"
      :actions="[
        { label: 'Retry', color: 'error', variant: 'outline', onClick: () => emit('retry') },
      ]"
    />

    <p v-else-if="summary.count === null" class="text-[13px] text-slate-ink">
      {{ summary.clause }}
    </p>
    <div v-else class="flex flex-wrap items-baseline gap-2 font-display text-[22px] leading-[1.1] font-bold text-ink">
      <span class="font-mono">{{ summary.count }}</span>{{ ' ' }}<small class="font-sans text-[13px] font-normal text-slate-ink">{{ summary.clause }}</small>
    </div>
  </section>
</template>
