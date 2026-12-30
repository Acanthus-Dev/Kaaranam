# KCORS.1: The origin is not allowed

Confidence: Certain

## Cause

The page that sent the request is not in the CORS policy, so the browser hides the response from it. Tools such as curl are not affected.

## What you see in the console

In Development:

```
200 GET /products/{id:int}   KCORS.1   Certain
Why:  Origin https://shop.example is not in the CORS policy, so the browser blocks the response
Fix:  Add that exact origin, with scheme and port and no trailing slash
      builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
          .WithOrigins("https://<your-site>")));
```

In every other environment, on one line:

```
200 GET /products/{id:int} KCORS.1 Certain. Why: The request's origin is not in the CORS policy, so the browser blocks the response. Fix: Add that exact origin, with scheme and port and no trailing slash. TraceId: …
```

## Evidence

The result of the framework's own CORS check. Requests from the app's own pages are ignored.

## Fix

Add the exact origin: scheme, host and port, without a slash at the end.

```csharp
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins("https://<your-site>")));
```

## Example

`WithOrigins("https://shop.example/")` never matches, because of the last slash.
