import { flushPromises } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'

import { jsonResponse, mountView, pagedCandidates, stubFetch, toastAdd, vacancyDetails } from './mountVacancyDetail'

vi.mock('@nuxt/ui/composables/useToast', () => ({
  useToast: () => ({ add: toastAdd }),
}))

describe('VacancyDetailView', () => {
  it('domain: a vacancy-detail load failure uses friendly retry copy', async () => {
    stubFetch(
      () => vacancyDetails(),
      (url) => {
        if (url.endsWith('/vacancies/1')) {
          return Promise.resolve(jsonResponse({ title: 'Server error' }, 500))
        }
        return undefined
      },
    )

    const { wrapper } = mountView()
    await flushPromises()

    expect(wrapper.find('[role="alert"]').text()).toContain('Something went wrong')
    expect(wrapper.find('[role="alert"]').text()).toContain('Please try again.')
    wrapper.unmount()
  })

  it('domain: switching vacancies keeps the current one visible until the next resolves', async () => {
    let resolveNext: (response: Response) => void = () => {}
    const nextVacancy = new Promise<Response>((resolve) => {
      resolveNext = resolve
    })
    stubFetch(
      () => vacancyDetails(),
      (url) => {
        if (url.endsWith('/vacancies/2')) {
          return nextVacancy
        }
        if (url.includes('/candidates')) {
          return Promise.resolve(jsonResponse(pagedCandidates([])))
        }
        return undefined
      },
    )

    const { wrapper } = mountView('1')
    await flushPromises()
    expect(wrapper.find('h1').text()).toBe('Welder')

    await wrapper.setProps({ id: '2' })
    await flushPromises()

    expect(wrapper.find('[aria-label="Loading vacancy"]').exists()).toBe(false)
    expect(wrapper.find('h1').text()).toBe('Welder')

    resolveNext(jsonResponse(vacancyDetails({ id: 2, title: 'Painter' })))
    await flushPromises()

    expect(wrapper.find('[aria-label="Loading vacancy"]').exists()).toBe(false)
    expect(wrapper.find('h1').text()).toBe('Painter')
    expect(document.title).toBe('Painter — Herring')
    wrapper.unmount()
  })

  it('updates document.title with the loaded vacancy title', async () => {
    document.title = 'Vacancy — Herring'
    stubFetch(
      () => vacancyDetails({ title: 'Senior Electrician' }),
      (url) => {
        if (url.includes('/candidates')) {
          return Promise.resolve(jsonResponse(pagedCandidates([])))
        }
        return undefined
      },
    )

    const { wrapper } = mountView('1')
    await flushPromises()

    expect(document.title).toBe('Senior Electrician — Herring')
    wrapper.unmount()
  })
})
