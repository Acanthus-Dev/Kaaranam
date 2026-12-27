# Benchmarks

What Kaaranam adds to one request. Measured in memory, without a network, database or console, with the Production defaults. A real request takes much longer than these, so the added time is a much smaller share of it.

Measured on 27 December 2026 on a shared 4-core Linux cloud machine. Each number is the median of 15 rounds of 4,000 requests, one at a time. Two identical apps without Kaaranam differed by 0.2 µs or less.

## .NET 10.0.16

| Response | Without | With | Added time | Added memory |
| --- | --- | --- | --- | --- |
| 200, success | 6.8 µs | 7.8 µs | 1.0 µs | 1,072 bytes |
| 404, no route | 5.7 µs | 10.7 µs | 5.0 µs | 6,016 bytes |
| 401, no credentials | 7.4 µs | 11.8 µs | 4.3 µs | 3,656 bytes |
| 400, binding failed | 6.5 µs | 10.5 µs | 4.1 µs | 3,832 bytes |

## .NET 11.0.1

| Response | Without | With | Added time | Added memory |
| --- | --- | --- | --- | --- |
| 200, success | 7.0 µs | 9.3 µs | 2.3 µs | 1,136 bytes |
| 404, no route | 5.9 µs | 13.8 µs | 7.9 µs | 6,032 bytes |
| 401, no credentials | 8.0 µs | 16.1 µs | 8.1 µs | 3,672 bytes |
| 400, binding failed | 6.6 µs | 13.3 µs | 6.7 µs | 3,872 bytes |

As requests per second on one connection, a successful request goes from about 147,000 to 128,000 on .NET 10, and from about 143,000 to 108,000 on .NET 11.

Repeat suppression was on, so most of the failing requests were explained but not logged.

## Run it yourself

```
dotnet run -c Release --project benchmarks/Kaaranam.Benchmarks --framework net10.0
```

## Target

Set by the owner on 27 December 2026, for the added cost per request on a machine like the one above:

| Request | Added time | Added memory |
| --- | --- | --- |
| Successful | At most 5 µs | At most 1.5 KB |
| Failing | At most 15 µs | No target |

Every result above meets it.
