# KCORS.3: The CORS error hides another error

Confidence: Likely

## Cause

The request failed before CORS ran, so the response has no CORS headers. The browser then reports a CORS error, although the real problem is another one.

## Evidence

The request has an `Origin` of another site, the status is 400 or higher, and CORS never ran. It is always shown next to a main explanation. It is Likely, because behind a proxy the app may not know its own address.

## Fix

Fix the main problem first. Then place `UseCors()` before the middleware that rejected the request.

## Example

`UseCors()` stands below `UseAuthorization()`, and the user is not signed in.
