# Coding standards

Adopt the formatter, ESLint rules, TypeScript settings, module boundaries and test conventions of the pinned Bitwarden revision. Document baseline commands in Phase 02.

| Element | Convention |
| --- | --- |
| Classes, interfaces and types | PascalCase |
| Functions and variables | camelCase |
| Constants, filenames and imports | Upstream convention |
| Directory names | kebab-case where consistent with upstream |
| Tests | Describe expected behavior and use synthetic data |
| Errors | Use explicit outcome types or descriptive domain errors |
| Checks | Upstream formatting, linting and TypeScript type checking |

- Keep matching logic deterministic and independently testable. Keep DOM, browser messaging, Angular and vault access behind existing integration boundaries.
- Validate external input and constrain domain input types. Prefer clear types to untyped values and unnecessary assertions.
- Use existing services and data models where they preserve correctness. Avoid duplicate vault and cryptographic logic and unnecessary dependencies.
- Document the rationale for security-sensitive behavior, including lifecycle and failure handling.
- Address lint or compiler errors at the source. Keep unrelated formatting and refactoring out of resolver patches.
