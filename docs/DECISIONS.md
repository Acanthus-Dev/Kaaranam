# Decisions

## Made by the owner

| ID | Decision | Date |
| --- | --- | --- |
| D1 | The name is Kaaranam | 27 Dec 2026 |
| D2 | Support .NET 10 and .NET 11 | 27 Dec 2026 |
| D3 | Support controller APIs, Minimal APIs, MVC and Razor Pages first | 27 Dec 2026 |
| D4 | Incoming requests first; outgoing calls later | 27 Dec 2026 |
| D5 | Output goes to console and logs, and to the response header or body | 27 Dec 2026 |
| D6 | The package runs in all environments, and developers control the options and masking in each | 27 Dec 2026 |
| D7 | Explanations give the cause, the fix and a code sample | 27 Dec 2026 |
| D8 | Tokens and passwords stay hidden even when masking is off | 27 Dec 2026 |
| D9 | Header and body are off by default outside Development | 27 Dec 2026 |
| D10 | Free and open source, in `Acanthus-Dev/Kaaranam` | 27 Dec 2026 |

## Defaults approved by the owner

Proposed while planning and approved on 27 December 2026.

| ID | Decision | Reason |
| --- | --- | --- |
| P1 | MIT licence | Simple, and common for .NET packages |
| P2 | Do not register a missing framework service; warn at startup instead | Registering one could change an app that does not use it |
| P3 | JWT rules in a separate package | The main package stays free of extra dependencies |
| P4 | Outside Development, log the same rule and route once per 60 seconds | Scanners would otherwise fill production logs |
| P5 | Skip the added body when the caller accepts `text/html` | Browsers should keep the app's normal pages |
| P6 | The header has rule IDs only | Headers are often logged by proxies and other tools |
| P7 | No AOT or trimming support in v1.0 | MVC does not support it, and it would limit the design |

## Rejected

| Option | Reason |
| --- | --- |
| Development only | The owner wants every environment |
| Setting `JwtBearerEvents` for the app | It could overwrite the app's own events. Wrapping the authentication service works for every scheme |
| Parsing formatted log text | Structured values are safer, and formatted text may contain secrets |
| Explaining only 4xx codes | Rate limits, CORS and exceptions need other codes |
| A dashboard | Others already offer one. A clear console message is the point of this package |
