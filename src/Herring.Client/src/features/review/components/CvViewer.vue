<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, shallowRef, useTemplateRef, watch } from 'vue'
import VuePdfEmbed from 'vue-pdf-embed'
import type { CvDocumentResult } from '@/features/candidates/api'

const props = defineProps<{
  documents: CvDocumentResult[]
}>()

const selectedId = shallowRef<number | null>(null)
const selectedDocument = computed(
  () =>
    props.documents.find((document) => document.id === selectedId.value) ??
    props.documents.find((document) => document.isPrimary) ??
    props.documents[0] ??
    null,
)
const documentItems = computed(() =>
  props.documents.map((document) => ({
    label: document.originalFilename,
    value: document.id,
  })),
)

interface PdfSlot {
  key: string
  document: CvDocumentResult
  page: number
  pageCount: number
}

const INITIAL_SKELETON_DELAY_MS = 150

const activeSlot = shallowRef<PdfSlot | null>(null)
const stagingSlot = shallowRef<PdfSlot | null>(null)
const showInitialSkeleton = shallowRef(false)
const failed = shallowRef(false)
const reloadKey = shallowRef(0)

let skeletonTimer: ReturnType<typeof setTimeout> | null = null

const targetSlot = computed(() => stagingSlot.value ?? activeSlot.value)
const renderedSlots = computed(() => [
  ...(activeSlot.value ? [{ slot: activeSlot.value, ready: true }] : []),
  ...(stagingSlot.value ? [{ slot: stagingSlot.value, ready: false }] : []),
])
const page = computed(() => targetSlot.value?.page ?? 1)
const pageCount = computed(() => targetSlot.value?.pageCount ?? 0)

// 100% = fit the viewer width; zoom steps of 25% within 50%–300%.
const zoom = shallowRef(1)
const zoomPercent = computed(() => `${Math.round(zoom.value * 100)}%`)
const canZoomOut = computed(() => zoom.value > 0.5)
const canZoomIn = computed(() => zoom.value < 3)

const viewer = useTemplateRef<HTMLDivElement>('viewer')
const containerWidth = shallowRef(0)
const pageWidth = computed(() =>
  containerWidth.value > 0 ? Math.floor(containerWidth.value * zoom.value) : undefined,
)

let resizeObserver: ResizeObserver | null = null

onMounted(() => {
  window.addEventListener('keydown', onGlobalKeydown)

  if (typeof ResizeObserver === 'undefined' || !viewer.value) {
    return
  }
  resizeObserver = new ResizeObserver((entries) => {
    const width = entries[0]?.contentRect.width ?? 0
    if (width > 0) {
      containerWidth.value = width
    }
  })
  resizeObserver.observe(viewer.value)
})

onBeforeUnmount(() => {
  window.removeEventListener('keydown', onGlobalKeydown)
  resizeObserver?.disconnect()
  clearSkeletonTimer()
})

function clearSkeletonTimer() {
  if (skeletonTimer !== null) {
    clearTimeout(skeletonTimer)
    skeletonTimer = null
  }
  showInitialSkeleton.value = false
}

function startSkeletonTimer() {
  clearSkeletonTimer()
  skeletonTimer = setTimeout(() => {
    skeletonTimer = null
    showInitialSkeleton.value = true
  }, INITIAL_SKELETON_DELAY_MS)
}

function updateSlot(key: string, patch: Partial<Pick<PdfSlot, 'page' | 'pageCount'>>) {
  if (stagingSlot.value?.key === key) {
    stagingSlot.value = { ...stagingSlot.value, ...patch }
  } else if (activeSlot.value?.key === key) {
    activeSlot.value = { ...activeSlot.value, ...patch }
  }
}

function promoteSlot(key: string) {
  if (stagingSlot.value?.key !== key) {
    return
  }

  clearSkeletonTimer()
  const previous = activeSlot.value
  const next = stagingSlot.value
  activeSlot.value = next
  stagingSlot.value = null
  if (previous && previous.document.id !== next.document.id && viewer.value) {
    viewer.value.scrollTop = 0
  }
}

function onSlotLoaded(key: string, pdf: { numPages: number }) {
  updateSlot(key, { pageCount: pdf.numPages })
}

function onSlotRendered(key: string) {
  promoteSlot(key)
}

function onSlotFailed(key: string) {
  if (targetSlot.value?.key !== key) {
    return
  }
  activeSlot.value = null
  stagingSlot.value = null
  failed.value = true
  clearSkeletonTimer()
}

function retry() {
  failed.value = false
  reloadKey.value += 1
}

function goToPage(target: number) {
  const slot = targetSlot.value
  if (slot && target >= 1 && target <= slot.pageCount) {
    updateSlot(slot.key, { page: target })
  }
}

function focusViewer() {
  viewer.value?.focus()
}

function isPageShortcut(event: KeyboardEvent) {
  if (
    !event.shiftKey ||
    event.altKey ||
    event.ctrlKey ||
    event.metaKey ||
    (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight')
  ) {
    return false
  }
  return true
}

function isEditableElement(element: Element | null) {
  return Boolean(
    element &&
      (element.tagName === 'TEXTAREA' ||
        element.tagName === 'INPUT' ||
        element.tagName === 'SELECT' ||
        element.tagName === 'BUTTON' ||
        (element instanceof HTMLElement && element.isContentEditable)),
  )
}

function isInDialog(element: Element | null) {
  return Boolean(element?.closest('[role="dialog"]'))
}

function onViewerKeydown(event: KeyboardEvent) {
  if (!isPageShortcut(event) || !selectedDocument.value || pageCount.value === 0) {
    return
  }

  event.preventDefault()
  event.stopPropagation()
  goToPage(page.value + (event.key === 'ArrowLeft' ? -1 : 1))
}

function onGlobalKeydown(event: KeyboardEvent) {
  if (
    !isPageShortcut(event) ||
    isEditableElement(document.activeElement) ||
    isInDialog(event.target instanceof Element ? event.target : null) ||
    isInDialog(document.activeElement) ||
    (event.target instanceof Node && viewer.value?.contains(event.target))
  ) {
    return
  }

  if (!selectedDocument.value || pageCount.value === 0) {
    return
  }

  focusViewer()
  onViewerKeydown(event)
}

function zoomBy(delta: number) {
  zoom.value = Math.min(3, Math.max(0.5, Math.round((zoom.value + delta) * 100) / 100))
}

function selectDocument(id: number | null) {
  if (id !== null && id !== selectedDocument.value?.id) {
    selectedId.value = id
  }
}

watch(
  () => props.documents,
  (documents) => {
    if (selectedId.value !== null && !documents.some((document) => document.id === selectedId.value)) {
      selectedId.value = null
    }
  },
)

// A different document (candidate switch or manual selection) restarts at page 1.
watch(
  () =>
    selectedDocument.value ? `${selectedDocument.value.id}:${reloadKey.value}` : null,
  (key) => {
    const document = selectedDocument.value
    failed.value = false
    if (!document || key === null) {
      activeSlot.value = null
      stagingSlot.value = null
      clearSkeletonTimer()
      return
    }

    if (activeSlot.value?.key === key) {
      stagingSlot.value = null
      clearSkeletonTimer()
      return
    }

    stagingSlot.value = { key, document, page: 1, pageCount: 0 }
    if (activeSlot.value) {
      clearSkeletonTimer()
    } else {
      startSkeletonTimer()
    }
  },
  { immediate: true },
)
</script>

<template>
  <section class="flex min-h-0 min-w-0 flex-1 flex-col bg-evidence-canvas" aria-label="CV viewer">
    <div
      v-if="selectedDocument"
      class="sticky top-0 z-10 flex flex-nowrap items-center gap-2 bg-sidebar px-3 py-2 text-white"
    >
      <div class="flex min-w-0 flex-1 items-center gap-1.5">
        <!-- Document switcher only appears when the candidate has several CVs. -->
        <template v-if="documents.length > 1">
          <USelect
            :model-value="selectedDocument?.id ?? null"
            :items="documentItems"
            value-key="value"
            label-key="label"
            variant="none"
            aria-label="Choose CV document"
            class="min-w-0 max-w-44 flex-1 rounded-lg bg-white px-2.5 py-1 text-[13px] font-semibold text-ink sm:max-w-64"
            @update:model-value="selectDocument"
          />
          <UBadge
            v-if="selectedDocument?.isPrimary"
            color="neutral"
            variant="subtle"
            class="hidden bg-white/10 text-white sm:inline-flex"
          >
            Primary
          </UBadge>
        </template>
        <span
          v-else
          class="inline-flex min-w-0 max-w-full items-center gap-1.5 rounded-lg bg-white px-2.5 py-1.5 text-[13px] font-semibold text-ink"
        >
          <UIcon name="i-lucide-file-text" class="size-3.5 shrink-0" aria-hidden="true" />
          <span class="truncate">{{ selectedDocument.originalFilename }}</span>
        </span>
      </div>

      <div class="flex shrink-0 items-center gap-1.5 sm:gap-2">
        <div class="flex items-center gap-1">
          <UButton
            icon="i-lucide-chevron-left"
            color="neutral"
            variant="ghost"
            class="size-[30px] justify-center rounded-lg bg-white/10 px-0 text-white hover:bg-white/20 disabled:bg-white/5 disabled:text-white/40 md:w-auto md:px-2"
            :disabled="page <= 1"
            aria-label="Previous page"
            aria-keyshortcuts="Shift+ArrowLeft"
            title="Previous page (Shift+ArrowLeft)"
            @click="goToPage(page - 1)"
          >
            <kbd class="herring-kbd hidden bg-white/15 text-white/90 md:inline-flex" aria-hidden="true">Shift+←</kbd>
          </UButton>
          <span class="min-w-9 text-center font-mono text-[12.5px] font-medium tabular-nums text-[#d6dfeb]">
            {{ page }} / {{ pageCount || '–' }}
          </span>
          <UButton
            icon="i-lucide-chevron-right"
            color="neutral"
            variant="ghost"
            class="size-[30px] justify-center rounded-lg bg-white/10 px-0 text-white hover:bg-white/20 disabled:bg-white/5 disabled:text-white/40 md:w-auto md:px-2"
            :disabled="pageCount === 0 || page >= pageCount"
            aria-label="Next page"
            @click="goToPage(page + 1)"
            aria-keyshortcuts="Shift+ArrowRight"
            title="Next page (Shift+ArrowRight)"
          >
            <kbd class="herring-kbd hidden bg-white/15 text-white/90 md:inline-flex" aria-hidden="true">Shift+→</kbd>
          </UButton>
        </div>
        <div class="flex items-center gap-1">
          <UButton
            icon="i-lucide-zoom-out"
            color="neutral"
            variant="ghost"
            class="size-[30px] justify-center rounded-lg bg-white/10 px-0 text-white hover:bg-white/20 disabled:bg-white/5 disabled:text-white/40"
            :disabled="!canZoomOut"
            aria-label="Zoom out"
            @click="zoomBy(-0.25)"
          />
          <span class="min-w-10 text-center font-mono text-[12.5px] font-medium tabular-nums text-[#d6dfeb]">
            {{ zoomPercent }}
          </span>
          <UButton
            icon="i-lucide-zoom-in"
            color="neutral"
            variant="ghost"
            class="size-[30px] justify-center rounded-lg bg-white/10 px-0 text-white hover:bg-white/20 disabled:bg-white/5 disabled:text-white/40"
            :disabled="!canZoomIn"
            aria-label="Zoom in"
            @click="zoomBy(0.25)"
          />
        </div>
      </div>
    </div>

    <div
      ref="viewer"
      class="relative flex min-h-0 flex-1 items-start overflow-auto p-3 [scrollbar-gutter:stable] focus-visible:outline-2 focus-visible:outline-primary focus-visible:outline-offset-2 md:p-5"
      tabindex="0"
      aria-label="CV document pages"
      aria-keyshortcuts="Shift+ArrowLeft Shift+ArrowRight"
      @keydown="onViewerKeydown"
      @pointerdown="focusViewer"
    >
      <template v-if="selectedDocument">
        <div
          v-if="failed"
          class="mx-auto flex flex-col items-center gap-3 self-center py-16 text-center"
          role="alert"
        >
          <UIcon name="i-lucide-file-x-2" class="size-8 text-slate-ink" aria-hidden="true" />
          <p class="m-0 text-sm text-slate-ink">Couldn't load the CV document.</p>
          <UButton color="neutral" variant="outline" @click="retry">Try again</UButton>
        </div>
        <USkeleton
          v-if="!failed && showInitialSkeleton"
          class="mx-auto aspect-[210/297] w-full max-w-2xl"
          aria-busy="true"
          aria-label="Loading CV"
        />
        <!-- Auto margins centre the sheet and, unlike justify-center, never
             clip its left edge when zoomed past the viewport. -->
        <div
          v-for="entry in renderedSlots"
          :key="entry.slot.key"
          :class="
            entry.ready
              ? 'mx-auto bg-white shadow-[0_2px_4px_rgba(0,0,0,0.12),0_12px_30px_-8px_rgba(12,35,64,0.28)]'
              : 'pointer-events-none invisible absolute left-5 right-5 top-5 flex justify-center'
          "
        >
          <VuePdfEmbed
            :source="entry.slot.document.downloadUrl"
            :page="entry.slot.page"
            :width="pageWidth"
            @loaded="onSlotLoaded(entry.slot.key, $event)"
            @rendered="onSlotRendered(entry.slot.key)"
            @loading-failed="onSlotFailed(entry.slot.key)"
            @rendering-failed="onSlotFailed(entry.slot.key)"
          />
        </div>
      </template>
      <p v-else class="mx-auto self-center text-sm text-slate-ink">This candidate has no CV document.</p>
    </div>
  </section>
</template>

