import { computed, shallowRef, watch, type Ref } from 'vue'
import type { CandidateSummary } from '@/features/candidates/api'
import { useMessagingSummary } from '@/features/candidates/useMessagingSummary'
import type {
  EmailTemplateKind,
  EmailTemplateWritePayload,
} from '@/features/email-templates/api'
import { useEmailTemplates } from '@/features/email-templates/useEmailTemplates'
import { usePreparedMessages } from '@/features/prepared-messages/usePreparedMessages'
import {
  sendScope,
  type PreparedMessageAudience,
  type PreparedMessageTab,
} from '@/features/prepared-messages/format'
import { roundDisplayName } from '@/features/intake-rounds/useIntakeRounds'
import type { VacancyRound } from '@/features/vacancies/api'

export interface MessagingConsoleInput {
  vacancyId: Ref<string>
  /** The page's selectedRoundParam — '' while no round is selected. */
  roundId: Ref<string>
  /** The page's selected round — the send-scope naming derivation reads it. */
  selectedRound: Ref<VacancyRound | null>
}

export function useMessagingConsole(input: MessagingConsoleInput) {
  const { vacancyId, roundId } = input

  const messagingSummary = useMessagingSummary(vacancyId, roundId)
  const emailTemplates = useEmailTemplates(vacancyId)

  const preparedOpen = shallowRef(false)
  const preparedCandidate = shallowRef<CandidateSummary | null>(null)
  const activeTab = shallowRef<PreparedMessageTab>('messages')
  const audience = shallowRef<PreparedMessageAudience>('all')

  const isSingleScope = computed(() => preparedCandidate.value !== null)
  const sendCandidates = computed<CandidateSummary[] | null>(() =>
    sendScope(preparedCandidate.value, messagingSummary.summaries.value),
  )
  const sendRoundName = computed(() => {
    const round = input.selectedRound.value
    return round ? roundDisplayName(round) : 'the selected round'
  })

  const preparedMessages = usePreparedMessages(
    vacancyId,
    sendCandidates,
    preparedOpen,
    audience,
  )

  watch([preparedOpen, activeTab], ([isOpen, tab]) => {
    if (isOpen && tab === 'templates') {
      void emailTemplates.load()
      emailTemplates.loadSources('shortlisted')
      emailTemplates.loadSources('rejected')
    }
  })

  function openPrepared(
    candidate?: CandidateSummary,
    initialAudience?: PreparedMessageAudience,
  ) {
    preparedCandidate.value = candidate ?? null
    activeTab.value = 'messages'
    audience.value =
      candidate !== undefined
        ? 'all'
        : initialAudience === 'shortlisted' || initialAudience === 'rejected'
          ? initialAudience
          : 'all'
    preparedOpen.value = true
  }

  function openEmailTemplates() {
    activeTab.value = 'templates'
    preparedOpen.value = true
  }

  async function saveTemplate(
    kind: EmailTemplateKind,
    payload: EmailTemplateWritePayload,
  ): Promise<void> {
    await emailTemplates.save(kind, payload)
    preparedMessages.invalidate()
  }

  async function removeTemplate(kind: EmailTemplateKind): Promise<void> {
    await emailTemplates.remove(kind)
    preparedMessages.invalidate()
  }

  return {
    messagingSummary,
    preparedMessages,
    emailTemplates,
    preparedOpen,
    activeTab,
    audience,
    isSingleScope,
    sendCandidates,
    sendRoundName,
    openPrepared,
    openEmailTemplates,
    saveTemplate,
    removeTemplate,
  }
}
