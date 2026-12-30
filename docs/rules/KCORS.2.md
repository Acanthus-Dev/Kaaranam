# KCORS.2: The CORS policy does not allow a method or header

Confidence: Certain

## Cause

The origin is allowed, but the policy does not name the method or a header that the browser asks for.

## What you see in the console

In Development:

```
204 OPTIONS /p***   KCORS.2   Certain
Why:  The CORS policy does not allow PUT
Fix:  Add it with WithMethods
      policy.WithMethods("GET", "POST", "<method>");
```

In every other environment, on one line:

```
204 OPTIONS an unknown path KCORS.2 Certain. Why: The CORS policy does not allow PUT. Fix: Add it with WithMethods. TraceId: …
```

## Evidence

The result of the framework's own CORS check on an `OPTIONS` request.

## Fix

Add it with `WithMethods` or `WithHeaders`.

```csharp
policy.WithMethods("GET", "POST", "<method>");
```

## Example

A page sends `PUT`, and the policy has only `WithMethods("GET")`.
