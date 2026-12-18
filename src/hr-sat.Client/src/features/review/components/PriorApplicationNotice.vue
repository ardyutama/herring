<script setup lang="ts">
import { computed } from 'vue'
import type { PriorApplication } from '../api'
import { formatPriorApplications } from '../format'

const props = defineProps<{
  applications: PriorApplication[]
}>()

const sentence = computed(() => formatPriorApplications(props.applications))
</script>

<template>
  <div
    v-if="sentence"
    data-testid="prior-application-notice"
    class="flex items-start gap-2.5 bg-[#e3edfd] px-5 py-2.5 text-[13.5px] text-[#0b3382]"
  >
    <UIcon name="i-lucide-history" class="mt-0.5 size-4 shrink-0" aria-hidden="true" />
    <p class="m-0"><span class="font-bold">Prior application.</span> {{ sentence }}</p>
  </div>
</template>
