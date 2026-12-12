# STERNENWERK | ARCHIVAR

**Independent engineering intelligence powered by SubQ Savant**

ARCHIVAR AR-03 (FEINSCHLIFF) is a Windows x64 desktop workstation for AI-assisted review of source code and technical documents. Built with C#, .NET 8, WPF, MahApps.Metro and Markdig, it connects directly to the SubQ API.

## Features
- Savant model discovery and streamed or non-streamed Chat Completions.
- Folder and text import, DOCX text extraction and PDF attachments; source line numbering for imported text.
- Separate conversation drafts, retry history, Markdown rendering and export.
- Context estimation, local budget, financial reservations and usage tracking.
- Windows DPAPI protection for the API key; heuristic secret filtering for text imports.

## Quick start
On Windows x64 install the .NET 8 SDK and allow access to NuGet. Extract the source archive, then double-click `START-ARCHIVAR.cmd`. It backs up existing local application data, runs tests, publishes a self-contained executable, runs a Windows self-test and starts the app. Enter your own SubQ API key in the application. Never commit your API key or private project documents.

## Architecture
`Core/` contains the HTTP client, import, context estimation and persistence. `App/` contains the WPF interface and session orchestration. `Tests/` contains regression tests with mocked HTTP responses. The original Russian documentation is retained in `docs/README.ru.md` and the accompanying root documentation.

## Engineering case study
ARTHEVOX, an electronic musical instrument under development, is the intended public demonstration. A saved static review covers four circuit-description files. The review distinguishes possible defects from hypotheses and does not claim physical validation or exhaustive connectivity checks. Private engineering documents are not distributed here.

## Limitations
Token and price estimates are heuristic; actual usage and billing depend on the provider. PDF attachments are transmitted in full without content-level secret scanning. Chat history contains imported documents in plaintext; only the API key is DPAPI-protected. AI findings require independent engineering verification. The supplied archive contains Windows build outputs, but this source-only submission candidate has not been rebuilt or executed in the packaging environment. See LIMITATIONS.md and VERIFICATION.md.

## Licensing
Third-party components are listed in LICENSES.md. The project owner's publication and licensing decision is pending; this package is a review candidate, not an authorized public release.
