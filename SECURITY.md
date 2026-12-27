# Security policy

## Supported versions

Only the newest version on nuget.org gets fixes. Always update `Acanthus.Kaaranam.AspNetCore` and `Acanthus.Kaaranam.JwtBearer` together.

## Report a problem privately

Do not open a public issue. [Report it here](https://github.com/Acanthus-Dev/Kaaranam/security/advisories/new). Only the maintainers can see your report.

Please include the version, the masking level, the rule ID and the steps to reproduce it. Use a made-up secret in your example, never a real one.

## What counts

- A token, cookie, password, private key or connection string secret appears in a log, header or body, at any masking level
- Personal data appears although the masking level should hide it
- Kaaranam changes a status code, a sign-in or permission decision, or an existing body
- A request can make Kaaranam crash the app, or use too much memory or time

It is not a security problem that explanations are visible in the response in Development, or if you turn that on yourself.

## If a real secret was exposed

Replace the secret first. Then report the problem.
