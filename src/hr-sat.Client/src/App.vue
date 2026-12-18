<script setup lang="ts">
import { computed, onBeforeUnmount, shallowRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import { useLocalStorage } from '@vueuse/core'
import TechnicalFailureView from './technical-failure/TechnicalFailureView.vue'
import { technicalFailure } from './technical-failure/technicalFailure'

const route = useRoute()
const sidebarCollapsedPref = useLocalStorage('herring-sidebar-collapsed', false)
const mobileMenuOpen = shallowRef(false)

const isReviewRoute = computed(() => route.name === 'candidate-review')
const settledIsReview = shallowRef(isReviewRoute.value)
const isVacancyRoute = computed(() => route.path === '/' || route.path.startsWith('/vacancies'))
const currentVacancyId = computed(() => {
  const id = route.params.id
  return typeof id === 'string' && id.length > 0 ? id : null
})

const sidebarCollapsed = computed({
  get: () => settledIsReview.value || sidebarCollapsedPref.value,
  set: (value: boolean) => {
    if (!settledIsReview.value) {
      sidebarCollapsedPref.value = value
    }
  },
})

const manualToggleAnimating = shallowRef(false)
let sidebarAnimationTimer: ReturnType<typeof setTimeout> | undefined

function clearSidebarAnimation() {
  clearTimeout(sidebarAnimationTimer)
  manualToggleAnimating.value = false
}

function toggleCollapse() {
  clearSidebarAnimation()
  manualToggleAnimating.value = true
  sidebarAnimationTimer = setTimeout(clearSidebarAnimation, 250)
  sidebarCollapsedPref.value = !sidebarCollapsedPref.value
}

function onSidebarTransitionEnd(event: TransitionEvent) {
  if (event.target === event.currentTarget && event.propertyName === 'width') {
    clearSidebarAnimation()
  }
}

onBeforeUnmount(clearSidebarAnimation)

watch(
  () => route.fullPath,
  () => {
    mobileMenuOpen.value = false
  },
)

watch(technicalFailure, (failed) => {
  if (!failed) {
    leavingScrollHost = null
    settledIsReview.value = isReviewRoute.value
  }
})

const panelBodyClass = computed(() =>
  settledIsReview.value
    ? 'gap-0 overflow-hidden p-0 sm:p-0'
    : 'gap-0 bg-app-background px-3.5 pt-[18px] pb-10 sm:px-8 sm:pt-7 sm:pb-12 [scrollbar-gutter:stable]',
)

let leavingScrollHost: Element | null = null

function onPageBeforeLeave(el: Element) {
  leavingScrollHost = el.closest('[data-slot="body"]')
}

function swapShellBetweenPages() {
  clearSidebarAnimation()
  settledIsReview.value = isReviewRoute.value
  leavingScrollHost?.scrollTo({ top: 0 })
  leavingScrollHost = null
}

function onPageLeaveCancelled() {
  leavingScrollHost = null
  settledIsReview.value = isReviewRoute.value
}

function onPageBeforeEnter() {
  settledIsReview.value = isReviewRoute.value
}
</script>

<template>
  <UApp>
    <UDashboardGroup unit="px" :persistent="false">
      <UDashboardSidebar
        v-model:open="mobileMenuOpen"
        v-model:collapsed="sidebarCollapsed"
        collapsible
        :default-size="248"
        :collapsed-size="72"
        :class="['app-sidebar overflow-hidden border-r-0 bg-sidebar', { 'app-sidebar-animating': manualToggleAnimating }]"
        :menu="{ close: false }"
        @transitionend="onSidebarTransitionEnd"
        :ui="{
          header: 'h-auto border-b-0 px-3.5 pt-[18px] pb-4',
          body: 'gap-1.5 px-3.5 py-0',
          footer: 'mt-auto flex-col items-stretch gap-2.5 border-t-0 px-3.5 pb-[18px] pt-3',
          content: 'app-sidebar bg-sidebar',
        }"
      >
        <template #header="{ collapsed }">
          <RouterLink
            to="/"
            aria-label="Herring home"
            class="flex items-center rounded-lg py-0.5 text-white no-underline focus-visible:outline-2 focus-visible:outline-white/70"
            :class="collapsed ? 'mx-auto justify-center gap-0 px-0' : 'gap-2.5 px-1.5'"
          >
            <svg
              width="36"
              height="36"
              viewBox="0 0 128 128"
              fill="none"
              xmlns="http://www.w3.org/2000/svg"
              class="shrink-0"
              aria-hidden="true"
            >
              <rect width="128" height="128" rx="28" fill="#1457D6" />
              <path
                d="M33.6 82.6C32 68.4 40.6 50.4 54.2 37.2C67.8 24 86 19 98.2 24.4C107.2 28.4 109 38.4 102.4 48C95.4 58.4 82.4 66.6 68.6 71.2C58 74.8 51.4 79.2 48 86.8L56.8 107.6C50.5333 103.6 44.4667 101.133 38.6 100.2C32.8667 99.4 26.6667 100.8 20 104.4L33.6 82.6Z"
                stroke="#FFFEF8"
                stroke-width="7.4"
                stroke-linecap="round"
                stroke-linejoin="round"
              />
              <path
                d="M67.2002 40C68.0002 46.9333 71.2669 52 77.0002 55.2"
                stroke="#FFFEF8"
                stroke-width="6.6"
                stroke-linecap="round"
              />
              <path
                d="M89.9998 41.6C92.8717 41.6 95.1998 39.2719 95.1998 36.4C95.1998 33.5281 92.8717 31.2 89.9998 31.2C87.1279 31.2 84.7998 33.5281 84.7998 36.4C84.7998 39.2719 87.1279 41.6 89.9998 41.6Z"
                fill="#FFFEF8"
              />
              <path
                d="M88.8001 61.6L100 56.6L97.4001 66.6L101.6 77.2L94.6001 84L87.6001 77.2L91.8001 66.8L88.8001 61.6Z"
                fill="#FFFEF8"
              />
            </svg>
            <span
              v-if="!collapsed"
              class="font-display text-2xl font-bold leading-none tracking-[-0.02em] text-white"
            >
              Herring
            </span>
          </RouterLink>
        </template>

        <template #default="{ collapsed }">
          <div
            v-if="!collapsed"
            class="whitespace-nowrap px-3 pb-1.5 pt-2.5 font-mono text-[11px] font-medium uppercase tracking-[0.14em] text-sidebar-foreground"
          >
            Sorting CV
          </div>
          <nav aria-label="Sorting CV" class="flex flex-col gap-1">
            <RouterLink
              to="/"
              :aria-current="route.path === '/' ? 'page' : undefined"
              :title="collapsed ? 'Vacancies' : undefined"
              class="flex items-center whitespace-nowrap rounded-[10px] py-2.5 text-sm font-medium no-underline transition-colors"
              :class="[
                isVacancyRoute
                  ? 'bg-sidebar-surface font-semibold text-white'
                  : 'text-sidebar-foreground hover:bg-white/5 hover:text-white',
                collapsed ? 'justify-center gap-0 px-2.5' : 'gap-3 px-3',
              ]"
            >
              <span class="size-2 shrink-0 rounded-full bg-spring" aria-hidden="true" />
              <span v-if="!collapsed" class="truncate">Vacancies</span>
            </RouterLink>

            <div
              v-if="!collapsed && currentVacancyId"
              class="ml-3.5 mt-0.5 flex flex-col gap-0.5 border-l border-white/12 pl-2.5"
            >
              <RouterLink
                :to="{ name: 'vacancy-detail', params: { id: currentVacancyId } }"
                class="flex items-center gap-2.5 whitespace-nowrap rounded-[10px] px-2.5 py-2 text-sm font-medium no-underline transition-colors"
                :class="
                  route.name === 'vacancy-detail' && route.query.messages !== '1'
                    ? 'text-white'
                    : 'text-sidebar-foreground hover:bg-white/5 hover:text-white'
                "
              >
                <UIcon name="i-lucide-inbox" class="size-4 shrink-0" aria-hidden="true" />
                <span class="truncate">Active Round</span>
              </RouterLink>
              <RouterLink
                :to="{
                  name: 'vacancy-detail',
                  params: { id: currentVacancyId },
                  query: { messages: '1' },
                }"
                class="flex items-center gap-2.5 whitespace-nowrap rounded-[10px] px-2.5 py-2 text-sm font-medium no-underline transition-colors"
                :class="
                  route.name === 'vacancy-detail' && route.query.messages === '1'
                    ? 'text-white'
                    : 'text-sidebar-foreground hover:bg-white/5 hover:text-white'
                "
              >
                <UIcon name="i-lucide-send" class="size-4 shrink-0" aria-hidden="true" />
                <span class="truncate">Prepared Messages</span>
              </RouterLink>
            </div>
          </nav>
        </template>

        <template #footer="{ collapsed }">
          <button
            type="button"
            :aria-label="collapsed ? 'Expand sidebar' : 'Collapse sidebar'"
            :aria-pressed="collapsed"
            class="hidden items-center whitespace-nowrap rounded-[10px] py-2.5 text-sm font-medium text-sidebar-foreground transition-colors hover:bg-white/5 hover:text-white lg:flex"
            :class="collapsed ? 'justify-center gap-0 px-2.5' : 'gap-3 px-3'"
            @click="toggleCollapse"
          >
            <UIcon name="i-lucide-panel-left" class="size-4 shrink-0" aria-hidden="true" />
            <span v-if="!collapsed">Collapse</span>
          </button>
          <p
            v-if="!collapsed"
            class="m-0 px-2.5 text-[12.5px] leading-[1.35] text-sidebar-foreground"
          >
            Sharply sorted. Swiftly shortlisted.
          </p>
        </template>
      </UDashboardSidebar>

      <UDashboardPanel :ui="{ body: panelBodyClass }">
        <template #header>
          <header
            class="sticky top-0 z-20 flex h-14 items-center gap-2.5 bg-sidebar px-3 text-white lg:hidden"
          >
            <UButton
              icon="i-lucide-menu"
              color="neutral"
              variant="ghost"
              square
              aria-label="Open navigation"
              class="text-white hover:bg-white/10"
              @click="mobileMenuOpen = true"
            />
            <RouterLink to="/" class="flex items-center gap-2 text-white no-underline">
              <svg
                width="30"
                height="30"
                viewBox="0 0 128 128"
                fill="none"
                xmlns="http://www.w3.org/2000/svg"
                aria-hidden="true"
              >
                <rect width="128" height="128" rx="28" fill="#1457D6" />
                <path
                  d="M33.6 82.6C32 68.4 40.6 50.4 54.2 37.2C67.8 24 86 19 98.2 24.4C107.2 28.4 109 38.4 102.4 48C95.4 58.4 82.4 66.6 68.6 71.2C58 74.8 51.4 79.2 48 86.8L56.8 107.6C50.5333 103.6 44.4667 101.133 38.6 100.2C32.8667 99.4 26.6667 100.8 20 104.4L33.6 82.6Z"
                  stroke="#FFFEF8"
                  stroke-width="7.4"
                  stroke-linecap="round"
                  stroke-linejoin="round"
                />
                <path
                  d="M67.2002 40C68.0002 46.9333 71.2669 52 77.0002 55.2"
                  stroke="#FFFEF8"
                  stroke-width="6.6"
                  stroke-linecap="round"
                />
                <path
                  d="M89.9998 41.6C92.8717 41.6 95.1998 39.2719 95.1998 36.4C95.1998 33.5281 92.8717 31.2 89.9998 31.2C87.1279 31.2 84.7998 33.5281 84.7998 36.4C84.7998 39.2719 87.1279 41.6 89.9998 41.6Z"
                  fill="#FFFEF8"
                />
                <path
                  d="M88.8001 61.6L100 56.6L97.4001 66.6L101.6 77.2L94.6001 84L87.6001 77.2L91.8001 66.8L88.8001 61.6Z"
                  fill="#FFFEF8"
                />
              </svg>
              <span class="font-display text-xl font-bold tracking-[-0.02em]">Herring</span>
            </RouterLink>
          </header>
        </template>

        <template #body>
          <TechnicalFailureView v-if="technicalFailure" />
          <router-view v-else v-slot="{ Component, route: currentRoute }">
            <Transition
              name="herring-page"
              mode="out-in"
              @before-leave="onPageBeforeLeave"
              @after-leave="swapShellBetweenPages"
              @leave-cancelled="onPageLeaveCancelled"
              @before-enter="onPageBeforeEnter"
            >
              <div
                v-if="Component"
                :key="String(currentRoute.name ?? currentRoute.path)"
                :class="
                  currentRoute.name === 'candidate-review'
                    ? 'flex min-h-0 flex-1 flex-col'
                    : 'mx-auto w-full max-w-[1500px]'
                "
              >
                <component :is="Component" />
              </div>
            </Transition>
          </router-view>
        </template>
      </UDashboardPanel>
    </UDashboardGroup>
  </UApp>
</template>
