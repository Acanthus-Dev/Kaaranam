# KCORS.2: The CORS policy does not allow a method or header

Confidence: Certain

## Cause

The origin is allowed, but the policy does not name the method or a header that the browser asks for.

## Evidence

The result of the framework's own CORS check on an `OPTIONS` request.

## Fix

Add it with `WithMethods` or `WithHeaders`.

```csharp
policy.WithMethods("GET", "POST", "<method>");
```

## Example

A page sends `PUT`, and the policy has only `WithMethods("GET")`.
