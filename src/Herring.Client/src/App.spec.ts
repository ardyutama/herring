import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { createMemoryHistory, createRouter, type Router } from 'vue-router'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import App from './App.vue'

const DETAIL_PATH = '/vacancies/1'
const REVIEW_PATH = '/vacancies/1/rounds/1/review/1'

function page(label: string) {
  return defineComponent({ render: () => h('p', { 'data-testid': 'page' }, label) })
}

function createTestRouter(): Router {
  return createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/', name: 'vacancy-list', component: () => Promise.resolve(page('List')) },
      { path: '/vacancies/:id', name: 'vacancy-detail', component: () => Promise.resolve(page('Detail')) },
      {
        path: '/vacancies/:id/rounds/:roundId/review/:candidateId',
        name: 'candidate-review',
        component: () => Promise.resolve(page('Review')),
      },
    ],
  })
}

const realGetComputedStyle = window.getComputedStyle.bind(window)

// jsdom has no CSS transitions; report a long leave so the leaving page stays
// mounted until the spec dispatches `transitionend` on it.
function holdPageLeaves() {
  vi.spyOn(window, 'getComputedStyle').mockImplementation((el, pseudo) => {
    const style = realGetComputedStyle(el, pseudo)
    if (!el.classList.contains('herring-page-leave-active')) return style
    return new Proxy(style, {
      get(target, prop) {
        if (prop === 'transitionDuration') return '10s'
        if (prop === 'transitionDelay') return '0s'
        if (prop === 'transitionProperty') return 'opacity'
        const value = Reflect.get(target, prop)
        return typeof value === 'function' ? value.bind(target) : value
      },
    })
  })
}

async function frames(count = 3) {
  for (let i = 0; i < count; i += 1) {
    await new Promise((resolve) => requestAnimationFrame(() => resolve(undefined)))
  }
  await flushPromises()
}

async function mountAt(path: string | null) {
  const router = createTestRouter()
  if (path) {
    await router.push(path)
    await router.isReady()
  }
  const wrapper = mount(App, {
    attachTo: document.body,
    global: { plugins: [router], stubs: { transition: false } },
  })
  await frames()
  return { wrapper, router }
}

function desktopSidebar() {
  const sidebar = document.body.querySelector('[data-collapsed]')
  expect(sidebar, 'the desktop sidebar').not.toBeNull()
  return sidebar as HTMLElement
}

function panelBody() {
  const body = Array.from(document.body.querySelectorAll<HTMLElement>('[data-slot="body"]')).find(
    (candidate) => candidate.querySelector('[data-testid="page"]'),
  )
  expect(body, 'the panel body').toBeDefined()
  return body as HTMLElement
}

function leavingPage() {
  return document.body.querySelector('.herring-page-leave-active')
}

async function finishLeave() {
  const leaving = leavingPage()
  expect(leaving, 'a leaving page').not.toBeNull()
  leaving?.dispatchEvent(new Event('transitionend'))
  await frames()
}

describe('App shell', () => {
  let wrapper: VueWrapper | undefined
  const scrollTo = vi.fn()

  beforeEach(() => {
    localStorage.clear()
    scrollTo.mockClear()
    // jsdom does not implement Element.scrollTo.
    Element.prototype.scrollTo = scrollTo
  })

  afterEach(() => {
    wrapper?.unmount()
    wrapper = undefined
    vi.restoreAllMocks()
    document.body.innerHTML = ''
    Reflect.deleteProperty(Element.prototype, 'scrollTo')
  })

  it('collapses the sidebar and removes panel padding when the first navigation lands on review', async () => {
    const mounted = await mountAt(null)
    wrapper = mounted.wrapper
    expect(desktopSidebar().dataset.collapsed).toBe('false')

    await mounted.router.push(REVIEW_PATH)
    await frames()

    expect(desktopSidebar().dataset.collapsed).toBe('true')
    expect(panelBody().classList).toContain('p-0')
  })

  it('keeps the sidebar and panel padding stable until the leaving page is gone', async () => {
    holdPageLeaves()
    const mounted = await mountAt(DETAIL_PATH)
    wrapper = mounted.wrapper
    expect(desktopSidebar().dataset.collapsed).toBe('false')
    expect(panelBody().classList).not.toContain('p-0')

    await mounted.router.push(REVIEW_PATH)
    await frames()

    expect(leavingPage()).not.toBeNull()
    expect(desktopSidebar().dataset.collapsed).toBe('false')
    expect(panelBody().classList).not.toContain('p-0')

    await finishLeave()

    expect(leavingPage()).toBeNull()
    expect(scrollTo).toHaveBeenCalledWith({ top: 0 })
    expect(desktopSidebar().dataset.collapsed).toBe('true')
    expect(panelBody().classList).toContain('p-0')
  })

  it('restores the shell for the active route when a leave is cancelled', async () => {
    holdPageLeaves()
    const mounted = await mountAt(DETAIL_PATH)
    wrapper = mounted.wrapper

    await mounted.router.push(REVIEW_PATH)
    await frames()
    expect(leavingPage()).not.toBeNull()

    await mounted.router.push(DETAIL_PATH)
    await frames()
    if (leavingPage()) await finishLeave()

    expect(document.body.textContent).toContain('Detail')
    expect(desktopSidebar().dataset.collapsed).toBe('false')
    expect(panelBody().classList).not.toContain('p-0')
  })

  it('animates the sidebar only for the manual toggle', async () => {
    const mounted = await mountAt(DETAIL_PATH)
    wrapper = mounted.wrapper
    expect(desktopSidebar().classList).not.toContain('app-sidebar-animating')

    const toggle = document.body.querySelector('button[aria-label="Collapse sidebar"]')
    expect(toggle, 'the Collapse button').not.toBeNull()
    toggle?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    await flushPromises()

    expect(desktopSidebar().classList).toContain('app-sidebar-animating')
    expect(desktopSidebar().dataset.collapsed).toBe('true')
  })

  it('keeps the desktop sidebar collapsed on review when the mobile drawer opens', async () => {
    const mounted = await mountAt(REVIEW_PATH)
    wrapper = mounted.wrapper
    expect(desktopSidebar().dataset.collapsed).toBe('true')

    const open = document.body.querySelector('button[aria-label="Open navigation"]')
    expect(open, 'the Open navigation button').not.toBeNull()
    open?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    await frames()

    expect(desktopSidebar().dataset.collapsed).toBe('true')
  })

  it('shows the Prepared Messages sidebar link under Active Round and highlights the active query state', async () => {
    const mounted = await mountAt(DETAIL_PATH)
    wrapper = mounted.wrapper

    const links = Array.from(desktopSidebar().querySelectorAll('a'))
    const activeRoundLink = links.find((link) => link.textContent?.includes('Active Round'))
    const preparedMessagesLink = links.find((link) =>
      link.textContent?.includes('Prepared Messages'),
    )
    expect(activeRoundLink, 'Active Round link').toBeDefined()
    expect(preparedMessagesLink, 'Prepared Messages link').toBeDefined()
    expect(preparedMessagesLink?.getAttribute('href')).toBe('/vacancies/1?messages=1')
    expect(activeRoundLink?.classList).toContain('text-white')
    expect(preparedMessagesLink?.classList).not.toContain('text-white')

    await mounted.router.push({ name: 'vacancy-detail', params: { id: '1' }, query: { messages: '1' } })
    await frames()

    expect(activeRoundLink?.classList).not.toContain('text-white')
    expect(preparedMessagesLink?.classList).toContain('text-white')
  })

  it('renders the canonical /favicon.svg mark in both desktop and mobile headers without inline SVGs', async () => {
    const mounted = await mountAt(DETAIL_PATH)
    wrapper = mounted.wrapper

    const desktopBrandLink = desktopSidebar().querySelector('a[aria-label="Herring home"]')
    expect(desktopBrandLink, 'desktop brand link').not.toBeNull()
    const desktopLogo = desktopBrandLink?.querySelector('img')
    const desktopSrc = desktopLogo?.getAttribute('src') ?? ''
    expect(
      desktopSrc === '/favicon.svg' || decodeURIComponent(desktopSrc).includes('herring-favicon-clip'),
    ).toBe(true)
    expect(desktopLogo?.getAttribute('width')).toBe('36')
    expect(desktopLogo?.getAttribute('height')).toBe('36')
    expect(desktopLogo?.getAttribute('alt')).toBe('')
    expect(desktopLogo?.getAttribute('aria-hidden')).toBe('true')
    expect(desktopBrandLink?.querySelector('svg')).toBeNull()

    const mobileHeader = document.body.querySelector('header')
    expect(mobileHeader, 'mobile header').not.toBeNull()
    const mobileBrandLink = mobileHeader?.querySelector('a')
    expect(mobileBrandLink, 'mobile brand link').not.toBeNull()
    const mobileLogo = mobileBrandLink?.querySelector('img')
    const mobileSrc = mobileLogo?.getAttribute('src') ?? ''
    expect(mobileSrc).toBe(desktopSrc)
    expect(mobileLogo?.getAttribute('width')).toBe('30')
    expect(mobileLogo?.getAttribute('height')).toBe('30')
    expect(mobileLogo?.getAttribute('alt')).toBe('')
    expect(mobileLogo?.getAttribute('aria-hidden')).toBe('true')
    expect(mobileBrandLink?.querySelector('svg')).toBeNull()
  })
})
