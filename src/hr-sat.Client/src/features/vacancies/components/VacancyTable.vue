<script setup lang="ts">
import StatusBadge from './StatusBadge.vue'
import type { VacancyReviewCounts, VacancySummary } from '../api'
import type { SortDirection, VacancySortKey } from '../useVacancies'
import { formatDate, progressPercent } from '../format'
import { hiringShortage, isFilled } from '../hiring'

const props = defineProps<{
  rows: VacancySummary[]
  sortKey: VacancySortKey | null
  sortDirection: SortDirection
}>()

const emit = defineEmits<{
  edit: [row: VacancySummary]
  remove: [row: VacancySummary]
  sort: [key: VacancySortKey]
}>()

// Column proportions applied via <colgroup> so the semantic table keeps a fixed layout.
const columnWidths = ['28%', '32%', '18%', '12%', '10rem']

const headCell =
  'sticky top-0 z-10 whitespace-nowrap border-b border-line bg-surface-subtle px-3.5 py-2.5 text-left font-mono text-xs font-semibold uppercase tracking-[0.06em] text-slate-ink'
const sortButton =
  'inline-flex cursor-pointer items-center gap-1.5 uppercase tracking-[0.06em] transition-colors hover:text-ink focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-cobalt'
const baseCell = 'border-b border-line-subtle px-3.5 py-3 align-middle max-md:border-b-0 max-md:px-0'
const dataCell = `${baseCell} max-md:flex max-md:items-center max-md:justify-between max-md:gap-3 max-md:py-1.5 max-md:before:flex-none max-md:before:font-mono max-md:before:text-[11px] max-md:before:font-medium max-md:before:uppercase max-md:before:tracking-[0.08em] max-md:before:text-slate-ink max-md:before:content-[attr(data-label)]`

function reviewCountParts(counts: VacancyReviewCounts): { count: number; label: string }[] {
  const parts: { count: number; label: string }[] = []
  if (counts.new > 0) {
    parts.push({ count: counts.new, label: 'new' })
  }
  if (counts.flagged > 0) {
    parts.push({ count: counts.flagged, label: 'flagged' })
  }
  if (counts.shortlisted > 0) {
    parts.push({ count: counts.shortlisted, label: 'shortlisted' })
  }
  if (counts.rejected > 0) {
    parts.push({ count: counts.rejected, label: 'rejected' })
  }
  return parts
}

function ariaSort(key: VacancySortKey): 'ascending' | 'descending' | 'none' {
  if (props.sortKey !== key) {
    return 'none'
  }
  return props.sortDirection === 'asc' ? 'ascending' : 'descending'
}

function sortIcon(key: VacancySortKey): string {
  if (props.sortKey !== key) {
    return 'i-lucide-chevrons-up-down'
  }
  return props.sortDirection === 'asc' ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'
}
</script>

<template>
  <div class="overflow-x-auto">
    <table class="vtable w-full table-fixed border-separate border-spacing-0 max-md:block md:min-w-[56rem]">
      <colgroup class="max-md:hidden">
        <col v-for="width in columnWidths" :key="width" :style="{ width }" />
      </colgroup>
      <thead class="max-md:hidden">
        <tr>
          <th scope="col" :aria-sort="ariaSort('title')" :class="headCell">
            <button type="button" :class="sortButton" @click="emit('sort', 'title')">
              Vacancy
              <UIcon :name="sortIcon('title')" class="size-3.5 shrink-0" aria-hidden="true" />
            </button>
          </th>
          <th scope="col" :aria-sort="ariaSort('progress')" :class="headCell">
            <button type="button" :class="sortButton" @click="emit('sort', 'progress')">
              Progress
              <UIcon :name="sortIcon('progress')" class="size-3.5 shrink-0" aria-hidden="true" />
            </button>
          </th>
          <th scope="col" :class="headCell">Hiring</th>
          <th scope="col" :aria-sort="ariaSort('opened')" :class="headCell">
            <button type="button" :class="sortButton" @click="emit('sort', 'opened')">
              Opened
              <UIcon :name="sortIcon('opened')" class="size-3.5 shrink-0" aria-hidden="true" />
            </button>
          </th>
          <th scope="col" :class="headCell"><span class="sr-only">Actions</span></th>
        </tr>
      </thead>

      <tbody class="max-md:block">
        <tr
          v-for="row in rows"
          :key="row.id"
          class="vrow transition-colors hover:bg-[#f6faff] max-md:block max-md:border-b max-md:border-line-subtle max-md:p-3.5 max-md:last:border-b-0 [&:last-child>td]:border-b-0"
        >
          <td :class="[baseCell, 'max-md:block max-md:pt-0 max-md:pb-1.5']">
            <RouterLink
              class="vrow__title vrow__title--link block truncate font-display text-base font-semibold text-ink no-underline hover:text-cobalt"
              :to="{ name: 'vacancy-detail', params: { id: row.id } }"
            >
              {{ row.title }}
            </RouterLink>
            <div class="mt-1.5">
              <StatusBadge :status="row.status" />
            </div>
          </td>

          <td :class="dataCell" data-label="Progress">
            <div class="flex min-w-0 flex-col gap-1 max-md:flex-1">
              <div class="vrow__progress flex items-center gap-2.5">
                <div class="h-2 min-w-14 flex-1 overflow-hidden rounded-full bg-track">
                  <div
                    class="h-full rounded-full bg-cobalt transition-[width] duration-300 ease-[cubic-bezier(0.16,1,0.3,1)]"
                    :style="{ width: `${progressPercent(row.progress)}%` }"
                  />
                </div>
                <span class="whitespace-nowrap text-right font-mono text-[12.5px] tabular-nums text-slate-ink">
                  <strong class="font-semibold text-ink">{{ row.progress.processedCandidates }}</strong>/{{ row.progress.totalCandidates }}
                </span>
              </div>
              <div
                v-if="reviewCountParts(row.reviewCounts).length > 0"
                class="vrow__review-counts text-[12.5px] text-slate-ink"
              >
                <template v-for="(part, index) in reviewCountParts(row.reviewCounts)" :key="part.label">
                  <template v-if="index > 0"> · </template><strong class="font-mono font-semibold text-ink tabular-nums">{{ part.count }}</strong> {{ part.label }}
                </template>
              </div>
            </div>
          </td>

          <td :class="dataCell" data-label="Hiring">
            <div v-if="row.hiring" class="vrow__hiring flex flex-wrap items-center gap-x-1.5 gap-y-1 text-[14px] text-ink">
              <span>
                <span class="font-mono tabular-nums"><strong class="font-semibold text-ink">{{ row.hiring.activeHires }}</strong>/{{ row.hiring.neededHires }}</span> hired
              </span>
              <span v-if="isFilled(row.hiring)" class="herring-badge herring-badge-filled">
                <UIcon name="i-lucide-check" class="size-3" aria-hidden="true" />Filled
              </span>
              <span v-else class="text-[12.5px] text-slate-ink tabular-nums">· <strong class="font-mono font-semibold text-ink">{{ hiringShortage(row.hiring) }}</strong> to go</span>
            </div>
            <span v-else class="vrow__hiring vrow__hiring--none text-sm text-slate-ink">—</span>
          </td>

          <td :class="dataCell" data-label="Opened">
            <span class="whitespace-nowrap text-[12.5px] text-slate-ink">{{ formatDate(row.openedOn) }}</span>
          </td>

          <td :class="[baseCell, 'max-md:flex max-md:justify-start max-md:pt-1.5 max-md:pb-0']">
            <div class="vrow__actions flex justify-end gap-1 max-md:justify-start">
              <UButton
                v-if="row.status === 'open'"
                icon="i-lucide-pencil"
                color="neutral"
                variant="ghost"
                size="sm"
                aria-label="Edit vacancy"
                @click="emit('edit', row)"
              >
                Edit
              </UButton>
              <UButton
                icon="i-lucide-trash-2"
                color="error"
                variant="ghost"
                size="sm"
                aria-label="Purge vacancy"
                @click="emit('remove', row)"
              >
                Purge
              </UButton>
            </div>
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
