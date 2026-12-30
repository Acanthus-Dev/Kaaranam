# KAPP.1: The endpoint returned the status itself

Confidence: Certain

## Cause

The app's own code chose this status. No framework check was involved.

## What you see in the console

In Development:

```
409 POST /orders/{id:int}/ship   KAPP.1   Certain
Why:  POST /orders/{id:int}/ship returned 409 itself
Fix:  Look in that handler
```

In every other environment, on one line:

```
409 POST /orders/{id:int}/ship KAPP.1 Certain. Why: POST /orders/{id:int}/ship returned 409 itself. Fix: Look in that handler. TraceId: …
```

## Evidence

The endpoint ran, the status is 400 or higher, and there is no rule for that status.

## Fix

Look in the handler that is named. To explain your own statuses, write a custom rule: see `IResponseRule` in the README.

## Example

`return Results.Conflict();`
