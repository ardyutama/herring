<script setup lang="ts">
import { computed } from 'vue'
import type { VacancyRound } from '@/features/vacancies/api'
import { roundDisplayName } from '../useIntakeRounds'

const props = withDefaults(
  defineProps<{
    rounds: VacancyRound[]
    selectedRoundId: number | null
    canCreateRound?: boolean
    creating?: boolean
  }>(),
  { canCreateRound: false, creating: false },
)

const emit = defineEmits<{
  select: [round: VacancyRound]
  create: []
  close: [round: VacancyRound]
}>()

const orderedRounds = computed(() =>
  [...props.rounds].sort((left, right) => left.roundNumber - right.roundNumber),
)
</script>

<template>
  <section
    class="flex flex-wrap items-center justify-between gap-3 border-b border-line px-3.5 pt-3"
    aria-label="Intake rounds"
  >
    <ul class="-mb-px flex max-w-full gap-1 overflow-x-auto" role="list">
      <li v-for="round in orderedRounds" :key="round.id" class="shrink-0">
        <div
          class="flex min-w-40 items-start gap-2 rounded-t-[10px] border border-b-0 px-4 pt-[9px] pb-2.5 transition-colors md:min-w-[190px]"
          :class="
            round.id === selectedRoundId
              ? 'border-line bg-white text-ink shadow-[inset_0_3px_0_var(--color-cobalt)]'
              : 'border-transparent text-slate-ink hover:bg-[#f3f8fc]'
          "
        >
          <button
            type="button"
            class="flex min-w-0 flex-1 flex-col items-start gap-[3px] rounded-md text-left focus-visible:outline-2 focus-visible:outline-primary"
            :aria-current="round.id === selectedRoundId ? 'true' : undefined"
            @click="emit('select', round)"
          >
            <span class="text-[14.5px] leading-tight font-semibold">
              {{ roundDisplayName(round) }}
            </span>
            <span class="flex flex-wrap items-center gap-2">
              <span
                v-if="round.status === 'open'"
                class="herring-badge herring-badge-open h-5 text-[11.5px]"
              >
                <span class="size-1.5 rounded-full bg-spring" aria-hidden="true" />
                Open
              </span>
              <span v-else class="herring-badge herring-badge-closed h-5 text-[11.5px]">
                <UIcon name="i-lucide-lock" class="size-3" aria-hidden="true" />
                Closed · Settled
              </span>
              <span class="font-mono text-xs text-slate-ink tabular-nums">
                {{ round.candidateCount }} {{ round.candidateCount === 1 ? 'candidate' : 'candidates' }}
              </span>
            </span>
          </button>
          <UButton
            v-if="round.status === 'open'"
            color="neutral"
            variant="ghost"
            size="xs"
            icon="i-lucide-lock"
            class="shrink-0"
            :aria-label="`Close ${roundDisplayName(round)}`"
            @click="emit('close', round)"
          >
            Close
          </UButton>
        </div>
      </li>
    </ul>

    <div class="flex flex-wrap items-center gap-2 pb-3">
      <slot name="actions" />
      <UButton
        v-if="canCreateRound"
        color="neutral"
        variant="outline"
        size="sm"
        icon="i-lucide-plus"
        :loading="creating"
        @click="emit('create')"
      >
        New round
      </UButton>
    </div>
  </section>
</template>
