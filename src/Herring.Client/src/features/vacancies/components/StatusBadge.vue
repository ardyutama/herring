<script setup lang="ts">
defineProps<{
  status: 'open' | 'closed'
}>()
</script>

<template>
  <span
    class="herring-badge"
    :class="status === 'open' ? 'herring-badge-open' : 'herring-badge-closed'"
  >
    <span
      v-if="status === 'open'"
      class="size-1.5 rounded-full bg-spring"
      aria-hidden="true"
    />
    <UIcon
      v-else
      name="i-lucide-lock"
      class="size-3 shrink-0"
      aria-hidden="true"
    />
    {{ status === 'open' ? 'Open' : 'Closed' }}
  </span>
</template>
