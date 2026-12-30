# Output and masking

## Defaults

| Setting | Development | All other environments |
| --- | --- | --- |
| Log | On, several lines, with code sample | On, one structured line |
| Response header | On | Off |
| Response body | On | Off |
| Masking level | Standard | Strict |
| Hints | Off | Off |
| Repeat suppression | Off | On, 60 seconds |

The developer can change every value in any environment. If the header or body is turned on outside Development, log one startup warning that explanations are visible to callers.

## Log

Category: `Kaaranam`.

| Case | Level |
| --- | --- |
| Status 500 or higher | Warning |
| Status 400 to 499, CORS, and redirects from 1.1 | Information |
| Hints | Debug |
| Kaaranam's own errors and startup warnings | Warning |

Development format:

```
403 GET /reports   K403.1   Certain
Why:  This needs one of these roles: Manager
Fix:  Give the user a role, or change the policy
      builder.Services.AddAuthorization(o =>
          o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
Also: KCORS.3  The browser will report a CORS error, but the real problem is the main explanation above
```

Structured values, in every environment: `RuleId`, `Confidence`, `StatusCode`, `Method`, `Route`, `Why`, `Fix`, `LinkedRules`, `TraceId`. When present: `Evidence`, `CodeSample` and `Skipped`. `RuleId` is `KNONE` when nothing matched. Use the route pattern, not the raw path, whenever an endpoint is known.

**Repeat suppression** stops scanners from filling production logs. The same problem is logged once per window: the same rule, route, status, type of the root exception and linked rules. So a 422 is still logged after a 409 from the same endpoint. The next entry says how many were skipped. Limit the number of tracked entries, so memory cannot grow without bound.

## Response header

`X-Kaaranam: K403.1`

The header has the main rule ID only. Linked rule IDs may follow, separated by commas. Never put a cause or value in it. If nothing matched, send no header.

## Response body

Add one field, `kaaranam`, to problem details:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403,
  "kaaranam": {
    "rule": "K403.1",
    "confidence": "certain",
    "why": "This needs one of these roles: Manager",
    "fix": "Give the user a role, or change the policy",
    "linked": []
  }
}
```

| Situation | Log | Header | Body |
| --- | --- | --- | --- |
| Empty error response | Yes | Yes | New problem details |
| Response is already problem details | Yes | Yes | Extra field |
| Any other body | Yes | Yes | No |
| Exception with no handler | Yes | No | No |
| Rejected by Kestrel | Yes | No | No |
| 204, 304 or `HEAD` | Yes | Yes | No |
| Redirect, if a rule matches (from 1.1) | Yes | Yes | No |
| The caller has disconnected | No | No | No |

A new body is written only when all of these are true: the response has not started, the status is 400 or higher, no `Content-Length` is set, and the `Accept` header does not list `text/html`.

For existing problem details there are two routes. MVC results are changed in the result filter. All others use `ProblemDetailsOptions.CustomizeProblemDetails`, after calling the app's own callback. Both routes are tested on .NET 10 and .NET 11:

| Source of the problem details | Extra field |
| --- | --- |
| Controllers: `[ApiController]`, `Problem()`, `ValidationProblem()`, or a returned `ProblemDetails` | Yes. The field is removed from the object again after writing, because an app may reuse it |
| Exception handler, status code pages, developer page and `Results.Problem()`, with `AddProblemDetails()` | Yes |
| `Results.Problem()` without `AddProblemDetails()` | No. The framework writes it without any service that can be extended. Header and log still have the explanation |

The last row also applies to `TypedResults.Problem()` and `Results.ValidationProblem()`. In that case a validation error is explained as K400.10, not K400.5, because Kaaranam cannot see the problem details. Kaaranam does not call `AddProblemDetails()` itself: that would change the app's own responses.

## Masking classes

| Class | Contents | Off | Standard | Strict |
| --- | --- | --- | --- | --- |
| `S` Secret | Tokens, cookies, passwords, API keys, connection strings | Hidden | Hidden | Hidden |
| `P` Personal | User ID, email, claim values | Shown | Partly hidden | Hidden |
| `I` Input | Submitted values, raw paths, host names | Shown | Partly hidden | Hidden |
| `C` Configuration | Expected audience and issuer, roles, claim types, origins | Shown | Shown | Hidden |
| `X` Exception text | Exception messages and reasons | Shown, scrubbed | Shown, scrubbed | Type name only |
| `N` Name | Rule ID, status, route pattern, field, type and scheme names | Shown | Shown | Shown |

- **Hidden** is written as `***`.
- **Partly hidden** keeps the first two characters: `ab***`. Values of four characters or fewer are fully hidden.
- When a value is hidden, the sentence must still make sense: "this needs a role that the user does not have".
- Raw paths can contain personal data. In Strict, show the route pattern, or "an unknown path" if there is no endpoint.
- In Strict, do not suggest close routes in the response body. Logs may include them.

## Removing secrets

The scrubber runs on every value of every class, at every level, as the last step before output.

| Remove | Notes |
| --- | --- |
| JWTs | Three base64url parts separated by dots, starting with `eyJ` |
| Authorization values | Anything after `Bearer ` or `Basic ` |
| Connection string secrets | `Password=`, `Pwd=`, `AccountKey=`, `SharedAccessKey=` and similar |
| Named fields | Default names below, plus the developer's own |
| Private keys | PEM blocks |

Default field names, ignoring case: `password`, `pwd`, `secret`, `token`, `access_token`, `refresh_token`, `id_token`, `api_key`, `apikey`, `client_secret`, `authorization`, `cookie`, `pin`, `otp`, `cvv`, `cardNumber`, `aadhaar`, `aadhaarNumber`, `pan`, `ssn`.

Collectors must not store raw credentials in evidence at all. Record only facts such as "Authorization header present: yes".

**The `Location` header is never shown**, at any level and in any output. It can contain return addresses and the `state` value of a sign-in.

## Hiding more

Developers can add field names, claim types and regular expressions. A regular expression runs with a short timeout. If it times out, hide the whole value.
