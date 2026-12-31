# Output and masking

What Kaaranam writes, where it writes it, and what it hides.

## Defaults

| Setting | Development | All other environments |
| --- | --- | --- |
| Log | On, several lines, with code sample | On, one structured line |
| Response header | On | Off |
| Response body | On | Off |
| Masking level | Standard | Strict |
| Hints | Off | Off |
| The same problem again | Logged every time | Logged once in 60 seconds |

Every value can be changed, in every environment. See [Options](API.md#options). If the header or the body is on outside Development, a warning at startup says that your callers can see it.

## Log

The category is `Kaaranam`.

| Case | Level |
| --- | --- |
| Status 500 or higher | Warning |
| Status 400 to 499, and CORS | Information |
| Hints | Debug |
| Kaaranam's own errors and warnings at startup | Warning |

In Development:

```
403 GET /reports   K403.1   Certain
Why:  This needs one of these roles: Manager
Fix:  Give the user a role, or change the policy
      builder.Services.AddAuthorization(o =>
          o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
Also: KCORS.3  The browser will report a CORS error, but the real problem is the main explanation above
```

In every other environment, the same request gives one line:

```
403 GET /reports K403.1 Certain. Why: This needs a role that the user does not have. Fix: Give the user a role, or change the policy. Also: KCORS.3 The browser will report a CORS error, but the real problem is the main explanation above. TraceId: …
```

Every entry has these structured values: `RuleId`, `Confidence`, `StatusCode`, `Method`, `Route`, `Why`, `Fix`, `LinkedRules` and `TraceId`. When there is something to say, also `Evidence`, `CodeSample` and `Skipped`. `RuleId` is `KNONE` if no rule matched. `Route` is the route pattern whenever an endpoint is known, not the address. [How to use them](guide/production.md#structured-values)

### The same problem again

Scanners and retries can cause thousands of equal errors. The same problem is logged once in 60 seconds, and the next entry says how many were skipped. "The same" means that all of these are equal: the rule, the route, the status, the type of the exception and the linked rules. A 422 is still logged after a 409 from the same endpoint.

All addresses without a route count as one, so different unknown addresses share one entry.

## Response header

`X-Kaaranam: K403.1`

The header has only rule IDs: the main one, and linked ones after it, separated by commas. It never has a cause or a value. If no rule matched, there is no header.

## Response body

Problem details get one more field, `kaaranam`:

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
| The caller has disconnected | No | No | No |

An empty response gets a new body only if all of these are true: the response has not started, the status is 400 or higher, no `Content-Length` is set, and the caller does not accept `text/html`. An existing body is never replaced.

Not every problem details response can be extended:

| Where it comes from | Extra field |
| --- | --- |
| Controllers: `[ApiController]`, `Problem()`, `ValidationProblem()`, or a returned `ProblemDetails` | Yes |
| Exception handler, status code pages, developer page and `Results.Problem()`, with `AddProblemDetails()` | Yes |
| `Results.Problem()` without `AddProblemDetails()` | No. The header and the log still have the explanation |

The last row also applies to `TypedResults.Problem()` and `Results.ValidationProblem()`. A validation error is then explained as K400.10 and not as K400.5, because Kaaranam cannot see its fields. Add `builder.Services.AddProblemDetails()` to change that. Kaaranam does not add it for you, because it would change your app's own responses.

## Masking levels

Every value in an explanation belongs to a class. The level decides what happens to it:

| Class | Contents | Off | Standard | Strict |
| --- | --- | --- | --- | --- |
| `S` Secret | Tokens, cookies, passwords, API keys, connection strings | Hidden | Hidden | Hidden |
| `P` Personal | User ID, email, claim values | Shown | Partly hidden | Hidden |
| `I` Input | Submitted values, raw paths, host names | Shown | Partly hidden | Hidden |
| `C` Configuration | Expected audience and issuer, roles, claim types, origins | Shown | Shown | Hidden |
| `X` Exception text | Exception messages and reasons | Shown, scrubbed | Shown, scrubbed | Type name only |
| `N` Name | Rule ID, status, route pattern, field, type and scheme names | Shown | Shown | Shown |

- **Hidden** values are left out and the sentence changes, as in "this needs a role that the user does not have". Where that is not possible, you see `***`.
- **Partly hidden** values keep the first two characters: `ab***`. Values of four characters or fewer are hidden completely.
- Addresses can contain personal data. With `Strict`, you see the route pattern, or "an unknown path" if no route matched.

## What is always removed

These secrets are removed from everything that Kaaranam writes, at every level, as the last step before the output. A secret without a known form or name next to it cannot be recognised. [Your part](../SECURITY.md#your-part)

| Removed | Examples |
| --- | --- |
| JWTs | Three parts separated by dots, starting with `eyJ` |
| Authorization values | Anything after `Bearer ` or `Basic ` |
| Secrets in connection strings | `Password=`, `Pwd=`, `AccountKey=`, `SharedAccessKey=` and similar |
| Values of secret fields | The names below, and your own |
| Private keys | PEM blocks |

These field names are always secret, in upper or lower case: `password`, `pwd`, `secret`, `token`, `access_token`, `refresh_token`, `id_token`, `api_key`, `apikey`, `client_secret`, `authorization`, `cookie`, `pin`, `otp`, `cvv`, `cardNumber`, `aadhaar`, `aadhaarNumber`, `pan`, `ssn`.

Kaaranam itself never stores a token or a cookie. It notes only facts, such as "there was an Authorization header". The message of an exception can contain a secret, so it goes through the same removal.

## Hide more

```csharp
builder.Services.AddKaaranam(options =>
{
    options.Masking.Fields.Add("employeeCode");
    options.Masking.ClaimTypes.Add("department");
    options.Masking.Patterns.Add(@"INV-\d+");
});
```

A pattern is a regular expression. If it takes too long on a value, the whole value is hidden. Test your patterns: one that is too broad hides the text you need.
