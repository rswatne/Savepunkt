# Savepunkt working guide

- Speak Norwegian with the owner. Keep UI, docs and release notes in English.
- Start with git status and PROJECT.md. Read the modules and tests relevant to the task. Preserve existing local changes, backup compatibility, Nordic Blue themes and portable mode.
- Work locally. Push or publish only when the owner explicitly requests it. Preserve repository visibility and history. Leave payment features alone.
- Run build.ps1 and relevant checks while iterating. Use test.ps1 before distribution and test.ps1 -Visual for theme regressions. Summarize failures and final results briefly.
- Version releases semantically in Savepunkt.csproj. Update README.md and CHANGELOG.md when behavior changes. Package on request or at a release milestone. Never include personal data, credentials, live Data directories or test artifacts.
