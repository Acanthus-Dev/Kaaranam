# KCORS.1: The origin is not allowed

Confidence: Certain

## Cause

The page that sent the request is not in the CORS policy, so the browser hides the response from it. Tools such as curl are not affected.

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
