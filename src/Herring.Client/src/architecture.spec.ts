import { describe, expect, it } from 'vitest'

const sourceFiles = import.meta.glob<string>('./**/*.{ts,vue}', {
  query: '?raw',
  import: 'default',
  eager: true,
})

const IMPORT_PATTERN = /from\s+['"]([^'"]+)['"]/g
const WRAPPER_VM_PATTERN = /\bwrapper\.vm\b/
const SNAPSHOT_PATTERN = /\btoMatch(?:Inline)?Snapshot\s*\(/

function collectImports(content: string): string[] {
  const targets: string[] = []
  for (const match of content.matchAll(IMPORT_PATTERN)) {
    const target = match[1]
    if (target) {
      targets.push(target)
    }
  }
  return targets
}

describe('domain: client feature-slice and ADR boundaries', () => {
  it('features never import from pages', () => {
    const violations: string[] = []

    for (const [path, content] of Object.entries(sourceFiles)) {
      if (!path.startsWith('./features/')) continue
      for (const target of collectImports(content)) {
        if (target.startsWith('@/pages/') || target.includes('/pages/')) {
          violations.push(`${path} -> ${target}`)
        }
      }
    }

    expect(
      violations,
      'Features must not import from src/pages/ (AGENTS.md, docs/agents/vue.md).',
    ).toEqual([])
  })

  it('production feature modules never import a sibling feature internals', () => {
    const violations: string[] = []

    for (const [path, content] of Object.entries(sourceFiles)) {
      if (!path.startsWith('./features/') || path.endsWith('.spec.ts')) continue
      const featureMatch = path.match(/^\.\/features\/([^/]+)\//)
      const currentFeature = featureMatch?.[1]
      if (!currentFeature) continue

      for (const target of collectImports(content)) {
        const siblingMatch = target.match(/^@\/features\/([^/]+)\/(.+)$/)
        if (!siblingMatch) continue
        const [, targetFeature, subpath] = siblingMatch
        if (targetFeature && targetFeature !== currentFeature && subpath?.includes('/')) {
          violations.push(`${path} -> ${target}`)
        }
      }
    }

    expect(
      violations,
      'Cross-feature imports must use the sibling feature root modules only, never nested internals like components/ (AGENTS.md, .agents/skills/vue-feature-slices/SKILL.md).',
    ).toEqual([])
  })

  it('forbids App* UI wrappers and src/shared/ui (ADR-0007)', () => {
    const violations = Object.keys(sourceFiles).filter((path) => {
      if (path === './App.vue') return false
      if (path.startsWith('./shared/ui/')) return true
      return /\/App[^/]+\.vue$/.test(path)
    })

    expect(
      violations,
      'Use Nuxt UI v4 U* components directly instead of App* wrappers or src/shared/ui/ (docs/adr/0007-nuxt-ui-as-ui-source-of-truth.md).',
    ).toEqual([])
  })

  it('specs avoid wrapper.vm internals and snapshot assertions (ADR-0003)', () => {
    const violations: string[] = []

    for (const [path, content] of Object.entries(sourceFiles)) {
      if (!path.endsWith('.spec.ts') || path === './architecture.spec.ts') continue
      if (WRAPPER_VM_PATTERN.test(content)) {
        violations.push(`${path} uses wrapper.vm`)
      }
      if (SNAPSHOT_PATTERN.test(content)) {
        violations.push(`${path} uses snapshot assertion`)
      }
    }

    expect(
      violations,
      'Assert user-visible outcomes instead of wrapper.vm internals or snapshots (docs/agents/vue.md, docs/agents/testing.md).',
    ).toEqual([])
  })
})
