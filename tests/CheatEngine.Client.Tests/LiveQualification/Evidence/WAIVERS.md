# Client 2.1.0 qualification limits

## Release-only waivers for 2026-12-26

These waivers apply to Client 2.1.0 with the signed SDK 3.1.0 package. Each covers only an unavailable
check. Neither counts as a pass or satisfies a runtime capability gate.

- Cheat Engine 7.7.0.10621 x64 was unavailable. The minimum profile remains `NotExecuted`.
  Checks on 7.7.3.10978 do not establish compatibility with the earlier build.
- Q30.b requires Windows to reuse a process ID on demand. When that cannot be reproduced, record
  `NotExecuted` for Q30.b. Q30.a still requires its own observations. If reuse occurs, record the
  actual outcome and resolve any failure.

The available host still requires S1 through S6 against the release rehearsal packages. The waivers
exclude failures, managed consumer tests and any checks available on the installed host.

## Private development checks on 2026-12-26

The Client build at `b69af50259ff4bd229e31853b1b7ecbaa1342631` used an isolated SDK package built from
`931b5e4e117cb90c1a2ddc6592cf497ee6976015`. On Cheat Engine 7.7.3.10978 x64, both .NET 11.0.1 and
.NET 10.0.15 returned the expected global structure header, two ordered fields and empty final page.
Both runs read two scan pages and released the scanner. Those observations cover the development
packages only. They neither qualify Client 2.1.0 nor remove any experimental diagnostic.

| Private input | SHA-256 |
| --- | --- |
| Client 2.0.1-alpha.0.3 | `F7217B4733C0E37A530A5B7CA6182F6210936AD827520C7AEABFDCF8424559F9` |
| Client.Core 2.0.1-alpha.0.3 | `C29E43E4F5C792564EFEB83C56D9C79BB8FDDCADA34FB06FB608F29A7B47540E` |
| Local SDK candidate | `41759D3CC8C761AAC6BA5C49D7177D4FF4B547001FE4A8DD87A362B638A7C522` |

## Historical Client 2.0.0 qualification limits

The maintainer approved these Client 2.0.0 release-only waivers on 2026-12-13.

- The minimum Cheat Engine 7.7.0.10621 x64 host was unavailable. The results on 7.7.3.10978 do not qualify that host or a .NET 10 plugin.
- Q30.b remains `NotExecuted`. Windows did not provide a reproducible way to reuse a process ID on demand. The separate allocation and target-change check Q30.a passed.

Neither waiver satisfies a runtime capability gate.

See [the run summary](https://github.com/CheatEngineNet/CheatEngine.Client/blob/v2.0.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence/summary.json) and [the individual checks](https://github.com/CheatEngineNet/CheatEngine.Client/blob/v2.0.0/tests/CheatEngine.Client.Tests/LiveQualification/Evidence/receipts.jsonl) for run `20261213T221754Z-758b`.
