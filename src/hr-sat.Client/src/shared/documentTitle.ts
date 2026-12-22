export const BRAND_TITLE = 'Herring'

export function formatDocumentTitle(section?: string | null): string {
  const trimmed = section?.trim()
  return trimmed ? `${trimmed} — ${BRAND_TITLE}` : BRAND_TITLE
}

export function setDocumentTitle(section?: string | null): void {
  document.title = formatDocumentTitle(section)
}
