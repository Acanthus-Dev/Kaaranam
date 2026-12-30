# Rule pages

One page for each rule: the cause, what you see in the console, the evidence and the fix. IDs never change, so you can search for them.

`KNONE` is not a rule. It means that none of these matched. [What to do then](../guide/how-it-works.md#when-no-rule-matches)

| Rule | Meaning | Confidence |
| --- | --- | --- |
| [K400.1](K400.1.md) | A parameter has the wrong type | Certain |
| [K400.2](K400.2.md) | A required parameter is missing | Certain |
| [K400.3](K400.3.md) | The JSON body is invalid | Certain |
| [K400.4](K400.4.md) | The request has no body | Certain |
| [K400.5](K400.5.md) | Validation failed | Certain |
| [K400.6](K400.6.md) | The antiforgery token is missing or invalid | Certain |
| [K400.7](K400.7.md) | .NET 11 blocked a form from another site | Certain |
| [K400.8](K400.8.md) | The host name is not allowed | Certain |
| [K400.9](K400.9.md) | The server rejected a malformed request | Certain |
| [K400.10](K400.10.md) | The endpoint returned 400 itself | Certain |
| [K401.1](K401.1.md) | No credentials were sent | Certain |
| [K401.2](K401.2.md) | The Authorization header was not read | Likely |
| [K401.3](K401.3.md) | The token expired | Certain |
| [K401.4](K401.4.md) | The token is for another audience | Certain |
| [K401.5](K401.5.md) | The token has another issuer | Certain |
| [K401.6](K401.6.md) | The token's signature is not valid | Certain |
| [K401.7](K401.7.md) | The identity provider's settings could not be loaded | Likely |
| [K401.8](K401.8.md) | Signed in with the wrong scheme | Certain |
| [K401.9](K401.9.md) | Permission was checked before sign-in | Likely |
| [K401.10](K401.10.md) | The endpoint returned 401 itself | Certain |
| [K401.11](K401.11.md) | The credentials were rejected | Certain |
| [K403.1](K403.1.md) | A role is missing | Certain |
| [K403.2](K403.2.md) | A claim is missing | Certain |
| [K403.3](K403.3.md) | The role is in another claim | Likely |
| [K403.4](K403.4.md) | A requirement was not met | Certain |
| [K403.5](K403.5.md) | The action accepts HTTPS only | Likely |
| [K403.6](K403.6.md) | The WebSocket origin is not allowed | Likely |
| [K403.7](K403.7.md) | The endpoint returned 403 itself | Certain |
| [K404.1](K404.1.md) | No route matches | Certain |
| [K404.2](K404.2.md) | A route constraint was not met | Certain |
| [K404.3](K404.3.md) | The endpoint returned 404 itself | Certain |
| [K404.4](K404.4.md) | A static file was not found | Likely |
| [K405.1](K405.1.md) | The method is not allowed | Certain |
| [K405.2](K405.2.md) | A CORS check reached routing | Certain |
| [K406.1](K406.1.md) | The app cannot produce the requested type | Certain |
| [K413.1](K413.1.md) | The request is too large | Certain |
| [K415.1](K415.1.md) | The content type is not accepted | Certain |
| [KCORS.1](KCORS.1.md) | The origin is not allowed | Certain |
| [KCORS.2](KCORS.2.md) | The CORS policy does not allow a method or header | Certain |
| [KCORS.3](KCORS.3.md) | The CORS error hides another error | Likely |
| [KCORS.4](KCORS.4.md) | No CORS policy was found | Certain |
| [K503.1](K503.1.md) | The rate limit was reached | Certain |
| [K503.2](K503.2.md) | A health check reported Unhealthy | Likely |
| [K504.1](K504.1.md) | The app's request timeout ended the request | Certain |
| [K500.1](K500.1.md) | A service is not registered | Certain |
| [K500.2](K500.2.md) | A scoped service was used by a singleton | Certain |
| [K500.3](K500.3.md) | The returned object refers back to itself | Certain |
| [K500.4](K500.4.md) | PostgreSQL accepts only UTC dates | Certain |
| [K500.5](K500.5.md) | One DbContext was used twice at once | Certain |
| [K500.6](K500.6.md) | The database call failed | Likely |
| [K500.7](K500.7.md) | Middleware is missing | Certain |
| [K500.8](K500.8.md) | No default authentication scheme | Certain |
| [K500.9](K500.9.md) | More than one route matches | Certain |
| [K500.10](K500.10.md) | A null value was used | Likely |
| [K500.11](K500.11.md) | A client error was reported as 500 | Certain |
| [K500.99](K500.99.md) | Another exception | Certain |
| [KAPP.1](KAPP.1.md) | The endpoint returned the status itself | Certain |
