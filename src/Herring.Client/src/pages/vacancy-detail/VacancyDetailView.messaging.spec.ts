import { DOMWrapper, flushPromises, type VueWrapper } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'

import {
  bobSummary,
  candidateSummary,
  jsonResponse,
  mountView,
  mountViewWithQuery,
  pagedCandidates,
  stubFetch,
  toastAdd,
  vacancyDetails,
  type CandidateListItem,
  type FetchHandler,
} from './mountVacancyDetail'

vi.mock('@nuxt/ui/composables/useToast', () => ({
  useToast: () => ({ add: toastAdd }),
}))

describe('VacancyDetailView · messaging (US-19)', () => {
  /** Serves the candidates list plus the email-templates endpoints; anything else still throws via stubFetch. */
  function emailTemplatesFetch(
    options: {
      templates?: () => unknown
      sources?: Record<string, unknown[]>
      candidates?: () => CandidateListItem[]
      onUpsert?: (kind: string, body: unknown) => unknown
      onDelete?: (kind: string) => void
      onRender?: (body: unknown) => unknown
    } = {},
  ): FetchHandler {
    return (url, init) => {
      if (url.endsWith('/vacancies/1/email-templates')) {
        return Promise.resolve(jsonResponse(options.templates?.() ?? []))
      }
      if (init?.method === 'PUT' && url.includes('/email-templates/')) {
        const kind = url.slice(url.lastIndexOf('/') + 1)
        const body = JSON.parse(String(init.body))
        return Promise.resolve(jsonResponse(options.onUpsert?.(kind, body) ?? { kind, ...body }))
      }
      if (init?.method === 'DELETE' && url.includes('/email-templates/')) {
        options.onDelete?.(url.slice(url.lastIndexOf('/') + 1))
        return Promise.resolve(new Response(null, { status: 204 }))
      }
      if (url.includes('/email-templates/sources')) {
        const kind = new URL(url, 'http://localhost').searchParams.get('kind') ?? ''
        return Promise.resolve(jsonResponse(options.sources?.[kind] ?? []))
      }
      if (init?.method === 'POST' && url.endsWith('/email-templates/render')) {
        const body = JSON.parse(String(init.body))
        return Promise.resolve(
          jsonResponse(
            options.onRender?.(body) ?? {
              subject: 'Good news, Bob Builder',
              body: 'Hi Bob Builder, we would like to invite you to an interview.',
            },
          ),
        )
      }
      if (url.includes('/rounds/1/candidates')) {
        return Promise.resolve(jsonResponse(pagedCandidates(options.candidates?.() ?? [])))
      }
      if (url.endsWith('/rounds/1/messaging-summary')) {
        return Promise.resolve(jsonResponse(options.candidates?.() ?? []))
      }
      return undefined
    }
  }

  function topDialog(): Element {
    const dialogs = document.body.querySelectorAll('[role="dialog"]')
    const top = dialogs[dialogs.length - 1]
    if (!top) {
      throw new Error('Expected an open dialog in document.body')
    }
    return top
  }

  function buttonIn(root: Element, text: string): HTMLButtonElement {
    const button = Array.from(root.querySelectorAll('button')).find((candidate) =>
      candidate.textContent?.includes(text),
    )
    if (!button) {
      throw new Error(`Expected a "${text}" button`)
    }
    return button as HTMLButtonElement
  }

  function tabIn(root: Element, text: string): HTMLButtonElement {
    const tab = Array.from(root.querySelectorAll('[role="tab"]')).find((candidate) =>
      candidate.textContent?.includes(text),
    )
    if (!tab) {
      throw new Error(`Expected a "${text}" tab`)
    }
    return tab as HTMLButtonElement
  }

  async function openPreparedMessagesDialog(wrapper: VueWrapper) {
    const button = wrapper
      .findAll('button')
      .find((candidate) => candidate.text().trim() === 'Send email')
    expect(button, 'a Send email button').toBeDefined()
    await button!.trigger('click')
    await flushPromises()
  }

  describe('US-19: send via mailto', () => {
    it('US-19: send stays disabled with the reason until a candidate is contactable', async () => {
      stubFetch(
        () => vacancyDetails(),
        (url) => {
          if (url.includes('/rounds/1/candidates')) {
            return Promise.resolve(
              jsonResponse(
                pagedCandidates([
                  candidateSummary(1),
                  bobSummary({ contactEmail: 'bob@example.com' }),
                  candidateSummary(3, {
                    sourceSenderName: 'Fred Flagged',
                    sourceSenderEmail: 'fred@example.com',
                    reviewStatus: 'flagged',
                  }),
                  candidateSummary(4, {
                    sourceSenderName: 'Hilda Hired',
                    sourceSenderEmail: 'hilda@example.com',
                    reviewStatus: 'shortlisted',
                    hireOutcome: 'hired',
                    contactEmail: 'hilda@example.com',
                  }),
                  candidateSummary(5, {
                    sourceSenderName: 'Eve Emailless',
                    sourceSenderEmail: 'eve@example.com',
                    reviewStatus: 'rejected',
                  }),
                ]),
              ),
            )
          }
          return undefined
        },
      )

      const { wrapper } = mountView()
      await flushPromises()

      const sendButtonIn = (name: string) =>
        wrapper
          .findAll('.crow')
          .find((row) => row.text().includes(name))!
          .find('button[aria-label*="Send email"]')

      // The only Contactable Candidate: shortlisted on the Bench with an email.
      const bobSend = sendButtonIn('Bob Builder')
      expect(bobSend.attributes('aria-label')).toBe('Send email')
      expect((bobSend.element as HTMLButtonElement).disabled).toBe(false)

      // Everyone else keeps a rendered but disabled button whose label says why.
      const blocked: Array<[string, string]> = [
        ['Alice Applicant', 'Send email — Not yet shortlisted or rejected'],
        ['Fred Flagged', 'Send email — Not yet shortlisted or rejected'],
        ['Hilda Hired', 'Send email — Hire outcome already recorded'],
        ['Eve Emailless', 'Send email — Needs an email address'],
      ]
      for (const [name, label] of blocked) {
        const button = sendButtonIn(name)
        expect(button.attributes('aria-label'), name).toBe(label)
        expect(button.attributes('title'), name).toBe(label)
        expect((button.element as HTMLButtonElement).disabled, name).toBe(true)
      }
      wrapper.unmount()
    })

    function shortlistedTemplate() {
      return {
        id: 1,
        vacancyId: 1,
        kind: 'shortlisted',
        subject: 'Good news, {{candidate_name}}',
        body: 'Hi {{candidate_name}}, we would like to invite you to an interview.',
      }
    }

    function rejectedTemplate() {
      return {
        id: 2,
        vacancyId: 1,
        kind: 'rejected',
        subject: 'Thank you, {{candidate_name}}',
        body: 'Hi {{candidate_name}}, thank you for applying.',
      }
    }

    it('US-19: the row send action opens Prepared Messages scoped to that candidate', async () => {
      stubFetch(
        () => vacancyDetails(),
        emailTemplatesFetch({
          templates: () => [shortlistedTemplate()],
          candidates: () => [bobSummary({ contactEmail: 'bob@example.com' })],
        }),
      )

      const { wrapper } = mountView()
      await flushPromises()

      const bobRow = wrapper.findAll('.crow').find((row) => row.text().includes('Bob Builder'))
      await bobRow!.find('button[aria-label="Send email"]').trigger('click')
      await flushPromises()

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Prepared Messages')
      expect(dialog.textContent).toContain('Welder · Round 1')
      expect(dialog.querySelector('[aria-label="Audience"]')).toBeNull()
      expect(dialog.textContent).toContain('1 message ready.')
      expect(dialog.textContent).toContain('Bob Builder')
      wrapper.unmount()
    })

    it('US-19: Send email opens Prepared Messages scoped to the round and carries active shortlisted/rejected filter into Audience', async () => {
      stubFetch(
        () => vacancyDetails(),
        emailTemplatesFetch({
          templates: () => [shortlistedTemplate(), rejectedTemplate()],
          candidates: () => [
            candidateSummary(1),
            bobSummary({ contactEmail: 'bob@example.com' }),
            candidateSummary(3, {
              sourceSenderName: 'Carol Welder',
              sourceSenderEmail: 'carol@example.com',
              reviewStatus: 'rejected',
              contactEmail: 'carol@example.com',
            }),
          ],
          onRender: (body) => {
            const { candidateId } = body as { candidateId: number }
            return candidateId === 2
              ? { subject: 'Good news, Bob Builder', body: 'Hi Bob' }
              : { subject: 'Thank you, Carol Welder', body: 'Hi Carol' }
          },
        }),
      )

      const { wrapper } = await mountViewWithQuery('1', { status: 'rejected' })
      await flushPromises()
      await openPreparedMessagesDialog(wrapper)

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Prepared Messages')
      expect(dialog.textContent).toContain('Welder · Round 1')
      expect(dialog.querySelector('[aria-label="Audience"]')?.textContent).toContain('Rejected')
      expect(dialog.textContent).toContain('Thank you, Carol Welder')
      expect(dialog.textContent).not.toContain('Good news, Bob Builder')
      wrapper.unmount()
    })

    it('US-19: ?messages=1 opens Prepared Messages automatically and closing removes the query param', async () => {
      stubFetch(
        () => vacancyDetails(),
        emailTemplatesFetch({
          templates: () => [shortlistedTemplate()],
          candidates: () => [bobSummary({ contactEmail: 'bob@example.com' })],
        }),
      )

      const { router, wrapper } = await mountViewWithQuery('1', { messages: '1' })
      await flushPromises()

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Prepared Messages')
      expect(dialog.textContent).toContain('Good news, Bob Builder')

      await new DOMWrapper(buttonIn(dialog, 'Done')).trigger('click')
      await flushPromises()

      expect(router.currentRoute.value.query.messages).toBeUndefined()
      await vi.waitFor(() => {
        expect(document.body.querySelector('[role="dialog"]')).toBeNull()
      })
      wrapper.unmount()
    })

    it('US-19: Edit Templates tab renders the inline email templates panel', async () => {
      stubFetch(() => vacancyDetails(), emailTemplatesFetch())

      const { wrapper } = mountView()
      await flushPromises()
      await openPreparedMessagesDialog(wrapper)

      await new DOMWrapper(tabIn(topDialog(), 'Edit Templates')).trigger('click')
      await flushPromises()

      expect(topDialog().textContent).toContain('Shortlisted template')
      expect(topDialog().textContent).toContain('Rejected template')
      expect(topDialog().querySelector('[aria-label="Shortlisted subject"]')).not.toBeNull()
      wrapper.unmount()
    })

    it('US-19: Add email in review navigates to the review workspace and closes the dialog', async () => {
      stubFetch(
        () => vacancyDetails(),
        emailTemplatesFetch({
          templates: () => [shortlistedTemplate()],
          candidates: () => [
            bobSummary({ contactEmail: 'bob@example.com' }),
            candidateSummary(5, {
              sourceSenderName: 'Eve Emailless',
              sourceSenderEmail: 'eve@example.com',
              reviewStatus: 'rejected',
            }),
          ],
        }),
      )

      const { router, wrapper } = await mountViewWithQuery('1', { messages: '1' })
      await flushPromises()

      // The fix path for an email-less candidate jumps to her review workspace.
      const missingSection = topDialog().querySelector('[aria-label="Needs an email address"]')
      expect(missingSection).not.toBeNull()
      await new DOMWrapper(buttonIn(missingSection as Element, 'Add email in review')).trigger(
        'click',
      )
      await flushPromises()
      expect(router.currentRoute.value.name).toBe('candidate-review')
      expect(router.currentRoute.value.params).toMatchObject({
        id: '1',
        roundId: '1',
        candidateId: '5',
      })
      await vi.waitFor(() => {
        expect(document.body.querySelector('[role="dialog"]')).toBeNull()
      })
      wrapper.unmount()
    })
  })
})
