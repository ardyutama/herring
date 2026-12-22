import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, shallowRef, toRef, type PropType } from 'vue'

import { candidateDisplayName } from '@/features/candidates/format'
import type {
  EmailTemplateKind,
  EmailTemplateWritePayload,
} from '@/features/email-templates/api'
import EmailTemplatesPanel from '@/features/email-templates/components/EmailTemplatesPanel.vue'
import PreparedMessageListDialog from '@/features/prepared-messages/components/PreparedMessageListDialog.vue'
import type {
  PreparedMessageAudience,
  PreparedMessageTab,
} from '@/features/prepared-messages/format'
import type { VacancyRound } from '@/features/vacancies/api'
import { useMessagingConsole } from './useMessagingConsole'

const MessagingConsoleHarness = defineComponent({
  props: {
    id: { type: String, required: true },
    status: { type: String as PropType<'open' | 'closed'>, default: 'open' },
  },
  setup(props) {
    const vacancyId = toRef(props, 'id')
    const roundId = shallowRef('1')
    // The console's one send-scope input living outside the leaves: the
    // selected round, read only for the send dialog's round naming.
    const selectedRound = shallowRef<VacancyRound | null>({
      id: 1,
      roundNumber: 1,
      name: null,
      status: 'open',
      closedAt: null,
      candidateCount: 0,
    })
    const messaging = useMessagingConsole({ vacancyId, roundId, selectedRound })
    const { preparedMessages, emailTemplates } = messaging
    const summaries = messaging.messagingSummary.summaries

    const templatesPanel = shallowRef<InstanceType<typeof EmailTemplatesPanel>>()

    async function onSave(kind: EmailTemplateKind, payload: EmailTemplateWritePayload) {
      try {
        await messaging.saveTemplate(kind, payload)
        templatesPanel.value?.saveSucceeded(kind)
      } catch (error) {
        templatesPanel.value?.saveFailed(kind, error)
      }
    }

    async function onRemove(kind: EmailTemplateKind) {
      try {
        await messaging.removeTemplate(kind)
        templatesPanel.value?.removeSettled(kind)
      } catch (error) {
        templatesPanel.value?.removeSettled(kind, error)
      }
    }

    return () =>
      h('div', [
        h(
          'button',
          { type: 'button', onClick: () => messaging.openPrepared() },
          'Send email',
        ),
        // Per-candidate send mirrors the page's CandidateList row action.
        ...(summaries.value ?? []).map((candidate) =>
          h(
            'button',
            {
              type: 'button',
              key: candidate.id,
              onClick: () => messaging.openPrepared(candidate),
            },
            `Send email to ${candidateDisplayName(candidate)}`,
          ),
        ),
        h(
          PreparedMessageListDialog,
          {
            open: messaging.preparedOpen.value,
            'onUpdate:open': (open: boolean) => {
              messaging.preparedOpen.value = open
            },
            activeTab: messaging.activeTab.value,
            'onUpdate:activeTab': (tab: PreparedMessageTab) => {
              messaging.activeTab.value = tab
            },
            audience: messaging.audience.value,
            'onUpdate:audience': (value: PreparedMessageAudience) => {
              messaging.audience.value = value
            },
            vacancyTitle: 'Welder',
            roundName: messaging.sendRoundName.value,
            singleCandidate: messaging.isSingleScope.value,
            viewState: preparedMessages.viewState.value,
            loadError: preparedMessages.loadError.value,
            rows: preparedMessages.rows.value,
            missingEmail: preparedMessages.missingEmail.value,
            excludedUndecided: preparedMessages.excludedUndecided.value,
            excludedOutcome: preparedMessages.excludedOutcome.value,
            excludedScreenedOut: preparedMessages.excludedScreenedOut.value,
            missingTemplateKinds: preparedMessages.missingTemplateKinds.value,
            copiedCandidateId: preparedMessages.copiedCandidateId.value,
            onOpenReview: () => {},
            onRetry: preparedMessages.retry,
            onCopy: preparedMessages.copy,
            onReload: preparedMessages.load,
          },
          {
            templates: () =>
              h(EmailTemplatesPanel, {
                ref: templatesPanel,
                vacancyId: props.id,
                status: props.status,
                roundCandidates: summaries.value ?? [],
                templates: emailTemplates.templates.value,
                loadError: emailTemplates.loadError.value,
                viewState: emailTemplates.viewState.value,
                saving: emailTemplates.saving.value,
                deleting: emailTemplates.deleting.value,
                sources: emailTemplates.sources.value,
                onReload: emailTemplates.load,
                onSave,
                onRemove,
              }),
          },
        ),
      ])
  },
})

const toastAdd = vi.hoisted(() => vi.fn())

vi.mock('@nuxt/ui/composables/useToast', () => ({
  useToast: () => ({ add: toastAdd }),
}))

function mountConsole(props: { status?: 'open' | 'closed' } = {}) {
  return mount(MessagingConsoleHarness, { props: { id: '1', ...props } })
}

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

type FetchHandler = (url: string, init?: RequestInit) => Promise<Response> | undefined

function stubFetch(handler: FetchHandler): void {
  vi.stubGlobal(
    'fetch',
    vi.fn((input: RequestInfo | URL, init?: RequestInit) => {
      const url = String(input)
      const matched = handler(url, init)
      if (matched !== undefined) {
        return matched
      }
      throw new Error(`Unstubbed fetch: ${init?.method ?? 'GET'} ${url}`)
    }),
  )
}

/** Serves the messaging summary plus the email-templates endpoints; anything else still throws via stubFetch. */
function messagingFetch(
  options: {
    templates?: () => unknown
    sources?: Record<string, unknown[]>
    candidates?: () => unknown[]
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
    if (url.endsWith('/messaging-summary')) {
      return Promise.resolve(jsonResponse(options.candidates?.() ?? []))
    }
    return undefined
  }
}

function candidateSummary(id: number, overrides: Partial<Record<string, unknown>> = {}) {
  return {
    id,
    fullName: null,
    contactEmail: null,
    notes: null,
    reviewStatus: 'new',
    hireOutcome: 'none',
    isResubmitted: false,
    intakeSource: 'email',
    screenedOut: false,
    firedRules: [] as { index: number; display: string }[],
    sourceSenderName: 'Alice Applicant',
    sourceSenderEmail: 'alice@example.com',
    sourceSubject: 'Application for Welder',
    sourceSentAt: '2026-08-28T09:00:00Z',
    cvDocumentCount: 1,
    ...overrides,
  }
}

function bobSummary(overrides: Partial<Record<string, unknown>> = {}) {
  return candidateSummary(2, {
    sourceSenderName: 'Bob Builder',
    sourceSenderEmail: 'bob@example.com',
    sourceSubject: 'Bob application',
    reviewStatus: 'shortlisted',
    ...overrides,
  })
}

function bodyElement(selector: string): Element {
  const element = document.body.querySelector(selector)
  if (!element) {
    throw new Error(`Expected "${selector}" to exist in document.body`)
  }
  return element
}

// The dialogs teleport to document.body.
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

async function selectMenuOption(trigger: Element, optionLabel: string) {
  await new DOMWrapper(trigger).trigger('keydown', { key: 'ArrowDown' })
  await flushPromises()

  const option = Array.from(document.body.querySelectorAll('[role="option"]')).find((candidate) =>
    candidate.textContent?.includes(optionLabel),
  )
  expect(option).toBeDefined()
  await new DOMWrapper(option as HTMLElement).trigger('keydown', { key: 'Enter' })
  await flushPromises()
}

async function openPreparedDialog(wrapper: VueWrapper) {
  const button = wrapper
    .findAll('button')
    .find((candidate) => candidate.text().trim() === 'Send email')
  expect(button, 'a Send email button').toBeDefined()
  await button!.trigger('click')
  await flushPromises()
}

/** Stubs the Clipboard API for one test; afterEach removes the property again. */
function stubClipboard() {
  const writeText = vi.fn<(text: string) => Promise<void>>().mockResolvedValue(undefined)
  Object.defineProperty(window.navigator, 'clipboard', {
    configurable: true,
    value: { writeText },
  })
  return writeText
}

afterEach(() => {
  vi.clearAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
  delete (window.navigator as { clipboard?: unknown }).clipboard
})

describe('useMessagingConsole · email templates and prepared messages', () => {
  describe('US-19: email templates', () => {
    function emailTemplate(kind: 'shortlisted' | 'rejected') {
      return {
        id: kind === 'shortlisted' ? 1 : 2,
        vacancyId: 1,
        kind,
        subject: 'Good news, {{candidate_name}}',
        body: 'Hi {{candidate_name}}, we would like to invite you to an interview.',
      }
    }

    function plumberSource() {
      return {
        vacancyId: 9,
        vacancyTitle: 'Plumber',
        openedOn: '2026-01-15',
        subject: 'Copied subject',
        body: 'Copied body',
      }
    }

    function templateSection(heading: string): Element {
      return bodyElement(`[aria-label="${heading}"]`)
    }

    async function openTemplatesTab(wrapper: VueWrapper) {
      await openPreparedDialog(wrapper)
      await new DOMWrapper(tabIn(topDialog(), 'Edit Templates')).trigger('click')
      await flushPromises()
    }

    it('opens the Edit Templates tab with inline Shortlisted and Rejected forms and placeholder legend', async () => {
      stubFetch(messagingFetch())

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Prepared Messages')
      expect(dialog.textContent).toContain('Welder · Round 1')
      expect(dialog.textContent).toContain('Shortlisted template')
      expect(dialog.textContent).toContain('Rejected template')
      expect(dialog.querySelector('[aria-label="Shortlisted subject"]')).not.toBeNull()
      expect(dialog.querySelector('[aria-label="Shortlisted body"]')).not.toBeNull()
      expect(dialog.querySelector('[aria-label="Rejected subject"]')).not.toBeNull()
      expect(dialog.querySelector('[aria-label="Rejected body"]')).not.toBeNull()
      expect(dialog.textContent).toContain('{{candidate_name}}')
      expect(dialog.textContent).toContain('{{vacancy_title}}')
      wrapper.unmount()
    })

    it('creates the shortlisted template inline and re-renders the Messages tab', async () => {
      let putBody: unknown
      let storedTemplates: unknown[] = []
      stubFetch(
        messagingFetch({
          templates: () => storedTemplates,
          candidates: () => [bobSummary({ contactEmail: 'bob@example.com' })],
          onUpsert: (_kind, body) => {
            putBody = body
            const saved = { id: 1, vacancyId: 1, kind: 'shortlisted', ...(body as object) }
            storedTemplates = [saved]
            return saved
          },
          onRender: () => ({
            subject: 'Welcome to the team',
            body: 'Hi Bob Builder, welcome!',
          }),
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      const section = templateSection('Shortlisted template')
      await new DOMWrapper(
        section.querySelector('[aria-label="Shortlisted subject"]') as HTMLElement,
      ).setValue('Welcome to the team')
      await new DOMWrapper(
        section.querySelector('[aria-label="Shortlisted body"]') as HTMLElement,
      ).setValue('Hi {{candidate_name}}, welcome!')
      await new DOMWrapper(buttonIn(section, 'Create template')).trigger('click')
      await flushPromises()

      expect(putBody).toEqual({
        subject: 'Welcome to the team',
        body: 'Hi {{candidate_name}}, welcome!',
      })
      expect(toastAdd).toHaveBeenCalledWith(
        expect.objectContaining({ title: 'Shortlisted template saved', color: 'success' }),
      )
      expect(section.textContent).toContain('Saved')

      await new DOMWrapper(tabIn(topDialog(), 'Messages')).trigger('click')
      await flushPromises()
      expect(topDialog().textContent).toContain('Welcome to the team')
      expect(topDialog().textContent).toContain('Hi Bob Builder, welcome!')
      wrapper.unmount()
    })

    it('previews a template and renders the prepared message for the matching candidate', async () => {
      let renderBody: unknown
      stubFetch(
        messagingFetch({
          templates: () => [emailTemplate('shortlisted')],
          candidates: () => [candidateSummary(1), bobSummary()],
          onRender: (body) => {
            renderBody = body
            return {
              subject: 'Good news, Bob Builder',
              body: 'Hi Bob Builder, we would like to invite you to an interview.',
            }
          },
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      await new DOMWrapper(buttonIn(templateSection('Shortlisted template'), 'Preview')).trigger(
        'click',
      )
      await flushPromises()

      // The default preview candidate is the first one matching the template kind
      // (Bob is shortlisted; Alice is new).
      expect(renderBody).toEqual({
        subject: 'Good news, {{candidate_name}}',
        body: 'Hi {{candidate_name}}, we would like to invite you to an interview.',
        candidateId: 2,
      })
      const viewer = topDialog()
      expect(viewer.textContent).toContain('Prepared message')
      expect(viewer.textContent).toContain('Good news, Bob Builder')

      const previewPicker = viewer.querySelector('[aria-label="Preview for"]')
      expect(previewPicker).not.toBeNull()
      vi.useFakeTimers()
      try {
        await selectMenuOption(previewPicker as HTMLElement, 'Alice Applicant')
        await vi.advanceTimersByTimeAsync(350)
        await flushPromises()
      } finally {
        vi.useRealTimers()
      }
      expect(renderBody).toMatchObject({ candidateId: 1 })
      wrapper.unmount()
    })

    it('copies a template from a previous vacancy into the inline form and saves on submit', async () => {
      let putBody: unknown
      stubFetch(
        messagingFetch({
          sources: { shortlisted: [plumberSource()] },
          onUpsert: (_kind, body) => {
            putBody = body
            return { id: 1, vacancyId: 1, kind: 'shortlisted', ...(body as object) }
          },
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      const section = templateSection('Shortlisted template')
      expect(section.textContent).toContain('Copy from a previous vacancy')
      const copyPicker = section.querySelector('[aria-label="Copy from a previous vacancy"]')
      expect(copyPicker).not.toBeNull()
      await selectMenuOption(copyPicker as HTMLElement, 'Plumber')

      expect(section.textContent).toContain(
        'Copied from Plumber — nothing is saved until you save.',
      )
      expect(
        (section.querySelector('[aria-label="Shortlisted subject"]') as HTMLInputElement).value,
      ).toBe('Copied subject')
      expect(
        (section.querySelector('[aria-label="Shortlisted body"]') as HTMLTextAreaElement).value,
      ).toBe('Copied body')
      expect(putBody).toBeUndefined()

      // Nothing persisted until HR saves; the save upserts an independent copy.
      await new DOMWrapper(buttonIn(section, 'Create template')).trigger('click')
      await flushPromises()

      expect(putBody).toEqual({ subject: 'Copied subject', body: 'Copied body' })
      wrapper.unmount()
    })

    it('keeps a copied template after closing and reopening Prepared Messages', async () => {
      let storedTemplates: unknown[] = []
      stubFetch(
        messagingFetch({
          templates: () => storedTemplates,
          sources: { shortlisted: [plumberSource()] },
          onUpsert: (_kind, body) => {
            const template = { id: 1, vacancyId: 1, kind: 'shortlisted', ...(body as object) }
            storedTemplates = [template]
            return template
          },
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      const section = templateSection('Shortlisted template')
      const copyPicker = section.querySelector('[aria-label="Copy from a previous vacancy"]')
      expect(copyPicker).not.toBeNull()
      await selectMenuOption(copyPicker as HTMLElement, 'Plumber')

      await new DOMWrapper(buttonIn(section, 'Create template')).trigger('click')
      await flushPromises()

      await new DOMWrapper(buttonIn(topDialog(), 'Done')).trigger('click')
      await flushPromises()

      await openTemplatesTab(wrapper)
      expect(
        (
          templateSection('Shortlisted template').querySelector(
            '[aria-label="Shortlisted subject"]',
          ) as HTMLInputElement
        ).value,
      ).toBe('Copied subject')
      wrapper.unmount()
    })

    it('deletes a template through the inline confirm', async () => {
      let deletedKind: string | undefined
      let templateGone = false
      stubFetch(
        messagingFetch({
          templates: () => (templateGone ? [] : [emailTemplate('shortlisted')]),
          onDelete: (kind) => {
            deletedKind = kind
            templateGone = true
          },
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openTemplatesTab(wrapper)

      const section = templateSection('Shortlisted template')
      await new DOMWrapper(buttonIn(section, 'Delete')).trigger('click')
      await flushPromises()

      expect(section.textContent).toContain('Delete this template?')
      await new DOMWrapper(buttonIn(section, 'Delete')).trigger('click')
      await flushPromises()

      expect(deletedKind).toBe('shortlisted')
      expect(toastAdd).toHaveBeenCalledWith(
        expect.objectContaining({ title: 'Shortlisted template deleted', color: 'success' }),
      )
      expect(section.textContent).toContain('Not saved yet')
      expect(
        (section.querySelector('[aria-label="Shortlisted subject"]') as HTMLInputElement).value,
      ).toBe('')
      wrapper.unmount()
    })

    it('opens read-only for a closed vacancy: mutations hidden, View and copy-from remain', async () => {
      let putCalls = 0
      stubFetch(
        messagingFetch({
          templates: () => [emailTemplate('shortlisted')],
          sources: { rejected: [plumberSource()] },
          candidates: () => [bobSummary()],
          onUpsert: (_kind, body) => {
            putCalls += 1
            return body
          },
        }),
      )

      const wrapper = mountConsole({ status: 'closed' })
      await flushPromises()
      await openTemplatesTab(wrapper)

      const dialog = topDialog()
      expect(dialog.textContent).toContain(
        'Vacancy closed — templates are settled. Reopen the vacancy to change them.',
      )

      const shortlisted = templateSection('Shortlisted template')
      expect(buttonIn(shortlisted, 'View')).toBeDefined()
      expect(shortlisted.querySelectorAll('input, textarea').length).toBe(0)
      expect(
        shortlisted.querySelectorAll('button').length,
        'no mutating buttons on the existing template',
      ).toBe(1)

      const rejected = templateSection('Rejected template')
      expect(rejected.textContent).toContain('No rejected template yet.')
      expect(rejected.textContent).not.toContain('Create template')
      expect(rejected.querySelectorAll('input, textarea').length).toBe(0)
      // Copy-from stays available on a closed vacancy.
      const copyPicker = rejected.querySelector('[aria-label="Copy from a previous vacancy"]')
      expect(copyPicker).not.toBeNull()
      await selectMenuOption(copyPicker as HTMLElement, 'Plumber')

      const copiedSource = topDialog()
      expect(copiedSource.textContent).toContain('Template copied from Plumber')
      expect(copiedSource.textContent).not.toContain('Create template')
      const copiedSubject = copiedSource.querySelector('input') as HTMLInputElement
      const copiedBody = copiedSource.querySelector('textarea') as HTMLTextAreaElement
      expect(copiedSubject.value).toBe('Copied subject')
      expect(copiedBody.value).toBe('Copied body')
      expect(copiedSubject.readOnly).toBe(true)
      expect(copiedBody.readOnly).toBe(true)
      expect(putCalls).toBe(0)
      wrapper.unmount()
    })
  })

  describe('US-19: send via mailto', () => {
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

    it('US-19: HR opens one candidate’s prepared message and sends it from their mail client', async () => {
      stubFetch(
        messagingFetch({
          templates: () => [shortlistedTemplate()],
          candidates: () => [bobSummary({ contactEmail: 'bob@example.com' })],
          onRender: () => ({
            subject: 'Good news, Bob Builder',
            body: 'Hi Bob Builder,\n\nWe would like to invite you to an interview.',
          }),
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()

      const sendBob = wrapper
        .findAll('button')
        .find((candidate) => candidate.text().includes('Send email to Bob Builder'))
      expect(sendBob, 'a per-candidate send button').toBeDefined()
      await sendBob!.trigger('click')
      await flushPromises()

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Prepared Messages')
      expect(dialog.textContent).toContain('Welder · Round 1')
      expect(dialog.querySelector('[aria-label="Audience"]')).toBeNull()
      expect(dialog.textContent).toContain('1 message ready.')
      expect(dialog.textContent).toContain('Bob Builder')
      expect(dialog.textContent).toContain('Good news, Bob Builder')
      expect(dialog.textContent).toContain('We would like to invite you to an interview.')

      // RFC 6068: header values percent-encoded, body line breaks as CRLF.
      const mailto = dialog.querySelector('a[href^="mailto:"]') as HTMLAnchorElement
      expect(mailto).not.toBeNull()
      expect(mailto.getAttribute('href')).toBe(
        'mailto:bob@example.com?subject=Good%20news%2C%20Bob%20Builder&body=Hi%20Bob%20Builder%2C%0D%0A%0D%0AWe%20would%20like%20to%20invite%20you%20to%20an%20interview.',
      )
      wrapper.unmount()
    })

    it('US-19: Send To All prepares messages, counts every left-out reason, and filters by Audience without re-rendering cached rows', async () => {
      let renderCalls = 0
      stubFetch(
        messagingFetch({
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
            candidateSummary(6, {
              sourceSenderName: 'Sam Screened',
              sourceSenderEmail: 'sam@example.com',
              reviewStatus: 'new',
              screenedOut: true,
            }),
          ],
          onRender: (body) => {
            renderCalls += 1
            const { candidateId } = body as { candidateId: number }
            const names: Record<number, string> = { 2: 'Bob Builder', 3: 'Carol Welder' }
            return {
              subject: `Update for ${names[candidateId]}`,
              body: `Dear ${names[candidateId]}`,
            }
          },
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openPreparedDialog(wrapper)

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Welder · Round 1')
      expect(dialog.textContent).toContain(
        '2 messages ready · 4 left out: 1 undecided (New/Flagged), 1 with a Hire Outcome, 1 screened out, 1 without an email address.',
      )

      // One prepared message per Contactable Candidate, each rendered with their data.
      expect(dialog.querySelectorAll('a[href^="mailto:"]')).toHaveLength(2)
      expect(dialog.textContent).toContain('Update for Bob Builder')
      expect(dialog.textContent).toContain('Update for Carol Welder')
      expect(dialog.textContent).not.toContain('Hilda')
      expect(dialog.textContent).not.toContain('Alice Applicant')
      expect(renderCalls).toBe(2)

      const missingSection = dialog.querySelector('[aria-label="Needs an email address"]')
      expect(missingSection).not.toBeNull()
      expect(missingSection!.textContent).toContain('Eve Emailless')
      expect(missingSection!.textContent).toContain('no email on file')
      expect(buttonIn(missingSection as Element, 'Add email in review')).toBeDefined()

      const audiencePicker = dialog.querySelector('[aria-label="Audience"]')
      expect(audiencePicker).not.toBeNull()
      await selectMenuOption(audiencePicker as HTMLElement, 'Shortlisted (Bench)')

      expect(dialog.textContent).toContain(
        '1 message ready · 1 left out: 1 with a Hire Outcome.',
      )
      expect(dialog.querySelectorAll('a[href^="mailto:"]')).toHaveLength(1)
      expect(dialog.textContent).toContain('Update for Bob Builder')
      expect(dialog.textContent).not.toContain('Update for Carol Welder')
      expect(renderCalls).toBe(2)
      wrapper.unmount()
    })

    it('US-19: a missing template blocks that kind and Create template switches to the Edit Templates tab', async () => {
      stubFetch(
        messagingFetch({
          templates: () => [rejectedTemplate()],
          candidates: () => [
            bobSummary({ contactEmail: 'bob@example.com' }),
            candidateSummary(3, {
              sourceSenderName: 'Carol Welder',
              sourceSenderEmail: 'carol@example.com',
              reviewStatus: 'rejected',
              contactEmail: 'carol@example.com',
            }),
          ],
          onRender: () => ({ subject: 'Update for Carol Welder', body: 'Dear Carol Welder' }),
        }),
      )

      const wrapper = mountConsole()
      await flushPromises()
      await openPreparedDialog(wrapper)

      const dialog = topDialog()
      expect(dialog.textContent).toContain('Update for Carol Welder')
      expect(dialog.textContent).toContain('No shortlisted template yet')
      expect(dialog.textContent).not.toContain('bob@example.com')

      await new DOMWrapper(buttonIn(dialog, 'Create template')).trigger('click')
      await flushPromises()
      expect(tabIn(dialog, 'Edit Templates').getAttribute('aria-selected')).toBe('true')
      expect(dialog.querySelector('[aria-label="Shortlisted subject"]')).not.toBeNull()
      wrapper.unmount()
    })

    it('US-19: Copy writes the prepared message to the clipboard as To/Subject/body', async () => {
      stubFetch(
        messagingFetch({
          templates: () => [shortlistedTemplate(), rejectedTemplate()],
          candidates: () => [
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
            const names: Record<number, string> = { 2: 'Bob Builder', 3: 'Carol Welder' }
            return {
              subject: `Update for ${names[candidateId]}`,
              body: `Dear ${names[candidateId]},\n\nSee you soon.`,
            }
          },
        }),
      )
      const writeText = stubClipboard()

      const wrapper = mountConsole()
      await flushPromises()
      await openPreparedDialog(wrapper)

      const dialog = topDialog()
      const carolRow = Array.from(dialog.querySelectorAll('li')).find((item) =>
        item.textContent?.includes('Carol Welder'),
      )
      expect(carolRow, "Carol's prepared message row").toBeDefined()
      await new DOMWrapper(buttonIn(carolRow as Element, 'Copy')).trigger('click')
      await flushPromises()

      // The clipboard fallback carries headers, a blank line, then the body; the row confirms.
      expect(writeText).toHaveBeenCalledWith(
        'To: carol@example.com\nSubject: Update for Carol Welder\n\nDear Carol Welder,\n\nSee you soon.',
      )
      expect(buttonIn(carolRow as Element, 'Copied')).toBeDefined()
      wrapper.unmount()
    })
  })
})
