# KCORS.4: No CORS policy was found

Confidence: Certain

## Cause

The app calls `UseCors()`, but there is no default policy, or the named policy does not exist.

## Evidence

The CORS middleware's `NoCorsPolicyFound` log event.

## Fix

Add a default policy, or correct the name.

## Example

`app.UseCors("web")`, and the policy is called `Web`.
