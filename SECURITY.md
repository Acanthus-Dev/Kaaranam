# Security policy

Kaaranam writes about failed requests, and failed requests can contain sensitive data. It hides what it recognises, but no tool recognises everything. **You are responsible for what your app logs, where the logs go and who can read them.**

## What Kaaranam does

- It hides tokens, cookies, passwords, private keys and connection string secrets that it recognises, at every masking level
- Outside Development, by default, it uses the strictest masking level, and writes nothing into responses
- It does not read request bodies, and it sends nothing out of your app

## What it cannot do

- **Recognise every secret.** It looks for known forms, such as JWTs, and for names, such as `password=`. In "Login with hunter2 failed" or "Key sk_live_… was refused", nothing marks the secret
- **Recognise personal data in exception messages.** With `Standard` and `Off`, their text is shown. With `Strict`, only the type of the exception is
- **Clean other logs.** ASP.NET Core, other packages and your own code write their own entries, often with the full exception. Kaaranam does not change them

## Your part

Before you use it with real data:

1. **Keep `Strict`** in production, and in every test environment that has real data. Never set `Off` there.
2. **Keep the header and the body off** where people you do not trust can call the app. They are off by default.
3. **Never run a public server as `Development`.** That turns on the header, the body and the weaker masking.
4. **Add your own sensitive names** to `Masking.Fields` and `Masking.ClaimTypes`, and other forms, such as customer numbers, to `Masking.Patterns`.
5. **Keep secrets and personal data out of exception messages**, route patterns and the text of your own rules.
6. **Protect the logs.** Limit who can read them and how long they are kept, and follow the privacy law that applies to you.
7. **Look at real entries** in a test environment before you go live, and again after you change a masking setting.

[All masking options](docs/OUTPUT-AND-MASKING.md#masking-levels)

## Supported versions

Only the newest version on nuget.org gets fixes. Always update `Acanthus.Kaaranam.AspNetCore` and `Acanthus.Kaaranam.JwtBearer` together.

## Report a problem privately

Do not open a public issue. [Report it here](https://github.com/Acanthus-Dev/Kaaranam/security/advisories/new). Only the maintainers can see your report.

Please include the version, the masking level, the rule ID and the steps to reproduce it. Use a made-up secret in your example, never a real one.

## What counts

- A secret of a kind that Kaaranam [should recognise](docs/OUTPUT-AND-MASKING.md#what-is-always-removed) appears in its log entry, header or body, at any masking level
- Personal data appears although the masking level should hide it
- Kaaranam changes a status code, a sign-in or permission decision, or an existing body
- A request can make Kaaranam crash the app, or use too much memory or time

It is not a security problem that explanations are visible in the response in Development, or if you turn that on yourself. If you find a common kind of secret that Kaaranam does not recognise, please report it privately too.

## If a real secret was exposed

Replace the secret first, and delete it from the logs. Then report the problem.
