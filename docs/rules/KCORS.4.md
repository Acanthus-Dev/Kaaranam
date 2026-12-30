# KCORS.4: No CORS policy was found

Confidence: Certain

## Cause

The app calls `UseCors()`, but there is no default policy, or the named policy does not exist.

## What you see in the console

In Development:

```
200 GET /products/{id:int}   KCORS.4   Certain
Why:  CORS ran, but no policy was found
Fix:  Add a default policy, or correct the policy name
```

In every other environment, on one line:

```
200 GET /products/{id:int} KCORS.4 Certain. Why: CORS ran, but no policy was found. Fix: Add a default policy, or correct the policy name. TraceId: …
```

## Evidence

The CORS middleware's `NoCorsPolicyFound` log event.

## Fix

Add a default policy, or correct the name.

## Example

`app.UseCors("web")`, and the policy is called `Web`.
