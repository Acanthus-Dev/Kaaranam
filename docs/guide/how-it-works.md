# How it works

ASP.NET Core knows why it refuses a request, but it rarely tells you. Kaaranam listens while the request runs, and puts the pieces together at the end.

## What happens in a request

1. `AddKaaranam()` puts one middleware in front of everything else in your app.
2. Your app runs as usual. While it runs, Kaaranam notes facts: which route matched, which sign-in schemes ran, which requirement was not met, which parameter did not fit.
3. If the response is an error, or if CORS blocks it, Kaaranam compares the facts with its rules.
4. The best matching rule becomes the explanation. Private values are hidden, and the explanation goes to the log, the header and the body, depending on your settings.
5. The facts are dropped.

A successful request stops after step 2, so it costs very little. [The measurements](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/BENCHMARKS.md)

## Read an explanation

```
403 GET /reports   K403.1   Certain
Why:  This needs one of these roles: Manager
Fix:  Give the user a role, or change the policy
      builder.Services.AddAuthorization(o =>
          o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
```

| Part | Meaning |
| --- | --- |
| `403` | The status code that the caller received |
| `GET /reports` | The method and the route pattern. If no route matched, the path, partly hidden |
| `K403.1` | The rule. [Its page](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/rules/README.md) says more. An ID is never changed or used again |
| `Certain` | How sure Kaaranam is |
| `Why` | The cause |
| `Fix` | What to change. Names in angle brackets, such as `<role>`, are for you to fill in |
| `Also` | A second problem in the same request, with its own rule |

## How sure it is

| Word | Meaning | The text starts with |
| --- | --- | --- |
| `Certain` | The framework reported this exact cause | `Why` |
| `Likely` | The evidence fits, but another cause is possible | `Probably` |
| `Hint` | Not an answer, but something to look at. Hints are off by default | `Note` |

If two rules match, `Certain` wins against `Likely`, and the more exact rule wins against the more general one.

## When no rule matches

Kaaranam does not guess. It logs `KNONE` in place of a rule ID, with the facts it has. Here, a middleware answered 418 before any endpoint ran:

```
418 GET an unknown path   KNONE   None
No explanation available
Evidence: stopped at: App
```

`KNONE` has no page of its own. If you see it often for the same kind of response, please [open an issue](https://github.com/Acanthus-Dev/Kaaranam/issues), or [write your own rule](https://github.com/Acanthus-Dev/Kaaranam/blob/main/docs/API.md#custom-rules).

## 401 or 403

The two are easy to mix up:

| Status | Means | Look at |
| --- | --- | --- |
| 401 Unauthorized | The app does not know who is calling. Nothing was sent, or it was rejected | The token, the cookie, the sign-in settings |
| 403 Forbidden | The app knows who is calling, and this user may not do it | The roles, the claims, the policy |

A new token does not help with a 403, unless it has another role or claim.

## CORS

A browser lets a page read an answer from another origin only if that answer allows it. An origin is the scheme, the host and the port together, so `https://shop.example` and `http://shop.example` are two different origins.

This makes CORS problems confusing:

- **The server did nothing wrong.** It often answers 200. Only the browser refuses to show the answer to the page, so the server's log looks fine.
- **Another error can hide behind it.** If a 401 leaves the app without CORS headers, the browser reports only the CORS problem. Kaaranam explains the 401, and adds `Also: KCORS.3`.
- **Some requests ask first.** Before a `PUT`, for example, the browser sends an `OPTIONS` request. If that one fails, the `PUT` is never sent.

Tools such as curl and Postman do not check CORS. A request that works there can still fail in the browser.

## What it does not do

It does not change a status code, a redirect, a decision or an existing body. It does not read request bodies, and it sends nothing out of your app. [Safety and privacy](https://github.com/Acanthus-Dev/Kaaranam/blob/main/README.md#safety-and-privacy)
