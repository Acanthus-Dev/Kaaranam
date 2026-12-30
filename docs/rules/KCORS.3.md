# KCORS.3: The CORS error hides another error

Confidence: Likely

## Cause

The request failed before CORS ran, so the response has no CORS headers. The browser then reports a CORS error, although the real problem is another one.

## What you see in the console

This rule is linked to the main explanation, under "Also". In Development:

```
401 GET /orders   K401.1   Certain
Why:  No credentials were sent
Fix:  Send Authorization: Bearer <token>, or sign in first
Also: KCORS.3  The browser will report a CORS error, but the real problem is the main explanation above
```

In every other environment, on one line:

```
401 GET /orders K401.1 Certain. Why: No credentials were sent. Fix: Send Authorization: Bearer <token>, or sign in first. Also: KCORS.3 The browser will report a CORS error, but the real problem is the main explanation above. TraceId: …
```

## Evidence

The request has an `Origin` of another site, the status is 400 or higher, and CORS never ran. It is always shown next to a main explanation. It is Likely, because behind a proxy the app may not know its own address.

## Fix

Fix the main problem first. Then place `UseCors()` before the middleware that rejected the request.

## Example

`UseCors()` stands below `UseAuthorization()`, and the user is not signed in.
