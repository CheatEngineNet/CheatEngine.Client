# Client 2.0.0 qualification limits

The maintainer approved these Client 2.0.0 release-only waivers on 2026-12-13.

- The minimum Cheat Engine 7.7.0.10621 x64 host was unavailable. The results on 7.7.3.10978 do not qualify that host or a .NET 10 plugin.
- Q30.b remains `NotExecuted`. Windows did not provide a reproducible way to reuse a process ID on demand. The separate allocation and target-change check Q30.a passed.

Neither waiver satisfies a runtime capability gate.

See [the run summary](summary.json) and [the individual checks](receipts.jsonl) for run `20261213T221754Z-758b`.
